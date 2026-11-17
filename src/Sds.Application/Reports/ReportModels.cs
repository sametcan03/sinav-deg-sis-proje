namespace Sds.Application.Reports;

/// <summary>
/// Sınav analiz raporu. Yüzdeler 0-100 arasıdır. İptal edilen sorular ve sınava girmeyenler oranlara katılmaz.
/// Açık uçlu sınavda soru "doğru oranı", alınan puanın soru puanına oranıdır.
/// Kazanım eşleştirmesi olarak reddedilmemiş (onaylı + bekleyen) eşleştirmeler kullanılır.
/// </summary>
public record ExamReportDto(
    ExamInfoDto Exam,
    ScoreSummaryDto Summary,
    List<HistogramBinDto> ScoreDistribution,
    List<QuestionStatDto> Questions,
    List<OutcomeStatDto> Outcomes,
    List<TopicStatDto> Topics,
    List<string> Warnings,
    AiAnalysisDto? AiAnalysis,
    List<LetterCountDto>? LetterDistribution = null,
    OutcomeTotalsDto? OutcomeTotals = null);

/// <summary>
/// Çıktı genelinde toplam (4.2): çok çıktılı soruların puanı paylaştırıldığı için çıktılara dağıtılan puan,
/// eşleştirilmiş soruların puanına eşittir (çift sayım yok). OverallSuccess bu puan üzerinden genel başarıdır.
/// </summary>
public record OutcomeTotalsDto(decimal MappedPoints, decimal AttributedPoints, decimal? OverallSuccess);

public record LetterCountDto(string Letter, int Count);

/// <param name="StudentCount">Sınava giren (puanlanan) öğrenci sayısı.</param>
/// <param name="AbsentCount">Sınıf listesinde olup sınava girmeyen öğrenci sayısı.</param>
public record ExamInfoDto(
    Guid Id, string CourseCode, string CourseName, string Name, DateOnly ExamDate, string Type, string Status,
    int QuestionCount, decimal MaxScore, int StudentCount,
    string Format = "MultipleChoice", int AbsentCount = 0, string? AcademicYear = null,
    string? DepartmentName = null, string? FacultyName = null);

public record ScoreSummaryDto(
    decimal Mean, decimal Median, decimal StdDev, decimal Min, decimal Max,
    decimal SuccessRate, decimal PassThreshold);

public record HistogramBinDto(decimal From, decimal To, int Count);

/// <param name="Discrimination">Ayırt edicilik: üst %27 ile alt %27 grubun doğru oranı farkı (-1..1). 0.30 üstü iyi kabul edilir.</param>
public record QuestionStatDto(
    int Number, string? Topic, string? Text, decimal MaxPoints, bool Canceled,
    decimal CorrectRate, decimal WrongRate, decimal BlankRate,
    string? MostCommonWrongOption, decimal MostCommonWrongRate,
    decimal? Discrimination, List<string> OutcomeCodes);

/// <param name="SuccessRate">Kazanıma bağlı sorulardan alınan puanın, alınabilecek puana oranı.</param>
/// <param name="StudentsBelowThresholdRate">Bu kazanımda başarısı %50'nin altında kalan öğrenci oranı.</param>
/// <param name="Level">Yetersiz (&lt;50), Gelişmeli (50-70), Yeterli (≥70) ya da Ölçülmedi.</param>
public record OutcomeStatDto(
    Guid OutcomeId, int Number, string Code, string Description,
    List<int> QuestionNumbers, decimal? SuccessRate, decimal? StudentsBelowThresholdRate,
    string Level, List<WeakQuestionDto> WeakestQuestions, decimal Points = 0);

public record WeakQuestionDto(int Number, string? Topic, decimal WrongOrBlankRate);

public record TopicStatDto(string Topic, List<int> QuestionNumbers, decimal SuccessRate);

public record AiAnalysisDto(
    string Summary, List<AiFindingDto> Findings, List<string> Recommendations, string Model, DateTime CreatedAt);

public record AiFindingDto(string Title, string Detail, List<string> OutcomeCodes, List<int> QuestionNumbers);

/// <summary>Öğrenci × soru puan tablosu (Excel analiz formunun "Liste" sayfası). Sınava girmeyenler dahil değildir.</summary>
public record ExamScoreSheetDto(List<int> QuestionNumbers, List<decimal> QuestionMaxPoints, List<StudentScoreRowDto> Students);

/// <param name="QuestionScores">Soru sırasına göre alınan puan; soru bazında puan yoksa null.</param>
public record StudentScoreRowDto(string StudentNo, string FullName, decimal Score, string Letter, List<decimal?> QuestionScores);
