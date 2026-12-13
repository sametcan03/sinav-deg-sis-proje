using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class Ders : TemelVarlik, IYumusakSilinebilir
{
    public string Kod { get; set; } = string.Empty;
    public string Ad { get; set; } = string.Empty;

    public Guid AkademikDonemId { get; set; }
    public AkademikDonem AkademikDonem { get; set; } = null!;

    /// <summary>Programdaki yarıyılı (1-12).</summary>
    public int? Yariyil { get; set; }

    /// <summary>Ulusal kredi.</summary>
    public decimal? Kredi { get; set; }

    /// <summary>AKTS (ECTS).</summary>
    public decimal? Akts { get; set; }

    /// <summary>Dönem notunda ara sınavın (vize) yüzde ağırlığı; kalanı final (ya da bütünleme) sınavınındır.</summary>
    public int VizeAgirligi { get; set; } = 40;

    /// <summary>
    /// Değerlendirme planı (jsonb): bileşen türü ve yüzde ağırlığı, ör. [{"type":"Vize","weight":30},{"type":"Proje","weight":20},{"type":"Final","weight":50}].
    /// Bütünleme plana girmez, finalin yerine sayılır. Boşsa plan vize + final (<see cref="MidtermWeight"/>).
    /// </summary>
    public string? DegerlendirmePlani { get; set; }

    /// <summary>
    /// Sorumlu öğretim elemanı izin verdiyse bölümün Bölüm Başkanlığı dersin içeriğini (sınav, not, rapor) görür.
    /// İzin yokken Bölüm Başkanlığı yalnız dersin tanımını ve atamalarını görür.
    /// </summary>
    public bool BaskanGorebilir { get; set; }

    public Guid BolumId { get; set; }
    public Bolum Bolum { get; set; } = null!;

    public bool SilindiMi { get; set; }
    public DateTime? SilinmeZamani { get; set; }
    public Guid? SilenKullaniciId { get; set; }

    public ICollection<DersOgretimElemani> OgretimElemanlari { get; set; } = new List<DersOgretimElemani>();
    public ICollection<Sinav> Sinavlar { get; set; } = new List<Sinav>();
}
