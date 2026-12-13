using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class PuanDuzeltmesi : TemelVarlik
{
    public Guid SinavSonucId { get; set; }
    public SinavSonucu SinavSonucu { get; set; } = null!;

    public DuzeltmeCesiti Cesit { get; set; }
    public decimal Miktar { get; set; }
    public string Gerekce { get; set; } = string.Empty;

    public Guid OlusturanKullaniciId { get; set; }
}
