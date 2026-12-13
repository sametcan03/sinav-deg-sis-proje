namespace Sds.Web.Security;

/// <summary>
/// Kaba yetki politikaları (yönerge §2). İnce kapsam (hangi fakülte, hangi bölüm, hangi ders) servis katmanında
/// kontrol edilir; politika yalnızca rolü süzer.
/// </summary>
public static class Politikalar
{
    /// <summary>Giriş yapmış herkes (şifre değiştirme zorunluluğu olsa bile).</summary>
    public const string KimligiDogrulanmis = "Authenticated";

    /// <summary>Dekanlık Yönetimi: dönem, bölüm, bölüm başkanı, optik şablon, kayıtlar, sınav kilidi.</summary>
    public const string Dekan = "Dekan";

    /// <summary>Bölüm Başkanlığı: ders tanımlama ve öğretim elemanı atama.</summary>
    public const string BolumBaskani = "BolumBaskani";

    /// <summary>Hesap ve şifre işleri: Dekanlık Yönetimi ya da Bölüm Başkanlığı.</summary>
    public const string HesapYoneticisi = "AccountManager";
}
