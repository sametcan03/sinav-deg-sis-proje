namespace Sds.Application.Reports;

/// <summary>
/// Dönem (ders) değerlendirmesi: vize ve final (girdiyse bütünleme) puanlarından ağırlıklı başarı notu ve harf notu.
/// </summary>
public record DonemRaporDto(
    DonemDersDto Ders,
    List<DonemSinavDto> Sinavlar,
    DonemOzetDto Ozet,
    List<DonemOgrenciDto> Ogrenciler,
    List<HarfSayiDto> HarfDagilimi,
    List<HistogramKutuDto> AgirlikliDagilim,
    List<DonemCiktiDto> Ciktilar,
    List<string> Uyarilar,
    int KurallarSurumu = 0);

public record DonemDersDto(
    Guid Id, string Kod, string Ad, string AkademikYil, string Donem, string BolumAdi, string FakulteAdi,
    int VizeAgirligi, decimal FinalAgirligi, List<PlanOgeDto>? Plan = null);

/// <summary>Değerlendirme planı bileşeni: tür (Midterm, Final, Project, ...) ve yüzde ağırlık.</summary>
public record PlanOgeDto(string Tur, decimal Agirlik, int Sayi = 1, int? GrupIciAgirlik = null);

/// <param name="Tur">Midterm, Final ya da Makeup.</param>
/// <param name="GecmeOrani">Sınav bazında geçme notunu (100 üzerinden) alanların oranı.</param>
public record DonemSinavDto(
    Guid Id, string Tur, string Ad, DateOnly SinavTarihi, string Bicim, decimal EnFazlaPuan,
    int OgrenciSayisi, int DevamsizSayi, decimal Ortalama, decimal EnAz, decimal EnFazla, decimal Medyan, decimal StdSapmaDev, decimal GecmeOrani);

/// <param name="BasariOrani">Dönem sonunda başarılı (geçer harf notu) öğrenci oranı.</param>
public record DonemOzetDto(
    int OgrenciSayisi, decimal AgirlikliOrtalama, decimal AgirlikliEnAz, decimal AgirlikliEnFazla, decimal AgirlikliMedyan,
    decimal AgirlikliStdSapmaDev, int GecenSayi, int BasarisizSayi, decimal BasariOrani, decimal EnAzFinalPuani);

/// <param name="Vize">Vize puanı (100 üzerinden); girmediyse null.</param>
/// <param name="Bilesenler">Plandaki öteki bileşenlerin puanı (Project, Homework, ...), 100 üzerinden.</param>
/// <param name="FinalKullanilan">Ağırlıklı nota katılan sınav: Final, Makeup ya da (ikisine de girmediyse) null.</param>
public record DonemOgrenciDto(
    Guid OgrenciId, string OgrenciNo, string TamAd,
    decimal? Vize, string? VizeHarfi, decimal? Final, string? FinalHarfi, decimal? Butunleme, string? ButunlemeHarfi,
    string? FinalKullanilan, decimal Agirlikli, string Harf, bool Gecen, string? Not,
    Dictionary<string, decimal?>? Bilesenler = null);

public record DonemCiktiDto(string SinavTuru, string Kod, string Aciklama, decimal? BasariOrani, string Duzey);
