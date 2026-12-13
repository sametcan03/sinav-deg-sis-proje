using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

/// <summary>
/// Onay talebi: talep eden kullanıcı bir işlemi (ders açma, optik form değişikliği) yetkiliye gönderir.
/// Yetkili onaylarsa işlem talep içeriğiyle (Payload, JSON) uygulanır; reddederse gerekçe yazılır.
/// </summary>
public class OnayIstegi : TemelVarlik
{
    public OnayCesiti Cesit { get; set; }
    public OnayDurumu Durum { get; set; } = OnayDurumu.Bekleyen;

    public Guid IsteyenKullaniciId { get; set; }
    public Kullanici IsteyenKullanici { get; set; } = null!;

    /// <summary>Ders talebinde onaylayacak Bölüm Başkanlığının bölümü.</summary>
    public Guid? BolumId { get; set; }

    /// <summary>Optik form talebinde onaylayacak Dekanlığın fakültesi.</summary>
    public Guid? FakulteId { get; set; }

    /// <summary>Değiştirilmek istenen kayıt (ör. optik şablon); yeni kayıt talebinde null.</summary>
    public Guid? HedefId { get; set; }

    public string Baslik { get; set; } = string.Empty;
    public string Yuk { get; set; } = "{}";
    public string? IstekNotu { get; set; }

    public Guid? KararVerenKullaniciId { get; set; }
    public DateTime? KararZamani { get; set; }
    public string? RetGerekcesi { get; set; }

    /// <summary>Onayla oluşan/değişen kayıt (ör. açılan ders).</summary>
    public Guid? SonucId { get; set; }
}
