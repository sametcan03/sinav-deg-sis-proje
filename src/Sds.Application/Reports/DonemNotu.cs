using Sds.Application.Grading;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <summary>Bir öğrencinin dönem notu: hangi sınavın final yerine sayıldığı, ağırlıklı puan, harf ve açıklama.</summary>
public record DonemNotSonucu(string? Kullanilan, decimal? Final, decimal Agirlikli, string Harf, string? Not);

public static class DonemNotu
{
    /// <summary>Vize + final planı (eski çağrı biçimi).</summary>
    public static DonemNotSonucu Hesapla(decimal? vize, decimal? final, decimal? butunleme, decimal vizeAgirligi, NotlandirmaPolitikasi politika) =>
        Hesapla(DegerlendirmePlani.Eski((int)vizeAgirligi),
            new Dictionary<SinavTuru, decimal?> { [SinavTuru.Vize] = vize, [SinavTuru.Final] = final, [SinavTuru.Butunleme] = butunleme },
            politika);

    /// <summary>
    /// Değerlendirme planına göre dönem notu. Puanlar 100 üzerindendir; null = girmedi (0 sayılır).
    /// Bütünlemeye girdiyse final yerine bütünleme sayılır. Planda final varsa: final/bütünlemeye girmeyen ya da
    /// bu sınavdan en düşük puanın altında kalan öğrenci en düşük harfi alır. Finalsiz planda (ör. proje ağırlıklı)
    /// harf yalnızca ağırlıklı nota göredir.
    /// </summary>
    public static DonemNotSonucu Hesapla(IReadOnlyList<DegerlendirmeBileseni> plan, IReadOnlyDictionary<SinavTuru, decimal?> puanlar,
        NotlandirmaPolitikasi politika)
    {
        decimal? Puan(SinavTuru t) => puanlar.TryGetValue(t, out var s) ? s : null;
        var final = Puan(SinavTuru.Final);
        var butunleme = Puan(SinavTuru.Butunleme);
        var (kullanilan, sayilan) = butunleme is not null ? ("Butunleme", butunleme) : final is not null ? ("Final", final) : ((string?)null, (decimal?)null);

        var toplam = plan.Sum(c => (c.Tur == SinavTuru.Final ? sayilan ?? 0 : Puan(c.Tur) ?? 0) * c.Agirlik);
        var agirlikli = decimal.Round(toplam / 100, 2);

        if (plan.All(c => c.Tur != SinavTuru.Final))
            return new DonemNotSonucu(null, null, agirlikli, politika.Harf(agirlikli), null);
        if (sayilan is null)
            return new DonemNotSonucu(kullanilan, sayilan, agirlikli, politika.Araliklar[^1].Harf, "Final ya da bütünleme sınavına girmedi.");
        if (sayilan < politika.EnAzFinalPuani)
            return new DonemNotSonucu(kullanilan, sayilan, agirlikli, politika.Araliklar[^1].Harf,
                $"Final/bütünleme puanı {politika.EnAzFinalPuani:0.##} altında.");
        return new DonemNotSonucu(kullanilan, sayilan, agirlikli, politika.Harf(agirlikli), null);
    }
}
