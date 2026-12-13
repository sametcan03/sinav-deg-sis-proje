using Microsoft.Extensions.Configuration;
using System.Text.Json;
using Sds.Core.Entities;

namespace Sds.Application.Grading;

/// <summary>
/// Harf notu ve başarı kuralları. Varsayılanlar Selçuk Üniversitesi önlisans/lisans yönetmeliğine göredir.
/// Fakültenin geçerli kuralları sürümlü olarak <see cref="GradingRuleSet"/>'te tutulur (bkz. <see cref="FromRuleSet"/>);
/// "Grading" ayar bölümü yalnızca ilk sürümün varsayılanlarını verir.
/// </summary>
public class NotlandirmaPolitikasi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static readonly IReadOnlyList<HarfNotAraligi> VarsayilanHarfNotlari =
    [
        new("AA", 90, 4.0m), new("BA", 85, 3.5m), new("BB", 80, 3.0m), new("CB", 75, 2.5m), new("CC", 70, 2.0m),
        new("DC", 60, 1.5m), new("DD", 50, 1.0m), new("FD", 40, 0.5m), new("FF", 0, 0m)
    ];

    /// <summary>Sınav bazında başarılı sayılmak için gereken en düşük puan (100 üzerinden).</summary>
    [ConfigurationKeyName("PassingScore")]
    public decimal GecenPuan { get; set; } = 50;

    /// <summary>Dönem notunda final ya da bütünleme sınavından alınması gereken en düşük puan; altı FF.</summary>
    [ConfigurationKeyName("MinFinalScore")]
    public decimal EnAzFinalPuani { get; set; } = 50;

    /// <summary>Dönem sonunda başarılı sayılan en düşük harf notu.</summary>
    [ConfigurationKeyName("PassingLetter")]
    public string GecenHarf { get; set; } = "DD";

    /// <summary>Yüksekten düşüğe harf notu aralıkları; boşsa <see cref="DefaultLetterGrades"/>.</summary>
    [ConfigurationKeyName("LetterGrades")]
    public List<HarfNotAraligi>? HarfNotlari { get; set; }

    /// <summary>Yeni derslerde varsayılan vize ağırlığı (yüzde).</summary>
    [ConfigurationKeyName("DefaultMidtermWeight")]
    public int VarsayilanVizeAgirligi { get; set; } = 40;

    /// <summary>Yeni derslerin varsayılan değerlendirme planı; boşsa vize <see cref="DefaultMidtermWeight"/> + final.</summary>
    [ConfigurationKeyName("DefaultPlan")]
    public IReadOnlyList<DegerlendirmeBileseni>? VarsayilanPlan { get; set; }

    public IReadOnlyList<DegerlendirmeBileseni> GecerliVarsayilanPlan =>
        VarsayilanPlan is { Count: > 0 } p ? p : DegerlendirmePlani.Eski(VarsayilanVizeAgirligi);

    /// <summary>Öğrenme çıktısı başarısı bunun altındaysa "Yetersiz".</summary>
    [ConfigurationKeyName("OutcomeWeakThreshold")]
    public decimal CiktiZayifEsik { get; set; } = 50;

    /// <summary>Öğrenme çıktısı başarısı bu ve üstündeyse "Yeterli"; arası "Gelişmeli".</summary>
    [ConfigurationKeyName("OutcomeGoodThreshold")]
    public decimal CiktiIyiEsik { get; set; } = 70;

    /// <summary>Hangi kural sürümünden geldiği (0: ayar dosyası varsayılanı).</summary>
    [ConfigurationKeyName("Version")]
    public int Surum { get; set; }

    /// <summary>Öğrenme çıktısı başarı düzeyi.</summary>
    public string CiktiDuzeyi(decimal basari) =>
        basari < CiktiZayifEsik ? "Yetersiz" : basari < CiktiIyiEsik ? "Gelişmeli" : "Yeterli";

    public static NotlandirmaPolitikasi KuralSetindenOlustur(NotlandirmaKuralSeti r) => new()
    {
        Surum = r.Surum,
        HarfNotlari = JsonSerializer.Deserialize<List<HarfNotAraligi>>(r.HarfNotlari, Json),
        GecenHarf = r.GecenHarf,
        GecenPuan = r.GecenPuan,
        EnAzFinalPuani = r.EnAzFinalPuani,
        VarsayilanVizeAgirligi = r.VarsayilanVizeAgirligi,
        VarsayilanPlan = DegerlendirmePlani.Oku(r.VarsayilanDegerlendirmePlani, r.VarsayilanVizeAgirligi),
        CiktiZayifEsik = r.CiktiZayifEsik,
        CiktiIyiEsik = r.CiktiIyiEsik
    };

    /// <summary>Kuralları bir sürüm kaydına yazar (sürüm numarası, fakülte ve gerekçe çağıran tarafından verilir).</summary>
    public void Yaz(NotlandirmaKuralSeti r)
    {
        r.HarfNotlari = AraliklarSerilestir(Araliklar);
        r.GecenHarf = GecenHarf;
        r.GecenPuan = GecenPuan;
        r.EnAzFinalPuani = EnAzFinalPuani;
        var plan = GecerliVarsayilanPlan;
        r.VarsayilanDegerlendirmePlani = DegerlendirmePlani.Serilestir(plan);
        r.VarsayilanVizeAgirligi = DegerlendirmePlani.VizeAgirligi(plan);
        r.CiktiZayifEsik = CiktiZayifEsik;
        r.CiktiIyiEsik = CiktiIyiEsik;
    }

    public static string AraliklarSerilestir(IEnumerable<HarfNotAraligi> araliklar) => JsonSerializer.Serialize(araliklar, Json);

    public IReadOnlyList<HarfNotAraligi> Araliklar =>
        HarfNotlari is { Count: > 0 } ozel ? ozel.OrderByDescending(b => b.EnAz).ToList() : VarsayilanHarfNotlari;

    /// <summary>100 üzerinden puanın harf karşılığı (puan tam sayıya yuvarlanır).</summary>
    public string Harf(decimal puan)
    {
        var yuvarlanmis = decimal.Round(puan, 0, MidpointRounding.AwayFromZero);
        return Araliklar.FirstOrDefault(b => yuvarlanmis >= b.EnAz)?.Harf ?? Araliklar[^1].Harf;
    }

    /// <summary>Sınav puanının harf karşılığı; puan sınavın toplam puanına göre 100'e ölçeklenir.</summary>
    public string Harf(decimal puan, decimal enFazlaPuan) => Harf(enFazlaPuan == 100 || enFazlaPuan <= 0 ? puan : puan * 100 / enFazlaPuan);

    public bool GecenHarfMi(string harf)
    {
        var araliklar = Araliklar;
        var dizin = araliklar.ToList().FindIndex(b => b.Harf == harf);
        var gecen = araliklar.ToList().FindIndex(b => b.Harf == GecenHarf);
        return dizin >= 0 && (gecen < 0 || dizin <= gecen);
    }
}

public record HarfNotAraligi(string Harf, decimal EnAz, decimal Katsayi)
{
    public HarfNotAraligi() : this("", 0, 0) { }
}
