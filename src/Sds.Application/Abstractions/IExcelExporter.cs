using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Reports;

namespace Sds.Application.Abstractions;

/// <summary>Kurumsal form başlığı: logo, kurum adı ve doküman kontrol bilgileri.</summary>
/// <param name="Report">6.2 Rapor üst bilgisi; verilirse formun genel bilgilerine eklenir.</param>
public record ExcelFormHeader(
    string Organization, byte[]? Logo = null, string? DocumentNo = null, string? RevisionDate = null, string? RevisionNo = null,
    ReportHeaderDto? Report = null);

/// <summary>Sınav ve dönem sonuçlarını Excel (.xlsx) dosyasına dönüştürür.</summary>
public interface IExcelExporter
{
    /// <summary>OGRENCINO, ADSOYAD, SINAVNOTU sütunları (açık uçlu not dosyası biçiminde, tekrar yüklenebilir) ve ayrıntılar.</summary>
    byte[] ExamScores(ExamDto exam, List<ExamResultDto> results);

    /// <summary>Sınav Başarısı Analiz ve Değerlendirme Formu: Analiz, Liste ve öğrenme çıktıları sayfaları.</summary>
    byte[] ExamAnalysis(ExcelFormHeader header, ExamReportDto report, ExamScoreSheetDto sheet);

    /// <summary>Dönem analizi: Kurs Özeti, Öğrenci Puanları, Sınav İstatistikleri, Öğrenme Çıktıları.</summary>
    byte[] TermAnalysis(ExcelFormHeader header, TermReportDto report);
}
