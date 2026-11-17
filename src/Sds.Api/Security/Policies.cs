namespace Sds.Api.Security;

/// <summary>
/// Kaba yetki politikaları (yönerge §2). İnce kapsam (hangi fakülte, hangi bölüm, hangi ders) servis katmanında
/// kontrol edilir; politika yalnızca rolü süzer.
/// </summary>
public static class Policies
{
    /// <summary>Giriş yapmış herkes (şifre değiştirme zorunluluğu olsa bile).</summary>
    public const string Authenticated = "Authenticated";

    /// <summary>Dekanlık Yönetimi: dönem, bölüm, bölüm başkanı, optik şablon, kayıtlar, sınav kilidi.</summary>
    public const string Dean = "Dean";

    /// <summary>Bölüm Başkanlığı: ders tanımlama ve öğretim elemanı atama.</summary>
    public const string DepartmentHead = "DepartmentHead";

    /// <summary>Hesap ve şifre işleri: Dekanlık Yönetimi ya da Bölüm Başkanlığı.</summary>
    public const string AccountManager = "AccountManager";
}
