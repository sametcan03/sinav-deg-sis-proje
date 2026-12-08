using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>Bir kitapçığın cevap anahtarı: sıraya göre doğru seçenekler ve her sıranın asıl soru numarası.</summary>
public record BookletKey(string Booklet, string[] CorrectByPosition, int[] QuestionByPosition)
{
    /// <summary>Asıl soru numarasına göre doğru seçenekler.</summary>
    public Dictionary<int, string> CorrectByQuestion() =>
        QuestionByPosition.Select((q, i) => (q, CorrectByPosition[i])).ToDictionary(x => x.q, x => x.Item2);
}

/// <summary>
/// Optik kayıtları cevap anahtarıyla karşılaştırıp puanlar.
/// - Doğru: işaretlenen seçenek anahtardaki doğru seçenek(ler)den biri. Boş bırakılan soru boş sayılır;
///   çoklu ve tanınmayan işaret yanlış sayılır. Yanlışlar doğruyu götürmez.
/// - İptal edilen soru (anahtarda boş): dinamik dağıtımda puanı kalan sorulara bölünür; sabit puanlı sınavda herkese tam puan verilir.
/// - Kitapçık sırası farklıysa cevaplar asıl (A kitapçığı) soru numarasına çevrilerek kaydedilir.
/// - Sınıf listesinde olup sınava girmeyen öğrenci devamsız (puansız) sonuç alır.
/// - Düzeltilmiş puan = ham puan + ek puanlar (bonus, proje); 0 ile sınavın toplam puanı arasında tutulur.
/// </summary>
public class GradingService(IAppDbContext db)
{
    public const string MultipleMark = "*";
    public const string InvalidMark = "?";

    private static readonly MatchStatus[] MatchedStatuses = [MatchStatus.AutoMatched, MatchStatus.ManuallyMatched];

    public static IEnumerable<string> Booklets(Exam exam) =>
        Enumerable.Range(0, exam.BookletCount).Select(i => ((char)('A' + i)).ToString());

    public async Task<Dictionary<string, BookletKey>> LoadKeysAsync(Exam exam, CancellationToken ct)
    {
        var keys = await db.AnswerKeys.AsNoTracking()
            .Where(k => k.ExamId == exam.Id)
            .Select(k => new { k.Booklet, Items = k.Items.OrderBy(i => i.Position).Select(i => i.CorrectOptions).ToList() })
            .ToListAsync(ct);
        var maps = (await db.BookletQuestionMaps.AsNoTracking()
                .Where(m => m.ExamId == exam.Id)
                .ToListAsync(ct))
            .ToLookup(m => m.Booklet);

        return keys.ToDictionary(k => k.Booklet, k =>
        {
            var map = maps[k.Booklet].ToDictionary(m => m.Position, m => m.QuestionNumber);
            var order = Enumerable.Range(1, k.Items.Count).Select(p => map.GetValueOrDefault(p, p)).ToArray();
            return new BookletKey(k.Booklet, k.Items.ToArray(), order);
        });
    }

    /// <summary>Herhangi bir kitapçığın anahtarında boş bırakılan (iptal edilen) asıl soru numaraları.</summary>
    public static HashSet<int> CanceledQuestions(IEnumerable<BookletKey> keys) =>
        keys.SelectMany(k => k.CorrectByPosition
                .Select((c, i) => (c, q: k.QuestionByPosition[i]))
                .Where(x => x.c.Length == 0)
                .Select(x => x.q))
            .ToHashSet();

    /// <summary>
    /// Sınavın sonuçlarını yeniden hesaplar ve kaydeder. Çoktan seçmelide eşleşmiş optik kayıtlar puanlanır;
    /// açık uçluda yüklenen notlar korunur. Her iki biçimde devamsızlar ve düzeltilmiş puanlar güncellenir.
    /// </summary>
    public async Task<GradingSummaryDto> GradeAsync(Exam exam, CancellationToken ct)
    {
        if (exam.Format == ExamFormat.OpenEnded)
        {
            var all = await db.ExamResults.Include(r => r.Answers).Where(r => r.ExamId == exam.Id)
                .ToDictionaryAsync(r => r.StudentId, ct);
            var present = all.Values.Where(r => r.Attendance == AttendanceStatus.Present).Select(r => r.StudentId).ToHashSet();
            await FinalizeAsync(exam, all, present, removeStale: false, ct);
            await db.SaveChangesAsync(ct);
            return new GradingSummaryDto(present.Count, 0, [], []);
        }

        var warnings = new List<string>();
        var questions = await db.ExamQuestions.AsNoTracking()
            .Where(q => q.ExamId == exam.Id)
            .ToDictionaryAsync(q => q.Number, ct);
        var keys = await LoadKeysAsync(exam, ct);
        var canceled = CanceledQuestions(keys.Values);
        if (keys.Count == 0)
            warnings.Add("Cevap anahtarı girilmemiş; puanlama yapılamadı.");

        var points = QuestionPoints(exam, questions.Values, canceled);
        // Karma sınavda açık uçlu soruların puanları ekrandan/Excel'den gelir; optik puanlama onlara dokunmaz.
        var openIds = questions.Values.Where(q => ExamRules.IsOpenQuestion(exam, q.Number)).Select(q => q.Id).ToHashSet();
        decimal OpenTotal(ExamResult r) => r.Answers.Where(a => openIds.Contains(a.ExamQuestionId)).Sum(a => a.Score);

        var records = await db.OpticalRecords.AsNoTracking()
            .Where(r => r.ExamId == exam.Id && MatchedStatuses.Contains(r.MatchStatus) && r.SuggestedStudentId != null)
            .OrderBy(r => r.RowNumber)
            .ToListAsync(ct);

        var results = await db.ExamResults
            .Include(r => r.Answers)
            .Where(r => r.ExamId == exam.Id)
            .ToDictionaryAsync(r => r.StudentId, ct);

        var graded = new HashSet<Guid>();
        var skipped = 0;
        foreach (var record in records)
        {
            var studentId = record.SuggestedStudentId!.Value;
            if (!results.TryGetValue(studentId, out var result))
            {
                result = new ExamResult { ExamId = exam.Id, StudentId = studentId };
                db.ExamResults.Add(result);
                results[studentId] = result;
            }
            graded.Add(studentId);

            // Sınava girmiş ama puanlanamayan öğrenci: sonuç puansız kalır (devamsız sayılmaz).
            var booklet = record.Booklet ?? (exam.BookletCount == 1 ? "A" : null);
            if (keys.Count == 0 || booklet is null || !keys.TryGetValue(booklet, out var key))
            {
                if (keys.Count > 0)
                {
                    skipped++;
                    warnings.Add(booklet is null
                        ? $"Satır {record.RowNumber}: kitapçık okunamadı, puanlanmadı."
                        : $"Satır {record.RowNumber}: {booklet} kitapçığının cevap anahtarı yok, puanlanmadı.");
                }
                result.Attendance = AttendanceStatus.Present;
                result.Booklet = booklet;
                result.OpticalRecordId = record.Id;
                result.RawScore = null;
                result.FinalScore = null;
                db.ExamAnswers.RemoveRange(result.Answers.Where(a => !openIds.Contains(a.ExamQuestionId)));
                continue;
            }

            var answers = result.Answers.ToDictionary(a => a.ExamQuestionId);
            decimal total = 0;
            for (var position = 1; position <= key.CorrectByPosition.Length; position++)
            {
                var number = key.QuestionByPosition[position - 1];
                if (!questions.TryGetValue(number, out var question))
                    continue;

                var given = GivenOption(record.RawAnswers, position);
                var correct = key.CorrectByPosition[position - 1];
                var score = canceled.Contains(number) || (given is { Length: 1 } && correct.Contains(given))
                    ? points[number]
                    : 0m;
                total += score;

                if (!answers.TryGetValue(question.Id, out var answer))
                {
                    answer = new ExamAnswer { ExamResultId = result.Id, ExamQuestionId = question.Id };
                    result.Answers.Add(answer);
                    answers[question.Id] = answer;
                }
                answer.GivenOption = given;
                answer.Score = score;
            }

            result.Attendance = AttendanceStatus.Present;
            result.Booklet = booklet;
            result.OpticalRecordId = record.Id;
            result.RawScore = decimal.Round(total + OpenTotal(result), 2);
        }

        // Karma: optikte olmayıp açık uçlu puanı girilmiş öğrenci de sınava girmiş sayılır.
        if (exam.Format == ExamFormat.Mixed)
            foreach (var result in results.Values.Where(r => !graded.Contains(r.StudentId) && r.Answers.Any(a => openIds.Contains(a.ExamQuestionId))))
            {
                result.Attendance = AttendanceStatus.Present;
                result.RawScore = decimal.Round(OpenTotal(result), 2);
                graded.Add(result.StudentId);
            }

        await FinalizeAsync(exam, results, graded, removeStale: true, ct);

        // 3.5 Hangi anahtar sürümüyle puanlandığı sınava yazılır (kitapçık → sürüm).
        var versions = await Common.Versioning.LatestAsync(db, Common.Versioning.AnswerKey, exam.Id, ct);
        var tracked = await db.Exams.IgnoreQueryFilters().FirstAsync(e => e.Id == exam.Id, ct);
        tracked.AnswerKeyVersions = keys.Count == 0 ? null : System.Text.Json.JsonSerializer.Serialize(
            keys.Keys.Where(versions.ContainsKey).Order().ToDictionary(b => b, b => versions[b]));
        exam.AnswerKeyVersions = tracked.AnswerKeyVersions;
        await db.SaveChangesAsync(ct);
        return new GradingSummaryDto(keys.Count == 0 ? 0 : graded.Count - skipped, skipped, canceled.Order().ToList(), warnings);
    }

    /// <summary>Ek puan değiştiğinde yalnızca düzeltilmiş puanları yeniden hesaplar ve kaydeder.</summary>
    public async Task RecalculateFinalScoresAsync(Exam exam, CancellationToken ct)
    {
        var results = await db.ExamResults.Where(r => r.ExamId == exam.Id && r.Attendance == AttendanceStatus.Present)
            .ToListAsync(ct);
        await ApplyAdjustmentsAsync(exam, results, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Sınava girmeyenlerin sonuçları: sınıf listesindeyse devamsız yapılır, değilse (çoktan seçmelide) silinir.
    /// Listede olup sonucu olmayan öğrenciye devamsız sonuç eklenir. Ardından düzeltilmiş puanlar hesaplanır.
    /// </summary>
    private async Task FinalizeAsync(
        Exam exam, Dictionary<Guid, ExamResult> results, HashSet<Guid> attended, bool removeStale, CancellationToken ct)
    {
        var roster = (await db.ExamStudents.AsNoTracking().Where(s => s.ExamId == exam.Id).Select(s => s.StudentId)
            .ToListAsync(ct)).ToHashSet();

        foreach (var result in results.Values.Where(r => !attended.Contains(r.StudentId)).ToList())
        {
            if (roster.Contains(result.StudentId))
            {
                result.Attendance = AttendanceStatus.Absent;
                result.Booklet = null;
                result.OpticalRecordId = null;
                result.RawScore = null;
                result.FinalScore = null;
                db.ExamAnswers.RemoveRange(result.Answers);
            }
            else if (removeStale)
            {
                db.ExamResults.Remove(result);
                results.Remove(result.StudentId);
            }
        }

        foreach (var studentId in roster.Where(id => !results.ContainsKey(id)))
        {
            var absent = new ExamResult { ExamId = exam.Id, StudentId = studentId, Attendance = AttendanceStatus.Absent };
            db.ExamResults.Add(absent);
            results[studentId] = absent;
        }

        await ApplyAdjustmentsAsync(exam, results.Values.Where(r => attended.Contains(r.StudentId)).ToList(), ct);
    }

    private async Task ApplyAdjustmentsAsync(Exam exam, List<ExamResult> present, CancellationToken ct)
    {
        var adjustments = await db.ScoreAdjustments.AsNoTracking()
            .Where(a => a.ExamResult.ExamId == exam.Id)
            .GroupBy(a => a.ExamResultId)
            .Select(g => new { ResultId = g.Key, Total = g.Sum(a => a.Amount) })
            .ToDictionaryAsync(x => x.ResultId, x => x.Total, ct);

        foreach (var result in present)
            result.FinalScore = result.RawScore is { } raw
                ? Math.Clamp(raw + adjustments.GetValueOrDefault(result.Id), 0, exam.MaxScore)
                : null;
    }

    /// <summary>Asıl soru numarasına göre bir sorunun doğru cevap puanı (iptal edilenler dahil).</summary>
    public static Dictionary<int, decimal> QuestionPoints(Exam exam, IEnumerable<ExamQuestion> questions, HashSet<int> canceled)
    {
        var list = questions.ToList();
        // Karma sınavda soru puanları sabittir (açık uçlu soruların tavanı değişmesin): iptal edilen çoktan seçmeli
        // sorunun puanı yeniden dağıtılmaz, herkese tam verilir; sınavın toplamı korunur.
        if (!exam.DistributePointsDynamically || exam.Format == ExamFormat.Mixed)
            return list.ToDictionary(q => q.Number, q => q.MaxPoints);

        // Dinamik dağıtım: iptal edilen sorunun puanı kalan sorulara eşit bölünür.
        var valid = list.Count(q => !canceled.Contains(q.Number));
        return list.ToDictionary(q => q.Number, q =>
            valid == 0 ? exam.MaxScore / list.Count
            : canceled.Contains(q.Number) ? 0m
            : exam.MaxScore / valid);
    }

    /// <summary>Optik cevap dizisinden (bkz. OpticalLineParser) verilen cevap: harf, "*" (çoklu), "?" (tanınmayan) ya da null (boş).</summary>
    private static string? GivenOption(string rawAnswers, int position)
    {
        if (position > rawAnswers.Length)
            return null;
        return rawAnswers[position - 1] switch
        {
            OpticalTemplates.OpticalLineParser.BlankSymbol => null,
            OpticalTemplates.OpticalLineParser.MultipleSymbol => MultipleMark,
            OpticalTemplates.OpticalLineParser.InvalidSymbol => InvalidMark,
            var c => c.ToString()
        };
    }
}
