using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.Outcomes;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Mapping;

/// <summary>
/// Soru – öğrenme çıktısı eşleştirmesi. Yapay zeka sınav kağıdını okuyup her soru için konu ve ilgili
/// kazanımları önerir (durum: Suggested). Öğretim üyesi önerileri onaylar ya da düzeltir; reddedilen
/// eşleştirme bir sonraki öneride tekrar eklenmez. Raporlar reddedilmemiş eşleştirmeleri kullanır.
/// </summary>
public class OutcomeMappingService(
    IAppDbContext db, ICurrentUser currentUser, ExamAccess access, ExamPaperService papers, IAiClient ai)
{
    private const int MaxOutcomesPerQuestion = 3;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ExamMappingDto> GetAsync(Guid examId, CancellationToken ct)
    {
        var exam = await access.GetVisibleAsync(examId, ct);
        return await LoadAsync(exam, ct);
    }

    /// <summary>Sınav kağıdını yapay zekaya okutur ve önerileri kaydeder.</summary>
    public async Task<ExamMappingDto> SuggestAsync(Guid examId, SuggestMappingRequest request, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        EnsureEditable(exam);
        if (!ai.IsConfigured)
            throw new ServiceUnavailableException("Yapay zeka yapılandırılmamış; eşleştirmeyi elle yapabilirsiniz.");

        var paper = await papers.LoadAsync(examId, ct)
            ?? throw new BadRequestException("Önce sınav kağıdını yükleyin.");
        var outcomes = await db.LearningOutcomes.AsNoTracking()
            .Where(o => o.CourseId == exam.CourseId && o.ReplacedById == null)
            .OrderBy(o => o.Number)
            .ToListAsync(ct);
        if (outcomes.Count == 0)
            throw new BadRequestException("Dersin öğrenme çıktıları girilmemiş.");
        var questions = await db.ExamQuestions.Where(q => q.ExamId == examId).ToDictionaryAsync(q => q.Number, ct);
        if (questions.Count == 0)
            throw new BadRequestException("Sınavın soruları tanımlanmamış.");
        var course = await db.Courses.AsNoTracking().Where(c => c.Id == exam.CourseId)
            .Select(c => new { c.Code, c.Name }).FirstAsync(ct);

        var sendPdf = ai.SupportsPdf && paper.File.ContentType == "application/pdf";
        if (!sendPdf && paper.Text.Trim().Length == 0)
            throw new BadRequestException("Sınav kağıdından metin çıkarılamadı (taranmış PDF olabilir).");

        var response = await CallAiAsync(examId, new AiRequest(
            SystemPrompt,
            BuildPrompt(course.Code, course.Name, exam, questions.Count, outcomes, sendPdf ? null : paper.Text),
            sendPdf ? [new AiDocument("application/pdf", paper.Data, paper.File.OriginalFileName)] : [],
            BuildSchema(outcomes)), ct);

        SuggestionResult result;
        try
        {
            result = JsonSerializer.Deserialize<SuggestionResult>(response.Text, Json)
                ?? throw new JsonException("Boş yanıt");
        }
        catch (JsonException)
        {
            throw new ServiceUnavailableException("Yapay zeka yanıtı beklenen biçimde değil; tekrar deneyin.");
        }

        var byCode = outcomes.ToDictionary(o => OutcomeService.Code(o.Number), StringComparer.OrdinalIgnoreCase);
        var questionIds = questions.Values.Select(q => q.Id).ToList();
        var links = await db.QuestionOutcomes
            .Where(l => questionIds.Contains(l.ExamQuestionId))
            .ToDictionaryAsync(l => (l.ExamQuestionId, l.LearningOutcomeId), ct);
        var keep = new HashSet<(Guid, Guid)>();
        var aiPrimary = new Dictionary<Guid, Guid>(); // soru → yapay zekânın birincil önerdiği çıktı

        foreach (var item in result.Questions)
        {
            if (!questions.TryGetValue(item.Number, out var question))
                continue;

            if (request.OverwriteTopics || question.Topic is null)
                question.Topic = Clean(item.Topic, 200);
            if (request.OverwriteTopics || question.Text is null)
                question.Text = Clean(item.Text, 4000);

            var picked = item.Outcomes
                .Where(o => byCode.ContainsKey(o.Code))
                .OrderByDescending(o => o.Confidence)
                .DistinctBy(o => o.Code.ToUpperInvariant())
                .Take(MaxOutcomesPerQuestion)
                .ToList();
            // 4.2 Birincil/ikincil ilişkiyi yapay zekâ önerir; birden çok "primary" gelirse en güvenlisi, hiç gelmezse en güvenli öneri.
            var primary = picked.Where(o => string.Equals(o.Role, "primary", StringComparison.OrdinalIgnoreCase))
                              .OrderByDescending(o => o.Confidence).FirstOrDefault()
                          ?? picked.FirstOrDefault();
            if (primary is not null)
                aiPrimary[question.Id] = byCode[primary.Code].Id;

            foreach (var suggestion in picked)
            {
                var outcome = byCode[suggestion.Code];
                var key = (question.Id, outcome.Id);
                if (links.TryGetValue(key, out var link))
                {
                    // Onaylanmış, reddedilmiş ya da elle girilmiş eşleştirmeye dokunulmaz; yalnızca öneri tazelenir.
                    if (link.Status != LinkStatus.Suggested)
                        continue;
                }
                else
                {
                    link = new QuestionOutcome
                    {
                        ExamQuestionId = question.Id, LearningOutcomeId = outcome.Id,
                        Status = LinkStatus.Suggested, Source = LinkSource.Ai
                    };
                    db.QuestionOutcomes.Add(link);
                    links[key] = link;
                }
                link.Confidence = decimal.Round((decimal)Math.Clamp(suggestion.Confidence, 0, 1), 3);
                link.Rationale = Clean(suggestion.Rationale, 1000);
                link.AiModel = $"{ai.ProviderName}:{response.Model}".Truncate(100);
                keep.Add(key);
            }
        }

        // Birincil ilişki: öğretim elemanının onayladığı/elle seçtiği birincile dokunulmaz; yoksa yapay zekânın önerisi.
        foreach (var group in links.Values.Where(l => l.Status != LinkStatus.Rejected
                                                      && !(l.Status == LinkStatus.Suggested && l.Source == LinkSource.Ai
                                                           && !keep.Contains((l.ExamQuestionId, l.LearningOutcomeId))))
                     .GroupBy(l => l.ExamQuestionId))
        {
            if (group.Any(l => l.IsPrimary && l.Status == LinkStatus.Approved))
            {
                foreach (var l in group.Where(l => l.Status == LinkStatus.Suggested))
                    l.IsPrimary = false;
                continue;
            }
            var chosen = aiPrimary.TryGetValue(group.Key, out var p) ? group.FirstOrDefault(l => l.LearningOutcomeId == p) : null;
            chosen ??= group.OrderByDescending(l => l.IsPrimary).ThenByDescending(l => l.Confidence ?? 0).First();
            foreach (var l in group)
                l.IsPrimary = l == chosen;
        }

        // Yeni öneride yer almayan eski (onaylanmamış) yapay zeka önerileri kaldırılır.
        db.QuestionOutcomes.RemoveRange(links.Values.Where(l =>
            l.Status == LinkStatus.Suggested && l.Source == LinkSource.Ai
            && !keep.Contains((l.ExamQuestionId, l.LearningOutcomeId))));

        await db.SaveChangesAsync(ct);
        return await LoadAsync(exam, ct);
    }

    /// <summary>Bir sorunun kazanımlarını elle belirler (onaylı). Listede olmayan yapay zeka önerileri reddedilir.</summary>
    public async Task<ExamMappingDto> SetQuestionOutcomesAsync(
        Guid examId, int number, QuestionOutcomesRequest request, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        EnsureEditable(exam);
        var question = await db.ExamQuestions.FirstOrDefaultAsync(q => q.ExamId == examId && q.Number == number, ct)
            ?? throw new NotFoundException("Soru bulunamadı.");

        var wanted = request.OutcomeIds.Distinct().ToList();
        var valid = await db.LearningOutcomes
            .Where(o => o.CourseId == exam.CourseId && o.ReplacedById == null && wanted.Contains(o.Id))
            .Select(o => o.Id)
            .ToListAsync(ct);
        if (valid.Count != wanted.Count)
            throw new BadRequestException("Kazanımlardan biri bu derse ait değil.");
        if (request.PrimaryOutcomeId is { } p && !wanted.Contains(p))
            throw new BadRequestException("Birincil çıktı, sorunun bağlı olduğu çıktılardan biri olmalı.");
        if (request.Weights is { Count: > 0 } w)
        {
            if (w.Keys.Any(k => !wanted.Contains(k)) || wanted.Any(o => !w.ContainsKey(o)))
                throw new BadRequestException("Puan payı sorunun her çıktısı için verilmeli.");
            if (w.Values.Any(v => v <= 0 || v > 100) || w.Values.Sum() != 100)
                throw new BadRequestException($"Puan payları 0'dan büyük olmalı ve toplamı 100 olmalı (şu an {w.Values.Sum():0.##}).");
        }
        var links = await db.QuestionOutcomes.Where(l => l.ExamQuestionId == question.Id).ToListAsync(ct);
        // Birincil seçilmediyse mevcut (öğretim elemanının ya da yapay zekânın önerdiği) birincil korunur.
        var primary = request.PrimaryOutcomeId
                      ?? links.Where(l => l.IsPrimary && wanted.Contains(l.LearningOutcomeId)).Select(l => (Guid?)l.LearningOutcomeId).FirstOrDefault()
                      ?? (wanted.Count > 0 ? wanted[0] : null);
        var now = DateTime.UtcNow;
        foreach (var outcomeId in wanted)
        {
            var link = links.FirstOrDefault(l => l.LearningOutcomeId == outcomeId);
            if (link is null)
            {
                link = new QuestionOutcome { ExamQuestionId = question.Id, LearningOutcomeId = outcomeId, Source = LinkSource.Manual };
                db.QuestionOutcomes.Add(link);
            }
            Review(link, LinkStatus.Approved, now);
            link.IsPrimary = outcomeId == primary;
            link.Weight = request.Weights?.GetValueOrDefault(outcomeId) is > 0 and var weight ? weight : null;
        }
        foreach (var link in links.Where(l => !wanted.Contains(l.LearningOutcomeId)))
        {
            link.IsPrimary = false;
            link.Weight = null;
            if (link.Source == LinkSource.Ai)
                Review(link, LinkStatus.Rejected, now); // tekrar önerilmesin diye kayıt tutulur
            else
                db.QuestionOutcomes.Remove(link);
        }

        if (request.Topic is not null)
            question.Topic = Clean(request.Topic, 200);

        await db.SaveChangesAsync(ct);
        return await LoadAsync(exam, ct);
    }

    /// <summary>
    /// Kazanım × soru tablosunu bütün olarak kaydeder: işaretli bağlar onaylanır, işaretsizler kaldırılır
    /// (yapay zeka önerisiyse reddedilir). Tabloda olmayan sorulara dokunulmaz.
    /// </summary>
    public async Task<ExamMappingDto> SetMatrixAsync(Guid examId, Dictionary<int, List<Guid>> matrix, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        EnsureEditable(exam);
        var questions = await db.ExamQuestions.Where(q => q.ExamId == examId).ToDictionaryAsync(q => q.Number, ct);
        var outcomeIds = (await db.LearningOutcomes.Where(o => o.CourseId == exam.CourseId && o.ReplacedById == null).Select(o => o.Id).ToListAsync(ct)).ToHashSet();
        if (matrix.Values.SelectMany(v => v).Any(id => !outcomeIds.Contains(id)))
            throw new BadRequestException("Öğrenme çıktılarından biri bu derse ait değil.");

        var questionIds = matrix.Keys.Where(questions.ContainsKey).Select(n => questions[n].Id).ToList();
        var links = (await db.QuestionOutcomes.Where(l => questionIds.Contains(l.ExamQuestionId)).ToListAsync(ct))
            .ToLookup(l => l.ExamQuestionId);
        var now = DateTime.UtcNow;
        foreach (var (number, wantedList) in matrix)
        {
            if (!questions.TryGetValue(number, out var question))
                continue;
            var wanted = wantedList.ToHashSet();
            var existing = links[question.Id].ToList();
            // Çıktı kümesi değişen soruda eski puan payları geçersizdir (eşit bölünür); birincil kalırsa korunur.
            var before = existing.Where(l => l.Status != LinkStatus.Rejected).Select(l => l.LearningOutcomeId).ToHashSet();
            if (!before.SetEquals(wanted))
                foreach (var l in existing)
                    l.Weight = null;
            foreach (var outcomeId in wanted)
            {
                var link = existing.FirstOrDefault(l => l.LearningOutcomeId == outcomeId);
                if (link is null)
                {
                    link = new QuestionOutcome { ExamQuestionId = question.Id, LearningOutcomeId = outcomeId, Source = LinkSource.Manual };
                    db.QuestionOutcomes.Add(link);
                }
                if (link.Status != LinkStatus.Approved)
                    Review(link, LinkStatus.Approved, now);
            }
            foreach (var link in existing.Where(l => !wanted.Contains(l.LearningOutcomeId)))
            {
                link.IsPrimary = false;
                if (link.Source == LinkSource.Ai)
                {
                    if (link.Status != LinkStatus.Rejected)
                        Review(link, LinkStatus.Rejected, now);
                }
                else
                    db.QuestionOutcomes.Remove(link);
            }
            var kept = existing.Where(l => wanted.Contains(l.LearningOutcomeId)).ToList();
            if (kept.Count > 0 && !kept.Any(l => l.IsPrimary))
                kept.OrderByDescending(l => l.Confidence ?? 0).First().IsPrimary = true;
        }
        await db.SaveChangesAsync(ct);
        return await LoadAsync(exam, ct);
    }

    /// <summary>
    /// 4.2 Tek bir öneriyi kabul eder (onaylı olur; birincil/ikincil rolü ve gerekçesi korunur) ya da siler (reddedilir,
    /// yeniden önerilmez). Silinen birincilin yerine kalan en güvenli çıktı birincil olur; sorunun puan payları eşitlenir.
    /// </summary>
    public async Task<ExamMappingDto> DecideSuggestionAsync(Guid examId, int number, Guid outcomeId, bool accept, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        EnsureEditable(exam);
        var question = await db.ExamQuestions.FirstOrDefaultAsync(q => q.ExamId == examId && q.Number == number, ct)
            ?? throw new NotFoundException("Soru bulunamadı.");
        var links = await db.QuestionOutcomes.Where(l => l.ExamQuestionId == question.Id).ToListAsync(ct);
        var link = links.FirstOrDefault(l => l.LearningOutcomeId == outcomeId) ?? throw new NotFoundException("Öneri bulunamadı.");
        var now = DateTime.UtcNow;
        if (accept)
            Review(link, LinkStatus.Approved, now);
        else
        {
            Review(link, LinkStatus.Rejected, now);
            var wasPrimary = link.IsPrimary;
            link.IsPrimary = false;
            foreach (var l in links)
                l.Weight = null;
            if (wasPrimary && links.Where(l => l.Status != LinkStatus.Rejected).OrderByDescending(l => l.Status == LinkStatus.Approved)
                    .ThenByDescending(l => l.Confidence ?? 0).FirstOrDefault() is { } next)
                next.IsPrimary = true;
        }
        await db.SaveChangesAsync(ct);
        return await LoadAsync(exam, ct);
    }

    /// <summary>Sınavın tüm soru–kazanım eşleştirmelerini kaldırır.</summary>
    public async Task ClearAsync(Guid examId, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        EnsureEditable(exam);
        db.QuestionOutcomes.RemoveRange(await db.QuestionOutcomes.Where(l => l.ExamQuestion.ExamId == examId).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Bekleyen tüm yapay zeka önerilerini onaylar.</summary>
    public async Task<ExamMappingDto> ApproveAllAsync(Guid examId, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        EnsureEditable(exam);
        var pending = await db.QuestionOutcomes
            .Where(l => l.ExamQuestion.ExamId == examId && l.Status == LinkStatus.Suggested)
            .ToListAsync(ct);
        var now = DateTime.UtcNow;
        foreach (var link in pending)
            Review(link, LinkStatus.Approved, now);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(exam, ct);
    }

    // ---------- Yardımcılar ----------

    private async Task<AiResponse> CallAiAsync(Guid examId, AiRequest request, CancellationToken ct)
    {
        try
        {
            // 4.3: kişisel veri çıkarılır.
            return await ai.CompleteAsync(AiPrivacy.Redact(request, await AiPrivacy.StudentsAsync(db, examId, ct)), ct);
        }
        catch (AiUnavailableException ex)
        {
            throw new ServiceUnavailableException(ex.Message);
        }
    }

    private void Review(QuestionOutcome link, LinkStatus status, DateTime now)
    {
        link.Status = status;
        link.ReviewedByUserId = currentUser.UserId;
        link.ReviewedAt = now;
    }

    private async Task<ExamMappingDto> LoadAsync(Exam exam, CancellationToken ct)
    {
        var questions = await db.ExamQuestions.AsNoTracking()
            .Where(q => q.ExamId == exam.Id)
            .OrderBy(q => q.Number)
            .Select(q => new { q.Id, q.Number, q.Text, q.Topic, q.MaxPoints })
            .ToListAsync(ct);
        var links = (await db.QuestionOutcomes.AsNoTracking()
                .Where(l => l.ExamQuestion.ExamId == exam.Id)
                .Select(l => new
                {
                    l.ExamQuestionId, l.LearningOutcomeId, l.LearningOutcome.Number, l.LearningOutcome.Description,
                    l.Status, l.Source, l.Confidence, l.Rationale, l.AiModel, l.IsPrimary, l.Weight
                })
                .ToListAsync(ct))
            .ToLookup(l => l.ExamQuestionId);
        var paper = await db.ExamFiles.AsNoTracking()
            .Where(f => f.ExamId == exam.Id && f.Kind == FileKind.ExamPaper)
            .Select(f => f.OriginalFileName)
            .FirstOrDefaultAsync(ct);

        var dtos = questions.Select(q =>
        {
            var active = links[q.Id].Where(l => l.Status != LinkStatus.Rejected).ToList();
            var shares = OutcomeShares.For(active.Select(l => (l.LearningOutcomeId, l.Weight)).ToList());
            return new QuestionMappingDto(q.Number, q.Text, q.Topic, q.MaxPoints,
                links[q.Id].OrderByDescending(l => l.IsPrimary).ThenBy(l => l.Number).Select(l => new OutcomeLinkDto(
                    l.LearningOutcomeId, l.Number, OutcomeService.Code(l.Number), l.Description,
                    l.Status.ToString(), l.Source.ToString(), l.Confidence, l.Rationale, l.AiModel,
                    l.IsPrimary, decimal.Round(shares.GetValueOrDefault(l.LearningOutcomeId) * 100, 1))).ToList());
        }).ToList();

        var all = dtos.SelectMany(d => d.Outcomes).ToList();
        return new ExamMappingDto(exam.Id, paper is not null, paper, ai.IsConfigured,
            all.Count(l => l.Status == nameof(LinkStatus.Suggested)),
            all.Count(l => l.Status == nameof(LinkStatus.Approved)),
            dtos.Count(d => d.Outcomes.All(l => l.Status == nameof(LinkStatus.Rejected))),
            dtos);
    }

    private static void EnsureEditable(Exam exam)
    {
        if (exam.Status == ExamStatus.Archived)
            throw new ConflictException("Arşivlenmiş sınavda değişiklik yapılamaz.");
    }

    private static string? Clean(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text))
            return null;
        return text.Length > max ? text[..max] : text;
    }

    // ---------- Yapay zeka isteği ----------

    private const string SystemPrompt =
        """
        Sen bir üniversitede ölçme ve değerlendirme uzmanısın. Bir sınav kağıdındaki soruları dersin
        öğrenme çıktılarıyla (kazanımlarıyla) eşleştiriyorsun. Bu eşleştirme, öğrencilerin hangi
        kazanımlarda eksik kaldığını raporlamak için kullanılacak; bu yüzden her soru için sorunun
        gerçekten ölçtüğü kazanımı seç, yalnızca konu benzerliğine bakma. Bir soru birden fazla
        kazanımı ölçebilir; en ilgili olanları (en fazla üç) ver. Hiçbir kazanıma uymuyorsa liste boş kalsın.
        Tüm metinleri Türkçe yaz.
        """;

    private static string BuildPrompt(
        string courseCode, string courseName, Exam exam, int questionCount, List<LearningOutcome> outcomes, string? paperText)
    {
        var prompt = new StringBuilder();
        prompt.AppendLine($"Ders: {courseCode} - {courseName}");
        prompt.AppendLine($"Sınav: {exam.Name} ({exam.Format switch { ExamFormat.MultipleChoice => "çoktan seçmeli", ExamFormat.Mixed => "karma", _ => "klasik" }}), soru sayısı: {questionCount}");
        prompt.AppendLine();
        prompt.AppendLine("Dersin öğrenme çıktıları:");
        foreach (var o in outcomes)
            prompt.AppendLine($"- {OutcomeService.Code(o.Number)}: {o.Description}");
        prompt.AppendLine();
        if (paperText is not null)
        {
            prompt.AppendLine("<sinav_kagidi>");
            prompt.AppendLine(paperText);
            prompt.AppendLine("</sinav_kagidi>");
            prompt.AppendLine();
        }
        prompt.AppendLine(
            $"""
            Sınav kağıdındaki 1'den {questionCount}'e kadar her soru için (kitapçık varsa A kitapçığının numarası):
            - number: soru numarası
            - text: sorunun kısa metni (en fazla 300 karakter; formüller düz metin)
            - topic: sorunun konusu, kısa bir başlık (en fazla 80 karakter, ör. "Koşullu olasılık")
            - outcomes: ölçtüğü kazanımlar; code yukarıdaki kodlardan biri, confidence 0-1 arası güven,
              rationale tek cümlelik gerekçe, role "primary" (sorunun asıl ölçtüğü çıktı; soru başına tam bir tane)
              ya da "secondary" (ikincil olarak ölçtüğü çıktı). Örnek: S3 → ÖÇ2 primary, ÖÇ3 secondary.
            Kağıtta bulunamayan soru numarası için text ve topic boş, outcomes boş liste olsun.
            """);
        return prompt.ToString();
    }

    private static string BuildSchema(List<LearningOutcome> outcomes)
    {
        var codes = outcomes.Select(o => OutcomeService.Code(o.Number)).ToArray();
        var schema = new
        {
            type = "object",
            additionalProperties = false,
            required = new[] { "questions" },
            properties = new
            {
                questions = new
                {
                    type = "array",
                    items = new
                    {
                        type = "object",
                        additionalProperties = false,
                        required = new[] { "number", "text", "topic", "outcomes" },
                        properties = new
                        {
                            number = new { type = "integer" },
                            text = new { type = "string" },
                            topic = new { type = "string" },
                            outcomes = new
                            {
                                type = "array",
                                items = new
                                {
                                    type = "object",
                                    additionalProperties = false,
                                    required = new[] { "code", "confidence", "rationale", "role" },
                                    properties = new
                                    {
                                        code = new { type = "string", @enum = codes },
                                        confidence = new { type = "number" },
                                        rationale = new { type = "string" },
                                        role = new { type = "string", @enum = new[] { "primary", "secondary" } }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        };
        return JsonSerializer.Serialize(schema);
    }

    private record SuggestionResult(List<QuestionSuggestion> Questions);

    private record QuestionSuggestion(int Number, string? Text, string? Topic, List<OutcomeSuggestion> Outcomes);

    private record OutcomeSuggestion(string Code, double Confidence, string? Rationale, string? Role = null);
}
