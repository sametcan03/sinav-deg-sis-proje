using Sds.Application.Improvements;
using Sds.Application.Reports;

namespace Sds.Application.Abstractions;

/// <summary>7.1 Raporları Word (.docx) belgesine dönüştürür; değerler ekrandaki raporla aynıdır.</summary>
public interface IWordReportRenderer
{
    byte[] ExamReport(ExamReportDto report, IReadOnlyList<ImprovementDto> improvements, ReportHeaderDto? header = null);

    byte[] TermReport(TermReportDto report, ReportHeaderDto? header = null);
}
