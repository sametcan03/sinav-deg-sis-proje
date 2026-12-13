using Sds.Application.Organization;

namespace Sds.Web.Models;

public record BolumlerGorunumModeli(List<BolumDto> Bolumler, List<FakulteDto> Fakulteler, Guid? FakulteId);

public record BolumDuzenlemeGorunumModeli(BolumDto Bolum, List<FakulteDto> Fakulteler);
