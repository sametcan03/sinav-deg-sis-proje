using Sds.Application.Reports;

namespace Sds.Web.Models;

/// <param name="DuzenlemeAgirliklariYetkisi">Ağırlık ders ayarıdır: açık dönemde yalnızca dersin sorumlu öğretim elemanı değiştirir.</param>
public record DonemSayfaGorunumModeli(DonemRaporDto Rapor, bool DuzenlemeAgirliklariYetkisi);
