using Sds.Application.Reports;

namespace Sds.Web.Models;

/// <param name="CanEditWeights">Ağırlık ders ayarıdır: açık dönemde yalnızca dersin sorumlu öğretim elemanı değiştirir.</param>
/// <param name="Failures">Devamsızlık / imza eksikliği nedeniyle kaldı işaretleri.</param>
public record DonemSayfaGorunumModeli(DonemRaporDto Rapor, bool DuzenlemeAgirliklariYetkisi, List<Sds.Application.Courses.DersBasarisizlikDto>? Basarisizliklar = null);
