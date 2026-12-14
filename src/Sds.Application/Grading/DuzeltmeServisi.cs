using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>
/// Ek puanlar: seçili ya da tüm öğrencilere bonus, Excel'den proje puanı. Ek puanlar ham puana eklenir;
/// düzeltilmiş puan sınavın toplam puanını aşmaz. Devamsız öğrenciye ek puan verilmez.
/// </summary>
public class DuzeltmeServisi(
    IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, SinavErisimi erisim, ITabloOkuyucusu okuyucu, NotlandirmaServisi notlandirma,
    IDenetimGunlukYazicisi? denetim = null)
{
    public static readonly string[] ProjePuanSutunlari = ["PROJENOTU", "PROJE NOTU", "PROJE", "PROJEPUANI", "EKPUAN", "PUAN", "NOT"];

    public async Task<List<PuanDuzeltmeDto>> ListeleAsync(Guid sinavId, CancellationToken ct)
    {
        await erisim.GorunurGetirAsync(sinavId, ct);
        return await db.PuanDuzeltmeleri.AsNoTracking()
            .Where(a => a.SinavSonucu.SinavId == sinavId)
            .OrderBy(a => a.SinavSonucu.Ogrenci.OgrenciNo).ThenBy(a => a.OlusturmaZamani)
            .Select(a => new PuanDuzeltmeDto(a.Id, a.SinavSonucId, a.SinavSonucu.OgrenciId, a.SinavSonucu.Ogrenci.OgrenciNo,
                a.SinavSonucu.Ogrenci.TamAd, a.Cesit.ToString(), a.Miktar, a.Gerekce, a.OlusturmaZamani))
            .ToListAsync(ct);
    }

    public async Task<DuzeltmeSonucDto> BonusEkleAsync(Guid sinavId, BonusIstegi istek, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        SinavKurallari.NotlanabilirDogrula(sinav);
        MiktarDogrula(istek.Miktar);

        var sorgu = db.SinavSonuclari.Where(r => r.SinavId == sinavId && r.Katilim == KatilimDurumu.Katildi);
        if (istek.OgrenciIdler is { Count: > 0 } idler)
            sorgu = sorgu.Where(r => idler.Contains(r.OgrenciId));
        var sonuclar = await sorgu.Select(r => r.Id).ToListAsync(ct);
        if (sonuclar.Count == 0)
            throw new HataliIstekHatasi("Ek puan verilecek (sınava girmiş) öğrenci bulunamadı.");

        var gerekce = string.IsNullOrWhiteSpace(istek.Gerekce) ? "Bonus" : istek.Gerekce.Trim().Kisalt(500);
        foreach (var sonucId in sonuclar)
            db.PuanDuzeltmeleri.Add(Yeni(sonucId, DuzeltmeCesiti.Bonus, istek.Miktar, gerekce));
        await db.SaveChangesAsync(ct);
        await notlandirma.FinalPuanlariYenidenHesaplaAsync(sinav, ct);
        return new DuzeltmeSonucDto(sonuclar.Count, await TavanUyarisiAsync(sinav, sonuclar, ct));
    }

    /// <summary>
    /// §7 Bonus sınırı: düzeltilmiş puan sınavın toplam puanını aşamaz (fazlası sayılmaz). Tavana takılan öğrenci
    /// sayısı uyarı olarak döner.
    /// </summary>
    private async Task<List<string>> TavanUyarisiAsync(Sinav sinav, List<Guid> sonucIdleri, CancellationToken ct)
    {
        var satirlar = await db.SinavSonuclari.AsNoTracking().Where(r => sonucIdleri.Contains(r.Id) && r.HamPuan != null)
            .Select(r => new { Ham = r.HamPuan!.Value, Ek = db.PuanDuzeltmeleri.Where(a => a.SinavSonucId == r.Id).Sum(a => (decimal?)a.Miktar) ?? 0 })
            .ToListAsync(ct);
        var tavan = satirlar.Count(x => x.Ham + x.Ek > sinav.EnFazlaPuan);
        return tavan == 0 ? [] :
            [$"{tavan} öğrencinin puanı ek puanla {sinav.EnFazlaPuan:0.##} tavanına ulaştı; fazlası sayılmadı."];
    }

    /// <summary>Excel'deki proje puanlarını ek puan olarak yazar; önceki proje puanlarının yerini alır.</summary>
    public async Task<DuzeltmeSonucDto> ProjePuanlariIceAktarAsync(Guid sinavId, string dosyaAdi, byte[] veri, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        SinavKurallari.NotlanabilirDogrula(sinav);

        var tablo = SayfaTablosu.Oku(okuyucu, dosyaAdi, veri, SinifListesiServisi.OgrenciNoSutunlar, ProjePuanSutunlari);
        var yokSutun = tablo.Sutun(SinifListesiServisi.OgrenciNoSutunlar);
        var puanSutunu = tablo.Sutun(ProjePuanSutunlari);

        var sonuclar = await db.SinavSonuclari.Where(r => r.SinavId == sinavId)
            .Select(r => new { r.Id, r.Ogrenci.OgrenciNo, r.Katilim })
            .ToDictionaryAsync(r => r.OgrenciNo, ct);
        var uyarilar = new List<string>();
        var puanlar = new Dictionary<Guid, decimal>();
        foreach (var (satir, hucreler) in tablo.VeriSatirlari())
        {
            var no = SayfaTablosu.Hucre(hucreler, yokSutun);
            if (!SayfaTablosu.DeneAyristirPuan(SayfaTablosu.Hucre(hucreler, puanSutunu), out var puan))
            {
                uyarilar.Add($"Satır {satir}: puan sayı değil, atlandı.");
                continue;
            }
            if (puan is not { } value || value == 0)
                continue;
            if (!sonuclar.TryGetValue(no, out var sonuc))
                uyarilar.Add($"Satır {satir}: {no} numaralı öğrencinin bu sınavda sonucu yok.");
            else if (sonuc.Katilim != KatilimDurumu.Katildi)
                uyarilar.Add($"Satır {satir}: {no} sınava girmemiş; ek puan verilmedi.");
            else if (Math.Abs(value) > sinav.EnFazlaPuan || decimal.Round(value, 2) != value)
                uyarilar.Add($"Satır {satir}: puan geçersiz ({value}).");
            else
                puanlar[sonuc.Id] = value;
        }

        db.PuanDuzeltmeleri.RemoveRange(await db.PuanDuzeltmeleri
            .Where(a => a.SinavSonucu.SinavId == sinavId && a.Cesit == DuzeltmeCesiti.Proje).ToListAsync(ct));
        foreach (var (sonucId, value) in puanlar)
            db.PuanDuzeltmeleri.Add(Yeni(sonucId, DuzeltmeCesiti.Proje, value, $"Proje puanı ({Path.GetFileName(dosyaAdi)})".Kisalt(500)));
        await db.SaveChangesAsync(ct);
        await notlandirma.FinalPuanlariYenidenHesaplaAsync(sinav, ct);
        return new DuzeltmeSonucDto(puanlar.Count, uyarilar);
    }

    public async Task SilAsync(Guid sinavId, Guid duzeltmeId, CancellationToken ct, string? gerekce = null)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        SinavKurallari.NotlanabilirDogrula(sinav);
        var neden = KaldirmaGerekcesi(sinav, gerekce);
        var duzeltme = await db.PuanDuzeltmeleri
                .FirstOrDefaultAsync(a => a.Id == duzeltmeId && a.SinavSonucu.SinavId == sinavId, ct)
            ?? throw new BulunamadiHatasi("Ek puan bulunamadı.");
        db.PuanDuzeltmeleri.Remove(duzeltme);
        await db.SaveChangesAsync(ct);
        await notlandirma.FinalPuanlariYenidenHesaplaAsync(sinav, ct);
        await DenetimKaldirmasiAsync(sinavId, 1, neden, ct);
    }

    /// <summary>Sınavdaki tüm ek puanları (ya da yalnızca bir türü) kaldırır.</summary>
    public async Task TemizleAsync(Guid sinavId, DuzeltmeCesiti? cesit, CancellationToken ct, string? gerekce = null)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        SinavKurallari.NotlanabilirDogrula(sinav);
        var sorgu = db.PuanDuzeltmeleri.Where(a => a.SinavSonucu.SinavId == sinavId);
        if (cesit is { } k)
            sorgu = sorgu.Where(a => a.Cesit == k);
        var kaldirilan = await sorgu.ToListAsync(ct);
        if (kaldirilan.Count == 0)
            return;
        var neden = KaldirmaGerekcesi(sinav, gerekce);
        db.PuanDuzeltmeleri.RemoveRange(kaldirilan);
        await db.SaveChangesAsync(ct);
        await notlandirma.FinalPuanlariYenidenHesaplaAsync(sinav, ct);
        await DenetimKaldirmasiAsync(sinavId, kaldirilan.Count, neden, ct);
    }

    /// <summary>
    /// Yönerge 3: "Her değişiklikte eski/yeni değer, kullanıcı, tarih ve gerekçe saklanır." Kesinleşmiş (taslak olmayan)
    /// sınavda ek puan kaldırmak notu değiştirir; gerekçe zorunludur. Eski/yeni değer denetim kaydında (silinen ek puan ve
    /// sonucun düzeltilmiş puanı), gerekçe ayrı bir denetim satırında saklanır.
    /// </summary>
    private static string? KaldirmaGerekcesi(Sinav sinav, string? gerekce)
    {
        var metin = gerekce?.Trim();
        if (sinav.Durum != SinavDurumu.Taslak && (metin is null || metin.Length < 5))
            throw new HataliIstekHatasi("Tamamlanmış sınavda ek puan kaldırmak notu değiştirir; gerekçe yazın (en az 5 karakter).");
        return string.IsNullOrEmpty(metin) ? null : metin.Kisalt(500);
    }

    private Task DenetimKaldirmasiAsync(Guid sinavId, int sayi, string? gerekce, CancellationToken ct) =>
        denetim is null || gerekce is null ? Task.CompletedTask
            : denetim.YazAsync(new DenetimGirdisi(guncelKullanici.KullaniciId, guncelKullanici.Eposta ?? "system", DenetimIslemleri.Silme, nameof(PuanDuzeltmesi),
                sinavId, $"{sayi} ek puan kaldırıldı. Gerekçe: {gerekce}", guncelKullanici.IpAdresi), ct);

    private PuanDuzeltmesi Yeni(Guid sonucId, DuzeltmeCesiti cesit, decimal miktar, string gerekce) => new()
    {
        SinavSonucId = sonucId,
        Cesit = cesit,
        Miktar = miktar,
        Gerekce = gerekce,
        OlusturanKullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi()
    };

    private static void MiktarDogrula(decimal miktar)
    {
        if (miktar == 0 || Math.Abs(miktar) > 100 || decimal.Round(miktar, 2) != miktar)
            throw new HataliIstekHatasi("Ek puan sıfırdan farklı, en fazla 100 ve en fazla 2 ondalık olmalı.");
    }
}
