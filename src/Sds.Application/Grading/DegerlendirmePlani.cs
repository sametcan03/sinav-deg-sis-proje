using System.Text.Json;
using System.Text.Json.Serialization;
using Sds.Application.Common;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>
/// Değerlendirme planında bir bileşen: sınav türü, dönem notundaki yüzde ağırlığı ve kaç sınav yapılacağı (adet).
/// Aynı türdeki sınavlar kendi içinde eşit ağırlıkla ortalanır.
/// §7 Gruplu planda <paramref name="GrupIciAgirlik"/> bileşenin "yarıyıl içi" grubundaki payıdır (grup içi toplam 100);
/// <paramref name="Agirlik"/> ise dönem notuna etkin ağırlıktır (grup ağırlığı × grup içi pay / 100).
/// </summary>
public record DegerlendirmeBileseni(SinavTuru Tur, decimal Agirlik, int Sayi = 1, int? GrupIciAgirlik = null);

/// <summary>
/// 3.1–3.2 Dersin değerlendirme planı. Ağırlıklar toplamı 100'dür. Bütünleme plana girmez; öğrenci bütünlemeye
/// girdiyse yalnızca finalin yerine sayılır. Tek finalli ders: [Final 100]. Proje ağırlıklı ders: ör. [Proje 60, Final 40].
/// Varsayılan plan fakültenin not kuralları sürümünden gelir (<see cref="Core.Entities.GradingRuleSet.DefaultAssessmentPlan"/>).
/// </summary>
public static class DegerlendirmePlani
{
    public const int EnFazlaSayi = 10;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Plana girebilen bileşenler, gösterim sırasıyla.</summary>
    public static readonly IReadOnlyList<SinavTuru> Bilesenler =
        [SinavTuru.Vize, SinavTuru.KisaSinav, SinavTuru.Odev, SinavTuru.Uygulama, SinavTuru.Proje, SinavTuru.Final];

    /// <summary>
    /// Eski "vize %X, final %(100−X)" kuralının plan karşılığı (geçiş migration'ı ile aynı; bkz. DegerlendirmePlaniGecisi).
    /// Ağırlığı 0 olan bileşen plana girmez.
    /// </summary>
    public static IReadOnlyList<DegerlendirmeBileseni> Eski(int vizeAgirligi) =>
        Sirali(new[] { new DegerlendirmeBileseni(SinavTuru.Vize, vizeAgirligi), new DegerlendirmeBileseni(SinavTuru.Final, 100 - vizeAgirligi) }
            .Where(c => c.Agirlik > 0));

    /// <summary>Kayıtlı plan; yoksa eski kural (<see cref="Legacy"/>).</summary>
    public static IReadOnlyList<DegerlendirmeBileseni> Oku(string? json, int vizeAgirligi)
    {
        if (!string.IsNullOrWhiteSpace(json))
        {
            var plan = JsonSerializer.Deserialize<List<DegerlendirmeBileseni>>(json, Json);
            if (plan is { Count: > 0 })
                return Sirali(plan.Select(c => c with { Sayi = Math.Max(1, c.Sayi) }));
        }
        return Eski(vizeAgirligi);
    }

    public static string Serilestir(IEnumerable<DegerlendirmeBileseni> plan) => JsonSerializer.Serialize(Sirali(plan), Json);

    /// <summary>Ağırlığı 0 olanları atar; kuralları denetler. Hatalıysa <see cref="BadRequestException"/>.</summary>
    public static IReadOnlyList<DegerlendirmeBileseni> Dogrula(IEnumerable<DegerlendirmeBileseni> bilesenler)
    {
        var plan = bilesenler.Where(c => c.Agirlik != 0).ToList();
        if (plan.Count == 0)
            throw new HataliIstekHatasi("Değerlendirme planında en az bir bileşen olmalı.", "plan");
        if (plan.Any(c => c.Tur == SinavTuru.Butunleme))
            throw new HataliIstekHatasi("Bütünleme plana girmez; yalnızca finalin yerine sayılır.", "plan");
        if (plan.Any(c => !Bilesenler.Contains(c.Tur)))
            throw new HataliIstekHatasi("Plandaki bileşen türü geçersiz.", "plan");
        if (plan.GroupBy(c => c.Tur).Any(g => g.Count() > 1))
            throw new HataliIstekHatasi("Bir bileşen planda bir kez yer alabilir; birden fazla sınav için adet girin.", "plan");
        if (plan.Any(c => c.Agirlik is < 0 or > 100 || decimal.Round(c.Agirlik, 2) != c.Agirlik))
            throw new HataliIstekHatasi("Ağırlıklar 0 ile 100 arasında olmalı (en çok iki ondalık).", "plan");
        if (plan.Any(c => c.Sayi is < 1 or > EnFazlaSayi))
            throw new HataliIstekHatasi($"Sınav adedi 1 ile {EnFazlaSayi} arasında olmalı.", "plan");
        if (plan.Any(c => c.Tur == SinavTuru.Final && c.Sayi != 1))
            throw new HataliIstekHatasi("Final bir kez yapılır (adet 1); bütünleme finalin yerine geçer.", "plan");
        var toplam = plan.Sum(c => c.Agirlik);
        if (toplam != 100)
            throw new HataliIstekHatasi($"Ağırlıkların toplamı 100 olmalı (şu an {toplam:0.##}).", "plan");
        return Sirali(plan.Select(c => c with { Agirlik = Sade(c.Agirlik) }));
    }

    /// <summary>Sondaki sıfırları atar (28.00 → 28) ki JSON ve gösterim sade kalsın.</summary>
    private static decimal Sade(decimal d) => d / 1.0000000000000000000000000000m;

    /// <summary>Vize ağırlığı: plandaki vize payı (eski alanla uyum için).</summary>
    public static int VizeAgirligi(IEnumerable<DegerlendirmeBileseni> plan) =>
        (int)Math.Round(plan.FirstOrDefault(c => c.Tur == SinavTuru.Vize)?.Agirlik ?? 0, MidpointRounding.AwayFromZero);

    /// <summary>§7 Gruplu plan mı (yarıyıl içi bileşenler grup içi paylarla girilmiş).</summary>
    public static bool GrupluMu(IEnumerable<DegerlendirmeBileseni> plan) => plan.Any(c => c.GrupIciAgirlik is not null);

    /// <summary>§7 Yarıyıl içi grubunun dönem notundaki ağırlığı (finalden başka bileşenlerin toplamı).</summary>
    public static decimal YariyilIciAgirligi(IEnumerable<DegerlendirmeBileseni> plan) =>
        plan.Where(c => c.Tur != SinavTuru.Final).Sum(c => c.Agirlik);

    /// <summary>
    /// §7 Gruplu plan kurar: yarıyıl içi bileşenler grup içi paylarla (toplam 100), grup dönem notuna
    /// <paramref name="grupAgirligi"/> ile; final kalan payı alır. Etkin ağırlık = grup × pay / 100.
    /// </summary>
    public static IReadOnlyList<DegerlendirmeBileseni> Gruplu(int grupAgirligi, IEnumerable<DegerlendirmeBileseni> grupIci)
    {
        if (grupAgirligi is < 1 or > 100)
            throw new HataliIstekHatasi("Yarıyıl içi grubunun ağırlığı 1 ile 100 arasında olmalı.", "plan");
        var ic = grupIci.Where(c => c.Agirlik != 0 && c.Tur != SinavTuru.Final).ToList();
        if (ic.Count == 0)
            throw new HataliIstekHatasi("Yarıyıl içi grubunda en az bir bileşen olmalı.", "plan");
        if (ic.Any(c => c.Agirlik is < 0 or > 100 || c.Agirlik != decimal.Truncate(c.Agirlik)))
            throw new HataliIstekHatasi("Grup içi paylar 0 ile 100 arasında tam sayı olmalı.", "plan");
        var icToplam = ic.Sum(c => c.Agirlik);
        if (icToplam != 100)
            throw new HataliIstekHatasi($"Yarıyıl içi grubundaki payların toplamı 100 olmalı (şu an {icToplam:0.##}).", "plan");
        var plan = ic.Select(c => c with { GrupIciAgirlik = (int)c.Agirlik, Agirlik = grupAgirligi * c.Agirlik / 100 }).ToList();
        if (grupAgirligi < 100)
            plan.Add(new DegerlendirmeBileseni(SinavTuru.Final, 100 - grupAgirligi));
        return Dogrula(plan);
    }

    /// <summary>Bileşenin Türkçe adı (raporlarda).</summary>
    public static string Ad(SinavTuru tur) => tur switch
    {
        SinavTuru.Vize => "Vize", SinavTuru.Final => "Final", SinavTuru.Butunleme => "Bütünleme", SinavTuru.Proje => "Proje",
        SinavTuru.Odev => "Ödev", SinavTuru.Uygulama => "Uygulama", SinavTuru.KisaSinav => "Kısa sınav", _ => tur.ToString()
    };

    /// <summary>"Vize %40 · Ödev (2) %20 · Final %40" biçiminde kısa metin (Türkçe adlar çağırandan).</summary>
    public static string Acikla(IEnumerable<DegerlendirmeBileseni> plan, Func<SinavTuru, string> ad)
    {
        var liste = plan.ToList();
        string Bilesen(DegerlendirmeBileseni c, bool grupIci) =>
            $"{ad(c.Tur)}{(c.Sayi > 1 ? $" ({c.Sayi})" : "")} %{Yuzde(grupIci ? c.GrupIciAgirlik!.Value : c.Agirlik)}";
        if (!GrupluMu(liste))
            return string.Join(" · ", liste.Select(c => Bilesen(c, false)));
        // §7 "Yarıyıl içi %40 (Vize %70 · Proje %20 · Kısa sınav %10) · Final %60"
        var ic = liste.Where(c => c.Tur != SinavTuru.Final).ToList();
        var metin = $"Yarıyıl içi %{Yuzde(YariyilIciAgirligi(liste))} ({string.Join(" · ", ic.Select(c => Bilesen(c, true)))})";
        return liste.FirstOrDefault(c => c.Tur == SinavTuru.Final) is { } f ? $"{metin} · {Bilesen(f, false)}" : metin;
    }

    /// <summary>Yüzde gösterimi: tam sayıysa ondalıksız, değilse Türkçe virgüllü (24,5).</summary>
    public static string Yuzde(decimal deger) =>
        deger.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));

    private static List<DegerlendirmeBileseni> Sirali(IEnumerable<DegerlendirmeBileseni> plan) =>
        plan.OrderBy(c => Bilesenler.ToList().IndexOf(c.Tur)).ToList();
}
