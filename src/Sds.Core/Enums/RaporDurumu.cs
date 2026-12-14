namespace Sds.Core.Enums;

/// <summary>
/// Dersin değerlendirme raporlarının Bölüm Başkanlığına gönderim durumu (yönerge §11). Raporlar oluşturuldukları anda
/// Bölüm Başkanlığına açılmaz; öğretim elemanı "Bölüm Başkanlığına Gönder" dedikten sonra görünür.
/// </summary>
public enum RaporDurumu
{
    /// <summary>Öğretim elemanı hazırlıyor; Bölüm Başkanlığı içeriği göremez.</summary>
    Taslak = 1,
    /// <summary>Bölüm Başkanlığına gönderildi; Bölüm Başkanlığı sınavları, notları ve raporları görür.</summary>
    Gonderildi = 2,
    /// <summary>Bölüm Başkanlığı düzeltme istedi; rapor öğretim elemanına döner, yeniden gönderilene kadar görünmez.</summary>
    RevizyonIstendi = 3
}
