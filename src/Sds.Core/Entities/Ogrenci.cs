using Sds.Core.Common;

namespace Sds.Core.Entities;

public class Ogrenci : TemelVarlik
{
    public string OgrenciNo { get; set; } = string.Empty;
    public string TamAd { get; set; } = string.Empty;
}
