using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Organization;
using Sds.Application.Outcomes;
using Sds.Application.Terms;
using Sds.Application.Users;
using Sds.Core.Enums;

namespace Sds.Web.Models;

/// <param name="YonetmeYetkisi">Ders içeriğini (sınav, not) değiştirebilir: derse atanmış öğretim elemanı, açık dönem.</param>
/// <param name="IdareYetkisi">Dersin tanımını ve atamalarını değiştirebilir: bölümün Bölüm Başkanlığı, açık dönem.</param>
/// <param name="SorumluMi">Ders ayarlarını (öğrenme çıktıları, ağırlık) ve yardımcıları yönetir: sorumlu öğretim elemanı, açık dönem.</param>
/// <param name="Engeller">Sınav türü → henüz açılamama nedeni (ör. final için "önce vize tamamlanmalı").</param>
public record DersAyrintiGorunumModeli(
    DersDto Ders, bool YonetmeYetkisi, bool IdareYetkisi, bool SorumluMi, List<OgrenmeCiktiDto> Ciktilar, List<SinavDto> Sinavlar,
    List<OgretimElemaniAdayDto> AtanabilirOgretimElemanlari, Dictionary<string, string>? Engeller = null,
    List<Sds.Application.Reports.DonemSutunDto>? Gecmis = null, List<Sds.Application.Reports.DonemOgrenciDto>? Ogrenciler = null,
    bool IcerikGorunur = true);

/// <param name="Donemler">Seçilebilecek dönemler: açık dönemler (düzenlemede dersin kendi dönemi de).</param>
public record DersFormGorunumModeli(
    DersDto? Ders, List<BolumDto> Bolumler, List<AkademikDonemDto> Donemler, DersIstegi? Gonderilen = null)
{
    public string Kod => Gonderilen?.Kod ?? Ders?.Kod ?? "";
    public string Ad => Gonderilen?.Ad ?? Ders?.Ad ?? "";
    public Guid? AkademikDonemId => Gonderilen?.AkademikDonemId ?? Ders?.AkademikDonemId ?? Donemler.FirstOrDefault()?.Id;
    public Guid? BolumId => Gonderilen?.BolumId ?? Ders?.BolumId;
    /// <summary>Yeni derste boş: dönemin not kurallarındaki varsayılan kullanılır.</summary>
    public int? VizeAgirligi => Gonderilen?.VizeAgirligi ?? Ders?.VizeAgirligi;
    public int? Yariyil => Gonderilen?.Yariyil ?? Ders?.Yariyil;
    public decimal? Kredi => Gonderilen?.Kredi ?? Ders?.Kredi;
    public decimal? Akts => Gonderilen?.Akts ?? Ders?.Akts;
}

public record CiktiDuzenlemeGorunumModeli(Guid DersId, string DersBasligi, OgrenmeCiktiDto Cikti);

/// <param name="Sekme">"inbox" (onayıma düşenler) ya da "mine" (taleplerim).</param>
public record OnaylarSayfaGorunumModeli(
    List<Sds.Application.Approvals.OnayIstekDto> GelenKutusu, List<Sds.Application.Approvals.OnayIstekDto> Benim,
    bool KararVermeYetkisi, string Sekme);
