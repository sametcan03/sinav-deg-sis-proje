using Sds.Core.Enums;

namespace Sds.Core.Entities;

/// <summary>Öğretim elemanının derse ataması ve görevi (sorumlu ya da yardımcı).</summary>
public class DersOgretimElemani
{
    public Guid DersId { get; set; }
    public Ders Ders { get; set; } = null!;

    public Guid KullaniciId { get; set; }
    public Kullanici Kullanici { get; set; } = null!;

    public DersRolu Rol { get; set; } = DersRolu.Sorumlu;
}
