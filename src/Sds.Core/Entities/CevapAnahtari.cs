using Sds.Core.Common;

namespace Sds.Core.Entities;

public class CevapAnahtari : TemelVarlik
{
    public Guid SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;

    public string Kitapcik { get; set; } = string.Empty;

    public ICollection<CevapAnahtarOgesi> Ogeler { get; set; } = new List<CevapAnahtarOgesi>();
}
