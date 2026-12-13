using Sds.Core.Common;

namespace Sds.Core.Entities;

public class SinavSorusu : TemelVarlik
{
    public Guid SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;

    public int Numara { get; set; }
    public decimal EnFazlaSkorlar { get; set; }
    public string? Metin { get; set; }

    /// <summary>Sorunun konusu (ör. "Koşullu olasılık"). Yapay zeka önerir, öğretim üyesi düzeltebilir.</summary>
    public string? Konu { get; set; }
}
