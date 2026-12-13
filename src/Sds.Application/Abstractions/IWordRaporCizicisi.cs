using Sds.Application.Improvements;
using Sds.Application.Reports;

namespace Sds.Application.Abstractions;

/// <summary>7.1 Raporları Word (.docx) belgesine dönüştürür; değerler ekrandaki raporla aynıdır.</summary>
public interface IWordRaporCizicisi
{
    byte[] SinavRaporu(SinavRaporDto rapor, IReadOnlyList<IyilestirmeDto> iyilestirmeler, RaporUstBilgiDto? ustBilgi = null);

    byte[] DonemRaporu(DonemRaporDto rapor, RaporUstBilgiDto? ustBilgi = null);
}
