using Sds.Core.Common;

namespace Sds.Core.Entities;

/// <summary>Sınav sonuçları için yapay zekanın ürettiği yorum (JSON). Her üretim yeni bir kayıttır; raporda en yenisi gösterilir.</summary>
public class SinavAnalizi : TemelVarlik
{
    public Guid SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;

    public string Icerik { get; set; } = string.Empty;
    public string AiModeli { get; set; } = string.Empty;
    public Guid OlusturanKullaniciId { get; set; }
}
