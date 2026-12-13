using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Mapping;
using Sds.Application.OpticalTemplates;
using Sds.Application.Outcomes;
using Sds.Application.Reports;

namespace Sds.Web.Models;

public record SihirbazAdimi(int Numara, string Baslik, bool Biten);

/// <summary>Sınav sihirbazının bir adımı. Yalnızca o adımın ihtiyaç duyduğu alanlar doludur.</summary>
public class SihirbazGorunumModeli
{
    public required SinavDto Sinav { get; init; }
    public required DersDto Ders { get; init; }
    public required int Adim { get; init; }
    public required List<SihirbazAdimi> Adimlar { get; init; }
    public bool CokluSecimMi => Sinav.Bicim == "CokluSecim";
    public bool Duzenlenebilir => Sinav.YonetmeYetkisi && Sinav.Durum is "Taslak" or "Tamamlanan";

    public SinifListesiDto? SinifListesi { get; init; }
    public SinifListesiDosyaDto? OptikDosya { get; init; }
    public OptikSablonDto? Sablon { get; init; }
    public List<OptikKayitDto> Kayitlar { get; init; } = [];
    public CevapAnahtarSayfaGorunumModeli? Anahtarlar { get; init; }
    public List<SinavSonucDto> Sonuclar { get; init; } = [];
    public PuanOzetDto? Ozet { get; init; }
    public List<PuanDuzeltmeDto> Duzeltmeler { get; init; } = [];

    /// <summary>Final/bütünlemede öğrencinin dönem harf notu (vize ile ağırlıklı).</summary>
    public Dictionary<Guid, string> DonemHarfleri { get; init; } = [];

    public SinavEslestirmeDto? Eslestirme { get; init; }
    public List<OgrenmeCiktiDto> Ciktilar { get; init; } = [];
    public SinavKagitDto? Kagit { get; init; }

    public string Url(int adim) => $"/Sihirbaz/Liste/{Sinav.Id}?adim={adim}";
}
