using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Reports;

namespace Sds.Application.Abstractions;

/// <summary>Kurumsal form başlığı: logo, kurum adı ve doküman kontrol bilgileri.</summary>
/// <param name="Report">6.2 Rapor üst bilgisi; verilirse formun genel bilgilerine eklenir.</param>
public record ExcelFormUstBilgisi(
    string Organizasyon, byte[]? Logo = null, string? BelgeNo = null, string? RevizyonTarihi = null, string? RevizyonNo = null,
    RaporUstBilgiDto? Rapor = null);

/// <summary>Sınav ve dönem sonuçlarını Excel (.xlsx) dosyasına dönüştürür.</summary>
public interface IExcelDisaAktarici
{
    /// <summary>OGRENCINO, ADSOYAD, SINAVNOTU sütunları (açık uçlu not dosyası biçiminde, tekrar yüklenebilir) ve ayrıntılar.</summary>
    byte[] SinavPuanlari(SinavDto sinav, List<SinavSonucDto> sonuclar);

    /// <summary>Sınav Başarısı Analiz ve Değerlendirme Formu: Analiz, Liste ve öğrenme çıktıları sayfaları.</summary>
    byte[] SinavAnalizi(ExcelFormUstBilgisi ustBilgi, SinavRaporDto rapor, SinavPuanSayfaDto sayfa);

    /// <summary>Dönem analizi: Kurs Özeti, Öğrenci Puanları, Sınav İstatistikleri, Öğrenme Çıktıları.</summary>
    byte[] DonemAnalizi(ExcelFormUstBilgisi ustBilgi, DonemRaporDto rapor);
}
