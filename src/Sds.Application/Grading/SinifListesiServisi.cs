using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>
/// Sınavın sınıf listesi (OBS'den alınan Excel). Birden fazla dosya eklenebilir (ör. NÖ ve İÖ şubeleri).
/// Liste değişince optik kayıtlar yeniden eşleştirilir; listede olup sınava girmeyenler devamsız sayılır.
/// </summary>
public class SinifListesiServisi(
    IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, SinavErisimi erisim, ITabloOkuyucusu okuyucu,
    OptikIceAktarmaServisi optik, NotlandirmaServisi notlandirma)
{
    public static readonly string[] OgrenciNoSutunlar =
        ["OGRENCINO", "OGRENCI NUMARASI", "OGRNO", "OGR NO", "NUMARA", "NO", "OGRENCI NO"];
    public static readonly string[] TamAdSutunlari = ["ADSOYAD", "ADI SOYADI", "AD SOYAD", "ADSOYADI", "ISIM SOYISIM", "OGRENCI ADI SOYADI"];
    private static readonly string[] IlkAdSutunlari = ["ADI", "AD", "ISIM"];
    private static readonly string[] SonAdSutunlari = ["SOYADI", "SOYAD", "SOYISIM"];

    public async Task<SinifListesiDto> GetirAsync(Guid sinavId, CancellationToken ct)
    {
        await erisim.GorunurGetirAsync(sinavId, ct);
        return await YukleAsync(sinavId, ct);
    }

    public async Task<SinifListesiDto> DosyaYukleAsync(
        Guid sinavId, string dosyaAdi, string icerikTuru, byte[] veri, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        SinavKurallari.NotlanabilirDogrula(sinav);

        var tablo = SayfaTablosu.Oku(okuyucu, dosyaAdi, veri, OgrenciNoSutunlar, [.. TamAdSutunlari, .. IlkAdSutunlari]);
        var yokSutun = tablo.Sutun(OgrenciNoSutunlar);
        var adSutunu = tablo.Sutun(TamAdSutunlari);
        var ilkSutun = adSutunu is null ? tablo.Sutun(IlkAdSutunlari) : null;
        var sonSutun = adSutunu is null ? tablo.Sutun(SonAdSutunlari) : null;

        var uyarilar = new List<string>();
        var girdiler = new Dictionary<string, string>();
        foreach (var (satir, hucreler) in tablo.VeriSatirlari())
        {
            var no = SayfaTablosu.Hucre(hucreler, yokSutun);
            var ad = adSutunu is not null
                ? SayfaTablosu.Hucre(hucreler, adSutunu)
                : $"{SayfaTablosu.Hucre(hucreler, ilkSutun)} {SayfaTablosu.Hucre(hucreler, sonSutun)}".Trim();
            if (!OptikIceAktarmaServisi.GecerliOgrenciNoMu(no))
            {
                uyarilar.Add($"Satır {satir}: öğrenci numarası geçersiz ({no}), atlandı.");
                continue;
            }
            if (!girdiler.TryAdd(no, string.Join(' ', ad.Split(' ', StringSplitOptions.RemoveEmptyEntries))))
                uyarilar.Add($"Satır {satir}: {no} numarası listede tekrar ediyor.");
        }
        if (girdiler.Count == 0)
            throw new HataliIstekHatasi("Dosyada geçerli öğrenci satırı bulunamadı.");

        var numaralar = girdiler.Keys.ToList();
        var ogrenciler = await db.Ogrenciler.Where(s => numaralar.Contains(s.OgrenciNo)).ToDictionaryAsync(s => s.OgrenciNo, ct);
        var listelenen = (await db.SinavOgrencileri.Where(s => s.SinavId == sinavId).Select(s => s.OgrenciId).ToListAsync(ct)).ToHashSet();
        var eklenen = 0;
        foreach (var (no, ad) in girdiler)
        {
            if (!ogrenciler.TryGetValue(no, out var ogrenci))
            {
                ogrenci = new Ogrenci { OgrenciNo = no, TamAd = ad.Length > 0 ? ad.Kisalt(200) : "(ad yok)" };
                db.Ogrenciler.Add(ogrenci);
            }
            else if (ad.Length > 0 && ogrenci.TamAd != ad)
                ogrenci.TamAd = ad.Kisalt(200);

            if (listelenen.Add(ogrenci.Id))
            {
                db.SinavOgrencileri.Add(new SinavOgrencisi { SinavId = sinavId, OgrenciId = ogrenci.Id });
                eklenen++;
            }
        }

        db.SinavDosyalari.Add(new SinavDosyasi
        {
            SinavId = sinavId,
            Cesit = DosyaCesiti.SinifListesi,
            AsilDosyaAdi = Path.GetFileName(dosyaAdi).Kisalt(255),
            IcerikTuru = string.IsNullOrWhiteSpace(icerikTuru) ? "application/octet-stream" : icerikTuru.Kisalt(100),
            BoyutBaytlari = veri.Length,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(veri)),
            YukleyenKullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi(),
            Icerik = new SinavDosyaIcerigi { Veri = veri }
        });
        await db.SaveChangesAsync(ct);
        await YenileAsync(sinav, ct);

        var sonuc = await YukleAsync(sinavId, ct);
        return sonuc with { EklenenSayi = eklenen, Uyarilar = uyarilar };
    }

    /// <summary>Sınıf listesini ve dosyalarını kaldırır.</summary>
    public async Task<SinifListesiDto> TemizleAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        SinavKurallari.NotlanabilirDogrula(sinav);
        db.SinavOgrencileri.RemoveRange(await db.SinavOgrencileri.Where(s => s.SinavId == sinavId).ToListAsync(ct));
        db.SinavDosyalari.RemoveRange(await db.SinavDosyalari.Where(f => f.SinavId == sinavId && f.Cesit == DosyaCesiti.SinifListesi).ToListAsync(ct));
        // Devamsız sonuçlar yalnızca liste sayesinde vardı.
        db.SinavSonuclari.RemoveRange(await db.SinavSonuclari
            .Where(r => r.SinavId == sinavId && r.Katilim != KatilimDurumu.Katildi).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
        await YenileAsync(sinav, ct);
        return await YukleAsync(sinavId, ct);
    }

    private async Task YenileAsync(Sinav sinav, CancellationToken ct)
    {
        if (SinavKurallari.OptikVarMi(sinav) && await db.OptikKayitlar.AnyAsync(r => r.SinavId == sinav.Id, ct))
            await optik.EslestirAsync(sinav, ct);
        await notlandirma.NotAsync(sinav, ct);
    }

    private async Task<SinifListesiDto> YukleAsync(Guid sinavId, CancellationToken ct)
    {
        var dosyalar = await db.SinavDosyalari.AsNoTracking()
            .Where(f => f.SinavId == sinavId && f.Cesit == DosyaCesiti.SinifListesi)
            .OrderBy(f => f.OlusturmaZamani)
            .Select(f => new SinifListesiDosyaDto(f.Id, f.AsilDosyaAdi, f.BoyutBaytlari, f.OlusturmaZamani))
            .ToListAsync(ct);
        var eslesen = await db.OptikKayitlar.AsNoTracking()
            .Where(r => r.SinavId == sinavId && r.OnerilenOgrenciId != null
                && (r.EslestirmeDurumu == EslestirmeDurumu.OtomatikEslesen || r.EslestirmeDurumu == EslestirmeDurumu.ElleEslesen))
            .Select(r => r.OnerilenOgrenciId!.Value)
            .ToListAsync(ct);
        var katilim = await db.SinavSonuclari.AsNoTracking()
            .Where(r => r.SinavId == sinavId)
            .ToDictionaryAsync(r => r.OgrenciId, r => r.Katilim, ct);
        var ogrenciler = await db.SinavOgrencileri.AsNoTracking()
            .Where(s => s.SinavId == sinavId)
            .OrderBy(s => s.Ogrenci.OgrenciNo)
            .Select(s => new { s.OgrenciId, s.Ogrenci.OgrenciNo, s.Ogrenci.TamAd })
            .ToListAsync(ct);

        var eslesenSet = eslesen.ToHashSet();
        return new SinifListesiDto(dosyalar,
            ogrenciler.Select(s => new SinifListesiGirdiDto(s.OgrenciId, s.OgrenciNo, s.TamAd,
                eslesenSet.Contains(s.OgrenciId),
                katilim.TryGetValue(s.OgrenciId, out var a) ? a.ToString() : null)).ToList(),
            0, []);
    }
}
