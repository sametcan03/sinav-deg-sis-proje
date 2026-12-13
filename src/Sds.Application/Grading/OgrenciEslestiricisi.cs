namespace Sds.Application.Grading;

/// <summary>
/// Optik okuyucunun yanlış okuduğu kayıtlar için sınıf listesinden öneri bulur: öğrenci numarası birkaç
/// hane farklı (ör. 003311079 / 203311079) ya da ad soyad benzer olan öğrenci.
/// </summary>
public static class OgrenciEslestiricisi
{
    /// <summary>Bu skorun altındaki benzerlikler önerilmez (0..1).</summary>
    public const double EnAzPuan = 0.6;

    public record Aday(Guid OgrenciId, string OgrenciNo, string TamAd);

    public static (Aday Ogrenci, double Puan)? Oner(string ogrenciNo, string tamAd, IEnumerable<Aday> adaylar)
    {
        var ad = SayfaTablosu.Normallestir(tamAd);
        (Aday, double)? enIyi = null;
        foreach (var c in adaylar)
        {
            var yokPuan = ogrenciNo.Length > 0 && c.OgrenciNo.Length == ogrenciNo.Length
                ? 1 - (double)Uzaklik(ogrenciNo, c.OgrenciNo) / ogrenciNo.Length
                : 0;
            var adPuani = ad.Length > 0 ? Benzerlik(ad, SayfaTablosu.Normallestir(c.TamAd)) : 0;
            // Ad tutuyorsa numaradaki 1-2 hane farkı okuma hatasıdır; ad okunamadıysa numara benzerliği yeterli olmalı.
            var puan = ad.Length > 0 ? 0.6 * adPuani + 0.4 * yokPuan : yokPuan * 0.9;
            if (puan >= EnAzPuan && (enIyi is null || puan > enIyi.Value.Item2))
                enIyi = (c, puan);
        }
        return enIyi;
    }

    private static double Benzerlik(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0)
            return 0;
        return 1 - (double)Uzaklik(a, b) / Math.Max(a.Length, b.Length);
    }

    private static int Uzaklik(string a, string b)
    {
        var onceki = new int[b.Length + 1];
        var guncel = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) onceki[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            guncel[0] = i;
            for (var j = 1; j <= b.Length; j++)
                guncel[j] = Math.Min(Math.Min(guncel[j - 1] + 1, onceki[j] + 1), onceki[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (onceki, guncel) = (guncel, onceki);
        }
        return onceki[b.Length];
    }
}
