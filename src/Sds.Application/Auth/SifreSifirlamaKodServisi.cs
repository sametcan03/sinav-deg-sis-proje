using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Auth;

public enum KodSifirlamaDurumu { Basari, GecersizKod, PolitikaIhlali, Uyumsuzluk }

public record KodSifirlamaCiktisi(KodSifirlamaDurumu Durum, string? Hata = null);

/// <summary>
/// E-postayla şifre sıfırlama: kullanıcı e-postasını girer, kayıtlı ve aktifse 6 haneli tek kullanımlık kod gönderilir
/// (15 dakika geçerli, en fazla 5 deneme; yalnızca özeti saklanır). Kodla yeni şifre belirlenir. Hesabın var olup
/// olmadığı dışarıya belli edilmez. Yöneticiye talep iletme yolu (<see cref="Users.PasswordResetRequestService"/>) da sürer.
/// </summary>
public class SifreSifirlamaKodServisi(IUygulamaDbBaglami db, ISifreOzetleyicisi ozetleyici, IEpostaGonderici eposta, IDenetimGunlukYazicisi denetim, IGuncelKullanici guncelKullanici)
{
    public static readonly TimeSpan Omur = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan YenidenGondermeAraligi = TimeSpan.FromSeconds(60);
    public const int EnFazlaDenemeler = 5;

    public async Task GonderAsync(string adres, CancellationToken ct)
    {
        var normal = adres.Trim().ToLowerInvariant();
        var kullanici = await db.Kullanicilar.FirstOrDefaultAsync(u => u.Eposta == normal && u.AktifMi, ct);
        if (kullanici is null)
            return;

        var simdi = DateTime.UtcNow;
        var aktif = await db.SifreSifirlamaKodlari.Where(c => c.KullaniciId == kullanici.Id && c.KullanimZamani == null).ToListAsync(ct);
        if (aktif.Any(c => c.OlusturmaZamani > simdi - YenidenGondermeAraligi))
            return; // art arda gönderim engellenir
        foreach (var eski in aktif)
            eski.KullanimZamani = simdi; // önceki kodlar geçersiz

        var kod = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        db.SifreSifirlamaKodlari.Add(new SifreSifirlamaKodu { KullaniciId = kullanici.Id, KodKarmasi = ozetleyici.Karma(kod), BitisZamani = simdi + Omur });
        await db.SaveChangesAsync(ct);

        await eposta.GonderAsync(kullanici.Eposta, "Şifre sıfırlama kodunuz",
            $"Merhaba {kullanici.TamAd},\n\nSınav Değerlendirme Sistemi şifre sıfırlama kodunuz: {kod}\n\n" +
            $"Kod {Omur.TotalMinutes:0} dakika geçerlidir ve bir kez kullanılabilir. Bu talebi siz yapmadıysanız bu iletiyi " +
            "dikkate almayın; şifreniz değişmez.\n", ct);
        await denetim.YazAsync(new DenetimGirdisi(kullanici.Id, kullanici.Eposta, DenetimIslemleri.Guncelleme, "User", kullanici.Id,
            "Şifre sıfırlama kodu e-postaya gönderildi", guncelKullanici.IpAdresi), ct);
    }

    public async Task<KodSifirlamaCiktisi> SifirlaAsync(string adres, string kod, string yeniSifre, string onaylamaSifresi, CancellationToken ct)
    {
        if (yeniSifre != onaylamaSifresi)
            return new KodSifirlamaCiktisi(KodSifirlamaDurumu.Uyumsuzluk, "Şifreler eşleşmiyor.");
        if (!SifrePolitikasi.GecerliMi(yeniSifre, out var politikaHatasi))
            return new KodSifirlamaCiktisi(KodSifirlamaDurumu.PolitikaIhlali, politikaHatasi);

        const string gecersiz = "Kod geçersiz ya da süresi dolmuş. Yeni kod isteyin.";
        var normal = adres.Trim().ToLowerInvariant();
        var kullanici = await db.Kullanicilar.FirstOrDefaultAsync(u => u.Eposta == normal && u.AktifMi, ct);
        var simdi = DateTime.UtcNow;
        var girdi = kullanici is null ? null : await db.SifreSifirlamaKodlari
            .Where(c => c.KullaniciId == kullanici.Id && c.KullanimZamani == null && c.BitisZamani > simdi)
            .OrderByDescending(c => c.OlusturmaZamani)
            .FirstOrDefaultAsync(ct);
        if (kullanici is null || girdi is null)
        {
            ozetleyici.Denetle(kod, ozetleyici.SahteKarma);
            return new KodSifirlamaCiktisi(KodSifirlamaDurumu.GecersizKod, gecersiz);
        }

        girdi.DenemeSayisi++;
        var kirpilmis = kod.Trim();
        if (girdi.DenemeSayisi > EnFazlaDenemeler || kirpilmis.Length != 6 || !ozetleyici.Denetle(kirpilmis, girdi.KodKarmasi))
        {
            if (girdi.DenemeSayisi >= EnFazlaDenemeler)
                girdi.KullanimZamani = simdi; // deneme hakkı bitti
            await db.SaveChangesAsync(ct);
            return new KodSifirlamaCiktisi(KodSifirlamaDurumu.GecersizKod,
                girdi.KullanimZamani is null ? $"Kod hatalı. Kalan deneme: {EnFazlaDenemeler - girdi.DenemeSayisi}." : gecersiz);
        }

        girdi.KullanimZamani = simdi;
        kullanici.SifreKarmasi = ozetleyici.Karma(yeniSifre);
        kullanici.SifreDegistirmesiGerekir = false;
        kullanici.BasarisizGirisSayisi = 0;
        kullanici.KilitliKadar = null;
        // Yöneticiye iletilmiş bekleyen talep varsa kapanır.
        foreach (var istek in await db.SifreSifirlamaIstekleri.Where(r => r.KullaniciId == kullanici.Id && r.Durum == SifirlamaIstekDurumu.Bekleyen).ToListAsync(ct))
        {
            istek.Durum = SifirlamaIstekDurumu.Onayli;
            istek.CozumZamani = simdi;
        }
        await db.SaveChangesAsync(ct);
        await denetim.YazAsync(new DenetimGirdisi(kullanici.Id, kullanici.Eposta, DenetimIslemleri.Guncelleme, "User", kullanici.Id,
            "Şifre e-posta koduyla sıfırlandı", guncelKullanici.IpAdresi), ct);
        return new KodSifirlamaCiktisi(KodSifirlamaDurumu.Basari);
    }
}
