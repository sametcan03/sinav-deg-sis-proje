using Sds.Core.Common;

namespace Sds.Core.Entities;

public class Fakulte : TemelVarlik
{
    public string Ad { get; set; } = string.Empty;

    public ICollection<Bolum> Bolumler { get; set; } = new List<Bolum>();
}
