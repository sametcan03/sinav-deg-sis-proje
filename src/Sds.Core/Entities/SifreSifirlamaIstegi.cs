using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class SifreSifirlamaIstegi : TemelVarlik
{
    public Guid KullaniciId { get; set; }
    public Kullanici Kullanici { get; set; } = null!;

    public SifirlamaIstekDurumu Durum { get; set; } = SifirlamaIstekDurumu.Bekleyen;

    public Guid? CozenKullaniciId { get; set; }
    public Kullanici? CozenKullanici { get; set; }
    public DateTime? CozumZamani { get; set; }
}
