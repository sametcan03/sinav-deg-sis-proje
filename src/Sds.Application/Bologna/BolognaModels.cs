namespace Sds.Application.Bologna;

/// <summary>Bologna'dan alınan dosyadan (Excel/CSV) okunan bir ders ve öğrenme çıktıları.</summary>
public record BolognaDersi(string Kod, string Ad, int? Yariyil, decimal? Kredi, decimal? Akts, List<BolognaCiktisi> Ciktilar);

public record BolognaCiktisi(int Numara, string Aciklama);

/// <param name="Cesit">Added (yeni), Changed (açıklaması değişti), Removed (Bologna'da yok; silinmez), Versioned (soruya bağlı; yeni sürüm açılır, eski sınavlar eskisinde kalır).</param>
public record CiktiDegisiklikDto(int Numara, string Cesit, string? EskiAciklama, string? YeniAciklama, int BagliSoruSayisi);

/// <param name="Durum">New (dönemde yok, eklenecek), Changed (bilgisi ya da çıktısı değişti), Same (değişiklik yok).</param>
/// <param name="AlanDegisiklikleri">"Ad: Eski → Yeni" biçiminde değişen alanlar.</param>
public record DersDegisiklikDto(
    string Kod, string Ad, string Durum, Guid? DersId, List<string> AlanDegisiklikleri, List<CiktiDegisiklikDto> Ciktilar);

/// <summary>Bologna verisi ile dönemdeki derslerin karşılaştırması; onaylanınca uygulanır.</summary>
public record BolognaOnizlemeDto(
    Guid BolumId, Guid AkademikDonemId, List<DersDegisiklikDto> Dersler, List<string> Uyarilar)
{
    public int YeniSayi => Dersler.Count(c => c.Durum == "New");
    public int DegisenSayi => Dersler.Count(c => c.Durum == "Changed");
    public bool DegisikliklerVarMi => YeniSayi + DegisenSayi > 0;
}

/// <summary>Uygulama özeti.</summary>
/// <param name="CiktilarSurumlu">Soruya bağlı olduğu için yeni sürümü açılan çıktı sayısı.</param>
public record BolognaUygulamaSonucDto(int DerslerOlusturulan, int DerslerGuncellenen, int CiktilarEklenen, int CiktilarGuncellenen,
    int CiktilarSurumlu, List<string> Uyarilar);
