using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Exams;

/// <summary>
/// Sınav yönetimi. Okuma ders kapsamına tabidir; değişiklik yalnızca derse atanmış öğretim elemanına açıktır.
/// Kilitli sınavın kilidini açma ve arşivleme fakültenin Dekanlık Yönetimindedir.
/// Durum akışı: Taslak → Tamamlandı → Kilitli → Arşiv. Taslak ve tamamlanmış sınav düzenlenebilir; değişiklik
/// sonuçları etkiliyorsa yeniden puanlanır. Kilitli ve arşivlenmiş sınav değiştirilemez.
/// </summary>
public class SinavServisi(
    IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, DersKapsami kapsam, SinavErisimi erisim, NotlandirmaServisi notlandirma,
    OptikIceAktarmaServisi optik)
{
    // exam_questions.max_points: numeric(8,4)
    private const int PuanOndaliklari = 4;

    // ---------- Okuma (kapsama tabi) ----------

    public async Task<List<SinavDto>> ListeleAsync(Guid? dersId, CancellationToken ct)
    {
        var sorgu = await erisim.GorunurSinavlarAsync(ct);
        if (dersId is { } cid)
            sorgu = sorgu.Where(e => e.DersId == cid);

        return await DtolaraDonusturAsync(sorgu.OrderByDescending(e => e.SinavTarihi).ThenBy(e => e.Ad), sorularla: false, ct);
    }

    public async Task<SinavDto> GetirAsync(Guid id, CancellationToken ct)
    {
        var sorgu = await erisim.GorunurSinavlarAsync(ct);
        var dtolar = await DtolaraDonusturAsync(sorgu.Where(e => e.Id == id), sorularla: true, ct);
        // Görülemeyen sınav ile olmayan sınav aynı cevabı verir: varlığı sızdırılmaz.
        return dtolar.FirstOrDefault() ?? throw new BulunamadiHatasi("Sınav bulunamadı.");
    }

    // ---------- Oluşturma / düzenleme ----------

    public async Task<SinavDto> OlusturAsync(SinavOlusturmaIstegi istek, CancellationToken ct)
    {
        var gorunur = await kapsam.GorunurDerslerAsync(ct);
        if (!await gorunur.AnyAsync(c => c.Id == istek.DersId, ct))
            throw new HataliIstekHatasi("Ders bulunamadı.");
        await kapsam.DonemAcikDogrulaAsync(istek.DersId, ct);
        if (!await kapsam.YonetYetkisiAsync(istek.DersId, ct))
            throw new YasakHatasi("Yalnızca derse atanmış öğretim elemanı sınav oluşturabilir.");

        await DogrulaAsync(istek, guncelSablonId: null, ct);
        await SiraDogrulaAsync(istek.DersId, istek.Tur, ct);

        var sinav = new Sinav
        {
            DersId = istek.DersId,
            OlusturanKullaniciId = guncelKullanici.KullaniciId
                ?? throw new YetkisizHatasi(),
            Durum = SinavDurumu.Taslak
        };
        Uygula(sinav, istek);
        db.Sinavlar.Add(sinav);
        SorularEsitle(sinav, []);

        await db.SaveChangesAsync(ct);
        return await YukleAsync(sinav.Id, ct);
    }

    public async Task<SinavDto> GuncelleAsync(Guid id, SinavIstegi istek, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(id, ct);
        SinavKurallari.NotlanabilirDogrula(sinav);
        await DogrulaAsync(istek, sinav.OptikSablonId, ct);
        if (istek.Bicim != sinav.Bicim && await VeriVarMiAsync(id, ct))
            throw new HataliIstekHatasi("Veri yüklenmiş sınavın biçimi (çoktan seçmeli / açık uçlu / karma) değiştirilemez.", "Format");
        if (sinav.Bicim == SinavBicimi.Karma && istek.Bicim == SinavBicimi.Karma
            && (istek.CokluSecimSayisi != sinav.CokluSecimSayisi || istek.SoruSayisi != sinav.SoruSayisi)
            && await VeriVarMiAsync(id, ct))
            throw new HataliIstekHatasi(
                "Veri yüklenmiş karma sınavda soru sayısı ve çoktan seçmeli kısmın büyüklüğü değiştirilemez (puanlar başka sorulara kayar).",
                "MultipleChoiceCount");

        var soruSayiDegisen = istek.SoruSayisi != sinav.SoruSayisi
            || (istek.Bicim == SinavBicimi.Karma ? istek.CokluSecimSayisi : null) != sinav.CokluSecimSayisi;
        var sablonDegisen = istek.OptikSablonId != sinav.OptikSablonId;
        Uygula(sinav, istek);
        var sorular = await db.SinavSorulari.Where(q => q.SinavId == id).ToListAsync(ct);
        SorularEsitle(sinav, sorular);

        // Cevap anahtarı soru sayısına bağlıdır: sayı değişince anahtarlar silinir; azalan kitapçıkların anahtarı da.
        var kitapciklar = NotlandirmaServisi.Kitapciklar(sinav).ToList();
        db.CevapAnahtarlari.RemoveRange(await db.CevapAnahtarlari
            .Where(k => k.SinavId == id && (soruSayiDegisen || !kitapciklar.Contains(k.Kitapcik))).ToListAsync(ct));
        db.KitapcikSoruHaritalari.RemoveRange(await db.KitapcikSoruHaritalari
            .Where(m => m.SinavId == id && (soruSayiDegisen || !kitapciklar.Contains(m.Kitapcik))).ToListAsync(ct));

        await db.SaveChangesAsync(ct);
        if (soruSayiDegisen || sablonDegisen)
            await optik.YenidenAyristirAsync(sinav, ct);
        await SorularDegistiktenSonraAsync(sinav, ct);
        return await YukleAsync(id, ct);
    }

    /// <summary>Soru listesini bütün olarak kaydeder (1..QuestionCount, her numara bir kez).</summary>
    public async Task<SinavDto> SorularAyarlaAsync(Guid id, SinavSorulariIstegi istek, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(id, ct);
        SinavKurallari.NotlanabilirDogrula(sinav);

        var ogeler = istek.Sorular;
        var numaralar = ogeler.Select(q => q.Numara).ToHashSet();
        if (ogeler.Count != sinav.SoruSayisi || numaralar.Count != ogeler.Count
            || numaralar.Any(n => n < 1 || n > sinav.SoruSayisi))
            throw new HataliIstekHatasi(
                $"Sorular 1'den {sinav.SoruSayisi}'e kadar numaralanmalı ve her numara bir kez yer almalı.");

        if (!sinav.SkorlarDagitmaDinamik)
        {
            if (ogeler.Any(q => q.EnFazlaSkorlar is not > 0 || decimal.Round(q.EnFazlaSkorlar.Value, PuanOndaliklari) != q.EnFazlaSkorlar))
                throw new HataliIstekHatasi(
                    $"Her sorunun puanı sıfırdan büyük olmalı (en fazla {PuanOndaliklari} ondalık).");
            var toplam = ogeler.Sum(q => q.EnFazlaSkorlar!.Value);
            if (toplam != sinav.EnFazlaPuan)
                throw new HataliIstekHatasi(
                    $"Soru puanlarının toplamı ({toplam}) sınavın toplam puanına ({sinav.EnFazlaPuan}) eşit olmalı.");
        }

        var mevcut = await db.SinavSorulari.Where(q => q.SinavId == id).ToDictionaryAsync(q => q.Numara, ct);
        foreach (var oge in ogeler)
        {
            if (!mevcut.TryGetValue(oge.Numara, out var soru))
            {
                soru = new SinavSorusu { SinavId = id, Numara = oge.Numara };
                db.SinavSorulari.Add(soru);
                mevcut[oge.Numara] = soru;
            }
            soru.Metin = string.IsNullOrWhiteSpace(oge.Metin) ? null : oge.Metin.Trim();
            if (!sinav.SkorlarDagitmaDinamik)
                soru.EnFazlaSkorlar = oge.EnFazlaSkorlar!.Value;
        }
        SorularEsitle(sinav, mevcut.Values.ToList());

        await db.SaveChangesAsync(ct);
        await SorularDegistiktenSonraAsync(sinav, ct);
        return await YukleAsync(id, ct);
    }

    /// <summary>Soft delete: kilitli ya da arşivlenmiş sınav silinemez.</summary>
    public async Task SilAsync(Guid id, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(id, ct);
        SinavKurallari.NotlanabilirDogrula(sinav);

        sinav.SilindiMi = true;
        sinav.SilinmeZamani = DateTime.UtcNow;
        sinav.SilenKullaniciId = guncelKullanici.KullaniciId;
        await db.SaveChangesAsync(ct);
    }

    // ---------- Durum geçişleri ----------

    /// <summary>Taslak → Tamamlandı. Sorular eksiksiz ve puan toplamı tutarlı olmalı.</summary>
    public async Task<SinavDto> TamamlaAsync(Guid id, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(id, ct);
        DurumDogrula(sinav, SinavDurumu.Taslak, "Yalnızca taslak sınav tamamlanabilir.");

        var istatistikler = await SoruIstatistikleriAsync([id], ct);
        if (!SorularHazir(sinav, istatistikler.GetValueOrDefault(id)))
            throw new HataliIstekHatasi(
                "Sınav tamamlanamaz: tüm sorular girilmeli ve puan toplamı sınavın toplam puanına eşit olmalı.");

        sinav.Durum = SinavDurumu.Tamamlanan;
        await db.SaveChangesAsync(ct);

        // Taslakta sorular değişmiş olabilir; yüklenmiş optik veri varsa sonuçlar yeniden hesaplanır.
        if (await db.OptikKayitlar.AnyAsync(r => r.SinavId == id, ct))
            await notlandirma.NotAsync(sinav, ct);
        return await YukleAsync(id, ct);
    }

    /// <summary>Tamamlandı → Taslak (düzeltme için).</summary>
    public async Task<SinavDto> YenidenAcAsync(Guid id, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(id, ct);
        DurumDogrula(sinav, SinavDurumu.Tamamlanan, "Yalnızca tamamlanmış sınav taslağa döndürülebilir.");

        sinav.Durum = SinavDurumu.Taslak;
        await db.SaveChangesAsync(ct);
        return await YukleAsync(id, ct);
    }

    /// <summary>Tamamlandı → Kilitli. Kilitli sınavda hiçbir değişiklik yapılamaz.</summary>
    public async Task<SinavDto> KilitleAsync(Guid id, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(id, ct);
        DurumDogrula(sinav, SinavDurumu.Tamamlanan, "Yalnızca tamamlanmış sınav kilitlenebilir.");

        sinav.Durum = SinavDurumu.Kilitli;
        sinav.KilitlenmeZamani = DateTime.UtcNow;
        sinav.KilitleyenKullaniciId = guncelKullanici.KullaniciId;
        await db.SaveChangesAsync(ct);
        return await YukleAsync(id, ct);
    }

    /// <summary>Kilitli → Tamamlandı. Yalnızca fakültenin Dekanlık Yönetimi.</summary>
    public async Task<SinavDto> KilidiAcAsync(Guid id, CancellationToken ct)
    {
        var sinav = await erisim.DekanIcinGetirAsync(id, ct);
        DurumDogrula(sinav, SinavDurumu.Kilitli, "Yalnızca kilitli sınavın kilidi açılabilir.");

        sinav.Durum = SinavDurumu.Tamamlanan;
        sinav.KilitlenmeZamani = null;
        sinav.KilitleyenKullaniciId = null;
        await db.SaveChangesAsync(ct);
        return await YukleAsync(id, ct);
    }

    /// <summary>Kilitli → Arşiv. Yalnızca fakültenin Dekanlık Yönetimi; geri alınamaz.</summary>
    public async Task<SinavDto> ArsivAsync(Guid id, ArsivSinavIstegi istek, CancellationToken ct)
    {
        var sinav = await erisim.DekanIcinGetirAsync(id, ct);
        DurumDogrula(sinav, SinavDurumu.Kilitli, "Yalnızca kilitli sınav arşivlenebilir.");

        sinav.Durum = SinavDurumu.Arsivlenen;
        sinav.ArsivlenmeZamani = DateTime.UtcNow;
        sinav.ArsivBasvurusu = istek.Basvuru.Trim();
        await db.SaveChangesAsync(ct);
        return await YukleAsync(id, ct);
    }

    // ---------- Yardımcılar ----------

    /// <summary>
    /// Sınav sırası: final ancak vize tamamlandıktan, bütünleme ancak vize ve final tamamlandıktan sonra açılır.
    /// "Tamamlandı" taslak dışındaki her durumdur (tamamlandı, kilitli, arşiv).
    /// </summary>
    public async Task<HashSet<SinavTuru>> TamamlananTurlerAsync(Guid dersId, CancellationToken ct) =>
        (await db.Sinavlar.AsNoTracking()
            .Where(e => e.DersId == dersId && e.Durum != SinavDurumu.Taslak)
            .Select(e => e.Tur).Distinct().ToListAsync(ct)).ToHashSet();

    public static string? SiraEngeli(SinavTuru tur, HashSet<SinavTuru> tamamlanan) => tur switch
    {
        SinavTuru.Final when !tamamlanan.Contains(SinavTuru.Vize) =>
            "Final sınavı, vize sınavı tamamlandıktan sonra girilebilir.",
        SinavTuru.Butunleme when !tamamlanan.Contains(SinavTuru.Vize) || !tamamlanan.Contains(SinavTuru.Final) =>
            "Bütünleme sınavı, vize ve final sınavları tamamlandıktan sonra girilebilir.",
        _ => null
    };

    private async Task SiraDogrulaAsync(Guid dersId, SinavTuru tur, CancellationToken ct)
    {
        if (tur != SinavTuru.Vize && SiraEngeli(tur, await TamamlananTurlerAsync(dersId, ct)) is { } mesaj)
            throw new HataliIstekHatasi(mesaj, "Type");
    }

    /// <summary>
    /// Sorular (sayı/puan) değiştikten sonra: tamamlanmış sınavda sorular artık eksikse sınav taslağa döner;
    /// sonuç varsa yeniden puanlanır.
    /// </summary>
    private async Task SorularDegistiktenSonraAsync(Sinav sinav, CancellationToken ct)
    {
        if (sinav.Durum == SinavDurumu.Tamamlanan
            && !SorularHazir(sinav, (await SoruIstatistikleriAsync([sinav.Id], ct)).GetValueOrDefault(sinav.Id)))
        {
            sinav.Durum = SinavDurumu.Taslak;
            await db.SaveChangesAsync(ct);
        }
        if (await VeriVarMiAsync(sinav.Id, ct))
            await notlandirma.NotAsync(sinav, ct);
    }

    private async Task<bool> VeriVarMiAsync(Guid sinavId, CancellationToken ct) =>
        await db.OptikKayitlar.AnyAsync(r => r.SinavId == sinavId, ct)
        || await db.SinavSonuclari.AnyAsync(r => r.SinavId == sinavId, ct)
        || await db.SinavOgrencileri.AnyAsync(s => s.SinavId == sinavId, ct);

    private static void DurumDogrula(Sinav sinav, SinavDurumu beklenen, string mesaj)
    {
        if (sinav.Durum != beklenen)
            throw new CakismaHatasi(mesaj);
    }

    /// <param name="currentTemplateId">Sınavın mevcut şablonu; değişmediyse pasife alınmış olsa da kabul edilir.</param>
    private async Task DogrulaAsync(SinavIstegi istek, Guid? guncelSablonId, CancellationToken ct)
    {
        if (!Enum.IsDefined(istek.Tur))
            throw new HataliIstekHatasi("Geçersiz sınav bileşeni (Midterm, Final, Makeup, Project, Homework, Practice, Quiz).", nameof(istek.Tur));
        if (!Enum.IsDefined(istek.Bicim))
            throw new HataliIstekHatasi("Geçersiz sınav biçimi (MultipleChoice, OpenEnded, Mixed).");
        if (istek.Bicim == SinavBicimi.Karma)
        {
            if (istek.CokluSecimSayisi is not { } k || k < 1 || k >= istek.SoruSayisi)
                throw new HataliIstekHatasi("Karma sınavda çoktan seçmeli soru sayısı 1 ile toplam soru sayısının bir eksiği arasında olmalı.",
                    "MultipleChoiceCount");
        }
        else if (istek.CokluSecimSayisi is not null)
            throw new HataliIstekHatasi("Çoktan seçmeli soru sayısı yalnızca karma sınavda verilir.", "MultipleChoiceCount");
        if (decimal.Round(istek.EnFazlaPuan, 2) != istek.EnFazlaPuan)
            throw new HataliIstekHatasi("Toplam puan en fazla 2 ondalık basamak içerebilir.", "MaxScore");

        if (istek.Bicim == SinavBicimi.AcikBiten)
        {
            if (istek.KitapcikSayisi != 1)
                throw new HataliIstekHatasi("Klasik sınavda kitapçık sayısı 1 olmalı.", "BookletCount");
            if (istek.CokluDogruIzinVermeSecenekleri)
                throw new HataliIstekHatasi("Çoklu doğru seçenek yalnızca çoktan seçmeli sınavda kullanılabilir.");
            if (istek.OptikSablonId is not null)
                throw new HataliIstekHatasi("Optik şablon yalnızca çoktan seçmeli sınavda kullanılabilir.");
        }

        if (istek.OptikSablonId is { } sablonId && sablonId != guncelSablonId
            && !await db.OptikSablonlar.AnyAsync(t => t.Id == sablonId && t.AktifMi, ct))
            throw new HataliIstekHatasi("Optik şablon bulunamadı ya da aktif değil.", "OpticalTemplateId");
    }

    private static void Uygula(Sinav sinav, SinavIstegi istek)
    {
        sinav.Ad = istek.Ad.Trim();
        sinav.SinavTarihi = istek.SinavTarihi;
        sinav.Tur = istek.Tur;
        sinav.Bicim = istek.Bicim;
        sinav.SoruSayisi = istek.SoruSayisi;
        sinav.CokluSecimSayisi = istek.Bicim == SinavBicimi.Karma ? istek.CokluSecimSayisi : null;
        sinav.EnFazlaPuan = istek.EnFazlaPuan;
        sinav.KitapcikSayisi = istek.KitapcikSayisi;
        sinav.SkorlarDagitmaDinamik = istek.SkorlarDagitmaDinamik;
        sinav.CokluDogruIzinVermeSecenekleri = istek.CokluDogruIzinVermeSecenekleri;
        sinav.OptikSablonId = istek.OptikSablonId;
    }

    /// <summary>
    /// Soru sayısı dışında kalan soruları siler. Dinamik dağıtımda eksik soruları ekler ve
    /// puanları eşit dağıtır (yuvarlama farkı son soruya yazılır, toplam her zaman tam tutar).
    /// </summary>
    private void SorularEsitle(Sinav sinav, List<SinavSorusu> sorular)
    {
        foreach (var ek in sorular.Where(q => q.Numara > sinav.SoruSayisi).ToList())
        {
            db.SinavSorulari.Remove(ek);
            sorular.Remove(ek);
        }

        if (!sinav.SkorlarDagitmaDinamik)
            return;

        var numaraya = sorular.ToDictionary(q => q.Numara);
        var pay = decimal.Round(sinav.EnFazlaPuan / sinav.SoruSayisi, PuanOndaliklari, MidpointRounding.ToZero);
        for (var numara = 1; numara <= sinav.SoruSayisi; numara++)
        {
            if (!numaraya.TryGetValue(numara, out var soru))
            {
                soru = new SinavSorusu { SinavId = sinav.Id, Numara = numara };
                db.SinavSorulari.Add(soru);
            }
            soru.EnFazlaSkorlar = numara < sinav.SoruSayisi
                ? pay
                : sinav.EnFazlaPuan - pay * (sinav.SoruSayisi - 1);
        }
    }

    private record SoruIstatistikleri(int Sayi, decimal Toplam, decimal EnAzSkorlar, int EnFazlaNumara);

    /// <summary>Numaralar 1..N aralığında ve tekil (unique index) olduğundan sayı + toplam kontrolü yeterlidir.</summary>
    private static bool SorularHazir(Sinav sinav, SoruIstatistikleri? istatistikler) =>
        istatistikler is not null
        && istatistikler.Sayi == sinav.SoruSayisi
        && istatistikler.EnFazlaNumara <= sinav.SoruSayisi
        && istatistikler.EnAzSkorlar > 0
        && istatistikler.Toplam == sinav.EnFazlaPuan;

    private async Task<Dictionary<Guid, SoruIstatistikleri>> SoruIstatistikleriAsync(List<Guid> sinavIdler, CancellationToken ct) =>
        await db.SinavSorulari.AsNoTracking()
            .Where(q => sinavIdler.Contains(q.SinavId))
            .GroupBy(q => q.SinavId)
            .Select(g => new
            {
                SinavId = g.Key,
                Istatistikler = new SoruIstatistikleri(g.Count(), g.Sum(q => q.EnFazlaSkorlar), g.Min(q => q.EnFazlaSkorlar), g.Max(q => q.Numara))
            })
            .ToDictionaryAsync(x => x.SinavId, x => x.Istatistikler, ct);

    private async Task<SinavDto> YukleAsync(Guid id, CancellationToken ct) =>
        (await DtolaraDonusturAsync(db.Sinavlar.AsNoTracking().Where(e => e.Id == id), sorularla: true, ct)).First();

    private async Task<List<SinavDto>> DtolaraDonusturAsync(IQueryable<Sinav> sorgu, bool sorularla, CancellationToken ct)
    {
        var sinavlar = await sorgu
            .Select(e => new
            {
                Sinav = e,
                DersKodu = e.Ders.Kod,
                DersAdi = e.Ders.Ad,
                SablonAdi = e.OptikSablon != null ? e.OptikSablon.Ad : null,
                OlusturanAdi = e.OlusturanKullanici.TamAd
            })
            .ToListAsync(ct);

        var idler = sinavlar.Select(x => x.Sinav.Id).ToList();
        var istatistikler = await SoruIstatistikleriAsync(idler, ct);
        var sorular = sorularla
            ? (await db.SinavSorulari.AsNoTracking().Where(q => idler.Contains(q.SinavId)).ToListAsync(ct))
                .ToLookup(q => q.SinavId)
            : null;

        var yonetilebilir = await kapsam.YonetilebilirDersIdlerAsync(
            sinavlar.Select(x => x.Sinav.DersId).Distinct().ToList(), ct);

        return sinavlar.Select(x =>
        {
            var e = x.Sinav;
            return new SinavDto(
                e.Id, e.DersId, x.DersKodu, x.DersAdi,
                e.Ad, e.SinavTarihi, e.Tur.ToString(), e.Bicim.ToString(), e.Durum.ToString(),
                e.SoruSayisi, e.EnFazlaPuan, e.KitapcikSayisi,
                e.SkorlarDagitmaDinamik, e.CokluDogruIzinVermeSecenekleri,
                e.OptikSablonId, x.SablonAdi,
                x.OlusturanAdi, e.OlusturmaZamani, e.KilitlenmeZamani,
                e.ArsivlenmeZamani, e.ArsivBasvurusu,
                SorularHazir(e, istatistikler.GetValueOrDefault(e.Id)),
                yonetilebilir.Contains(e.DersId) && e.Durum != SinavDurumu.Arsivlenen,
                sorular?[e.Id].OrderBy(q => q.Numara)
                    .Select(q => new SinavSoruDto(q.Id, q.Numara, q.EnFazlaSkorlar, q.Metin, q.Konu))
                    .ToList(), e.CokluSecimSayisi,
                e.CevapAnahtarSurumleri is { } v ? System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, int>>(v) : null,
                e.OptikSablonSurumu);
        }).ToList();
    }
}
