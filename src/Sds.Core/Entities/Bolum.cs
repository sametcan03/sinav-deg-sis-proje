using Sds.Core.Common;

namespace Sds.Core.Entities;

public class Bolum : TemelVarlik
{
    public Guid FakulteId { get; set; }
    public Fakulte Fakulte { get; set; } = null!;

    public string Ad { get; set; } = string.Empty;
}
