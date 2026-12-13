using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Enums;

namespace Sds.Application.Auth;

public class OturumServisi(
    IUygulamaDbBaglami db,
    IGuncelKullanici guncelKullanici,
    ISifreOzetleyicisi ozetleyici,
    IBelirtecServisi belirtecler,
    IDenetimGunlukYazicisi denetim)
{
    private const int EnFazlaBasarisizDenemeler = 5;
    private static readonly TimeSpan KilitlemeSuresi = TimeSpan.FromMinutes(15);

    public async Task<GirisCiktisi> GirisAsync(GirisIstegi istek, CancellationToken ct)
    {
        var ip = guncelKullanici.IpAdresi;
        var eposta = istek.Eposta.Trim().ToLowerInvariant();
        var kullanici = await db.Kullanicilar.FirstOrDefaultAsync(u => u.Eposta == eposta, ct);

        if (kullanici is null)
        {
            ozetleyici.Denetle(istek.Sifre, ozetleyici.SahteKarma);
            await denetim.YazAsync(new DenetimGirdisi(null, eposta, DenetimIslemleri.GirisBasarisiz, "User", null,
                "Bilinmeyen e-posta", ip), ct);
            return new GirisCiktisi(GirisDurumu.GecersizKimlikBilgileri);
        }

        if (kullanici.KilitliKadar is { } kilitliKadar && kilitliKadar > DateTime.UtcNow)
        {
            await denetim.YazAsync(new DenetimGirdisi(kullanici.Id, kullanici.Eposta, DenetimIslemleri.GirisBasarisiz, "User", kullanici.Id,
                "Hesap kilitliyken giriş denendi", ip), ct);
            return new GirisCiktisi(GirisDurumu.HesapKilitli);
        }

        if (string.IsNullOrEmpty(kullanici.SifreKarmasi))
        {
            // Şifresi henüz belirlenmemiş hesap: genel hata (hesabın varlığı belli edilmez); kişi e-posta koduyla şifre belirler.
            ozetleyici.Denetle(istek.Sifre, ozetleyici.SahteKarma);
            await denetim.YazAsync(new DenetimGirdisi(kullanici.Id, kullanici.Eposta, DenetimIslemleri.GirisBasarisiz, "User", kullanici.Id,
                "Şifresi belirlenmemiş hesapla giriş denendi", ip), ct);
            return new GirisCiktisi(GirisDurumu.GecersizKimlikBilgileri);
        }

        if (!ozetleyici.Denetle(istek.Sifre, kullanici.SifreKarmasi))
        {
            kullanici.BasarisizGirisSayisi++;
            var ozet = $"Hatalı şifre ({kullanici.BasarisizGirisSayisi}/{EnFazlaBasarisizDenemeler})";
            if (kullanici.BasarisizGirisSayisi >= EnFazlaBasarisizDenemeler)
            {
                kullanici.KilitliKadar = DateTime.UtcNow + KilitlemeSuresi;
                kullanici.BasarisizGirisSayisi = 0;
                ozet += " - hesap 15 dk kilitlendi";
            }
            await db.SaveChangesAsync(ct);
            await denetim.YazAsync(new DenetimGirdisi(kullanici.Id, kullanici.Eposta, DenetimIslemleri.GirisBasarisiz, "User", kullanici.Id,
                ozet, ip), ct);
            return new GirisCiktisi(GirisDurumu.GecersizKimlikBilgileri);
        }

        if (!kullanici.AktifMi)
        {
            await denetim.YazAsync(new DenetimGirdisi(kullanici.Id, kullanici.Eposta, DenetimIslemleri.GirisBasarisiz, "User", kullanici.Id,
                "Pasif hesap girişi denendi", ip), ct);
            return new GirisCiktisi(GirisDurumu.GecersizKimlikBilgileri);
        }

        kullanici.BasarisizGirisSayisi = 0;
        kullanici.KilitliKadar = null;
        kullanici.SonGirisZamani = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        var belirtec = belirtecler.BelirtecOlustur(kullanici);
        await denetim.YazAsync(new DenetimGirdisi(kullanici.Id, kullanici.Eposta, DenetimIslemleri.Giris, "User", kullanici.Id,
            "Giriş yapıldı", ip), ct);

        var yanit = new GirisYaniti(
            belirtec.ErisimBelirteci,
            belirtec.BitisZamani,
            kullanici.SifreDegistirmesiGerekir,
            new KullaniciBilgisi(kullanici.Id, kullanici.Eposta, kullanici.TamAd, kullanici.Roller.AdlaraDonustur()))
        {
            GuvenlikDamgasi = kullanici.GuvenlikDamgasi
        };

        return new GirisCiktisi(GirisDurumu.Basari, yanit);
    }

    public async Task<SifreDegistirmeSonucu> SifreDegistirAsync(SifreDegistirmeIstegi istek, CancellationToken ct)
    {
        var ip = guncelKullanici.IpAdresi;
        var kullanici = guncelKullanici.KullaniciId is { } kullaniciId
            ? await db.Kullanicilar.FirstOrDefaultAsync(u => u.Id == kullaniciId, ct)
            : null;
        if (kullanici is null)
            return new SifreDegistirmeSonucu(SifreDegistirmeDurumu.KullaniciBulunamadi);

        if (!ozetleyici.Denetle(istek.GuncelSifre, kullanici.SifreKarmasi))
            return new SifreDegistirmeSonucu(SifreDegistirmeDurumu.YanlisGuncelSifre, "Mevcut şifre hatalı.");

        if (!SifrePolitikasi.GecerliMi(istek.YeniSifre, out var hata))
            return new SifreDegistirmeSonucu(SifreDegistirmeDurumu.PolitikaIhlali, hata);

        if (istek.YeniSifre == istek.GuncelSifre)
            return new SifreDegistirmeSonucu(SifreDegistirmeDurumu.PolitikaIhlali,
                "Yeni şifre mevcut şifreyle aynı olamaz.");

        kullanici.SifreKarmasi = ozetleyici.Karma(istek.YeniSifre);
        kullanici.SifreDegistirmesiGerekir = false;
        kullanici.GuvenlikDamgasi = Guid.NewGuid().ToString("N"); // diğer açık oturumlar kapanır
        await db.SaveChangesAsync(ct);

        await denetim.YazAsync(new DenetimGirdisi(kullanici.Id, kullanici.Eposta, DenetimIslemleri.Guncelleme, "User", kullanici.Id,
            "Şifre değiştirildi", ip), ct);

        return new SifreDegistirmeSonucu(SifreDegistirmeDurumu.Basari);
    }

    /// <summary>Token'daki bilgilerle oturumdaki kullanıcı (veritabanına gitmez).</summary>
    public async Task<BenYaniti> GuncelKullaniciGetirAsync(CancellationToken ct)
    {
        if (guncelKullanici.KullaniciId is not { } id)
            throw new YetkisizHatasi();

        var kurum = await db.Kullanicilar.AsNoTracking().Where(u => u.Id == id)
            .Select(u => new { u.BolumId, FakulteId = u.Bolum != null ? (Guid?)u.Bolum.FakulteId : null })
            .FirstOrDefaultAsync(ct);
        return new BenYaniti(id, guncelKullanici.Eposta, guncelKullanici.TamAd,
            guncelKullanici.Roller.AdlaraDonustur(), guncelKullanici.SifreDegistirmesiGerekir, kurum?.BolumId, kurum?.FakulteId);
    }

    /// <summary>Oturumun hâlâ geçerli olup olmadığı: hesap aktif ve güvenlik damgası değişmemiş (şifre değişmedi, iptal edilmedi).</summary>
    public static async Task<bool> OturumGecerliMiAsync(IUygulamaDbBaglami db, Guid kullaniciId, string? damga, CancellationToken ct) =>
        !string.IsNullOrEmpty(damga)
        && await db.Kullanicilar.AsNoTracking().AnyAsync(u => u.Id == kullaniciId && u.AktifMi && u.GuvenlikDamgasi == damga, ct);

    public Task<string?> GuvenlikDamgasiAsync(Guid kullaniciId, CancellationToken ct) =>
        db.Kullanicilar.AsNoTracking().Where(u => u.Id == kullaniciId).Select(u => u.GuvenlikDamgasi).FirstOrDefaultAsync(ct);
}
