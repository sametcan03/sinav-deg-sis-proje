using Sds.Core.Common;

namespace Sds.Core.Entities;

/// <summary>
/// İyileştirme önerisi ya da önlem (6.1, 7.3). Yapay zekâ önerisi (Source=Ai) ilgili çıktı, soru ve orana dayanır ve
/// sınav istatistikleriyle karşılaştırılarak doğrulanır. Öğretim elemanı kabul eder, düzenler, reddeder ya da kendi
/// değerlendirmesini (Source=Instructor) yazar. Kabul edilen/düzenlenen/kendi yazdığı kayıt MÜDEK önlemidir;
/// BaselineRate o andaki çıktı başarısıdır, sonraki dönemdeki etkisi buna göre ölçülür.
/// </summary>
public class IyilestirmeIslemi : TemelVarlik
{
    public Guid SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;
    public Guid DersId { get; set; }

    /// <summary>Ai ya da Instructor.</summary>
    public string Kaynak { get; set; } = "Ai";

    /// <summary>Proposed, Accepted, Edited, Rejected, Own.</summary>
    public string Durum { get; set; } = "Proposed";

    public string Metin { get; set; } = string.Empty;
    public string? AsilMetin { get; set; }
    public string? Dayanak { get; set; }

    /// <summary>Dayandığı çıktı numarası (ÖÇn); yoksa null.</summary>
    public int? CiktiNumarasi { get; set; }

    /// <summary>Dayandığı sorular, virgülle.</summary>
    public string SoruNumaralari { get; set; } = string.Empty;

    /// <summary>Önerinin dayandığını söylediği oran (%).</summary>
    public decimal? BelirtilenOran { get; set; }

    /// <summary>Belirtilen oranın türü (outcomeSuccess, belowThreshold, questionCorrect, questionWrong, questionBlank,
    /// wrongOption, topicSuccess); eski kayıtlarda null.</summary>
    public string? OranCesiti { get; set; }

    /// <summary>wrongOption'da şık, topicSuccess'te konu.</summary>
    public string? OranAyrintisi { get; set; }

    /// <summary>İstatistikteki gerçek oran (türüne göre çıktı/konu başarısı, soru ya da şık oranı).</summary>
    public decimal? TabanOrani { get; set; }

    public bool Tutarli { get; set; } = true;
    public string? DogrulamaNotu { get; set; }

    public string? KararNotu { get; set; }
    public Guid? KararVerenKullaniciId { get; set; }
    public DateTime? KararZamani { get; set; }
    public string? AiModeli { get; set; }
    public Guid OlusturanKullaniciId { get; set; }
}
