namespace Sds.Application.Reports;

/// <summary>
/// Sınav analiz raporu. Yüzdeler 0-100 arasıdır. İptal edilen sorular oranlara katılmaz.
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
    AiAnalysisDto? AiAnalysis);

public record ExamInfoDto(
    Guid Id, string CourseCode, string CourseName, string Name, DateOnly ExamDate, string Type, string Status,
    int QuestionCount, decimal MaxScore, int StudentCount);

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
    string Level, List<WeakQuestionDto> WeakestQuestions);

public record WeakQuestionDto(int Number, string? Topic, decimal WrongOrBlankRate);

public record TopicStatDto(string Topic, List<int> QuestionNumbers, decimal SuccessRate);

public record AiAnalysisDto(
    string Summary, List<AiFindingDto> Findings, List<string> Recommendations, string Model, DateTime CreatedAt);

public record AiFindingDto(string Title, string Detail, List<string> OutcomeCodes, List<int> QuestionNumbers);
