using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>
/// Açık uçlu (klasik) sınav notları. Excel'de OGRENCINO ve SINAVNOTU sütunları beklenir; isteğe bağlı
/// S1..Sn sütunlarıyla soru bazında puan verilirse kazanım analizi de yapılabilir (toplam bu sütunlardan
/// hesaplanır). Not hücresi boş ya da "G" olan öğrenci sınava girmemiş sayılır. Yeni dosya öncekinin yerini alır.
/// </summary>
public class OpenEndedScoreService(
    IAppDbContext db, ICurrentUser currentUser, ExamAccess access, ISpreadsheetReader reader, GradingService grading)
{
    public static readonly string[] ScoreColumns = ["SINAVNOTU", "SINAV NOTU", "NOT", "PUAN", "TOPLAM", "TOPLAMPUAN"];
    private static readonly HashSet<string> AbsentMarks = ["G", "GIRMEDI", "GR", "DZ", "DEVAMSIZ", "-"];

    public Task<OpenEndedImportResultDto> ImportAsync(
        Guid examId, string fileName, string contentType, byte[] data, CancellationToken ct) =>
        ImportAsync(examId, fileName, contentType, data, null, ct);

    /// <summary>
    /// Not dosyası. Açık uçlu sınavda bütün sorular (ya da toplam), karma sınavda yalnız açık uçlu soruların S sütunları.
    /// Dosya girilmiş notları değiştiriyorsa (ya da dosyada olmayan öğrencinin notunu siliyorsa) gerekçe zorunlu;
    /// her değişiklik eski/yeni değerle kayda geçer.
    /// </summary>
    public async Task<OpenEndedImportResultDto> ImportAsync(
        Guid examId, string fileName, string contentType, byte[] data, string? reason, CancellationToken ct)
    {
        var exam = await LoadExamAsync(examId, ct, allowMixed: true);
        var mixed = exam.Format == ExamFormat.Mixed;
        var questions = (await db.ExamQuestions.Where(q => q.ExamId == examId).OrderBy(q => q.Number).ToListAsync(ct))
            .Where(q => ExamRules.IsOpenQuestion(exam, q.Number)).ToList();

        var table = SheetTable.Read(reader, fileName, data, ClassListService.StudentNoColumns);
        var noCol = table.Column(ClassListService.StudentNoColumns);
        var nameCol = table.Column(ClassListService.FullNameColumns);
        var totalCol = mixed ? null : table.Column(ScoreColumns);
        var questionCols = questions.ToDictionary(q => q.Number, q => table.Column($"S{q.Number}", $"SORU{q.Number}", $"SORU {q.Number}"));
        var perQuestion = questionCols.Values.Any(c => c is not null);
        if (mixed && !perQuestion)
            throw new BadRequestException(
                $"Karma sınavda açık uçlu soruların puanları S sütunlarıyla verilir ({string.Join(", ", questions.Select(q => $"S{q.Number}"))}).");
        if (totalCol is null && !perQuestion)
            throw new BadRequestException("Dosyada not sütunu (SINAVNOTU) ya da soru sütunları (S1, S2, ...) olmalı.");

        var warnings = new List<string>();
        if (perQuestion && questionCols.Values.Any(c => c is null))
            warnings.Add($"Soru sütunlarından bazıları yok ({string.Join(", ", questionCols.Where(c => c.Value is null).Select(c => $"S{c.Key}"))}); bu sorular 0 sayıldı.");

        var rows = new Dictionary<string, (string Name, decimal? Total, Dictionary<int, decimal>? Scores)>();
        foreach (var (row, cells) in table.DataRows())
        {
            var no = SheetTable.Cell(cells, noCol);
            if (!OpticalImportService.IsValidStudentNo(no))
            {
                warnings.Add($"Satır {row}: öğrenci numarası geçersiz ({no}), atlandı.");
                continue;
            }
            var name = SheetTable.Cell(cells, nameCol);
            if (!TryReadRow(exam, questions, cells, totalCol, perQuestion ? questionCols : null, out var total, out var scores, out var error))
            {
                warnings.Add($"Satır {row} ({no}): {error}");
                continue;
            }
            if (!rows.TryAdd(no, (name, total, scores)))
                warnings.Add($"Satır {row}: {no} numarası tekrar ediyor; ilk satır kullanıldı.");
        }
        if (rows.Count == 0)
            throw new BadRequestException("Dosyada geçerli öğrenci satırı bulunamadı.");

        // Önceki not dosyası kaldırılır.
        db.ExamFiles.RemoveRange(await db.ExamFiles.Where(f => f.ExamId == examId && f.Kind == FileKind.OpenEndedScores).ToListAsync(ct));
        db.ExamFiles.Add(new ExamFile
        {
            ExamId = examId,
            Kind = FileKind.OpenEndedScores,
            OriginalFileName = Path.GetFileName(fileName).Truncate(255),
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType.Truncate(100),
            SizeBytes = data.Length,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(data)),
            UploadedByUserId = currentUser.UserId ?? throw new UnauthorizedException(),
            Content = new ExamFileContent { Data = data }
        });

        var numbers = rows.Keys.ToList();
        var students = await db.Students.Where(s => numbers.Contains(s.StudentNo)).ToDictionaryAsync(s => s.StudentNo, ct);
        var roster = (await db.ExamStudents.Where(s => s.ExamId == examId).Select(s => s.StudentId).ToListAsync(ct)).ToHashSet();
        var results = await db.ExamResults.Include(r => r.Answers).Where(r => r.ExamId == examId).ToDictionaryAsync(r => r.StudentId, ct);

        // 3.4: dosya girilmiş notları değiştiriyor mu? (veriye dokunmadan önce, gerekçe denetimi için)
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var openIds = questions.Select(q => q.Id).ToHashSet();
        var changes = new List<ScoreChange>();
        void Compare(ExamResult r, decimal? total, Dictionary<int, decimal>? scores)
        {
            var old = r.Answers.Where(a => openIds.Contains(a.ExamQuestionId)).ToDictionary(a => a.ExamQuestionId, a => a.Score);
            if (old.Count > 0)
            {
                foreach (var q in questions)
                {
                    decimal? before = old.TryGetValue(q.Id, out var o) ? o : null;
                    decimal? after = total is null && scores is null ? null : scores?.GetValueOrDefault(q.Number);
                    if (scores is null && total is not null)
                        after = before; // yalnız toplam verildi: soru puanı ayrıca kıyaslanmaz, toplam kıyaslanır
                    if (before != after)
                        changes.Add(ScoreGridService.Change(examId, r.StudentId, q.Number, before, after, reason, userId));
                }
            }
            if (!mixed && r.Attendance == AttendanceStatus.Present && r.RawScore is { } was
                && (old.Count == 0 || (scores is null && total is not null)) && was != total)
                changes.Add(ScoreGridService.Change(examId, r.StudentId, null, was, total, reason, userId));
        }
        foreach (var (no, (_, total, scores)) in rows)
            if (students.TryGetValue(no, out var st) && results.TryGetValue(st.Id, out var existing))
                Compare(existing, total, scores);
        var fileIds = rows.Keys.Where(students.ContainsKey).Select(no => students[no].Id).ToHashSet();
        foreach (var stale in results.Values.Where(r => !fileIds.Contains(r.StudentId)))
            Compare(stale, null, null);
        ScoreGridService.EnsureReason(changes.Count, reason);

        int created = 0, graded = 0, absent = 0;
        var inFile = new HashSet<Guid>();
        foreach (var (no, (name, total, scores)) in rows)
        {
            if (!students.TryGetValue(no, out var student))
            {
                student = new Student { StudentNo = no, FullName = name.Length > 0 ? name.Truncate(200) : "(ad yok)" };
                db.Students.Add(student);
                students[no] = student;
                created++;
            }
            if (roster.Count > 0 && roster.Add(student.Id))
            {
                db.ExamStudents.Add(new ExamStudent { ExamId = examId, StudentId = student.Id });
                warnings.Add($"{no} {student.FullName} sınıf listesinde yoktu; listeye eklendi.");
            }
            inFile.Add(student.Id);

            if (!results.TryGetValue(student.Id, out var result))
            {
                result = new ExamResult { ExamId = examId, StudentId = student.Id };
                db.ExamResults.Add(result);
                results[student.Id] = result;
            }
            if (mixed)
                ApplyOpenPart(result, questions, total is null ? null : scores);
            else
                Apply(result, questions, total, scores);
            if (total is null) absent++; else graded++;
        }

        // Dosyada olmayanların notu silinir (sınıf listesindeyse devamsız sonuç kalır). Karma sınavda yalnız açık uçlu kısım.
        foreach (var stale in results.Values.Where(r => !inFile.Contains(r.StudentId)))
        {
            if (mixed)
                ApplyOpenPart(stale, questions, null);
            else if (roster.Contains(stale.StudentId))
                Apply(stale, questions, null, null);
            else
                db.ExamResults.Remove(stale);
        }

        db.ScoreChanges.AddRange(changes);
        await db.SaveChangesAsync(ct);
        await grading.GradeAsync(exam, ct);
        if (!perQuestion)
            warnings.Add("Soru bazında puan (S1, S2, ...) olmadığı için kazanım analizi yapılamaz; yalnızca toplam notlar kullanılır.");
        return new OpenEndedImportResultDto(Path.GetFileName(fileName), rows.Count, graded, absent, created, perQuestion, warnings);
    }

    /// <summary>Bir öğrencinin notunu elle girer ya da değiştirir (RawScore null: sınava girmedi).</summary>
    public async Task SetScoreAsync(Guid examId, Guid studentId, OpenEndedScoreRequest request, CancellationToken ct)
    {
        var exam = await LoadExamAsync(examId, ct);
        var questions = await db.ExamQuestions.Where(q => q.ExamId == examId).OrderBy(q => q.Number).ToListAsync(ct);
        var result = await db.ExamResults.Include(r => r.Answers)
            .FirstOrDefaultAsync(r => r.ExamId == examId && r.StudentId == studentId, ct);
        if (result is null)
        {
            if (!await db.ExamStudents.AnyAsync(s => s.ExamId == examId && s.StudentId == studentId, ct))
                throw new NotFoundException("Öğrenci bu sınavın listesinde değil.");
            result = new ExamResult { ExamId = examId, StudentId = studentId };
            db.ExamResults.Add(result);
        }

        Dictionary<int, decimal>? scores = null;
        var total = request.RawScore;
        if (request.QuestionScores is { Count: > 0 } qs)
        {
            if (qs.Count != questions.Count)
                throw new BadRequestException($"{questions.Count} sorunun puanı girilmeli.");
            scores = new Dictionary<int, decimal>();
            for (var i = 0; i < questions.Count; i++)
            {
                var value = qs[i] ?? 0;
                if (value < 0 || value > questions[i].MaxPoints)
                    throw new BadRequestException($"{questions[i].Number}. soru en fazla {questions[i].MaxPoints:0.##} puan olabilir.");
                scores[questions[i].Number] = value;
            }
            total = scores.Values.Sum();
        }
        if (total is { } t && (t < 0 || t > exam.MaxScore || decimal.Round(t, 2) != t))
            throw new BadRequestException($"Not 0 ile {exam.MaxScore:0.##} arasında, en fazla 2 ondalık olmalı.");

        // 3.4: girilmiş notun değişikliği gerekçesiyle kayıt altına alınır.
        var old = result.Attendance == AttendanceStatus.Present ? result.RawScore : null;
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        if (old is not null && old != total)
        {
            ScoreGridService.EnsureReason(1, reason);
            db.ScoreChanges.Add(new ScoreChange
            {
                ExamId = examId, StudentId = studentId, OldScore = old, NewScore = total, Reason = reason,
                ChangedByUserId = currentUser.UserId ?? throw new UnauthorizedException()
            });
        }

        Apply(result, questions, total, scores);
        await db.SaveChangesAsync(ct);
        await grading.GradeAsync(exam, ct);
    }

    private async Task<Exam> LoadExamAsync(Guid examId, CancellationToken ct, bool allowMixed = false)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        if (!(exam.Format == ExamFormat.OpenEnded || (allowMixed && exam.Format == ExamFormat.Mixed)))
            throw new BadRequestException(allowMixed
                ? "Not dosyası açık uçlu ve karma sınavlara yüklenir; çoktan seçmelide optik dosya kullanılır."
                : "Toplam not yalnızca açık uçlu sınavda girilir; karma sınavda puan tablosunu kullanın.");
        ExamRules.EnsureGradable(exam);
        return exam;
    }

    /// <summary>Karma sınavın açık uçlu kısmı: yalnız bu soruların puanları değişir; toplamı puanlama hesaplar.</summary>
    private void ApplyOpenPart(ExamResult result, List<ExamQuestion> openQuestions, Dictionary<int, decimal>? scores)
    {
        var ids = openQuestions.Select(q => q.Id).ToHashSet();
        foreach (var a in result.Answers.Where(a => ids.Contains(a.ExamQuestionId)).ToList())
        {
            db.ExamAnswers.Remove(a);
            result.Answers.Remove(a);
        }
        if (scores is null)
            return;
        foreach (var q in openQuestions)
            result.Answers.Add(new ExamAnswer { ExamResultId = result.Id, ExamQuestionId = q.Id, Score = scores.GetValueOrDefault(q.Number) });
    }

    private void Apply(ExamResult result, List<ExamQuestion> questions, decimal? total, Dictionary<int, decimal>? scores)
    {
        db.ExamAnswers.RemoveRange(result.Answers.ToList());
        result.Answers.Clear();
        result.Booklet = null;
        result.OpticalRecordId = null;
        if (total is null)
        {
            result.Attendance = AttendanceStatus.Absent;
            result.RawScore = null;
            result.FinalScore = null;
            return;
        }

        result.Attendance = AttendanceStatus.Present;
        result.RawScore = decimal.Round(total.Value, 2);
        if (scores is null)
            return;
        foreach (var q in questions)
            result.Answers.Add(new ExamAnswer { ExamResultId = result.Id, ExamQuestionId = q.Id, Score = scores.GetValueOrDefault(q.Number) });
    }

    private static bool TryReadRow(
        Exam exam, List<ExamQuestion> questions, IReadOnlyList<string> cells, int? totalCol,
        Dictionary<int, int?>? questionCols, out decimal? total, out Dictionary<int, decimal>? scores, out string error)
    {
        total = null;
        scores = null;
        error = "";

        var totalText = SheetTable.Cell(cells, totalCol);
        if (AbsentMarks.Contains(SheetTable.Normalize(totalText)) && totalText.Length > 0)
            return true;

        if (questionCols is not null)
        {
            var values = new Dictionary<int, decimal>();
            var any = false;
            foreach (var q in questions)
            {
                if (!SheetTable.TryParseScore(SheetTable.Cell(cells, questionCols[q.Number]), out var v))
                {
                    error = $"S{q.Number} sayı değil.";
                    return false;
                }
                if (v is { } value)
                {
                    any = true;
                    if (value < 0 || value > q.MaxPoints)
                    {
                        error = $"S{q.Number} en fazla {q.MaxPoints:0.##} puan olabilir ({value}).";
                        return false;
                    }
                }
                values[q.Number] = v ?? 0;
            }
            if (any)
            {
                scores = values;
                total = values.Values.Sum();
                return true;
            }
        }

        if (!SheetTable.TryParseScore(totalText, out var parsed))
        {
            error = $"not sayı değil ({totalText}).";
            return false;
        }
        if (parsed is { } p && (p < 0 || p > exam.MaxScore))
        {
            error = $"not 0 ile {exam.MaxScore:0.##} arasında olmalı ({p}).";
            return false;
        }
        total = parsed is { } r ? decimal.Round(r, 2) : null;
        return true;
    }
}
