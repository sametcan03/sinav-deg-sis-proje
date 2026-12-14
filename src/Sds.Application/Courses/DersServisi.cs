using Sds.Application.Reports;
using Sds.Application.Grading;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Courses;

public class DersServisi(IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, DersKapsami kapsam, KurumKapsami kurum, Grading.NotKurallariServisi kurallar)
{
    // ---------- Okuma (kapsama tabi) ----------

    public async Task<List<DersDto>> ListeleAsync(CancellationToken ct)
    {
        var gorunur = await kapsam.TanimliDerslerAsync(ct);
        return await DtolaraDonusturAsync(gorunur
            .OrderByDescending(c => c.AkademikDonem.Yil).ThenByDescending(c => c.AkademikDonem.Sezon).ThenBy(c => c.Kod), ct);
    }

    public async Task<DersDto> GetirAsync(Guid id, CancellationToken ct)
    {
        var gorunur = await kapsam.TanimliDerslerAsync(ct);
        var dtolar = await DtolaraDonusturAsync(gorunur.Where(c => c.Id == id), ct);
        // Görülemeyen ders ile olmayan ders aynı cevabı verir: varlığı sızdırılmaz.
        return dtolar.FirstOrDefault() ?? throw new BulunamadiHatasi("Ders bulunamadı.");
    }

    // ---------- Yönetim: dersin bölümünün Bölüm Başkanlığı (yönerge §2) ----------

    public async Task<DersDto> OlusturAsync(DersIstegi istek, CancellationToken ct)
    {
        var bolum = await db.Bolumler.FirstOrDefaultAsync(d => d.Id == istek.BolumId, ct)
            ?? throw new HataliIstekHatasi("Bölüm bulunamadı.", nameof(DersIstegi.BolumId));
        await kurum.BaskaniOldugunuDogrulaAsync(bolum.Id, ct, "Ders yalnızca kendi bölümünün Bölüm Başkanlığınca tanımlanır.");

        var kod = istek.Kod.Trim().ToUpperInvariant();
        await AcikDonemDogrulaAsync(istek.AkademikDonemId, bolum.FakulteId, ct);
        await BenzersizDogrulaAsync(kod, istek.AkademikDonemId, null, ct);

        var ders = new Ders
        {
            Kod = kod,
            Ad = istek.Ad.Trim(),
            AkademikDonemId = istek.AkademikDonemId,
            Yariyil = istek.Yariyil,
            Kredi = istek.Kredi,
            Akts = istek.Akts,
            BolumId = bolum.Id
        };
        // 3.2: plan dönemin not kuralları sürümündeki varsayılandan gelir; eski API'nin vize ağırlığı verilirse vize + final.
        var plan = istek.VizeAgirligi is { } w ? DegerlendirmePlani.Eski(w) : await VarsayilanPlanAsync(istek.AkademikDonemId, ct);
        ders.DegerlendirmePlani = DegerlendirmePlani.Serilestir(plan);
        ders.VizeAgirligi = DegerlendirmePlani.VizeAgirligi(plan);
        db.Dersler.Add(ders);
        await db.SaveChangesAsync(ct);
        return await YukleAsync(ders.Id, ct);
    }

    public async Task<DersDto> GuncelleAsync(Guid id, DersIstegi istek, CancellationToken ct)
    {
        var ders = await YonetimeGorunenleriYukleAsync(id, ct);
        var bolum = await db.Bolumler.FirstOrDefaultAsync(d => d.Id == istek.BolumId, ct)
            ?? throw new HataliIstekHatasi("Bölüm bulunamadı.", nameof(DersIstegi.BolumId));
        if (bolum.Id != ders.BolumId)
            await kurum.BaskaniOldugunuDogrulaAsync(bolum.Id, ct, "Ders yalnızca kendi bölümünüze taşınabilir.");

        var kod = istek.Kod.Trim().ToUpperInvariant();
        if (istek.AkademikDonemId != ders.AkademikDonemId)
            await AcikDonemDogrulaAsync(istek.AkademikDonemId, bolum.FakulteId, ct);
        await BenzersizDogrulaAsync(kod, istek.AkademikDonemId, id, ct);

        ders.Kod = kod;
        ders.Ad = istek.Ad.Trim();
        ders.AkademikDonemId = istek.AkademikDonemId;
        ders.Yariyil = istek.Yariyil;
        ders.Kredi = istek.Kredi;
        ders.Akts = istek.Akts;
        // Değerlendirme planı burada değişmez: planı yalnız sorumlu öğretim elemanı açık dönemde düzenler (SetAssessmentPlanAsync).
        ders.BolumId = bolum.Id;
        await db.SaveChangesAsync(ct);
        return await YukleAsync(ders.Id, ct);
    }

    /// <summary>Dönem notu ağırlığı (ders ayarı): yalnızca sorumlu öğretim elemanı değiştirebilir.</summary>
    public async Task<DersDto> VizeAgirligiAyarlaAsync(Guid id, DersAgirlikIstegi istek, CancellationToken ct)
    {
        await kapsam.SorumluDogrulaAsync(id, ct, "Ağırlığı yalnızca dersin sorumlu öğretim elemanı değiştirebilir.");

        var ders = await db.Dersler.FirstAsync(c => c.Id == id, ct);
        // Eski uç: "vize %X" → plan vize %X + final %(100−X).
        var plan = DegerlendirmePlani.Dogrula(DegerlendirmePlani.Eski(istek.VizeAgirligi));
        ders.DegerlendirmePlani = DegerlendirmePlani.Serilestir(plan);
        ders.VizeAgirligi = DegerlendirmePlani.VizeAgirligi(plan);
        await db.SaveChangesAsync(ct);
        return await YukleAsync(id, ct);
    }

    /// <summary>
    /// Değerlendirme planı (ders ayarı): yalnızca sorumlu öğretim elemanı, açık dönemde. Ağırlıklar toplamı 100;
    /// bütünleme plana girmez (finalin yerine sayılır). Tek finalli ders: Final 100.
    /// </summary>
    public async Task<DersDto> DegerlendirmePlaniAyarlaAsync(Guid id, DegerlendirmePlanIstegi istek, CancellationToken ct)
    {
        await kapsam.SorumluDogrulaAsync(id, ct, "Değerlendirme planını yalnızca dersin sorumlu öğretim elemanı değiştirebilir.");

        var bilesenler = istek.Bilesenler.Select(NotKurallariServisi.BilesenYap);
        var plan = istek.YariyilIciAgirligi is { } grup
            ? DegerlendirmePlani.Gruplu(grup, bilesenler)
            : DegerlendirmePlani.Dogrula(bilesenler.Select(b => b with { GrupIciAgirlik = null }));
        var ders = await db.Dersler.FirstAsync(c => c.Id == id, ct);
        ders.DegerlendirmePlani = DegerlendirmePlani.Serilestir(plan);
        ders.VizeAgirligi = DegerlendirmePlani.VizeAgirligi(plan);
        await db.SaveChangesAsync(ct);
        return await YukleAsync(id, ct);
    }

    /// <summary>Soft delete: satır durur, sorgulardan gizlenir, audit'e "Delete" yazılır.</summary>
    public async Task SilAsync(Guid id, CancellationToken ct)
    {
        var ders = await YonetimeGorunenleriYukleAsync(id, ct);

        ders.SilindiMi = true;
        ders.SilinmeZamani = DateTime.UtcNow;
        ders.SilenKullaniciId = guncelKullanici.KullaniciId;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Derse öğretim elemanı atar: bölümün Bölüm Başkanlığı, fakültedeki aktif öğretim elemanlarından; görev
    /// sorumlu (varsayılan) ya da yardımcı olabilir.
    /// </summary>
    /// <summary>
    /// "Bölüm Başkanlığına Gönder" (yönerge §11): sorumlu öğretim elemanı taslak ya da revizyon istenmiş raporları gönderir;
    /// Bölüm Başkanlığı dersin sınavlarını, notlarını ve raporlarını bundan sonra görür.
    /// </summary>
    public async Task<DersDto> RaporuGonderAsync(Guid id, CancellationToken ct)
    {
        await kapsam.SorumluDogrulaAsync(id, ct, "Raporları Bölüm Başkanlığına yalnızca dersin sorumlu öğretim elemanı gönderir.");
        var ders = await db.Dersler.FirstAsync(c => c.Id == id, ct);
        if (ders.RaporDurumu == RaporDurumu.Gonderildi)
            throw new CakismaHatasi("Raporlar zaten Bölüm Başkanlığına gönderildi.");
        ders.RaporDurumu = RaporDurumu.Gonderildi;
        ders.RaporGonderimZamani = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return await YukleAsync(id, ct);
    }

    /// <summary>Sorumlu öğretim elemanı gönderdiği raporları düzeltmek için geri çeker (yeniden taslak olur).</summary>
    public async Task<DersDto> RaporuGeriCekAsync(Guid id, CancellationToken ct)
    {
        await kapsam.SorumluDogrulaAsync(id, ct, "Gönderimi yalnızca dersin sorumlu öğretim elemanı geri çeker.");
        var ders = await db.Dersler.FirstAsync(c => c.Id == id, ct);
        if (ders.RaporDurumu != RaporDurumu.Gonderildi)
            throw new CakismaHatasi("Geri çekilecek gönderilmiş rapor yok.");
        ders.RaporDurumu = RaporDurumu.Taslak;
        await db.SaveChangesAsync(ct);
        return await YukleAsync(id, ct);
    }

    /// <summary>
    /// Bölüm Başkanlığı gönderilmiş raporlar için gerekçeyle revizyon ister; raporlar öğretim elemanına döner ve
    /// yeniden gönderilene kadar Bölüm Başkanlığına görünmez.
    /// </summary>
    public async Task<DersDto> RevizyonIsteAsync(Guid id, string not, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(not))
            throw new HataliIstekHatasi("Revizyon gerekçesi zorunludur.", "not");
        if (!kurum.BolumBaskaniMi || !await (await kapsam.GorunurDerslerAsync(ct)).AnyAsync(c => c.Id == id, ct))
            throw new BulunamadiHatasi("Ders bulunamadı.");
        var ders = await db.Dersler.FirstAsync(c => c.Id == id, ct);
        if (ders.RaporDurumu != RaporDurumu.Gonderildi)
            throw new CakismaHatasi("Yalnızca gönderilmiş raporlar için revizyon istenir.");
        await kapsam.DonemAcikDogrulaAsync(id, ct);
        ders.RaporDurumu = RaporDurumu.RevizyonIstendi;
        ders.RevizyonNotu = not.Trim();
        await db.SaveChangesAsync(ct);
        return await YukleAsync(id, ct);
    }

    public async Task<DersDto> OgretimElemaniEkleAsync(Guid dersId, Guid kullaniciId, CancellationToken ct,
        DersRolu rol = DersRolu.Sorumlu)
    {
        var ders = await YonetimeGorunenleriYukleAsync(dersId, ct);
        return await AtaAsync(ders, kullaniciId, rol, ct);
    }

    /// <summary>Sorumlu öğretim elemanı dersine yardımcı atar (yardımcı başka yardımcı atayamaz).</summary>
    public async Task<DersDto> YardimciEkleAsync(Guid dersId, Guid kullaniciId, CancellationToken ct)
    {
        await kapsam.SorumluDogrulaAsync(dersId, ct, "Yardımcıyı yalnızca dersin sorumlu öğretim elemanı atar.");
        var ders = await db.Dersler.FirstAsync(c => c.Id == dersId, ct);
        return await AtaAsync(ders, kullaniciId, DersRolu.Yardimci, ct);
    }

    /// <summary>Yardımcının yetkisini kaldırır: dersin sorumlu öğretim elemanı ya da bölümün Bölüm Başkanlığı.</summary>
    public async Task<DersDto> YardimciKaldirAsync(Guid dersId, Guid kullaniciId, CancellationToken ct)
    {
        if (await kapsam.IdareYetkisiAsync(dersId, ct))
            await YonetimeGorunenleriYukleAsync(dersId, ct);
        else
            await kapsam.SorumluDogrulaAsync(dersId, ct, "Yardımcıyı yalnızca dersin sorumlu öğretim elemanı kaldırır.");

        var baglanti = await db.DersOgretimElemanlari
                       .FirstOrDefaultAsync(ci => ci.DersId == dersId && ci.KullaniciId == kullaniciId && ci.Rol == DersRolu.Yardimci, ct)
                   ?? throw new BulunamadiHatasi("Yardımcı ataması bulunamadı.");
        db.DersOgretimElemanlari.Remove(baglanti);
        await db.SaveChangesAsync(ct);
        return await YukleAsync(dersId, ct);
    }

    private async Task<DersDto> AtaAsync(Ders ders, Guid kullaniciId, DersRolu rol, CancellationToken ct)
    {
        if (!Enum.IsDefined(rol))
            throw new HataliIstekHatasi("Görev sorumlu ya da yardımcı olmalı.", "Role");
        var dersId = ders.Id;
        // Öğretim elemanı başka fakültenin dersini de aynı hesapla yürütebilir: atamada fakülte sınırı yoktur.
        var kullanici = await db.Kullanicilar.Where(u => u.Id == kullaniciId)
                       .Select(u => new { u.AktifMi, u.Roller })
                       .FirstOrDefaultAsync(ct)
                   ?? throw new HataliIstekHatasi("Kullanıcı bulunamadı.");
        if (!kullanici.AktifMi || !kullanici.Roller.HasFlag(KullaniciRolleri.OgretimElemani))
            throw new HataliIstekHatasi("Kullanıcı aktif bir öğretim elemanı olmalı.");

        if (await db.DersOgretimElemanlari.AnyAsync(ci => ci.DersId == dersId && ci.KullaniciId == kullaniciId, ct))
            throw new CakismaHatasi("Bu öğretim elemanı derse zaten atanmış.");

        db.DersOgretimElemanlari.Add(new DersOgretimElemani { DersId = dersId, KullaniciId = kullaniciId, Rol = rol });
        await db.SaveChangesAsync(ct);
        return await YukleAsync(dersId, ct);
    }

    public async Task<DersDto> OgretimElemaniKaldirAsync(Guid dersId, Guid kullaniciId, CancellationToken ct)
    {
        await YonetimeGorunenleriYukleAsync(dersId, ct);

        var baglanti = await db.DersOgretimElemanlari
            .FirstOrDefaultAsync(ci => ci.DersId == dersId && ci.KullaniciId == kullaniciId, ct)
            ?? throw new BulunamadiHatasi("Atama bulunamadı.");

        db.DersOgretimElemanlari.Remove(baglanti);
        await db.SaveChangesAsync(ct);
        return await YukleAsync(dersId, ct);
    }

    /// <summary>Ders formunda seçilebilecek bölümler: isteği yapanın Bölüm Başkanı olduğu bölüm.</summary>
    public async Task<List<Organization.BolumDto>> TanimlanabilirBolumlerAsync(CancellationToken ct)
    {
        var me = await kurum.BenAsync(ct);
        if (!kurum.BolumBaskaniMi || me.BolumId is not { } bolumId)
            return [];
        return await db.Bolumler.AsNoTracking().Where(d => d.Id == bolumId)
            .Select(d => new Organization.BolumDto(d.Id, d.FakulteId, d.Fakulte.Ad, d.Ad))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Derse atanabilecek öğretim elemanları: Bölüm Başkanlığı ya da sorumlu öğretim elemanı için (yardımcı
    /// ataması); yetkisi yoksa boş liste.
    /// </summary>
    public async Task<List<OgretimElemaniAdayDto>> AtanabilirOgretimElemanlariAsync(Guid dersId, CancellationToken ct)
    {
        if (!await kapsam.IdareYetkisiAsync(dersId, ct) && !await kapsam.SorumluMiAsync(dersId, ct))
            return [];
        // Önce dersin fakültesindekiler; başka fakültedeki öğretim elemanları da (bölüm · fakülte adıyla) atanabilir.
        var fakulteId = await db.Dersler.Where(c => c.Id == dersId).Select(c => c.Bolum.FakulteId).FirstAsync(ct);
        var adaylar = await db.Kullanicilar.AsNoTracking()
            .Where(u => u.AktifMi && (u.Roller & KullaniciRolleri.OgretimElemani) != 0 && u.Bolum != null
                        && !db.DersOgretimElemanlari.Any(ci => ci.DersId == dersId && ci.KullaniciId == u.Id))
            .Select(u => new { u.Id, u.TamAd, Bolum = u.Bolum!.Ad, Fakulte = u.Bolum.Fakulte.Ad, u.Bolum.FakulteId })
            .ToListAsync(ct);
        return adaylar.OrderBy(u => u.FakulteId != fakulteId).ThenBy(u => u.TamAd)
            .Select(u => new OgretimElemaniAdayDto(u.Id, u.TamAd, u.FakulteId == fakulteId ? u.Bolum : $"{u.Bolum} · {u.Fakulte}"))
            .ToList();
    }

    // ---------- Yardımcılar ----------

    /// <summary>Dönemin not kuralları sürümündeki varsayılan değerlendirme planı.</summary>
    public static async Task<IReadOnlyList<DegerlendirmeBileseni>> VarsayilanPlanAsync(IUygulamaDbBaglami db, Guid donemId, CancellationToken ct)
    {
        var set = await db.AkademikDonemler.AsNoTracking().Where(t => t.Id == donemId).Select(t => t.NotlandirmaKuralSeti).FirstOrDefaultAsync(ct);
        return set is null ? DegerlendirmePlani.Eski(40) : NotlandirmaPolitikasi.KuralSetindenOlustur(set).GecerliVarsayilanPlan;
    }

    private Task<IReadOnlyList<DegerlendirmeBileseni>> VarsayilanPlanAsync(Guid donemId, CancellationToken ct) => VarsayilanPlanAsync(db, donemId, ct);

    /// <summary>Görünmüyorsa 404, dönem açık değilse 409, bölüm başkanı değilse 403. Dönen ders izlenir.</summary>
    private async Task<Ders> YonetimeGorunenleriYukleAsync(Guid id, CancellationToken ct)
    {
        var ders = await db.Dersler.FirstOrDefaultAsync(c => c.Id == id, ct);
        var gorunur = await kapsam.TanimliDerslerAsync(ct);
        if (ders is null || !await gorunur.AnyAsync(c => c.Id == id, ct))
            throw new BulunamadiHatasi("Ders bulunamadı.");
        await kapsam.DonemAcikDogrulaAsync(id, ct);
        await kurum.BaskaniOldugunuDogrulaAsync(ders.BolumId, ct, "Dersi yalnızca bölümün Bölüm Başkanlığı değiştirebilir.");
        return ders;
    }

    private async Task<DersDto> YukleAsync(Guid id, CancellationToken ct) =>
        (await DtolaraDonusturAsync(db.Dersler.AsNoTracking().Where(c => c.Id == id), ct)).First();

    private async Task<List<DersDto>> DtolaraDonusturAsync(IQueryable<Ders> sorgu, CancellationToken ct)
    {
        var dersler = await sorgu
            .Select(c => new
            {
                c.Id, c.Kod, c.Ad, c.AkademikDonemId, c.AkademikDonem.Yil, c.AkademikDonem.Sezon, DonemDurumu = c.AkademikDonem.Durum,
                c.BolumId, c.VizeAgirligi, c.Yariyil, c.Kredi, c.Akts, c.DegerlendirmePlani, c.RaporDurumu, c.RaporGonderimZamani, c.RevizyonNotu,
                BolumAdi = c.Bolum.Ad,
                FakulteAdi = c.Bolum.Fakulte.Ad
            })
            .ToListAsync(ct);

        var idler = dersler.Select(c => c.Id).ToList();
        var ogretimElemanlari = await db.DersOgretimElemanlari.AsNoTracking()
            .Where(ci => idler.Contains(ci.DersId))
            .Join(db.Kullanicilar, ci => ci.KullaniciId, u => u.Id,
                (ci, u) => new { ci.DersId, KullaniciId = u.Id, u.TamAd, ci.Rol })
            .ToListAsync(ct);

        return dersler.Select(c => new DersDto(
            c.Id, c.Kod, c.Ad, c.Yil, c.Sezon.ToString(),
            c.BolumId, c.BolumAdi, c.FakulteAdi,
            ogretimElemanlari.Where(i => i.DersId == c.Id)
                .OrderBy(i => i.Rol).ThenBy(i => i.TamAd)
                .Select(i => new DersOgretimElemaniDto(i.KullaniciId, i.TamAd, i.Rol.ToString()))
                .ToList(),
            c.VizeAgirligi, c.AkademikDonemId, c.DonemDurumu.ToString(), c.Yariyil, c.Kredi, c.Akts,
            DegerlendirmePlani.Oku(c.DegerlendirmePlani, c.VizeAgirligi).Select(p => new PlanOgeDto(p.Tur.ToString(), p.Agirlik, p.Sayi, p.GrupIciAgirlik)).ToList(),
            c.RaporDurumu == RaporDurumu.Gonderildi, c.RaporDurumu.ToString(), c.RaporGonderimZamani, c.RevizyonNotu)).ToList();
    }

    private async Task BenzersizDogrulaAsync(string kod, Guid donemId, Guid? harictutmaId, CancellationToken ct)
    {
        // Silinmiş (soft delete) dersler de benzersizlik indeksine dahildir.
        var varma = await db.Dersler.IgnoreQueryFilters().AnyAsync(
            c => c.Kod == kod && c.AkademikDonemId == donemId && c.Id != harictutmaId, ct);
        if (varma)
            throw new CakismaHatasi("Bu kod ve dönemde bir ders zaten var (silinmiş olabilir).");
    }

    private async Task AcikDonemDogrulaAsync(Guid donemId, Guid fakulteId, CancellationToken ct)
    {
        var donem = await db.AkademikDonemler.Where(t => t.Id == donemId).Select(t => new { t.Durum, t.FakulteId }).FirstOrDefaultAsync(ct);
        if (donem is null || donem.FakulteId != fakulteId)
            throw new HataliIstekHatasi("Dönem bulunamadı ya da bölümün fakültesine ait değil.", nameof(DersIstegi.AkademikDonemId));
        if (donem.Durum != DonemDurumu.Acik)
            throw new HataliIstekHatasi("Ders yalnızca açık döneme eklenebilir.", nameof(DersIstegi.AkademikDonemId));
    }
}
