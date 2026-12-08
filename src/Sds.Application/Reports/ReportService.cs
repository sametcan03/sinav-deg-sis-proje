using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Outcomes;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <summary>
/// Sınav analiz raporu: genel istatistikler, soru, kazanım ve konu bazında başarı; isteğe bağlı yapay zeka yorumu.
/// </summary>
public class ReportService(
    IAppDbContext db, ICurrentUser currentUser, ExamAccess access, GradingService grading, IAiClient ai, GradingRulesService rules)
{
    private const decimal GroupRatio = 0.27m;

    /// <summary>5.1 Madde güçlük ve ayırt edicilik için gereken en az öğrenci (üst/alt %27 grupları en az 3 kişi).</summary>
    public const int MinItemAnalysisStudents = 10;
    public const string InsufficientData = "Yetersiz veri";

    /// <summary>5.3 Kimliği gizlenmiş öğrenci etiketi (sıra: puana göre).</summary>
    public static string AnonymousNo(int index) => $"Ö-{index + 1:000}";
    public static string AnonymousName(int index) => $"Öğrenci {index + 1}";

    public static string DifficultyLevel(decimal? p) => p switch
    {
        null => InsufficientData, < 0.20m => "Çok zor", < 0.40m => "Zor", < 0.60m => "Orta", < 0.80m => "Kolay", _ => "Çok kolay"
    };

    public static string DiscriminationLevel(decimal? d) => d switch
    {
        null => InsufficientData, < 0 => "Negatif", < 0.20m => "Zayıf", < 0.30m => "Düzeltilmeli", < 0.40m => "İyi", _ => "Çok iyi"
    };
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ExamReportDto> BuildAsync(Guid examId, CancellationToken ct) =>
        await BuildForAsync(await access.GetVisibleAsync(examId, ct), ct);

    /// <summary>Yetki denetimi çağırana aittir (ör. dönem karşılaştırması yalnız özet değer kullanır).</summary>
    internal async Task<ExamReportDto> BuildForAsync(Exam exam, CancellationToken ct)
    {
        var examId = exam.Id;
        var policy = await rules.ForCourseAsync(exam.CourseId, ct); // dersin döneminin not kuralları sürümü
        var course = await db.Courses.AsNoTracking().Where(c => c.Id == exam.CourseId)
            .Select(c => new { c.Code, c.Name, AcademicYear = c.AcademicTerm.Year, Department = c.Department.Name, Faculty = c.Department.Faculty.Name })
            .FirstAsync(ct);
        var isOpen = exam.Format == ExamFormat.OpenEnded;

        var questions = await db.ExamQuestions.AsNoTracking()
            .Where(q => q.ExamId == examId).OrderBy(q => q.Number).ToListAsync(ct);
        var optionCount = exam.OpticalTemplateId is { } templateId
            ? await db.OpticalTemplates.Where(t => t.Id == templateId).Select(t => t.OptionCount).FirstOrDefaultAsync(ct)
            : 5;
        if (optionCount == 0)
            optionCount = 5;
        var keys = await grading.LoadKeysAsync(exam, ct);
        var canceled = GradingService.CanceledQuestions(keys.Values);
        var points = GradingService.QuestionPoints(exam, questions, canceled);

        var absentCount = await db.ExamResults.CountAsync(r => r.ExamId == examId && r.Attendance != AttendanceStatus.Present, ct);
        var results = (await db.ExamResults.AsNoTracking()
                .Where(r => r.ExamId == examId && r.Attendance == AttendanceStatus.Present && r.RawScore != null)
                .Select(r => new
                {
                    r.StudentId, r.Student.StudentNo, r.Student.FullName,
                    Score = r.FinalScore ?? r.RawScore ?? 0m,
                    Answers = r.Answers.Select(a => new { a.ExamQuestionId, a.GivenOption, a.Score }).ToList()
                })
                .ToListAsync(ct))
            .Select(r => new StudentRow(r.Score, r.Answers.ToDictionary(a => a.ExamQuestionId, a => (a.GivenOption, a.Score)),
                r.StudentId, r.StudentNo, r.FullName))
            .ToList();

        // Güncel çıktılar ve bu sınavın sorularının bağlı olduğu (sonradan yeni sürümü açılmış) eski sürümler.
        var outcomes = await db.LearningOutcomes.AsNoTracking()
            .Where(o => o.CourseId == exam.CourseId && (o.ReplacedById == null
                || db.QuestionOutcomes.Any(l => l.LearningOutcomeId == o.Id && l.ExamQuestion.ExamId == examId)))
            .OrderBy(o => o.Number).ThenBy(o => o.Version).ToListAsync(ct);
        var links = await db.QuestionOutcomes.AsNoTracking()
            .Where(l => l.ExamQuestion.ExamId == examId && l.Status != LinkStatus.Rejected)
            .Select(l => new { l.ExamQuestionId, l.LearningOutcomeId, l.Status, l.Weight })
            .ToListAsync(ct);
        // 4.2: sorunun puanından her çıktıya düşen pay (toplam 1).
        var shares = links.GroupBy(l => l.ExamQuestionId).ToDictionary(g => g.Key,
            g => Mapping.OutcomeShares.For(g.Select(l => (l.LearningOutcomeId, l.Weight)).ToList()));
        decimal Share(Guid questionId, Guid outcomeId) =>
            shares.TryGetValue(questionId, out var s) ? s.GetValueOrDefault(outcomeId) : 0;

        // Aynı numaranın bu sınava bağlı bir sürümü varsa yalnızca o gösterilir (eski sınav eski metinle raporlanır).
        var linkedIds = links.Select(l => l.LearningOutcomeId).ToHashSet();
        outcomes = outcomes.GroupBy(o => o.Number)
            .SelectMany(g => g.Any(o => linkedIds.Contains(o.Id)) ? g.Where(o => linkedIds.Contains(o.Id)) : g.Where(o => o.ReplacedById == null))
            .ToList();

        var codesByQuestion = links.ToLookup(l => l.ExamQuestionId, l => l.LearningOutcomeId);
        var outcomeCode = outcomes.ToDictionary(o => o.Id, o => OutcomeService.Code(o.Number));

        // ---------- Soru istatistikleri ----------
        var ranked = results.OrderByDescending(r => r.Score).ToList();
        var enough = results.Count >= MinItemAnalysisStudents;
        var groupSize = enough ? Math.Max(1, (int)Math.Round(results.Count * GroupRatio)) : 0;
        var questionStats = questions.Select(q =>
        {
            var codes = codesByQuestion[q.Id].Where(outcomeCode.ContainsKey).Select(id => outcomeCode[id])
                .OrderBy(c => c.Length).ThenBy(c => c).ToList();
            if (canceled.Contains(q.Number) || results.Count == 0)
                return new QuestionStatDto(q.Number, q.Topic, q.Text, points[q.Number], canceled.Contains(q.Number),
                    0, 0, 0, null, 0, null, codes);

            if (ExamRules.IsOpenQuestion(exam, q.Number))
                return OpenQuestionStat(q, points[q.Number], results, ranked, groupSize, codes, enough);

            var answers = results.Select(r => r.Answers.GetValueOrDefault(q.Id)).ToList();
            var correct = answers.Count(a => a.Score > 0);
            var blank = answers.Count(a => a.GivenOption is null);
            var wrong = answers.Count - correct - blank;
            var commonWrong = answers
                .Where(a => a.Score <= 0 && a.GivenOption is { Length: 1 } g && char.IsLetter(g[0]))
                .GroupBy(a => a.GivenOption!)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
                .FirstOrDefault();

            decimal? discrimination = groupSize == 0 ? null : decimal.Round(
                (decimal)ranked.Take(groupSize).Count(r => r.Answers.GetValueOrDefault(q.Id).Score > 0) / groupSize
                - (decimal)ranked.TakeLast(groupSize).Count(r => r.Answers.GetValueOrDefault(q.Id).Score > 0) / groupSize, 2);

            // 5.1 Şık tercihlerinin tam dağılımı (boş ve çoklu/geçersiz işaret dahil).
            var options = Enumerable.Range(0, optionCount).Select(i => ((char)('A' + i)).ToString())
                .ToDictionary(o => o, o => Pct(answers.Count(a => a.GivenOption == o), answers.Count));
            options["Boş"] = Pct(blank, answers.Count);
            var invalid = answers.Count(a => a.GivenOption is { } g && !options.ContainsKey(g));
            if (invalid > 0)
                options["Çoklu/geçersiz"] = Pct(invalid, answers.Count);

            decimal? difficulty = enough ? decimal.Round((decimal)correct / answers.Count, 2) : null;
            return new QuestionStatDto(q.Number, q.Topic, q.Text, decimal.Round(points[q.Number], 2), false,
                Pct(correct, answers.Count), Pct(wrong, answers.Count), Pct(blank, answers.Count),
                commonWrong?.Key, commonWrong is null ? 0 : Pct(commonWrong.Count(), answers.Count),
                discrimination, codes, options, null, difficulty, DifficultyLevel(difficulty), DiscriminationLevel(discrimination));
        }).ToList();
        var statByNumber = questionStats.ToDictionary(s => s.Number);

        // ---------- Kazanım istatistikleri ----------
        // Açık uçluda yalnızca soru bazında puanı girilmiş öğrenciler kazanım analizine katılır.
        var analyzable = isOpen ? results.Where(r => r.Answers.Count > 0).ToList() : results;
        var outcomeStats = outcomes.Select(o =>
        {
            var linked = questions
                .Where(q => !canceled.Contains(q.Number) && links.Any(l => l.ExamQuestionId == q.Id && l.LearningOutcomeId == o.Id))
                .ToList();
            // Çok çıktılı soruda yalnızca bu çıktıya düşen pay sayılır.
            var possible = linked.Sum(q => points[q.Number] * Share(q.Id, o.Id));
            if (linked.Count == 0 || possible == 0 || analyzable.Count == 0)
                return new OutcomeStatDto(o.Id, o.Number, OutcomeService.Code(o.Number), o.Description,
                    linked.Select(q => q.Number).ToList(), null, null,
                    linked.Count == 0 ? "Ölçülmedi" : InsufficientData, [], decimal.Round(possible, 2),
                    Threshold: policy.OutcomeWeakThreshold);

            var perStudent = analyzable.Select(r => linked.Sum(q => r.Answers.GetValueOrDefault(q.Id).Score * Share(q.Id, o.Id)) / possible).ToList();
            var success = decimal.Round(perStudent.Average() * 100, 1);
            return new OutcomeStatDto(o.Id, o.Number, OutcomeService.Code(o.Number), o.Description,
                linked.Select(q => q.Number).ToList(),
                success,
                Pct(perStudent.Count(s => s * 100 < policy.OutcomeWeakThreshold), perStudent.Count),
                policy.OutcomeLevel(success),
                linked.Select(q => statByNumber[q.Number])
                    .OrderByDescending(s => s.WrongRate + s.BlankRate).ThenBy(s => s.Number)
                    .Take(3)
                    .Select(s => new WeakQuestionDto(s.Number, s.Topic, s.WrongRate + s.BlankRate))
                    .ToList(), decimal.Round(possible, 2),
                // 5.2 Hesabın gösterimi: her sorunun çıktıya katkısı.
                linked.Select(q =>
                {
                    var share = Share(q.Id, o.Id);
                    var earned = analyzable.Average(r => r.Answers.GetValueOrDefault(q.Id).Score) * share;
                    var attributed = points[q.Number] * share;
                    return new OutcomeContributionDto(q.Number, decimal.Round(points[q.Number], 2), decimal.Round(share * 100, 1),
                        decimal.Round(attributed, 2), decimal.Round(earned, 2), attributed == 0 ? 0 : decimal.Round(earned / attributed * 100, 1));
                }).ToList(), policy.OutcomeWeakThreshold, perStudent.Count);
        }).ToList();

        // Çıktı geneli: her eşleştirilmiş soru bir kez sayılır.
        var reportedIds = outcomes.Select(o => o.Id).ToHashSet();
        var mapped = questions.Where(q => !canceled.Contains(q.Number)
            && links.Any(l => l.ExamQuestionId == q.Id && reportedIds.Contains(l.LearningOutcomeId))).ToList();
        var mappedPoints = mapped.Sum(q => points[q.Number]);
        var attributed = outcomeStats.Sum(o => o.Points);
        decimal? overall = mappedPoints == 0 || analyzable.Count == 0 ? null : decimal.Round(
            analyzable.Average(r => mapped.Sum(q => r.Answers.GetValueOrDefault(q.Id).Score) / mappedPoints) * 100, 1);
        var totals = new OutcomeTotalsDto(decimal.Round(mappedPoints, 2), decimal.Round(attributed, 2), overall);

        // ---------- Konu istatistikleri ----------
        List<TopicStatDto> topicStats = analyzable.Count == 0 ? [] : questions
            .Where(q => !canceled.Contains(q.Number) && !string.IsNullOrWhiteSpace(q.Topic) && points[q.Number] > 0)
            .GroupBy(q => q.Topic!.Trim(), StringComparer.CurrentCultureIgnoreCase)
            .Select(g =>
            {
                var possible = g.Sum(q => points[q.Number]) * analyzable.Count;
                var earned = analyzable.Sum(r => g.Sum(q => r.Answers.GetValueOrDefault(q.Id).Score));
                return new TopicStatDto(g.Key, g.Select(q => q.Number).ToList(), decimal.Round(earned / possible * 100, 1));
            })
            .OrderBy(t => t.SuccessRate)
            .ToList();

        // ---------- Özet ----------
        var scores = results.Select(r => r.Score).Order().ToList();
        var threshold = exam.MaxScore * policy.PassingScore / 100;
        var summary = scores.Count == 0
            ? new ScoreSummaryDto(0, 0, 0, 0, 0, 0, threshold)
            : new ScoreSummaryDto(
                decimal.Round(scores.Average(), 2),
                decimal.Round(scores.Count % 2 == 1 ? scores[scores.Count / 2] : (scores[scores.Count / 2 - 1] + scores[scores.Count / 2]) / 2, 2),
                decimal.Round((decimal)Math.Sqrt(scores.Average(s => Math.Pow((double)(s - scores.Average()), 2))), 2),
                scores[0], scores[^1],
                Pct(scores.Count(s => s >= threshold), scores.Count),
                threshold);

        var binWidth = exam.MaxScore / 10;
        var histogram = Enumerable.Range(0, 10).Select(i =>
        {
            var from = binWidth * i;
            var to = i == 9 ? exam.MaxScore : binWidth * (i + 1);
            return new HistogramBinDto(decimal.Round(from, 2), decimal.Round(to, 2),
                scores.Count(s => s >= from && (i == 9 ? s <= to : s < to)));
        }).ToList();

        var letters = policy.Bands
            .Select(b => new LetterCountDto(b.Letter, scores.Count(s => policy.Letter(s, exam.MaxScore) == b.Letter)))
            .ToList();

        // ---------- Uyarılar ----------
        var warnings = new List<string>();
        if (results.Count == 0)
            warnings.Add("Henüz puanlanmış sonuç yok.");
        if (isOpen && results.Count > 0 && results.All(r => r.Answers.Count == 0))
            warnings.Add("Soru bazında puan girilmediği için soru ve kazanım analizi yapılamadı; not dosyasına S1, S2, ... sütunları ekleyin.");
        if (canceled.Count > 0)
            warnings.Add($"İptal edilen sorular oranlara katılmadı: {string.Join(", ", canceled.Order())}.");
        var pending = links.Count(l => l.Status == LinkStatus.Suggested);
        if (pending > 0)
            warnings.Add($"{pending} soru–kazanım eşleştirmesi henüz onaylanmadı; rapor bu önerileri de kullanıyor.");
        var unmapped = questionStats.Where(s => !s.Canceled && s.OutcomeCodes.Count == 0).Select(s => s.Number).ToList();
        if (unmapped.Count > 0)
            warnings.Add($"Kazanımla eşleştirilmemiş sorular: {string.Join(", ", unmapped)}.");
        if (results.Count is > 0 and < MinItemAnalysisStudents)
            warnings.Add($"Madde güçlük ve ayırt edicilik için en az {MinItemAnalysisStudents} öğrenci gerekir ({results.Count} öğrenci var); " +
                         "bu değerler \"Yetersiz veri\" olarak gösterildi.");
        foreach (var s in questionStats.Where(s => s.Discrimination < 0))
            warnings.Add($"{s.Number}. sorunun ayırt ediciliği negatif ({s.Discrimination}); cevap anahtarı ya da soru gözden geçirilmeli.");

        var info = new ExamInfoDto(exam.Id, course.Code, course.Name, exam.Name, exam.ExamDate, exam.Type.ToString(),
            exam.Status.ToString(), exam.QuestionCount, exam.MaxScore, results.Count,
            exam.Format.ToString(), absentCount, course.AcademicYear, course.Department, course.Faculty);
        return new ExamReportDto(info, summary, histogram, questionStats, outcomeStats, topicStats, warnings,
            await LatestAnalysisAsync(examId, ct), letters, totals,
            Reliability(exam, questions.Where(q => !canceled.Contains(q.Number)).ToList(), points, results));
    }

    /// <summary>
    /// 5.2 Öğrenci bazında çıktı başarısı (paylı puanlarla) ve 5.3 yüksek/orta/düşük başarıdan birer örnek kâğıt.
    /// </summary>
    public async Task<StudentAnalysisDto> BuildStudentAnalysisAsync(Guid examId, bool anonymize, CancellationToken ct)
    {
        var exam = await access.GetVisibleAsync(examId, ct);
        var policy = await rules.ForCourseAsync(exam.CourseId, ct);
        var questions = await db.ExamQuestions.AsNoTracking().Where(q => q.ExamId == examId).OrderBy(q => q.Number).ToListAsync(ct);
        var keys = await grading.LoadKeysAsync(exam, ct);
        var canceled = GradingService.CanceledQuestions(keys.Values);
        var points = GradingService.QuestionPoints(exam, questions, canceled);
        var correct = keys.GetValueOrDefault("A")?.CorrectByQuestion() ?? [];
        var rows = await db.ExamResults.AsNoTracking()
            .Where(r => r.ExamId == examId && r.Attendance == AttendanceStatus.Present && r.RawScore != null)
            .Select(r => new
            {
                r.Student.StudentNo, r.Student.FullName, Score = r.FinalScore ?? r.RawScore ?? 0m,
                Answers = r.Answers.Select(a => new { a.ExamQuestionId, a.GivenOption, a.Score }).ToList()
            })
            .ToListAsync(ct);
        var links = await db.QuestionOutcomes.AsNoTracking()
            .Where(l => l.ExamQuestion.ExamId == examId && l.Status != LinkStatus.Rejected)
            .Select(l => new { l.ExamQuestionId, l.LearningOutcomeId, l.Weight, l.LearningOutcome.Number })
            .ToListAsync(ct);
        var shares = links.GroupBy(l => l.ExamQuestionId).ToDictionary(g => g.Key,
            g => Mapping.OutcomeShares.For(g.Select(l => (l.LearningOutcomeId, l.Weight)).ToList()));
        var outcomes = links.GroupBy(l => l.Number).OrderBy(g => g.Key)
            .Select(g => (Code: OutcomeService.Code(g.Key), Links: g.Where(l => !canceled.Contains(questions.First(q => q.Id == l.ExamQuestionId).Number)).ToList()))
            .ToList();

        var ordered = rows.OrderByDescending(r => r.Score).ThenBy(r => r.StudentNo).ToList();
        var students = ordered.Select((r, i) =>
        {
            var answers = r.Answers.ToDictionary(a => a.ExamQuestionId, a => a.Score);
            var rates = outcomes.ToDictionary(o => o.Code, o =>
            {
                var possible = o.Links.Sum(l => points[questions.First(q => q.Id == l.ExamQuestionId).Number] * shares[l.ExamQuestionId][l.LearningOutcomeId]);
                if (possible == 0 || answers.Count == 0)
                    return (decimal?)null;
                var earned = o.Links.Sum(l => answers.GetValueOrDefault(l.ExamQuestionId) * shares[l.ExamQuestionId][l.LearningOutcomeId]);
                return decimal.Round(earned / possible * 100, 1);
            });
            return new StudentOutcomeRowDto(anonymize ? AnonymousNo(i) : r.StudentNo, anonymize ? AnonymousName(i) : r.FullName,
                r.Score, rates, rates.Values.Count(v => v < policy.OutcomeWeakThreshold));
        }).ToList();

        // 5.3 Örnek kâğıtlar: en yüksek, ortanca ve en düşük puanlı öğrenci (kimliksiz).
        var samples = new List<SamplePaperDto>();
        if (ordered.Count > 0)
        {
            var picks = new[] { ("Yüksek", 0), ("Orta", ordered.Count / 2), ("Düşük", ordered.Count - 1) }
                .DistinctBy(p => p.Item2).ToList();
            foreach (var (band, index) in picks)
            {
                var r = ordered[index];
                var answers = r.Answers.ToDictionary(a => a.ExamQuestionId);
                samples.Add(new SamplePaperDto(band, $"{band} başarı örneği", r.Score, questions.Select(q =>
                {
                    var a = answers.GetValueOrDefault(q.Id);
                    return new SampleAnswerDto(q.Number, a?.GivenOption, correct.GetValueOrDefault(q.Number), a?.Score ?? 0, decimal.Round(points[q.Number], 2));
                }).ToList()));
            }
        }
        return new StudentAnalysisDto(examId, anonymize, outcomes.Select(o => o.Code).ToList(), students, samples, policy.OutcomeWeakThreshold);
    }

    /// <summary>
    /// 5.3 Öğrenci bazlı: bir öğrencinin çıktı başarısı (paylı puanlarla, sınav raporuyla aynı hesap). Sınava girmemişse boş.
    /// </summary>
    public async Task<List<StudentOutcomeDto>> StudentOutcomesAsync(Guid examId, Guid resultId, CancellationToken ct)
    {
        var exam = await access.GetVisibleAsync(examId, ct);
        var studentNo = await db.ExamResults.AsNoTracking().Where(r => r.Id == resultId && r.ExamId == examId)
            .Select(r => r.Student.StudentNo).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Sonuç bulunamadı.");
        var policy = await rules.ForCourseAsync(exam.CourseId, ct);
        var analysis = await BuildStudentAnalysisAsync(examId, false, ct);
        var row = analysis.Students.FirstOrDefault(s => s.StudentNo == studentNo);
        if (row is null)
            return [];
        var descriptions = (await BuildAsync(examId, ct)).Outcomes.GroupBy(o => o.Code).ToDictionary(g => g.Key, g => g.First().Description);
        return analysis.OutcomeCodes.Select(code =>
        {
            var rate = row.Rates.GetValueOrDefault(code);
            return new StudentOutcomeDto(code, descriptions.GetValueOrDefault(code) ?? "", rate,
                rate is { } v ? policy.OutcomeLevel(v) : InsufficientData);
        }).ToList();
    }

    public Task<ExamScoreSheetDto> BuildScoreSheetAsync(Guid examId, CancellationToken ct) => BuildScoreSheetAsync(examId, true, ct);

    /// <param name="anonymize">5.3 Toplu raporda öğrenci kimliği gizlenir ("Ö-001", "Öğrenci 1"); kimlikli liste açıkça istenir.</param>
    public async Task<ExamScoreSheetDto> BuildScoreSheetAsync(Guid examId, bool anonymize, CancellationToken ct)
    {
        var exam = await access.GetVisibleAsync(examId, ct);
        var policy = await rules.ForCourseAsync(exam.CourseId, ct);
        var questions = await db.ExamQuestions.AsNoTracking()
            .Where(q => q.ExamId == examId).OrderBy(q => q.Number).ToListAsync(ct);
        var canceled = GradingService.CanceledQuestions((await grading.LoadKeysAsync(exam, ct)).Values);
        var points = GradingService.QuestionPoints(exam, questions, canceled);

        var rows = await db.ExamResults.AsNoTracking()
            .Where(r => r.ExamId == examId && r.Attendance == AttendanceStatus.Present && r.RawScore != null)
            .Select(r => new
            {
                r.Student.StudentNo, r.Student.FullName, Score = r.FinalScore ?? r.RawScore ?? 0,
                Answers = r.Answers.Select(a => new { a.ExamQuestionId, a.Score }).ToList()
            })
            .ToListAsync(ct);

        return new ExamScoreSheetDto(
            questions.Select(q => q.Number).ToList(),
            questions.Select(q => decimal.Round(points[q.Number], 2)).ToList(),
            rows.OrderByDescending(r => r.Score).ThenBy(r => r.StudentNo)
                .Select((r, i) =>
                {
                    var byQuestion = r.Answers.ToDictionary(a => a.ExamQuestionId, a => a.Score);
                    return new StudentScoreRowDto(anonymize ? AnonymousNo(i) : r.StudentNo, anonymize ? AnonymousName(i) : r.FullName,
                        r.Score, policy.Letter(r.Score, exam.MaxScore),
                        questions.Select(q => byQuestion.TryGetValue(q.Id, out var v) ? (decimal?)decimal.Round(v, 2) : null).ToList());
                })
                .ToList());
    }

    /// <summary>Rapor istatistiklerinden yapay zeka yorumu üretir ve saklar.</summary>
    public async Task<ExamReportDto> GenerateAnalysisAsync(Guid examId, CancellationToken ct)
    {
        var managed = await access.GetManageableAsync(examId, ct);
        if (!ai.IsConfigured)
            throw new ServiceUnavailableException("Yapay zeka yapılandırılmamış.");
        var report = await BuildAsync(examId, ct);
        if (report.Exam.StudentCount == 0)
            throw new BadRequestException("Yorum için önce sınav sonuçları olmalı.");

        var stats = JsonSerializer.Serialize(report with { AiAnalysis = null }, Json);
        // 4.3 Kimliksizleştirme ve denetim kaydı geçitte.
        var response = await new AiGateway(db, ai, currentUser).CompleteAsync(AiFeatures.ReportAnalysis, examId,
            AnalysisSystemPrompt, _ => BuildAnalysisPrompt(stats), AnalysisSchema, null, false, ct);

        AnalysisContent content;
        try
        {
            content = JsonSerializer.Deserialize<AnalysisContent>(response.Text, Json) ?? throw new JsonException();
        }
        catch (JsonException)
        {
            throw new ServiceUnavailableException("Yapay zeka yanıtı beklenen biçimde değil; tekrar deneyin.");
        }

        var model = $"{ai.ProviderName}:{response.Model}".Truncate(100);
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        db.ExamAnalyses.Add(new ExamAnalysis
        {
            ExamId = examId,
            Content = JsonSerializer.Serialize(content, Json),
            AiModel = model,
            CreatedByUserId = userId
        });
        // 6.1: yapılandırılmış öneriler sayısal analizle doğrulanıp karar bekleyen öneri olarak kaydedilir.
        await Improvements.ImprovementService.ReplaceAiSuggestionsAsync(db, managed, report, content.Suggestions ?? [], model, userId, ct);
        await db.SaveChangesAsync(ct);
        return report with { AiAnalysis = await LatestAnalysisAsync(examId, ct) };
    }

    private async Task<AiAnalysisDto?> LatestAnalysisAsync(Guid examId, CancellationToken ct)
    {
        var latest = await db.ExamAnalyses.AsNoTracking()
            .Where(a => a.ExamId == examId)
            .OrderByDescending(a => a.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (latest is null)
            return null;

        var content = JsonSerializer.Deserialize<AnalysisContent>(latest.Content, Json)!;
        return new AiAnalysisDto(content.Summary,
            content.Findings.Select(f => new AiFindingDto(f.Title, f.Detail, f.OutcomeCodes, f.QuestionNumbers)).ToList(),
            content.Recommendations, latest.AiModel, latest.CreatedAt);
    }

    private static decimal Pct(int part, int total) => total == 0 ? 0 : decimal.Round(part * 100m / total, 1);

    /// <summary>Açık uçlu soru: doğru oranı yerine alınan puanın soru puanına oranı kullanılır.</summary>
    private static QuestionStatDto OpenQuestionStat(
        ExamQuestion q, decimal points, List<StudentRow> results, List<StudentRow> ranked, int groupSize, List<string> codes, bool enough)
    {
        decimal Ratio(StudentRow r) => points == 0 ? 0 : r.Answers.GetValueOrDefault(q.Id).Score / points;
        var answered = results.Where(r => r.Answers.ContainsKey(q.Id)).ToList();
        if (answered.Count == 0)
            return new QuestionStatDto(q.Number, q.Topic, q.Text, decimal.Round(points, 2), false, 0, 0, 0, null, 0, null, codes);

        var success = decimal.Round(answered.Average(Ratio) * 100, 1);
        var zero = Pct(answered.Count(r => r.Answers[q.Id].Score <= 0), answered.Count);
        // 5.1 Açık uçlu puan dağılımı.
        var bins = new (string Label, Func<decimal, bool> In)[]
        {
            ("0", x => x <= 0), ("%1–25", x => x > 0 && x <= 0.25m), ("%26–50", x => x > 0.25m && x <= 0.5m),
            ("%51–75", x => x > 0.5m && x <= 0.75m), ("%76–99", x => x > 0.75m && x < 1), ("Tam puan", x => x >= 1)
        }.Select(b => { var c = answered.Count(r => b.In(Ratio(r))); return new ScoreBinDto(b.Label, c, Pct(c, answered.Count)); }).ToList();
        decimal? discrimination = groupSize == 0 ? null : decimal.Round(
            ranked.Take(groupSize).Average(Ratio) - ranked.TakeLast(groupSize).Average(Ratio), 2);
        decimal? difficulty = enough ? decimal.Round(answered.Average(Ratio), 2) : null;
        return new QuestionStatDto(q.Number, q.Topic, q.Text, decimal.Round(points, 2), false,
            success, 100 - success, zero, null, 0, discrimination, codes, null, bins,
            difficulty, DifficultyLevel(difficulty), DiscriminationLevel(discrimination));
    }

    /// <summary>
    /// 5.1 Güvenirlik. Soru puanları (doğru/yanlış 0-1 ya da alınan puan) üzerinden Cronbach alfa:
    /// α = k/(k-1) · (1 - Σ soru varyansı / toplam puan varyansı). Yalnız doğru/yanlış puanlanan (çoktan seçmeli)
    /// sınavda bu KR-20'ye eşittir.
    /// </summary>
    private static ReliabilityDto Reliability(Exam exam, List<ExamQuestion> questions, Dictionary<int, decimal> points, List<StudentRow> results)
    {
        var method = exam.Format == ExamFormat.MultipleChoice ? "KR-20" : "Cronbach alfa";
        var rows = results.Where(r => r.Answers.Count > 0).ToList();
        var items = questions.Where(q => points[q.Number] > 0).ToList();
        if (items.Count < 2 || rows.Count < 2)
            return new ReliabilityDto(method, null, items.Count, rows.Count, "Hesaplanamadı (en az 2 soru ve 2 öğrenci gerekir).");

        static double Var(IReadOnlyList<double> xs)
        {
            var mean = xs.Average();
            return xs.Sum(x => (x - mean) * (x - mean)) / xs.Count;
        }
        var matrix = rows.Select(r => items.Select(q => (double)(exam.Format == ExamFormat.MultipleChoice
            ? (r.Answers.GetValueOrDefault(q.Id).Score > 0 ? 1 : 0)
            : r.Answers.GetValueOrDefault(q.Id).Score)).ToArray()).ToList();
        var totalVar = Var(matrix.Select(x => x.Sum()).ToList());
        if (totalVar == 0)
            return new ReliabilityDto(method, null, items.Count, rows.Count, "Hesaplanamadı (bütün öğrencilerin puanı aynı).");
        var itemVar = Enumerable.Range(0, items.Count).Sum(i => Var(matrix.Select(x => x[i]).ToList()));
        var k = items.Count;
        var alpha = decimal.Round((decimal)(k / (k - 1.0) * (1 - itemVar / totalVar)), 2);
        var text = alpha >= 0.8m ? "Yüksek" : alpha >= 0.7m ? "Yeterli" : alpha >= 0.6m ? "Sınırda" : "Düşük";
        return new ReliabilityDto(method, alpha, k, rows.Count, text);
    }

    private record StudentRow(decimal Score, Dictionary<Guid, (string? GivenOption, decimal Score)> Answers,
        Guid StudentId = default, string StudentNo = "", string FullName = "");

    // ---------- Yapay zeka isteği ----------

    private record AnalysisContent(string Summary, List<AnalysisFinding> Findings, List<string> Recommendations,
        List<Improvements.AiSuggestion>? Suggestions = null);

    private record AnalysisFinding(string Title, string Detail, List<string> OutcomeCodes, List<int> QuestionNumbers);

    private const string AnalysisSystemPrompt =
        """
        Sen deneyimli bir ölçme ve değerlendirme uzmanısın. Bir üniversite sınavının istatistiklerini
        öğretim üyesi için yorumluyorsun. Amaç, öğrencilerin hangi öğrenme çıktısında (kazanımda) ve
        hangi konuda eksik kaldığını, bunun hangi sorulardan anlaşıldığını açıkça göstermek ve
        öğretim üyesine somut öneriler vermek. Yalnızca verilen istatistiklere dayan; verilerde olmayan
        bir sayı ya da oran yazma. Tüm metinleri Türkçe ve sade yaz.
        """;

    private static string BuildAnalysisPrompt(string stats) =>
        $"""
        <istatistikler>
        {stats}
        </istatistikler>

        Alanların anlamı: oranlar yüzde (0-100); successRate kazanım/konu başarısı; studentsBelowThresholdRate
        o kazanımda %50'nin altında kalan öğrenci oranı; wrongRate/blankRate soru bazında yanlış/boş oranı;
        discrimination ayırt edicilik (0.30 üstü iyi, 0.20 altı zayıf, negatif sorunlu); mostCommonWrongOption
        en çok seçilen yanlış şık.

        Şunları yaz:
        - summary: sınavın genel durumunu anlatan 2-4 cümle (ortalama, başarı oranı, öne çıkan sorun).
        - findings: önem sırasına göre 3-6 bulgu. Her bulguda kazanım kodunu, konuyu, öğrenci oranını ve soru
          numaralarını birlikte ver. Örnek biçim: "ÖÇ2 (Koşullu olasılık hesaplar) kazanımında öğrencilerin
          %62'si 4, 7 ve 9. soruları yanlış yaptı; en sık seçilen yanlış şık B." Zayıf kazanım ve konuların
          yanında, ayırt ediciliği düşük ya da negatif sorular ve boş bırakma oranı yüksek sorular da bulgu
          olabilir. outcomeCodes ve questionNumbers alanlarına bulgunun dayandığı kodları ve soruları yaz.
        - recommendations: öğretim üyesi için 3-5 somut öneri (hangi konu tekrar edilmeli, hangi soru
          gözden geçirilmeli vb.).
        - suggestions: recommendations'daki her öneri için gerekçeli kayıt. Her öneri ilgili soru, oran ve çıktıyla
          gerekçelendirilir; soru ya da oran vermediğin öneri kabul edilmez. Alanlar: action (öneri metni), rationale
          (hangi sayıya dayandığı), outcomeCode (ilgili çıktı kodu; sorular bir çıktıya bağlıysa boş bırakma),
          questionNumbers (ilgili sorular, en az bir), rateKind (dayandığın oranın türü), citedRate (o oranın
          istatistiklerdeki değeri, aynen), option (rateKind wrongOption ise şık harfi, değilse boş), topic (rateKind
          topicSuccess ise konu adı, değilse boş). rateKind değerleri:
            outcomeSuccess  → outcomeCode çıktısının successRate değeri
            belowThreshold  → outcomeCode çıktısının studentsBelowThresholdRate değeri
            questionCorrect / questionWrong / questionBlank → ilk sorunun correctRate / wrongRate / blankRate değeri
            wrongOption     → ilk soruda option şıkkını seçenlerin oranı (optionRates; çoğu zaman mostCommonWrongOption)
            topicSuccess    → topics içindeki topic konusunun successRate değeri
          Örnek: "Öğrencilerin çoğu 7. soruda aynı yanlış seçeneği işaretledi" önerisi için rateKind wrongOption,
          questionNumbers [7], option "B", citedRate o şıkkın oranı.
        """;

    private static readonly string AnalysisSchema = JsonSerializer.Serialize(new
    {
        type = "object",
        additionalProperties = false,
        required = new[] { "summary", "findings", "recommendations", "suggestions" },
        properties = new
        {
            summary = new { type = "string" },
            findings = new
            {
                type = "array",
                items = new
                {
                    type = "object",
                    additionalProperties = false,
                    required = new[] { "title", "detail", "outcomeCodes", "questionNumbers" },
                    properties = new
                    {
                        title = new { type = "string" },
                        detail = new { type = "string" },
                        outcomeCodes = new { type = "array", items = new { type = "string" } },
                        questionNumbers = new { type = "array", items = new { type = "integer" } }
                    }
                }
            },
            recommendations = new { type = "array", items = new { type = "string" } },
            suggestions = new
            {
                type = "array",
                items = new
                {
                    type = "object",
                    additionalProperties = false,
                    required = new[] { "action", "rationale", "outcomeCode", "questionNumbers", "rateKind", "citedRate", "option", "topic" },
                    properties = new
                    {
                        action = new { type = "string" },
                        rationale = new { type = "string" },
                        outcomeCode = new { type = "string" },
                        questionNumbers = new { type = "array", items = new { type = "integer" } },
                        rateKind = new { type = "string", @enum = Improvements.RateKinds.All },
                        citedRate = new { type = "number" },
                        option = new { type = "string" },
                        topic = new { type = "string" }
                    }
                }
            }
        }
    });
}
