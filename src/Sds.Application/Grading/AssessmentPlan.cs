using System.Text.Json;
using System.Text.Json.Serialization;
using Sds.Application.Common;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>Değerlendirme planında bir bileşen: sınav türü ve dönem notundaki yüzde ağırlığı.</summary>
public record AssessmentComponent(ExamType Type, int Weight);

/// <summary>
/// Dersin değerlendirme planı. Ağırlıklar toplamı 100'dür. Bütünleme plana girmez; öğrenci bütünlemeye girdiyse
/// finalin yerine sayılır. Tek finalli ders: [Final 100]. Proje ağırlıklı ders: ör. [Proje 60, Final 40].
/// </summary>
public static class AssessmentPlan
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Plana girebilen bileşenler, gösterim sırasıyla.</summary>
    public static readonly IReadOnlyList<ExamType> Components =
        [ExamType.Midterm, ExamType.Quiz, ExamType.Homework, ExamType.Practice, ExamType.Project, ExamType.Final];

    /// <summary>Kayıtlı plan; yoksa vize + final (dersin vize ağırlığı).</summary>
    public static IReadOnlyList<AssessmentComponent> Read(string? json, int midtermWeight)
    {
        if (!string.IsNullOrWhiteSpace(json))
        {
            var plan = JsonSerializer.Deserialize<List<AssessmentComponent>>(json, Json);
            if (plan is { Count: > 0 })
                return Ordered(plan);
        }
        return Ordered(new[] { new AssessmentComponent(ExamType.Midterm, midtermWeight), new AssessmentComponent(ExamType.Final, 100 - midtermWeight) }
            .Where(c => c.Weight > 0));
    }

    public static string Serialize(IEnumerable<AssessmentComponent> plan) => JsonSerializer.Serialize(Ordered(plan), Json);

    /// <summary>Ağırlığı 0 olanları atar; kuralları denetler. Hatalıysa <see cref="BadRequestException"/>.</summary>
    public static IReadOnlyList<AssessmentComponent> Validate(IEnumerable<AssessmentComponent> components)
    {
        var plan = components.Where(c => c.Weight != 0).ToList();
        if (plan.Count == 0)
            throw new BadRequestException("Değerlendirme planında en az bir bileşen olmalı.", "plan");
        if (plan.Any(c => c.Type == ExamType.Makeup))
            throw new BadRequestException("Bütünleme plana girmez; finalin yerine sayılır.", "plan");
        if (plan.Any(c => !Components.Contains(c.Type)))
            throw new BadRequestException("Plandaki bileşen türü geçersiz.", "plan");
        if (plan.GroupBy(c => c.Type).Any(g => g.Count() > 1))
            throw new BadRequestException("Bir bileşen planda bir kez yer alabilir.", "plan");
        if (plan.Any(c => c.Weight is < 0 or > 100))
            throw new BadRequestException("Ağırlıklar 0 ile 100 arasında olmalı.", "plan");
        var total = plan.Sum(c => c.Weight);
        if (total != 100)
            throw new BadRequestException($"Ağırlıkların toplamı 100 olmalı (şu an {total}).", "plan");
        return Ordered(plan);
    }

    /// <summary>Vize ağırlığı: plandaki vize payı (eski alanla uyum için).</summary>
    public static int MidtermWeightOf(IEnumerable<AssessmentComponent> plan) =>
        plan.FirstOrDefault(c => c.Type == ExamType.Midterm)?.Weight ?? 0;

    /// <summary>"Vize %40 · Final %60" biçiminde kısa metin (Türkçe adlar çağırandan).</summary>
    public static string Describe(IEnumerable<AssessmentComponent> plan, Func<ExamType, string> name) =>
        string.Join(" · ", plan.Select(c => $"{name(c.Type)} %{c.Weight}"));

    private static List<AssessmentComponent> Ordered(IEnumerable<AssessmentComponent> plan) =>
        plan.OrderBy(c => Components.ToList().IndexOf(c.Type)).ToList();
}
