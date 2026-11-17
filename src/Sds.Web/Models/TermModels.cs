using Sds.Application.Reports;

namespace Sds.Web.Models;

/// <param name="CanEditWeights">Ağırlık ders ayarıdır: açık dönemde yalnızca dersin sorumlu öğretim elemanı değiştirir.</param>
public record TermPageViewModel(TermReportDto Report, bool CanEditWeights);
