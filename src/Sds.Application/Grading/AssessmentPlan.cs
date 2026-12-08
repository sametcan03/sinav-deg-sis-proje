using System.Text.Json;
using System.Text.Json.Serialization;
using Sds.Application.Common;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>
/// Değerlendirme planında bir bileşen: sınav türü, dönem notundaki yüzde ağırlığı ve kaç sınav yapılacağı (adet).
/// Aynı türdeki sınavlar kendi içinde eşit ağırlıkla ortalanır.
/// </summary>
public record AssessmentComponent(ExamType Type, int Weight, int Count = 1);

/// <summary>
/// 3.1–3.2 Dersin değerlendirme planı. Ağırlıklar toplamı 100'dür. Bütünleme plana girmez; öğrenci bütünlemeye
/// girdiyse yalnızca finalin yerine sayılır. Tek finalli ders: [Final 100]. Proje ağırlıklı ders: ör. [Proje 60, Final 40].
/// Varsayılan plan fakültenin not kuralları sürümünden gelir (<see cref="Core.Entities.GradingRuleSet.DefaultAssessmentPlan"/>).
/// </summary>
public static class AssessmentPlan
{
    public const int MaxCount = 10;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Plana girebilen bileşenler, gösterim sırasıyla.</summary>
    public static readonly IReadOnlyList<ExamType> Components =
        [ExamType.Midterm, ExamType.Quiz, ExamType.Homework, ExamType.Practice, ExamType.Project, ExamType.Final];

    /// <summary>
    /// Eski "vize %X, final %(100−X)" kuralının plan karşılığı (geçiş migration'ı ile aynı; bkz. DegerlendirmePlaniGecisi).
    /// Ağırlığı 0 olan bileşen plana girmez.
    /// </summary>
    public static IReadOnlyList<AssessmentComponent> Legacy(int midtermWeight) =>
        Ordered(new[] { new AssessmentComponent(ExamType.Midterm, midtermWeight), new AssessmentComponent(ExamType.Final, 100 - midtermWeight) }
            .Where(c => c.Weight > 0));

    /// <summary>Kayıtlı plan; yoksa eski kural (<see cref="Legacy"/>).</summary>
    public static IReadOnlyList<AssessmentComponent> Read(string? json, int midtermWeight)
    {
        if (!string.IsNullOrWhiteSpace(json))
        {
            var plan = JsonSerializer.Deserialize<List<AssessmentComponent>>(json, Json);
            if (plan is { Count: > 0 })
                return Ordered(plan.Select(c => c with { Count = Math.Max(1, c.Count) }));
        }
        return Legacy(midtermWeight);
    }

    public static string Serialize(IEnumerable<AssessmentComponent> plan) => JsonSerializer.Serialize(Ordered(plan), Json);

    /// <summary>Ağırlığı 0 olanları atar; kuralları denetler. Hatalıysa <see cref="BadRequestException"/>.</summary>
    public static IReadOnlyList<AssessmentComponent> Validate(IEnumerable<AssessmentComponent> components)
    {
        var plan = components.Where(c => c.Weight != 0).ToList();
        if (plan.Count == 0)
            throw new BadRequestException("Değerlendirme planında en az bir bileşen olmalı.", "plan");
        if (plan.Any(c => c.Type == ExamType.Makeup))
            throw new BadRequestException("Bütünleme plana girmez; yalnızca finalin yerine sayılır.", "plan");
        if (plan.Any(c => !Components.Contains(c.Type)))
            throw new BadRequestException("Plandaki bileşen türü geçersiz.", "plan");
        if (plan.GroupBy(c => c.Type).Any(g => g.Count() > 1))
            throw new BadRequestException("Bir bileşen planda bir kez yer alabilir; birden fazla sınav için adet girin.", "plan");
        if (plan.Any(c => c.Weight is < 0 or > 100))
            throw new BadRequestException("Ağırlıklar 0 ile 100 arasında olmalı.", "plan");
        if (plan.Any(c => c.Count is < 1 or > MaxCount))
            throw new BadRequestException($"Sınav adedi 1 ile {MaxCount} arasında olmalı.", "plan");
        if (plan.Any(c => c.Type == ExamType.Final && c.Count != 1))
            throw new BadRequestException("Final bir kez yapılır (adet 1); bütünleme finalin yerine geçer.", "plan");
        var total = plan.Sum(c => c.Weight);
        if (total != 100)
            throw new BadRequestException($"Ağırlıkların toplamı 100 olmalı (şu an {total}).", "plan");
        return Ordered(plan);
    }

    /// <summary>Vize ağırlığı: plandaki vize payı (eski alanla uyum için).</summary>
    public static int MidtermWeightOf(IEnumerable<AssessmentComponent> plan) =>
        plan.FirstOrDefault(c => c.Type == ExamType.Midterm)?.Weight ?? 0;

    /// <summary>Bileşenin Türkçe adı (raporlarda).</summary>
    public static string Name(ExamType type) => type switch
    {
        ExamType.Midterm => "Vize", ExamType.Final => "Final", ExamType.Makeup => "Bütünleme", ExamType.Project => "Proje",
        ExamType.Homework => "Ödev", ExamType.Practice => "Uygulama", ExamType.Quiz => "Kısa sınav", _ => type.ToString()
    };

    /// <summary>"Vize %40 · Ödev (2) %20 · Final %40" biçiminde kısa metin (Türkçe adlar çağırandan).</summary>
    public static string Describe(IEnumerable<AssessmentComponent> plan, Func<ExamType, string> name) =>
        string.Join(" · ", plan.Select(c => $"{name(c.Type)}{(c.Count > 1 ? $" ({c.Count})" : "")} %{c.Weight}"));

    private static List<AssessmentComponent> Ordered(IEnumerable<AssessmentComponent> plan) =>
        plan.OrderBy(c => Components.ToList().IndexOf(c.Type)).ToList();
}
