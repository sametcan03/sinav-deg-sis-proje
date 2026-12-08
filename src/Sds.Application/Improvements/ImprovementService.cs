using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.Outcomes;
using Sds.Application.Reports;
using Sds.Core.Entities;

namespace Sds.Application.Improvements;

/// <summary>Yapay zekânın yapılandırılmış önerisi: eylem, gerekçe, dayandığı çıktı, sorular ve oran.</summary>
/// <param name="RateKind">Belirtilen oranın türü (<see cref="RateKinds"/>); boşsa çıktı başarısı, çıktı yoksa ilk sorunun doğru oranı.</param>
/// <param name="Option">wrongOption türünde oranı verilen şık.</param>
/// <param name="Topic">topicSuccess türünde başarısı verilen konu.</param>
public record AiSuggestion(string Action, string Rationale, string? OutcomeCode, List<int> QuestionNumbers, decimal? CitedRate,
    string? RateKind = null, string? Option = null, string? Topic = null);

/// <summary>
/// 6.1 Önerinin dayandığı oranın türleri. Yönergedeki örnekler: "aynı yanlış seçeneği işaretleyen öğrenci oranı yüksek soru"
/// (wrongOption), "başarısı düşük konu" (topicSuccess), "başarısı düşük çıktı" (outcomeSuccess).
/// </summary>
public static class RateKinds
{
    public const string OutcomeSuccess = "outcomeSuccess";
    public const string BelowThreshold = "belowThreshold";
    public const string QuestionCorrect = "questionCorrect";
    public const string QuestionWrong = "questionWrong";
    public const string QuestionBlank = "questionBlank";
    public const string WrongOption = "wrongOption";
    public const string TopicSuccess = "topicSuccess";

    public static readonly string[] All = [OutcomeSuccess, BelowThreshold, QuestionCorrect, QuestionWrong, QuestionBlank, WrongOption, TopicSuccess];

    /// <summary>Ekranda gösterilen dayanak: "ÖÇ2 başarısı", "3. soruda B şıkkını seçenler" gibi.</summary>
    public static string? Describe(string? kind, string? detail, string? outcomeCode, IReadOnlyList<int> questions)
    {
        var q = questions.Count > 0 ? $"{questions[0]}. soru" : "soru";
        return kind switch
        {
            OutcomeSuccess => $"{outcomeCode} başarısı",
            BelowThreshold => $"{outcomeCode} eşiğinin altında kalan öğrenci",
            QuestionCorrect => $"{q} doğru oranı",
            QuestionWrong => $"{q} yanlış oranı",
            QuestionBlank => $"{q} boş bırakma oranı",
            WrongOption => $"{q}da {detail} şıkkını seçen öğrenci",
            TopicSuccess => $"{detail} konusu başarısı",
            _ => null
        };
    }
}

public record ImprovementDto(Guid Id, string Source, string Status, string Text, string? OriginalText, string? Rationale,
    string? OutcomeCode, List<int> QuestionNumbers, decimal? CitedRate, decimal? BaselineRate, bool Consistent,
    string? VerificationNote, string? DecisionNote, string? DecidedBy, DateTime? DecidedAt, string? AiModel, DateTime CreatedAt,
    string? RateKind = null, string? RateDetail = null, string? RateBasis = null);

public class ImprovementDecisionRequest
{
    /// <summary>Accept, Edit ya da Reject.</summary>
    [Required]
    public string Decision { get; init; } = "";

    /// <summary>Düzenlemede yeni metin.</summary>
    [StringLength(2000)]
    public string? Text { get; init; }

    [StringLength(2000)]
    public string? Note { get; init; }
}

public class OwnEvaluationRequest
{
    [Required, StringLength(2000, MinimumLength = 5)]
    public string Text { get; init; } = "";

    [StringLength(2000)]
    public string? Rationale { get; init; }

    /// <summary>İlgili çıktı (ÖÇ numarası); isteğe bağlı.</summary>
    public int? OutcomeNumber { get; init; }

    public List<int>? QuestionNumbers { get; init; }
}

/// <summary>
/// 6.1 İyileştirme önerisi akışı (kabul 8). Yapay zekâ önerileri sınav istatistikleriyle doğrulanır (<see cref="Verify"/>):
/// çıktı ve sorular raporda olmalı, belirtilen oran (türüne göre çıktı/konu başarısı, soru doğru/yanlış/boş oranı ya da
/// bir yanlış şıkkı seçenlerin oranı) ölçülen orana ±1 puan yakın olmalı, soru o çıktıya bağlı olmalı; her öneri soru, oran
/// ve çıktıyla gerekçelendirilmeli. Tutarsız ya da gerekçesi eksik öneri işaretlenir ve olduğu gibi kabul edilemez. Öğretim elemanı kabul eder, düzenler, reddeder ya da kendi
/// değerlendirmesini yazar; her karar kişi ve zamanla saklanır.
/// </summary>
public class ImprovementService(IAppDbContext db, ICurrentUser currentUser, ExamAccess access, ReportService reports)
{
    public const decimal Tolerance = 1.0m;

    /// <summary>
    /// Öneriyi rapordaki sayılarla karşılaştırır: (tutarlı mı, ölçülen oran, not). Çıktı ve sorular raporda olmalı, soru o
    /// çıktıya bağlı olmalı, belirtilen oran türüne göre ölçülen orana ±1 puan yakın olmalı. Yapay zekâ önerisinde
    /// (<paramref name="requireJustification"/>) yönergenin istediği gibi soru, oran ve (soru bir çıktıya bağlıysa) çıktı
    /// belirtilmiş olmalı; eksikse öneri "gerekçe eksik" sayılır.
    /// </summary>
    public static (bool Consistent, decimal? Actual, string? Note) Verify(ExamReportDto report, AiSuggestion s, bool requireJustification = true)
    {
        var notes = new List<string>();
        OutcomeStatDto? outcome = null;
        var code = string.IsNullOrWhiteSpace(s.OutcomeCode) ? null : s.OutcomeCode.Trim();
        if (code is not null)
        {
            outcome = report.Outcomes.FirstOrDefault(o => string.Equals(o.Code, code, StringComparison.OrdinalIgnoreCase));
            if (outcome is null)
                notes.Add($"{code} raporda yok.");
        }
        QuestionStatDto? first = null;
        foreach (var n in s.QuestionNumbers)
        {
            var q = report.Questions.FirstOrDefault(x => x.Number == n);
            if (q is null)
                notes.Add($"{n}. soru sınavda yok.");
            else if (q.Canceled)
                notes.Add($"{n}. soru iptal edildi.");
            else if (outcome is not null && !outcome.QuestionNumbers.Contains(n))
                notes.Add($"{n}. soru {outcome.Code} çıktısına bağlı değil.");
            if (n == s.QuestionNumbers[0] && q is { Canceled: false })
                first = q;
        }
        if (code is null && s.QuestionNumbers.Count == 0)
            notes.Add("Öneri hiçbir çıktı ya da soruya dayanmıyor.");

        var kind = string.IsNullOrWhiteSpace(s.RateKind) ? (outcome is not null ? RateKinds.OutcomeSuccess : RateKinds.QuestionCorrect) : s.RateKind.Trim();
        decimal? actual = null;
        switch (kind)
        {
            case RateKinds.OutcomeSuccess:
            case RateKinds.BelowThreshold:
                if (code is null)
                    notes.Add("Çıktı oranı verilmiş ama çıktı belirtilmemiş.");
                else if (outcome is not null)
                    actual = kind == RateKinds.OutcomeSuccess ? outcome.SuccessRate : outcome.StudentsBelowThresholdRate;
                break;
            case RateKinds.QuestionCorrect:
                actual = first?.CorrectRate;
                break;
            case RateKinds.QuestionWrong:
                actual = first?.WrongRate;
                break;
            case RateKinds.QuestionBlank:
                actual = first?.BlankRate;
                break;
            case RateKinds.WrongOption:
                var option = s.Option?.Trim().ToUpperInvariant();
                if (string.IsNullOrEmpty(option))
                    notes.Add("Yanlış şık oranı verilmiş ama şık belirtilmemiş.");
                else if (first is not null)
                {
                    if (first.OptionRates is { } rates && rates.TryGetValue(option, out var rate))
                        actual = rate;
                    else if (string.Equals(first.MostCommonWrongOption, option, StringComparison.OrdinalIgnoreCase))
                        actual = first.MostCommonWrongRate;
                    else
                        notes.Add($"{first.Number}. soruda {option} şıkkı için ölçüm yok.");
                }
                break;
            case RateKinds.TopicSuccess:
                var topic = report.Topics.FirstOrDefault(t => string.Equals(t.Topic, s.Topic?.Trim(), StringComparison.OrdinalIgnoreCase));
                if (topic is null)
                    notes.Add(string.IsNullOrWhiteSpace(s.Topic) ? "Konu oranı verilmiş ama konu belirtilmemiş." : $"{s.Topic} konusu raporda yok.");
                else
                {
                    actual = topic.SuccessRate;
                    foreach (var n in s.QuestionNumbers.Where(n => !topic.QuestionNumbers.Contains(n)))
                        notes.Add($"{n}. soru {topic.Topic} konusunda değil.");
                }
                break;
            default:
                notes.Add($"Oran türü tanınmadı: {kind}.");
                break;
        }

        if (requireJustification)
        {
            var missing = new List<string>();
            if (s.QuestionNumbers.Count == 0)
                missing.Add("ilgili soru");
            if (s.CitedRate is null)
                missing.Add("oran");
            if (code is null && first is { OutcomeCodes.Count: > 0 })
                missing.Add("çıktı (" + string.Join(", ", first.OutcomeCodes) + ")");
            if (missing.Count > 0)
                notes.Add($"Gerekçe eksik: {string.Join(", ", missing)} belirtilmemiş.");
        }
        if (s.CitedRate is { } cited)
        {
            if (actual is null)
                notes.Add($"Belirtilen %{cited:0.#} oranı karşılaştırılacak ölçüm yok.");
            else if (Math.Abs(cited - actual.Value) > Tolerance)
                notes.Add($"Belirtilen oran %{cited:0.#}, ölçülen %{actual:0.#}.");
        }
        return (notes.Count == 0, actual, notes.Count == 0 ? null : string.Join(" ", notes));
    }

    /// <summary>Yeni yapay zekâ önerilerini doğrulayıp kaydeder; karara bağlanmamış eski öneriler kaldırılır.</summary>
    internal static async Task ReplaceAiSuggestionsAsync(IAppDbContext db, Exam exam, ExamReportDto report, List<AiSuggestion> suggestions,
        string model, Guid userId, CancellationToken ct)
    {
        db.ImprovementActions.RemoveRange(await db.ImprovementActions
            .Where(a => a.ExamId == exam.Id && a.Source == "Ai" && a.Status == "Proposed").ToListAsync(ct));
        foreach (var s in suggestions)
        {
            var (ok, actual, note) = Verify(report, s);
            db.ImprovementActions.Add(new ImprovementAction
            {
                ExamId = exam.Id, CourseId = exam.CourseId, Source = "Ai", Status = "Proposed",
                Text = Clip(s.Action, 2000)!, Rationale = Clip(s.Rationale, 2000), OutcomeNumber = ParseCode(s.OutcomeCode),
                QuestionNumbers = string.Join(",", s.QuestionNumbers.Distinct()), CitedRate = s.CitedRate, BaselineRate = actual,
                RateKind = Clip(string.IsNullOrWhiteSpace(s.RateKind) ? null : s.RateKind.Trim(), 30),
                RateDetail = Clip(s.RateKind == RateKinds.WrongOption ? s.Option?.Trim().ToUpperInvariant()
                    : s.RateKind == RateKinds.TopicSuccess ? s.Topic?.Trim() : null, 200),
                Consistent = ok, VerificationNote = Clip(note, 1000), AiModel = model, CreatedByUserId = userId
            });
        }
    }

    public async Task<List<ImprovementDto>> ListAsync(Guid examId, CancellationToken ct)
    {
        await access.GetVisibleAsync(examId, ct);
        return await QueryAsync(db.ImprovementActions.Where(a => a.ExamId == examId), ct);
    }

    public async Task<ImprovementDto> DecideAsync(Guid examId, Guid id, ImprovementDecisionRequest request, CancellationToken ct)
    {
        await EnsureEditableAsync(examId, ct);
        var action = await db.ImprovementActions.FirstOrDefaultAsync(a => a.Id == id && a.ExamId == examId, ct)
            ?? throw new NotFoundException("Öneri bulunamadı.");
        if (action.Source != "Ai")
            throw new BadRequestException("Kendi değerlendirmeniz için karar verilmez.");
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        switch (request.Decision)
        {
            case "Accept":
                if (!action.Consistent)
                    throw new BadRequestException("Sayısal analizle tutarsız öneri olduğu gibi kabul edilemez; düzenleyin ya da reddedin.");
                action.Status = "Accepted";
                break;
            case "Edit":
                if (string.IsNullOrWhiteSpace(request.Text) || request.Text.Trim().Length < 5)
                    throw new BadRequestException("Düzenlenen öneri metni yazılmalı.", "Text");
                action.OriginalText ??= action.Text;
                action.Text = request.Text.Trim();
                action.Status = "Edited";
                break;
            case "Reject":
                action.Status = "Rejected";
                break;
            default:
                throw new BadRequestException("Karar Accept, Edit ya da Reject olmalı.");
        }
        action.DecisionNote = note;
        action.DecidedByUserId = currentUser.UserId;
        action.DecidedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return (await QueryAsync(db.ImprovementActions.Where(a => a.Id == id), ct)).Single();
    }

    /// <summary>Öğretim elemanının kendi değerlendirmesi; ilgili çıktının o anki başarısı kaydedilir.</summary>
    public async Task<ImprovementDto> AddOwnAsync(Guid examId, OwnEvaluationRequest request, CancellationToken ct)
    {
        var exam = await EnsureEditableAsync(examId, ct);
        var report = await reports.BuildAsync(examId, ct);
        var suggestion = new AiSuggestion(request.Text, request.Rationale ?? "",
            request.OutcomeNumber is { } n ? OutcomeService.Code(n) : null, request.QuestionNumbers ?? [], null);
        var (_, actual, note) = Verify(report, suggestion, requireJustification: false);
        if (note is not null && (note.Contains("raporda yok") || note.Contains("sınavda yok")))
            throw new BadRequestException(note);
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var action = new ImprovementAction
        {
            ExamId = examId, CourseId = exam.CourseId, Source = "Instructor", Status = "Own", Text = request.Text.Trim(),
            Rationale = Clip(request.Rationale, 2000), OutcomeNumber = request.OutcomeNumber,
            QuestionNumbers = string.Join(",", (request.QuestionNumbers ?? []).Distinct()), BaselineRate = actual,
            Consistent = true, CreatedByUserId = userId, DecidedByUserId = userId, DecidedAt = DateTime.UtcNow
        };
        db.ImprovementActions.Add(action);
        await db.SaveChangesAsync(ct);
        return (await QueryAsync(db.ImprovementActions.Where(a => a.Id == action.Id), ct)).Single();
    }

    private async Task<Exam> EnsureEditableAsync(Guid examId, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        if (exam.Status == Core.Enums.ExamStatus.Archived)
            throw new ConflictException("Arşivlenmiş sınavda değişiklik yapılamaz.");
        return exam;
    }

    internal async Task<List<ImprovementDto>> QueryAsync(IQueryable<ImprovementAction> query, CancellationToken ct)
    {
        var rows = await query.AsNoTracking().OrderBy(a => a.Source).ThenBy(a => a.CreatedAt)
            .GroupJoin(db.Users, a => a.DecidedByUserId, u => u.Id, (a, us) => new { a, us })
            .SelectMany(x => x.us.DefaultIfEmpty(), (x, u) => new { x.a, DecidedBy = u == null ? null : u.FullName })
            .ToListAsync(ct);
        return rows.Select(r => ToDto(r.a, r.DecidedBy)).ToList();
    }

    internal static ImprovementDto ToDto(ImprovementAction a, string? decidedBy)
    {
        var code = a.OutcomeNumber is { } n ? OutcomeService.Code(n) : null;
        var questions = a.QuestionNumbers.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
        var kind = a.RateKind ?? (a.CitedRate is null ? null : code is not null ? RateKinds.OutcomeSuccess : RateKinds.QuestionCorrect);
        return new(a.Id, a.Source, a.Status, a.Text, a.OriginalText, a.Rationale, code, questions, a.CitedRate, a.BaselineRate,
            a.Consistent, a.VerificationNote, a.DecisionNote, decidedBy, a.DecidedAt, a.AiModel, a.CreatedAt,
            kind, a.RateDetail, RateKinds.Describe(kind, a.RateDetail, code, questions));
    }

    internal static int? ParseCode(string? code)
    {
        var digits = new string((code ?? "").Where(char.IsDigit).ToArray());
        return int.TryParse(digits, out var n) ? n : null;
    }

    private static string? Clip(string? s, int max) => s is null ? null : s.Length > max ? s[..max] : s;
}
