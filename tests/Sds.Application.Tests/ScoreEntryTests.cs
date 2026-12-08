using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.Infrastructure.Spreadsheets;

namespace Sds.Application.Tests;

/// <summary>
/// 3.4 Açık uçlu puanlar: her öğrenciye soru soru puan; girilmiş bir notun her değişikliği (ekrandan, tek tek ya da
/// Excel'den yeniden yükleyerek) gerekçe ister ve eski/yeni değer, kullanıcı, tarih, gerekçeyle saklanır.
/// </summary>
public class ScoreEntryTests
{
    private readonly TestOrg _org = new();
    private readonly Course _course;

    public ScoreEntryTests()
    {
        _course = _org.Course(_org.Cs, null, _org.CsTeacher);
        _org.As(_org.CsTeacher);
    }

    private GradingService Grading => new(_org.Db);
    private OpenEndedScoreService OpenEnded => new(_org.Db, _org.Current, _org.Access, new ClosedXmlSpreadsheetReader(), Grading);
    private ScoreGridService Grid => new(_org.Db, _org.Current, _org.Access, Grading);

    private Exam NewExam(ExamFormat format, int questions, int? k = null)
    {
        var exam = new Exam
        {
            CourseId = _course.Id, Name = "Sınav", Type = ExamType.Midterm, Format = format, QuestionCount = questions,
            MultipleChoiceCount = k, MaxScore = questions * 10, BookletCount = 1, CreatedByUserId = _org.CsTeacher.Id
        };
        _org.Db.Exams.Add(exam);
        for (var n = 1; n <= questions; n++)
            _org.Db.ExamQuestions.Add(new ExamQuestion { ExamId = exam.Id, Number = n, MaxPoints = 10 });
        _org.Db.SaveChanges();
        return exam;
    }

    private static byte[] Xlsx(string[] header, params object?[][] rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Notlar");
        for (var c = 0; c < header.Length; c++)
            ws.Cell(1, c + 1).Value = header[c];
        for (var r = 0; r < rows.Length; r++)
            for (var c = 0; c < rows[r].Length; c++)
                ws.Cell(r + 2, c + 1).Value = rows[r][c] switch { null => "", string s => s, var v => Convert.ToDouble(v) };
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private ExamResult Result(Exam exam, string no) =>
        _org.Db.ExamResults.Include(r => r.Answers).AsNoTracking().Single(r => r.ExamId == exam.Id && r.Student.StudentNo == no);

    [Fact]
    public async Task Reimport_that_changes_scores_needs_reason_and_logs_each_change()
    {
        var exam = NewExam(ExamFormat.OpenEnded, 2);
        string[] h = ["OGRENCINO", "ADSOYAD", "S1", "S2"];
        await OpenEnded.ImportAsync(exam.Id, "n.xlsx", "", Xlsx(h, ["900000001", "Ali", 8, 6], ["900000002", "Veli", 5, 5]), null, default);
        Assert.Empty(_org.Db.ScoreChanges); // ilk yükleme

        // Aynı dosya tekrar: değişiklik yok, gerekçe gerekmez.
        await OpenEnded.ImportAsync(exam.Id, "n.xlsx", "", Xlsx(h, ["900000001", "Ali", 8, 6], ["900000002", "Veli", 5, 5]), null, default);

        // Ali'nin S2'si değişiyor, Veli dosyada yok (notu silinecek): gerekçesiz reddedilir, veri değişmez.
        var changed = Xlsx(h, ["900000001", "Ali", 8, 9]);
        var ex = await Assert.ThrowsAsync<BadRequestException>(() => OpenEnded.ImportAsync(exam.Id, "n.xlsx", "", changed, null, default));
        Assert.Contains("3 girilmiş puan değişiyor", ex.Message);
        Assert.Equal(14m, Result(exam, "900000001").RawScore);

        await OpenEnded.ImportAsync(exam.Id, "n.xlsx", "", changed, "İkinci okuma", default);
        Assert.Equal(17m, Result(exam, "900000001").RawScore);
        // Sınıf listesi yok: dosyada olmayanın sonucu kalkar (listede olsaydı "girmedi" kalırdı); silinen puanlar kayıtta.
        Assert.False(_org.Db.ExamResults.Any(r => r.ExamId == exam.Id && r.Student.StudentNo == "900000002"));
        var log = await Grid.HistoryAsync(exam.Id, default);
        Assert.Equal(3, log.Count);
        Assert.Contains(log, c => c.StudentNo == "900000001" && c.QuestionNumber == 2 && c.OldScore == 6 && c.NewScore == 9);
        Assert.Equal(2, log.Count(c => c.StudentNo == "900000002" && c.NewScore is null));
        Assert.All(log, c => Assert.Equal("İkinci okuma", c.Reason));
    }

    [Fact]
    public async Task Total_only_scores_are_logged_when_changed()
    {
        var exam = NewExam(ExamFormat.OpenEnded, 2);
        string[] h = ["OGRENCINO", "ADSOYAD", "SINAVNOTU"];
        await OpenEnded.ImportAsync(exam.Id, "n.xlsx", "", Xlsx(h, ["900000003", "Ayşe", 12]), null, default);
        var id = Result(exam, "900000003").StudentId;

        // Tek tek düzeltme (sihirbaz): gerekçesiz değiştirilemez.
        await Assert.ThrowsAsync<BadRequestException>(() =>
            OpenEnded.SetScoreAsync(exam.Id, id, new OpenEndedScoreRequest { RawScore = 15 }, default));
        await OpenEnded.SetScoreAsync(exam.Id, id, new OpenEndedScoreRequest { RawScore = 15, Reason = "Toplama hatası" }, default);

        // Toplamı girilmiş öğrenciye soru soru puan girmek de toplamı değiştirir (15 → 18).
        await Assert.ThrowsAsync<BadRequestException>(() => Grid.SaveAsync(exam.Id, new ScoreGridRequest
            { Rows = [new ScoreGridRowRequest { StudentId = id, Scores = [10, 8] }] }, default));
        await Grid.SaveAsync(exam.Id, new ScoreGridRequest
            { Rows = [new ScoreGridRowRequest { StudentId = id, Scores = [10, 8] }], Reason = "Soru bazında girildi" }, default);

        var log = await Grid.HistoryAsync(exam.Id, default);
        Assert.Equal([(15m, 18m), (12m, 15m)], log.Select(c => (c.OldScore!.Value, c.NewScore!.Value)));
        Assert.All(log, c => Assert.Null(c.QuestionNumber)); // toplam düzeyinde
        Assert.Equal(18m, Result(exam, "900000003").RawScore);
    }

    [Fact]
    public async Task Mixed_exam_open_part_is_imported_from_excel_and_optical_part_kept()
    {
        var exam = NewExam(ExamFormat.Mixed, 3, k: 1);
        var key = new AnswerKey { ExamId = exam.Id, Booklet = "A" };
        key.Items.Add(new AnswerKeyItem { AnswerKeyId = key.Id, Position = 1, CorrectOptions = "A" });
        _org.Db.AnswerKeys.Add(key);
        var st = new Student { StudentNo = "900000004", FullName = "Can" };
        _org.Db.Students.Add(st);
        _org.Db.OpticalRecords.Add(new OpticalRecord
        {
            ExamId = exam.Id, RowNumber = 1, Booklet = "A", RawAnswers = "A", MatchStatus = MatchStatus.AutoMatched, SuggestedStudentId = st.Id
        });
        await _org.Db.SaveChangesAsync();
        await Grading.GradeAsync(exam, default);

        // Karmada toplam sütunu yetmez; açık uçlu soruların S sütunları gerekir.
        await Assert.ThrowsAsync<BadRequestException>(() => OpenEnded.ImportAsync(exam.Id, "n.xlsx", "",
            Xlsx(["OGRENCINO", "SINAVNOTU"], ["900000004", 20]), null, default));

        await OpenEnded.ImportAsync(exam.Id, "n.xlsx", "", Xlsx(["OGRENCINO", "S2", "S3"], ["900000004", 7, 5]), null, default);
        Assert.Equal(22m, Result(exam, "900000004").RawScore); // optik 10 + açık uçlu 12

        await Assert.ThrowsAsync<BadRequestException>(() => OpenEnded.ImportAsync(exam.Id, "n.xlsx", "",
            Xlsx(["OGRENCINO", "S2", "S3"], ["900000004", 9, 5]), "", default));
        await OpenEnded.ImportAsync(exam.Id, "n.xlsx", "", Xlsx(["OGRENCINO", "S2", "S3"], ["900000004", 9, 5]), "Yeniden okundu", default);
        var r = Result(exam, "900000004");
        Assert.Equal(24m, r.RawScore);
        Assert.Equal("A", r.Answers.Single(a => a.GivenOption is not null).GivenOption); // optik cevap korunur
        Assert.Single(await Grid.HistoryAsync(exam.Id, default));
        // Karmada toplam not tek tek girilmez (puan tablosu kullanılır).
        await Assert.ThrowsAsync<BadRequestException>(() =>
            OpenEnded.SetScoreAsync(exam.Id, st.Id, new OpenEndedScoreRequest { RawScore = 20, Reason = "deneme" }, default));
    }
}
