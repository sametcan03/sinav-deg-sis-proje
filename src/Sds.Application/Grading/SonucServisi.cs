using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>Sınav sonuçları ve optik kayıtların (elle) eşleştirilmesi.</summary>
public class SonucServisi(
    IUygulamaDbBaglami db, SinavErisimi erisim, NotlandirmaServisi notlandirma, OptikIceAktarmaServisi optik, NotKurallariServisi kurallar)
{
    // ---------- Sonuçlar ----------

    public async Task<List<SinavSonucDto>> ListeleAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await erisim.GorunurGetirAsync(sinavId, ct);
        var politika = await kurallar.DersIcinAsync(sinav.DersId, ct);
        var iptalIdler = await IptalSoruIdlerAsync(sinav, ct);
        // Karma sınavda doğru/yanlış/boş yalnız çoktan seçmeli kısımda sayılır; açık uçlu sorunun "şıkkı" yoktur.
        var acikIdler = sinav.Bicim == SinavBicimi.Karma
            ? (await db.SinavSorulari.AsNoTracking().Where(q => q.SinavId == sinavId).Select(q => new { q.Id, q.Numara }).ToListAsync(ct))
                .Where(q => SinavKurallari.AcikSoruMi(sinav, q.Numara)).Select(q => q.Id).ToHashSet()
            : [];

        var satirlar = await db.SinavSonuclari.AsNoTracking()
            .Where(r => r.SinavId == sinavId)
            .Select(r => new
            {
                r.Id, r.OgrenciId, r.Ogrenci.OgrenciNo, r.Ogrenci.TamAd, r.Kitapcik, r.HamPuan, r.FinalPuani, r.Katilim,
                Duzeltme = r.Duzeltmeler.Sum(a => (decimal?)a.Miktar) ?? 0,
                Cevaplar = r.Cevaplar.Select(a => new { a.SinavSoruId, a.VerilenSecenek, a.Puan }).ToList()
            })
            .OrderBy(r => r.OgrenciNo)
            .ToListAsync(ct);

        return satirlar.Select(r =>
        {
            var sayilan = r.Cevaplar.Where(a => !iptalIdler.Contains(a.SinavSoruId) && !acikIdler.Contains(a.SinavSoruId)).ToList();
            var dogru = sayilan.Count(a => a.Puan > 0);
            var bos = sayilan.Count(a => a.VerilenSecenek is null);
            var var = r.Katilim == KatilimDurumu.Katildi;
            return new SinavSonucDto(r.Id, r.OgrenciId, r.OgrenciNo, r.TamAd, r.Kitapcik,
                dogru, sayilan.Count - dogru - bos, bos, r.HamPuan, r.FinalPuani,
                r.Katilim.ToString(), var ? r.Duzeltme : 0,
                var && r.FinalPuani is { } puan ? politika.Harf(puan, sinav.EnFazlaPuan) : null);
        }).ToList();
    }

    public async Task<SinavSonucAyrintiDto> GetirAsync(Guid sinavId, Guid sonucId, CancellationToken ct)
    {
        var sinav = await erisim.GorunurGetirAsync(sinavId, ct);
        var listeleme = await ListeleAsync(sinavId, ct);
        var sonuc = listeleme.FirstOrDefault(r => r.Id == sonucId)
            ?? throw new BulunamadiHatasi("Sonuç bulunamadı.");

        var anahtarlar = await notlandirma.AnahtarlarYukleAsync(sinav, ct);
        var iptal = NotlandirmaServisi.IptalSorular(anahtarlar.Values);
        var soruyaGoreDogru = sonuc.Kitapcik is { } b && anahtarlar.TryGetValue(b, out var anahtar)
            ? anahtar.SoruyaGoreDogru()
            : new Dictionary<int, string>();

        var cevaplar = await db.SinavCevaplari.AsNoTracking()
            .Where(a => a.SinavSonucId == sonucId)
            .Select(a => new { a.SinavSorusu.Numara, a.VerilenSecenek, a.Puan })
            .OrderBy(a => a.Numara)
            .ToListAsync(ct);

        return new SinavSonucAyrintiDto(sonuc, cevaplar.Select(a => new SinavCevapDto(
            a.Numara, a.VerilenSecenek, soruyaGoreDogru.GetValueOrDefault(a.Numara, ""),
            !iptal.Contains(a.Numara) && a.Puan > 0, iptal.Contains(a.Numara), a.Puan)).ToList());
    }

    public async Task<NotlandirmaOzetDto> YenidenNotlaAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        SinavKurallari.NotlanabilirDogrula(sinav);
        return await notlandirma.NotAsync(sinav, ct);
    }

    // ---------- Optik kayıtlar ----------

    public async Task<List<OptikKayitDto>> KayitlarListeleAsync(Guid sinavId, EslestirmeDurumu? durum, CancellationToken ct)
    {
        await erisim.GorunurGetirAsync(sinavId, ct);
        var sorgu = db.OptikKayitlar.AsNoTracking().Where(r => r.SinavId == sinavId);
        if (durum is { } s)
            sorgu = sorgu.Where(r => r.EslestirmeDurumu == s);

        return await sorgu.OrderBy(r => r.SatirNumarasi)
            .Select(r => new OptikKayitDto(
                r.Id, r.SatirNumarasi, r.HamOgrenciNo, r.HamTamAd, r.Kitapcik, r.HamCevaplar,
                r.EslestirmeDurumu.ToString(), r.OnerilenOgrenciId,
                db.Ogrenciler.Where(s => s.Id == r.OnerilenOgrenciId).Select(s => s.OgrenciNo).FirstOrDefault(),
                db.Ogrenciler.Where(s => s.Id == r.OnerilenOgrenciId).Select(s => s.TamAd).FirstOrDefault(),
                r.Not, r.SinavDosyaId == null))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Optikte okunmayan öğrencinin cevaplarını ekrandan girer: dosyadan bağımsız, elle eşleşmiş bir kayıt oluşturulur
    /// ve sınav yeniden puanlanır. Yeni optik dosya yüklense de bu kayıt korunur; "Geri al" ile silinir.
    /// </summary>
    public async Task<OptikKayitDto> ElleKayitEkleAsync(Guid sinavId, ElleCevapIstegi istek, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        if (!SinavKurallari.OptikVarMi(sinav))
            throw new HataliIstekHatasi("Elle cevap girişi yalnızca çoktan seçmeli ve karma sınavlarda yapılır.");
        SinavKurallari.NotlanabilirDogrula(sinav);

        var coktanSecmeliSayisi = SinavKurallari.CoktanSecmeliSayisi(sinav);
        var secenekSayisi = sinav.OptikSablonId is { } t
            ? await db.OptikSablonlar.AsNoTracking().Where(x => x.Id == t).Select(x => x.SecenekSayisi).FirstAsync(ct)
            : 5;
        var cevaplar = CevaplarNormallestir(istek.Cevaplar, coktanSecmeliSayisi, secenekSayisi);

        string? kitapcik = istek.Kitapcik?.Trim().ToUpperInvariant() is { Length: > 0 } b ? b : null;
        if (sinav.KitapcikSayisi > 1 && kitapcik is null)
            throw new HataliIstekHatasi("Kitapçık seçilmeli.", nameof(istek.Kitapcik));
        if (kitapcik is not null && (kitapcik[0] < 'A' || kitapcik[0] >= 'A' + Math.Max(1, sinav.KitapcikSayisi)))
            throw new HataliIstekHatasi($"Kitapçık A-{(char)('A' + Math.Max(1, sinav.KitapcikSayisi) - 1)} arasında olmalı.", nameof(istek.Kitapcik));

        var ogrenciNo = istek.OgrenciNo.Trim();
        if (!OptikIceAktarmaServisi.GecerliOgrenciNoMu(ogrenciNo))
            throw new HataliIstekHatasi("Geçerli bir öğrenci numarası girilmeli (en fazla 20 harf/rakam).", nameof(istek.OgrenciNo));
        // Listede olmayan öğrenci listeye eklenmez: kayıt silinirse sonucu da kalkar (devamsız görünmez).
        var ogrenci = await OgrenciCozAsync(sinavId, null, ogrenciNo, istek.TamAd, "", ct, listeyeEkle: false);

        var satir = await db.OptikKayitlar.Where(r => r.SinavId == sinavId).MaxAsync(r => (int?)r.SatirNumarasi, ct) ?? 0;
        var kayit = new OptikKayit
        {
            SinavId = sinavId,
            SinavDosyaId = null,
            SatirNumarasi = Math.Max(satir, ElleSatirBaslatmasi) + 1,
            HamOgrenciNo = ogrenci.OgrenciNo,
            HamTamAd = ogrenci.TamAd.Kisalt(200),
            Kitapcik = kitapcik ?? (sinav.KitapcikSayisi <= 1 ? "A" : null),
            HamCevaplar = cevaplar,
            EslestirmeDurumu = EslestirmeDurumu.ElleEslesen,
            OnerilenOgrenciId = ogrenci.Id,
            Not = "Cevaplar ekrandan girildi (optikte okunmadı)."
        };
        db.OptikKayitlar.Add(kayit);
        await db.SaveChangesAsync(ct);
        await notlandirma.NotAsync(sinav, ct);
        return (await KayitlarListeleAsync(sinavId, null, ct)).First(r => r.Id == kayit.Id);
    }

    /// <summary>Elle girilen kayıtların satır numaraları dosya satırlarından ayrılsın diye bu sayıdan başlar.</summary>
    public const int ElleSatirBaslatmasi = 9000;

    /// <summary>"abc d-e" → "ABCD-E" + boşlarla soru sayısına tamamlanır. Geçersiz şık hatadır.</summary>
    public static string CevaplarNormallestir(string? girdi, int soruSayisi, int secenekSayisi)
    {
        if (soruSayisi <= 0)
            throw new HataliIstekHatasi("Sınavda çoktan seçmeli soru yok.");
        var metin = (girdi ?? "").ToUpperInvariant().Replace(" ", "-").Replace("_", "-").Replace(",", "").Replace(";", "");
        if (metin.Length > soruSayisi)
            throw new HataliIstekHatasi($"En fazla {soruSayisi} cevap girilebilir ({metin.Length} girildi).", nameof(ElleCevapIstegi.Cevaplar));
        var son = (char)('A' + secenekSayisi - 1);
        var hatali = metin.Select((c, i) => (c, i)).FirstOrDefault(x => x.c != OpticalTemplates.OptikDizeAyristiricisi.BosSimge && (x.c < 'A' || x.c > son));
        if (hatali.c != default(char))
            throw new HataliIstekHatasi($"{hatali.i + 1}. soruda geçersiz şık \"{hatali.c}\" (A-{son} ya da - boş).", nameof(ElleCevapIstegi.Cevaplar));
        return metin.PadRight(soruSayisi, OpticalTemplates.OptikDizeAyristiricisi.BosSimge);
    }

    private async Task<Ogrenci> OgrenciCozAsync(Guid sinavId, Guid? kayitId, string ogrenciNo, string? tamAd, string yedekAdi,
        CancellationToken ct, bool listeyeEkle = true)
    {
        var ogrenci = await db.Ogrenciler.FirstOrDefaultAsync(s => s.OgrenciNo == ogrenciNo, ct);
        if (ogrenci is null)
        {
            var ad = tamAd?.Trim() is { Length: > 0 } n ? n : yedekAdi;
            ogrenci = new Ogrenci { OgrenciNo = ogrenciNo, TamAd = ad.Length > 0 ? ad : "(ad okunamadı)" };
            db.Ogrenciler.Add(ogrenci);
        }

        var alinan = await db.OptikKayitlar.AnyAsync(r => r.SinavId == sinavId && r.Id != kayitId
            && r.OnerilenOgrenciId == ogrenci.Id
            && (r.EslestirmeDurumu == EslestirmeDurumu.OtomatikEslesen || r.EslestirmeDurumu == EslestirmeDurumu.ElleEslesen), ct);
        if (alinan)
            throw new CakismaHatasi("Bu öğrenci sınavda başka bir optik kayıtla zaten eşleşmiş.");

        // Sınıf listesi kullanılıyorsa listede olmayan öğrenci listeye eklenir (sınava başka şubeden girmiş olabilir).
        var listeVarMi = listeyeEkle && await db.SinavOgrencileri.AnyAsync(x => x.SinavId == sinavId, ct);
        if (listeVarMi && !await db.SinavOgrencileri.AnyAsync(x => x.SinavId == sinavId && x.OgrenciId == ogrenci.Id, ct))
            db.SinavOgrencileri.Add(new SinavOgrencisi { SinavId = sinavId, OgrenciId = ogrenci.Id });
        return ogrenci;
    }

    /// <summary>Okunamayan ya da hatalı kaydı bir öğrenciyle eşleştirir veya puanlamadan çıkarır; ardından yeniden puanlar.</summary>
    public async Task<OptikKayitDto> KayitEslestirAsync(Guid sinavId, Guid kayitId, OptikKayitEslestirmeIstegi istek, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        SinavKurallari.NotlanabilirDogrula(sinav);
        var kayit = await db.OptikKayitlar.FirstOrDefaultAsync(r => r.Id == kayitId && r.SinavId == sinavId, ct)
            ?? throw new BulunamadiHatasi("Optik kayıt bulunamadı.");

        if (istek.Yoksayma)
        {
            kayit.EslestirmeDurumu = EslestirmeDurumu.Yoksayilan;
            kayit.OnerilenOgrenciId = null;
            kayit.Not = "Puanlamadan çıkarıldı.";
        }
        else
        {
            var ogrenciNo = istek.OgrenciNo?.Trim() ?? string.Empty;
            if (!OptikIceAktarmaServisi.GecerliOgrenciNoMu(ogrenciNo))
                throw new HataliIstekHatasi("Geçerli bir öğrenci numarası girilmeli (en fazla 20 harf/rakam).");

            var ogrenci = await OgrenciCozAsync(sinavId, kayitId, ogrenciNo, istek.TamAd, kayit.HamTamAd, ct);

            kayit.EslestirmeDurumu = EslestirmeDurumu.ElleEslesen;
            kayit.OnerilenOgrenciId = ogrenci.Id;
            kayit.Not = "Elle eşleştirildi.";
        }

        await db.SaveChangesAsync(ct);
        await notlandirma.NotAsync(sinav, ct);
        return (await KayitlarListeleAsync(sinavId, null, ct)).First(r => r.Id == kayitId);
    }

    /// <summary>Elle yapılan eşleştirmeyi ya da puanlamadan çıkarmayı geri alır; kayıt yeniden otomatik eşleştirilir.</summary>
    public async Task<OptikKayitDto> KayitSifirlaAsync(Guid sinavId, Guid kayitId, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        SinavKurallari.NotlanabilirDogrula(sinav);
        var kayit = await db.OptikKayitlar.FirstOrDefaultAsync(r => r.Id == kayitId && r.SinavId == sinavId, ct)
            ?? throw new BulunamadiHatasi("Optik kayıt bulunamadı.");

        // Ekrandan girilmiş kayıt geri alınınca silinir (dosyada karşılığı yok).
        if (kayit.SinavDosyaId is null)
        {
            var dto = (await KayitlarListeleAsync(sinavId, null, ct)).First(r => r.Id == kayitId);
            db.OptikKayitlar.Remove(kayit);
            await db.SaveChangesAsync(ct);
            await notlandirma.NotAsync(sinav, ct);
            return dto with { EslestirmeDurumu = nameof(EslestirmeDurumu.Yoksayilan), Not = "Elle girilen cevaplar silindi." };
        }

        kayit.EslestirmeDurumu = EslestirmeDurumu.Eslesmeyen;
        kayit.OnerilenOgrenciId = null;
        await db.SaveChangesAsync(ct);
        await optik.EslestirAsync(sinav, ct);
        await notlandirma.NotAsync(sinav, ct);
        return (await KayitlarListeleAsync(sinavId, null, ct)).First(r => r.Id == kayitId);
    }

    private async Task<HashSet<Guid>> IptalSoruIdlerAsync(Sinav sinav, CancellationToken ct)
    {
        var iptal = NotlandirmaServisi.IptalSorular((await notlandirma.AnahtarlarYukleAsync(sinav, ct)).Values);
        return (await db.SinavSorulari.AsNoTracking()
                .Where(q => q.SinavId == sinav.Id && iptal.Contains(q.Numara))
                .Select(q => q.Id)
                .ToListAsync(ct))
            .ToHashSet();
    }
}
