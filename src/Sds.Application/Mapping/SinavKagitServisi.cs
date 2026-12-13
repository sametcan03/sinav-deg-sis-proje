using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Mapping;

/// <summary>Sınav kağıdı (soruların kendisi): PDF, DOCX, TXT dosyası ya da düz metin. Yeni yükleme öncekinin yerini alır.</summary>
public class SinavKagitServisi(IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, SinavErisimi erisim, IBelgeMetinCikaricisi cikarici)
{
    public const long EnFazlaDosyaBaytlari = 20 * 1024 * 1024;
    private const int OnizlemeUzunlugu = 1000;

    public record KagitIcerigi(SinavDosyasi Dosya, byte[] Veri, string Metin);

    public async Task<SinavKagitDto> DosyaYukleAsync(Guid sinavId, string dosyaAdi, byte[] veri, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        DuzenlenebilirDogrula(sinav);
        if (veri.Length == 0)
            throw new HataliIstekHatasi("Dosya boş.");
        if (veri.Length > EnFazlaDosyaBaytlari)
            throw new HataliIstekHatasi($"Dosya en fazla {EnFazlaDosyaBaytlari / 1024 / 1024} MB olabilir.");

        CikarilanBelge cikarilan;
        try
        {
            cikarilan = cikarici.Cikar(dosyaAdi, veri);
        }
        catch (NotSupportedException ex)
        {
            throw new HataliIstekHatasi(ex.Message);
        }
        catch (Exception ex) when (ex is not UygulamaHatasi)
        {
            throw new HataliIstekHatasi("Dosya okunamadı; bozuk ya da şifreli olabilir.");
        }
        if (cikarilan.Metin.Trim().Length == 0 && cikarilan.MedyaTuru != "application/pdf")
            throw new HataliIstekHatasi("Dosyada metin bulunamadı.");

        return await KaydetAsync(sinav, Path.GetFileName(dosyaAdi), cikarilan.MedyaTuru, veri, cikarilan.Metin, ct);
    }

    public async Task<SinavKagitDto> MetinAyarlaAsync(Guid sinavId, SinavKagitMetinIstegi istek, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        DuzenlenebilirDogrula(sinav);
        var metin = istek.Metin.Trim();
        return await KaydetAsync(sinav, "sinav-kagidi.txt", "text/plain", Encoding.UTF8.GetBytes(metin), metin, ct);
    }

    public async Task<SinavKagitDto> GetirAsync(Guid sinavId, CancellationToken ct)
    {
        await erisim.GorunurGetirAsync(sinavId, ct);
        var kagit = await YukleAsync(sinavId, ct) ?? throw new BulunamadiHatasi("Sınav kağıdı yüklenmemiş.");
        return DtoyaDonustur(kagit.Dosya, kagit.Metin);
    }

    public async Task SilAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        DuzenlenebilirDogrula(sinav);
        var dosyalar = await db.SinavDosyalari.Where(f => f.SinavId == sinavId && f.Cesit == DosyaCesiti.SinavKagidi).ToListAsync(ct);
        if (dosyalar.Count == 0)
            throw new BulunamadiHatasi("Sınav kağıdı yüklenmemiş.");
        db.SinavDosyalari.RemoveRange(dosyalar);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Kağıdın ham içeriği ve çıkarılmış metni; yüklenmemişse null.</summary>
    public async Task<KagitIcerigi?> YukleAsync(Guid sinavId, CancellationToken ct)
    {
        var dosya = await db.SinavDosyalari.AsNoTracking()
            .Include(f => f.Icerik)
            .Where(f => f.SinavId == sinavId && f.Cesit == DosyaCesiti.SinavKagidi)
            .OrderByDescending(f => f.OlusturmaZamani)
            .FirstOrDefaultAsync(ct);
        if (dosya?.Icerik is null)
            return null;

        var metin = dosya.IcerikTuru == "text/plain"
            ? Encoding.UTF8.GetString(dosya.Icerik.Veri)
            : cikarici.Cikar(dosya.AsilDosyaAdi, dosya.Icerik.Veri).Metin;
        return new KagitIcerigi(dosya, dosya.Icerik.Veri, metin);
    }

    private async Task<SinavKagitDto> KaydetAsync(
        Sinav sinav, string dosyaAdi, string icerikTuru, byte[] veri, string metin, CancellationToken ct)
    {
        var onceki = await db.SinavDosyalari.Where(f => f.SinavId == sinav.Id && f.Cesit == DosyaCesiti.SinavKagidi).ToListAsync(ct);
        if (onceki.Count > 0)
        {
            db.SinavDosyalari.RemoveRange(onceki);
            await db.SaveChangesAsync(ct);
        }

        var dosya = new SinavDosyasi
        {
            SinavId = sinav.Id,
            Cesit = DosyaCesiti.SinavKagidi,
            AsilDosyaAdi = dosyaAdi.Length > 255 ? dosyaAdi[..255] : dosyaAdi,
            IcerikTuru = icerikTuru,
            BoyutBaytlari = veri.Length,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(veri)),
            YukleyenKullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi(),
            Icerik = new SinavDosyaIcerigi { Veri = veri }
        };
        db.SinavDosyalari.Add(dosya);

        // Soru metinleri kağıttan alınır; soru sayısının dışında kalanlar yok sayılır.
        var ayristirilan = SoruMetinAyristiricisi.Ayristir(metin);
        var sorular = await db.SinavSorulari.Where(q => q.SinavId == sinav.Id).ToListAsync(ct);
        foreach (var q in sorular)
            if (ayristirilan.TryGetValue(q.Numara, out var soruMetni))
                q.Metin = soruMetni;
        await db.SaveChangesAsync(ct);
        return DtoyaDonustur(dosya, metin) with { AyristirilanSoruSayisi = ayristirilan.Count };
    }

    private static SinavKagitDto DtoyaDonustur(SinavDosyasi dosya, string metin) =>
        new(dosya.Id, dosya.AsilDosyaAdi, dosya.IcerikTuru, dosya.BoyutBaytlari, dosya.OlusturmaZamani,
            metin.Length, metin.Length > OnizlemeUzunlugu ? metin[..OnizlemeUzunlugu] + "…" : metin);

    private static void DuzenlenebilirDogrula(Sinav sinav)
    {
        if (sinav.Durum == SinavDurumu.Arsivlenen)
            throw new CakismaHatasi("Arşivlenmiş sınavda değişiklik yapılamaz.");
    }
}
