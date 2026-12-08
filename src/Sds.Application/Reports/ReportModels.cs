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
    OutcomeTotalsDto? OutcomeTotals = null,
    ReliabilityDto? Reliability = null);

/// <summary>
/// 5.1 Güvenirlik: çoktan seçmelide KR-20, puanlı (açık uçlu/karma) sınavda Cronbach alfa. 0,70 ve üstü yeterli kabul edilir.
/// Coefficient null: hesaplanamadı (en az 2 soru ve 2 öğrenci, puan varyansı gerekir).
/// </summary>
public record ReliabilityDto(string Method, decimal? Coefficient, int ItemCount, int StudentCount, string Interpretation);

/// <summary>Açık uçlu soruda puan aralığı: alınan puanın soru puanına oranına göre öğrenci sayısı.</summary>
public record ScoreBinDto(string Label, int Count, decimal Rate);

/// <summary>5.2 Çıktı başarısının hesabı: bir sorunun çıktıya katkısı.</summary>
/// <param name="Share">Sorunun puanından bu çıktıya düşen pay (%).</param>
/// <param name="AverageEarned">Öğrencilerin bu sorudan çıktıya taşıdığı ortalama puan.</param>
public record OutcomeContributionDto(int QuestionNumber, decimal QuestionPoints, decimal Share, decimal AttributedPoints,
    decimal AverageEarned, decimal SuccessRate);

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

/// <param name="Discrimination">Ayırt edicilik: üst %27 ile alt %27 grubun doğru oranı farkı (-1..1). 0.30 üstü iyi kabul edilir.
/// Yeterli veri yoksa (en az <see cref="ReportService.MinItemAnalysisStudents"/> öğrenci) null.</param>
/// <param name="Difficulty">5.1 Madde güçlük indeksi p (0..1): doğru cevaplayanların oranı; açık uçluda ortalama puan / soru puanı.
/// Yeterli veri yoksa null.</param>
/// <param name="DifficultyLevel">Çok zor, Zor, Orta, Kolay, Çok kolay; yeterli veri yoksa "Yetersiz veri".</param>
/// <param name="DiscriminationLevel">Çok iyi, İyi, Düzeltilmeli, Zayıf, Negatif; yeterli veri yoksa "Yetersiz veri".</param>
public record QuestionStatDto(
    int Number, string? Topic, string? Text, decimal MaxPoints, bool Canceled,
    decimal CorrectRate, decimal WrongRate, decimal BlankRate,
    string? MostCommonWrongOption, decimal MostCommonWrongRate,
    decimal? Discrimination, List<string> OutcomeCodes,
    Dictionary<string, decimal>? OptionRates = null, List<ScoreBinDto>? ScoreBins = null,
    decimal? Difficulty = null, string? DifficultyLevel = null, string? DiscriminationLevel = null);

/// <param name="SuccessRate">Kazanıma bağlı sorulardan alınan puanın, alınabilecek puana oranı.</param>
/// <param name="StudentsBelowThresholdRate">Bu kazanımda başarısı eşiğin (Threshold) altında kalan öğrenci oranı.</param>
/// <param name="Level">Yetersiz, Gelişmeli, Yeterli (eşikler Dekanlık not kurallarından); hiç soru yoksa "Ölçülmedi",
/// soru var ama değerlendirilebilecek sonuç yoksa "Yetersiz veri".</param>
/// <param name="StudentCount">5.2 İlişkili öğrenci sayısı: çıktının sorularında puanı değerlendirilen öğrenci.</param>
public record OutcomeStatDto(
    Guid OutcomeId, int Number, string Code, string Description,
    List<int> QuestionNumbers, decimal? SuccessRate, decimal? StudentsBelowThresholdRate,
    string Level, List<WeakQuestionDto> WeakestQuestions, decimal Points = 0,
    List<OutcomeContributionDto>? Contributions = null, decimal Threshold = 50, int StudentCount = 0);

public record WeakQuestionDto(int Number, string? Topic, decimal WrongOrBlankRate);

public record TopicStatDto(string Topic, List<int> QuestionNumbers, decimal SuccessRate);

public record AiAnalysisDto(
    string Summary, List<AiFindingDto> Findings, List<string> Recommendations, string Model, DateTime CreatedAt);

public record AiFindingDto(string Title, string Detail, List<string> OutcomeCodes, List<int> QuestionNumbers);

/// <summary>Öğrenci × soru puan tablosu (Excel analiz formunun "Liste" sayfası). Sınava girmeyenler dahil değildir.</summary>
public record ExamScoreSheetDto(List<int> QuestionNumbers, List<decimal> QuestionMaxPoints, List<StudentScoreRowDto> Students);

/// <param name="QuestionScores">Soru sırasına göre alınan puan; soru bazında puan yoksa null.</param>
public record StudentScoreRowDto(string StudentNo, string FullName, decimal Score, string Letter, List<decimal?> QuestionScores);

/// <summary>
/// 5.2 Öğrenci bazında çıktı başarısı ve 5.3 örnek kâğıtlar. Anonymized: toplu raporda öğrenci kimliği gizlenir
/// (numara ve ad yerine "Öğrenci 1, 2, ..."). Örnek kâğıtlar her zaman kimliksizdir.
/// </summary>
public record StudentAnalysisDto(Guid ExamId, bool Anonymized, List<string> OutcomeCodes, List<StudentOutcomeRowDto> Students,
    List<SamplePaperDto> Samples, decimal Threshold);

/// <param name="Rates">Çıktı kodu → bu öğrencinin çıktı başarısı (%); ölçülmediyse null.</param>
public record StudentOutcomeRowDto(string StudentNo, string FullName, decimal Score, Dictionary<string, decimal?> Rates, int WeakCount);

/// <param name="Band">Yüksek, Orta ya da Düşük başarı.</param>
public record SamplePaperDto(string Band, string Label, decimal Score, List<SampleAnswerDto> Answers);

/// <summary>5.3 Bir öğrencinin çıktı başarısı (sonuç sayfası). Level: eşiklere göre düzey; puanı yoksa "Yetersiz veri".</summary>
public record StudentOutcomeDto(string Code, string Description, decimal? SuccessRate, string Level);

public record SampleAnswerDto(int Number, string? Given, string? Correct, decimal Score, decimal MaxPoints);
