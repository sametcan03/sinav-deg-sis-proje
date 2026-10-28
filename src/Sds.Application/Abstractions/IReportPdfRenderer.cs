using Sds.Application.Reports;

namespace Sds.Application.Abstractions;

/// <summary>Sınav analiz raporunu grafikli PDF'e dönüştürür.</summary>
public interface IReportPdfRenderer
{
    byte[] Render(ExamReportDto report);
}
