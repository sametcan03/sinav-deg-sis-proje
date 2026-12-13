using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Auth;

/// <summary>Auth bölümü: kod istenebilecek kurum e-posta alan adları (boşsa her adres).</summary>
public class DogrulamaKoduSecenekleri
{
    public string[] IzinliAlanlar { get; set; } = ["selcuk.edu.tr"];
}

public enum KodIstekDurumu { Gonderildi, GecersizAdres }

public record KodIstekCiktisi(KodIstekDurumu Durum, string Mesaj);

/// <param name="Belirtec">Kod doğruysa verilir; yalnız şifre belirleme adımında, kısa süre ve bir kez geçerlidir.</param>
public record KodDogrulamaCiktisi(bool Basarili, string? Belirtec = null, string? Hata = null, bool IlkGiris = false);

public enum SifreBelirlemeDurumu { Basari, GecersizBelirtec, PolitikaIhlali, Uyumsuzluk }

public record SifreBelirlemeCiktisi(SifreBelirlemeDurumu Durum, string? Hata = null);

/// <summary>
/// E-posta koduyla ilk giriş ve şifre sıfırlama (§3.6). Öğretim elemanı kurum e-postasını yazar; hesap kayıtlı ve aktifse
/// 6 haneli tek kullanımlık kod gönderilir (10 dakika geçerli, en fazla 5 deneme). Kod doğrulanınca kısa ömürlü bir
/// şifre belirleme belirteci verilir; yeni şifre bcrypt ile özetlenip kaydedilir. Kod ve belirtecin yalnız özeti saklanır,
/// yeni kod eskisini geçersiz kılar. Aynı adrese dakikada 1, saatte en çok 5 kod gider. Adres kayıtlı olsa da olmasa da
/// aynı yanıt verilir. Her adım denetim kaydına yazılır. Kod yalnız şifre belirlemek içindir; girişte istenmez.
/// </summary>
public class DogrulamaKoduServisi(
    IUygulamaDbBaglami db, ISifreOzetleyicisi ozetleyici, IEpostaGonderici eposta, IDenetimGunlukYazicisi denetim,
    IGuncelKullanici guncelKullanici, DogrulamaKoduSecenekleri secenekler)
{
    public static readonly TimeSpan KodOmru = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan BelirtecOmru = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan YenidenGondermeAraligi = TimeSpan.FromMinutes(1);
    public const int SaatlikEnFazlaKod = 5;
    public const int EnFazlaDeneme = 5;

    public const string GonderildiMesaji =
        "E-posta adresiniz sistemde kayıtlıysa 6 haneli doğrulama kodu gönderildi. Kod 10 dakika geçerlidir; gelen kutunuzu ve istenmeyen klasörünü kontrol edin.";
    private const string GecersizKod = "Kod geçersiz ya da süresi dolmuş. Yeni kod isteyin.";
    private const string VarlikTuru = "DogrulamaKodu";

    public async Task<KodIstekCiktisi> KodGonderAsync(string adres, CancellationToken ct)
    {
        if (!AdresGecerliMi(adres, out var normal))
            return new KodIstekCiktisi(KodIstekDurumu.GecersizAdres, AlanMesaji());

        // Kod ve özeti her durumda üretilir: yanıt süresi adresin kayıtlı olup olmadığını belli etmesin.
        var kod = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var kodKarmasi = ozetleyici.Karma(kod);
        var ip = guncelKullanici.IpAdresi;
        var simdi = DateTime.UtcNow;

        var kullanici = await db.Kullanicilar.FirstOrDefaultAsync(u => u.Eposta == normal && u.AktifMi, ct);
        if (kullanici is null)
        {
            await YazAsync(null, normal, "Kayıtsız ya da pasif adres için doğrulama kodu istendi (gönderilmedi)", ip, ct);
            return new KodIstekCiktisi(KodIstekDurumu.Gonderildi, GonderildiMesaji);
        }

        var sonSaat = await db.DogrulamaKodlari.Where(c => c.KullaniciId == kullanici.Id && c.OlusturmaZamani > simdi.AddHours(-1))
            .Select(c => c.OlusturmaZamani).ToListAsync(ct);
        if (sonSaat.Any(z => z > simdi - YenidenGondermeAraligi) || sonSaat.Count >= SaatlikEnFazlaKod)
        {
            await YazAsync(kullanici.Id, kullanici.Eposta, sonSaat.Count >= SaatlikEnFazlaKod
                ? $"Doğrulama kodu sınırı: saatte en çok {SaatlikEnFazlaKod} kod (gönderilmedi)"
                : "Doğrulama kodu sınırı: dakikada 1 kod (gönderilmedi)", ip, ct);
            return new KodIstekCiktisi(KodIstekDurumu.Gonderildi, GonderildiMesaji);
        }

        foreach (var eski in await db.DogrulamaKodlari.Where(c => c.KullaniciId == kullanici.Id && c.KullanimZamani == null).ToListAsync(ct))
            eski.KullanimZamani = simdi; // yeni kod eskisini geçersiz kılar

        var amac = string.IsNullOrEmpty(kullanici.SifreKarmasi) ? DogrulamaAmaci.IlkGiris : DogrulamaAmaci.SifreSifirlama;
        db.DogrulamaKodlari.Add(new DogrulamaKodu
        {
            KullaniciId = kullanici.Id, Amac = amac, KodKarmasi = kodKarmasi, BitisZamani = simdi + KodOmru, IpAdresi = ip
        });
        await db.SaveChangesAsync(ct);

        var (konu, govde) = Ileti(kullanici.TamAd, kod, amac);
        await eposta.GonderAsync(kullanici.Eposta, konu, govde, ct);
        await YazAsync(kullanici.Id, kullanici.Eposta,
            amac == DogrulamaAmaci.IlkGiris ? "İlk giriş doğrulama kodu e-postaya gönderildi" : "Şifre sıfırlama kodu e-postaya gönderildi", ip, ct);
        return new KodIstekCiktisi(KodIstekDurumu.Gonderildi, GonderildiMesaji);
    }

    public async Task<KodDogrulamaCiktisi> DogrulaAsync(string adres, string kod, CancellationToken ct)
    {
        var ip = guncelKullanici.IpAdresi;
        var simdi = DateTime.UtcNow;
        var kirpilmis = (kod ?? "").Trim();
        var (kullanici, girdi) = AdresGecerliMi(adres, out var normal) ? await AktifKodAsync(normal, simdi, ct) : (null, null);
        if (kullanici is null || girdi is null)
        {
            ozetleyici.Denetle(kirpilmis, ozetleyici.SahteKarma); // süre farkı oluşmasın
            await YazAsync(kullanici?.Id, kullanici?.Eposta ?? normal ?? "", "Geçersiz ya da süresi dolmuş doğrulama kodu girildi", ip, ct);
            return new KodDogrulamaCiktisi(false, Hata: GecersizKod);
        }

        girdi.DenemeSayisi++;
        if (kirpilmis.Length != 6 || !kirpilmis.All(char.IsAsciiDigit) || !ozetleyici.Denetle(kirpilmis, girdi.KodKarmasi))
        {
            var bitti = girdi.DenemeSayisi >= EnFazlaDeneme;
            if (bitti)
                girdi.KullanimZamani = simdi;
            await db.SaveChangesAsync(ct);
            await YazAsync(kullanici.Id, kullanici.Eposta, bitti
                ? $"Hatalı doğrulama kodu ({girdi.DenemeSayisi}/{EnFazlaDeneme}) - kod geçersiz kılındı"
                : $"Hatalı doğrulama kodu ({girdi.DenemeSayisi}/{EnFazlaDeneme})", ip, ct);
            return new KodDogrulamaCiktisi(false, Hata: bitti
                ? "Deneme hakkınız doldu. Yeni kod isteyin."
                : $"Kod hatalı. Kalan deneme: {EnFazlaDeneme - girdi.DenemeSayisi}.");
        }

        var belirtec = Base64Url(RandomNumberGenerator.GetBytes(32));
        girdi.DogrulamaZamani = simdi;
        girdi.BelirtecKarmasi = Sha256(belirtec);
        await db.SaveChangesAsync(ct);
        await YazAsync(kullanici.Id, kullanici.Eposta, "Doğrulama kodu doğrulandı", ip, ct);
        return new KodDogrulamaCiktisi(true, belirtec, IlkGiris: girdi.Amac == DogrulamaAmaci.IlkGiris);
    }

    public async Task<SifreBelirlemeCiktisi> SifreBelirleAsync(string adres, string belirtec, string yeniSifre, string onaylamaSifresi, CancellationToken ct)
    {
        if (yeniSifre != onaylamaSifresi)
            return new SifreBelirlemeCiktisi(SifreBelirlemeDurumu.Uyumsuzluk, "Şifreler eşleşmiyor.");
        if (!SifrePolitikasi.GecerliMi(yeniSifre, out var politikaHatasi))
            return new SifreBelirlemeCiktisi(SifreBelirlemeDurumu.PolitikaIhlali, politikaHatasi);

        const string gecersiz = "Doğrulamanın süresi doldu ya da bağlantı geçersiz. Yeni kod isteyin.";
        var ip = guncelKullanici.IpAdresi;
        var simdi = DateTime.UtcNow;
        if (!AdresGecerliMi(adres, out var normal) || string.IsNullOrEmpty(belirtec))
            return new SifreBelirlemeCiktisi(SifreBelirlemeDurumu.GecersizBelirtec, gecersiz);

        var kullanici = await db.Kullanicilar.FirstOrDefaultAsync(u => u.Eposta == normal && u.AktifMi, ct);
        var girdi = kullanici is null ? null : await db.DogrulamaKodlari
            .Where(c => c.KullaniciId == kullanici.Id && c.KullanimZamani == null && c.DogrulamaZamani != null
                        && c.DogrulamaZamani > simdi - BelirtecOmru)
            .OrderByDescending(c => c.OlusturmaZamani)
            .FirstOrDefaultAsync(ct);
        if (kullanici is null || girdi?.BelirtecKarmasi is null
            || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(girdi.BelirtecKarmasi), Encoding.ASCII.GetBytes(Sha256(belirtec))))
        {
            await YazAsync(kullanici?.Id, kullanici?.Eposta ?? normal, "Geçersiz şifre belirleme denemesi", ip, ct);
            return new SifreBelirlemeCiktisi(SifreBelirlemeDurumu.GecersizBelirtec, gecersiz);
        }

        girdi.KullanimZamani = simdi;
        kullanici.SifreKarmasi = ozetleyici.Karma(yeniSifre);
        kullanici.GuvenlikDamgasi = Guid.NewGuid().ToString("N"); // açık oturumlar kapanır
        kullanici.SifreDegistirmesiGerekir = false;
        kullanici.BasarisizGirisSayisi = 0;
        kullanici.KilitliKadar = null;
        await db.SaveChangesAsync(ct);
        await YazAsync(kullanici.Id, kullanici.Eposta, girdi.Amac == DogrulamaAmaci.IlkGiris
            ? "İlk giriş: şifre e-posta koduyla belirlendi"
            : "Şifre e-posta koduyla sıfırlandı", ip, ct);
        return new SifreBelirlemeCiktisi(SifreBelirlemeDurumu.Basari);
    }

    /// <summary>Adres biçimi ve izinli alan adı (ör. yalnız @selcuk.edu.tr).</summary>
    public bool AdresGecerliMi(string? adres, out string normal)
    {
        normal = (adres ?? "").Trim().ToLowerInvariant();
        if (normal.Length is 0 or > 254 || !MailAddress.TryCreate(normal, out var m) || m.Address != normal)
            return false;
        return secenekler.IzinliAlanlar.Length == 0
               || secenekler.IzinliAlanlar.Any(a => m.Host == a.Trim().TrimStart('@').ToLowerInvariant());
    }

    public string AlanMesaji() => secenekler.IzinliAlanlar.Length == 0
        ? "Geçerli bir e-posta adresi yazın."
        : $"Yalnız kurum e-posta adresiyle ({string.Join(", ", secenekler.IzinliAlanlar.Select(a => "@" + a.Trim().TrimStart('@')))}) kod istenebilir.";

    public static (string Konu, string Govde) Ileti(string ad, string kod, DogrulamaAmaci amac)
    {
        var islem = amac == DogrulamaAmaci.IlkGiris ? "ilk girişiniz ve şifrenizi belirlemeniz" : "şifrenizi sıfırlamanız";
        var konu = amac == DogrulamaAmaci.IlkGiris
            ? $"Sınav Değerlendirme Sistemi ilk giriş kodunuz: {kod}"
            : $"Sınav Değerlendirme Sistemi şifre sıfırlama kodunuz: {kod}";
        var govde =
            $"Sayın {ad},\n\n" +
            $"Sınav Değerlendirme Sistemi'ne {islem} için doğrulama kodunuz:\n\n" +
            $"    {kod}\n\n" +
            $"Kod {KodOmru.TotalMinutes:0} dakika geçerlidir ve yalnız bir kez kullanılabilir. Kodu kimseyle paylaşmayın; " +
            "sistem görevlileri kodunuzu hiçbir zaman sormaz.\n\n" +
            "Bu isteği siz yapmadıysanız bu iletiyi dikkate almayın; hesabınızda bir değişiklik olmaz.\n\n" +
            "Sınav Değerlendirme Sistemi\n(Bu ileti otomatik gönderilmiştir, yanıtlamayın.)\n";
        return (konu, govde);
    }

    private async Task<(Kullanici?, DogrulamaKodu?)> AktifKodAsync(string normal, DateTime simdi, CancellationToken ct)
    {
        var kullanici = await db.Kullanicilar.FirstOrDefaultAsync(u => u.Eposta == normal && u.AktifMi, ct);
        if (kullanici is null)
            return (null, null);
        var girdi = await db.DogrulamaKodlari
            .Where(c => c.KullaniciId == kullanici.Id && c.KullanimZamani == null && c.DogrulamaZamani == null && c.BitisZamani > simdi)
            .OrderByDescending(c => c.OlusturmaZamani)
            .FirstOrDefaultAsync(ct);
        return (kullanici, girdi);
    }

    private Task YazAsync(Guid? kullaniciId, string eposta, string ozet, string? ip, CancellationToken ct) =>
        denetim.YazAsync(new DenetimGirdisi(kullaniciId, eposta, DenetimIslemleri.Guncelleme, VarlikTuru, kullaniciId, ozet, ip), ct);

    private static string Sha256(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    private static string Base64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
