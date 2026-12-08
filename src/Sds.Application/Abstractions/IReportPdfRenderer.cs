using Sds.Application.Reports;

namespace Sds.Application.Abstractions;

/// <summary>Sınav analiz raporunu grafikli PDF'e dönüştürür.</summary>
public interface IReportPdfRenderer
{
    /// <param name="header">6.2 Rapor üst bilgisi (yıl, dönem, bölüm, ders, öğretim elemanı, sınav türü, rapor tarihi).</param>
    byte[] Render(ExamReportDto report, ReportHeaderDto? header = null);
}
