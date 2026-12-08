using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>Sınav sonuçları ve optik kayıtların (elle) eşleştirilmesi.</summary>
public class ResultService(
    IAppDbContext db, ExamAccess access, GradingService grading, OpticalImportService optical, GradingRulesService rules)
{
    // ---------- Sonuçlar ----------

    public async Task<List<ExamResultDto>> ListAsync(Guid examId, CancellationToken ct)
    {
        var exam = await access.GetVisibleAsync(examId, ct);
        var policy = await rules.ForCourseAsync(exam.CourseId, ct);
        var canceledIds = await CanceledQuestionIdsAsync(exam, ct);
        // Karma sınavda doğru/yanlış/boş yalnız çoktan seçmeli kısımda sayılır; açık uçlu sorunun "şıkkı" yoktur.
        var openIds = exam.Format == ExamFormat.Mixed
            ? (await db.ExamQuestions.AsNoTracking().Where(q => q.ExamId == examId).Select(q => new { q.Id, q.Number }).ToListAsync(ct))
                .Where(q => ExamRules.IsOpenQuestion(exam, q.Number)).Select(q => q.Id).ToHashSet()
            : [];

        var rows = await db.ExamResults.AsNoTracking()
            .Where(r => r.ExamId == examId)
            .Select(r => new
            {
                r.Id, r.StudentId, r.Student.StudentNo, r.Student.FullName, r.Booklet, r.RawScore, r.FinalScore, r.Attendance,
                Adjustment = r.Adjustments.Sum(a => (decimal?)a.Amount) ?? 0,
                Answers = r.Answers.Select(a => new { a.ExamQuestionId, a.GivenOption, a.Score }).ToList()
            })
            .OrderBy(r => r.StudentNo)
            .ToListAsync(ct);

        return rows.Select(r =>
        {
            var counted = r.Answers.Where(a => !canceledIds.Contains(a.ExamQuestionId) && !openIds.Contains(a.ExamQuestionId)).ToList();
            var correct = counted.Count(a => a.Score > 0);
            var blank = counted.Count(a => a.GivenOption is null);
            var present = r.Attendance == AttendanceStatus.Present;
            return new ExamResultDto(r.Id, r.StudentId, r.StudentNo, r.FullName, r.Booklet,
                correct, counted.Count - correct - blank, blank, r.RawScore, r.FinalScore,
                r.Attendance.ToString(), present ? r.Adjustment : 0,
                present && r.FinalScore is { } score ? policy.Letter(score, exam.MaxScore) : null);
        }).ToList();
    }

    public async Task<ExamResultDetailDto> GetAsync(Guid examId, Guid resultId, CancellationToken ct)
    {
        var exam = await access.GetVisibleAsync(examId, ct);
        var list = await ListAsync(examId, ct);
        var result = list.FirstOrDefault(r => r.Id == resultId)
            ?? throw new NotFoundException("Sonuç bulunamadı.");

        var keys = await grading.LoadKeysAsync(exam, ct);
        var canceled = GradingService.CanceledQuestions(keys.Values);
        var correctByQuestion = result.Booklet is { } b && keys.TryGetValue(b, out var key)
            ? key.CorrectByQuestion()
            : new Dictionary<int, string>();

        var answers = await db.ExamAnswers.AsNoTracking()
            .Where(a => a.ExamResultId == resultId)
            .Select(a => new { a.ExamQuestion.Number, a.GivenOption, a.Score })
            .OrderBy(a => a.Number)
            .ToListAsync(ct);

        return new ExamResultDetailDto(result, answers.Select(a => new ExamAnswerDto(
            a.Number, a.GivenOption, correctByQuestion.GetValueOrDefault(a.Number, ""),
            !canceled.Contains(a.Number) && a.Score > 0, canceled.Contains(a.Number), a.Score)).ToList());
    }

    public async Task<GradingSummaryDto> RegradeAsync(Guid examId, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        ExamRules.EnsureGradable(exam);
        return await grading.GradeAsync(exam, ct);
    }

    // ---------- Optik kayıtlar ----------

    public async Task<List<OpticalRecordDto>> ListRecordsAsync(Guid examId, MatchStatus? status, CancellationToken ct)
    {
        await access.GetVisibleAsync(examId, ct);
        var query = db.OpticalRecords.AsNoTracking().Where(r => r.ExamId == examId);
        if (status is { } s)
            query = query.Where(r => r.MatchStatus == s);

        return await query.OrderBy(r => r.RowNumber)
            .Select(r => new OpticalRecordDto(
                r.Id, r.RowNumber, r.RawStudentNo, r.RawFullName, r.Booklet, r.RawAnswers,
                r.MatchStatus.ToString(), r.SuggestedStudentId,
                db.Students.Where(s => s.Id == r.SuggestedStudentId).Select(s => s.StudentNo).FirstOrDefault(),
                db.Students.Where(s => s.Id == r.SuggestedStudentId).Select(s => s.FullName).FirstOrDefault(),
                r.Note))
            .ToListAsync(ct);
    }

    /// <summary>Okunamayan ya da hatalı kaydı bir öğrenciyle eşleştirir veya puanlamadan çıkarır; ardından yeniden puanlar.</summary>
    public async Task<OpticalRecordDto> MatchRecordAsync(Guid examId, Guid recordId, OpticalRecordMatchRequest request, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        ExamRules.EnsureGradable(exam);
        var record = await db.OpticalRecords.FirstOrDefaultAsync(r => r.Id == recordId && r.ExamId == examId, ct)
            ?? throw new NotFoundException("Optik kayıt bulunamadı.");

        if (request.Ignore)
        {
            record.MatchStatus = MatchStatus.Ignored;
            record.SuggestedStudentId = null;
            record.Note = "Puanlamadan çıkarıldı.";
        }
        else
        {
            var studentNo = request.StudentNo?.Trim() ?? string.Empty;
            if (!OpticalImportService.IsValidStudentNo(studentNo))
                throw new BadRequestException("Geçerli bir öğrenci numarası girilmeli (en fazla 20 harf/rakam).");

            var student = await db.Students.FirstOrDefaultAsync(s => s.StudentNo == studentNo, ct);
            if (student is null)
            {
                var name = request.FullName?.Trim() is { Length: > 0 } n ? n : record.RawFullName;
                student = new Student { StudentNo = studentNo, FullName = name.Length > 0 ? name : "(ad okunamadı)" };
                db.Students.Add(student);
            }

            var taken = await db.OpticalRecords.AnyAsync(r => r.ExamId == examId && r.Id != recordId
                && r.SuggestedStudentId == student.Id
                && (r.MatchStatus == MatchStatus.AutoMatched || r.MatchStatus == MatchStatus.ManuallyMatched), ct);
            if (taken)
                throw new ConflictException("Bu öğrenci sınavda başka bir optik kayıtla zaten eşleşmiş.");

            // Sınıf listesi kullanılıyorsa listede olmayan öğrenci listeye eklenir (sınava başka şubeden girmiş olabilir).
            var hasRoster = await db.ExamStudents.AnyAsync(x => x.ExamId == examId, ct);
            if (hasRoster && !await db.ExamStudents.AnyAsync(x => x.ExamId == examId && x.StudentId == student.Id, ct))
                db.ExamStudents.Add(new ExamStudent { ExamId = examId, StudentId = student.Id });

            record.MatchStatus = MatchStatus.ManuallyMatched;
            record.SuggestedStudentId = student.Id;
            record.Note = "Elle eşleştirildi.";
        }

        await db.SaveChangesAsync(ct);
        await grading.GradeAsync(exam, ct);
        return (await ListRecordsAsync(examId, null, ct)).First(r => r.Id == recordId);
    }

    /// <summary>Elle yapılan eşleştirmeyi ya da puanlamadan çıkarmayı geri alır; kayıt yeniden otomatik eşleştirilir.</summary>
    public async Task<OpticalRecordDto> ResetRecordAsync(Guid examId, Guid recordId, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        ExamRules.EnsureGradable(exam);
        var record = await db.OpticalRecords.FirstOrDefaultAsync(r => r.Id == recordId && r.ExamId == examId, ct)
            ?? throw new NotFoundException("Optik kayıt bulunamadı.");

        record.MatchStatus = MatchStatus.Unmatched;
        record.SuggestedStudentId = null;
        await db.SaveChangesAsync(ct);
        await optical.MatchAsync(exam, ct);
        await grading.GradeAsync(exam, ct);
        return (await ListRecordsAsync(examId, null, ct)).First(r => r.Id == recordId);
    }

    private async Task<HashSet<Guid>> CanceledQuestionIdsAsync(Exam exam, CancellationToken ct)
    {
        var canceled = GradingService.CanceledQuestions((await grading.LoadKeysAsync(exam, ct)).Values);
        return (await db.ExamQuestions.AsNoTracking()
                .Where(q => q.ExamId == exam.Id && canceled.Contains(q.Number))
                .Select(q => q.Id)
                .ToListAsync(ct))
            .ToHashSet();
    }
}
