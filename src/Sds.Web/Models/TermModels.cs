using Sds.Application.Reports;

namespace Sds.Web.Models;

public record TermPageViewModel(TermReportDto Report, bool CanManage);
