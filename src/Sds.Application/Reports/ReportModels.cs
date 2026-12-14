namespace Sds.Application.Reports;

/// <summary>
/// Sınav analiz raporu. Yüzdeler 0-100 arasıdır. İptal edilen sorular ve sınava girmeyenler oranlara katılmaz.
/// Açık uçlu sınavda soru "doğru oranı", alınan puanın soru puanına oranıdır.
/// Kazanım eşleştirmesi olarak reddedilmemiş (onaylı + bekleyen) eşleştirmeler kullanılır.
/// </summary>
public record SinavRaporDto(
    SinavBilgiDto Sinav,
    PuanOzetDto Ozet,
    List<HistogramKutuDto> PuanDagilimi,
    List<SoruIstatistikDto> Sorular,
    List<CiktiIstatistikDto> Ciktilar,
    List<KonuIstatistikDto> Konular,
    List<string> Uyarilar,
    AiAnalizDto? AiAnalizi,
    List<HarfSayiDto>? HarfDagilimi = null,
    CiktiToplamlariDto? CiktiToplamlari = null,
    GuvenirlikDto? Guvenirlik = null,
    GenelDegerlendirmeDto? GenelDegerlendirme = null);

/// <summary>§10 Sınavın genel değerlendirmesi (öğretim elemanının metni; yapay zekâ yorumundan düzenlenebilir).</summary>
public record GenelDegerlendirmeDto(string Metin, DateTime? Zaman);

public class GenelDegerlendirmeIstegi
{
    /// <summary>Boş metin değerlendirmeyi kaldırır.</summary>
    [System.ComponentModel.DataAnnotations.MaxLength(8000, ErrorMessage = "Genel değerlendirme en fazla 8000 karakter olabilir.")]
    public string? Metin { get; set; }
}

/// <summary>
/// 5.1 Güvenirlik: çoktan seçmelide KR-20, puanlı (açık uçlu/karma) sınavda Cronbach alfa. 0,70 ve üstü yeterli kabul edilir.
/// Coefficient null: hesaplanamadı (en az 2 soru ve 2 öğrenci, puan varyansı gerekir).
/// </summary>
public record GuvenirlikDto(string Yontem, decimal? Katsayi, int OgeSayisi, int OgrenciSayisi, string Yorum);

/// <summary>Açık uçlu soruda puan aralığı: alınan puanın soru puanına oranına göre öğrenci sayısı.</summary>
public record PuanKutuDto(string Etiket, int Sayi, decimal Oran);

/// <summary>5.2 Çıktı başarısının hesabı: bir sorunun çıktıya katkısı.</summary>
/// <param name="Pay">Sorunun puanından bu çıktıya düşen pay (%).</param>
/// <param name="OrtalamaKazanilan">Öğrencilerin bu sorudan çıktıya taşıdığı ortalama puan.</param>
public record CiktiKatkiDto(int SoruNumarasi, decimal SoruPuanlari, decimal Pay, decimal AtfedilenPuan,
    decimal OrtalamaKazanilan, decimal BasariOrani);

/// <summary>
/// Çıktı genelinde toplam (4.2): çok çıktılı soruların puanı paylaştırıldığı için çıktılara dağıtılan puan,
/// eşleştirilmiş soruların puanına eşittir (çift sayım yok). OverallSuccess bu puan üzerinden genel başarıdır.
/// </summary>
public record CiktiToplamlariDto(decimal EslenenPuan, decimal AtfedilenPuan, decimal? GenelBasari);

public record HarfSayiDto(string Harf, int Sayi);

/// <param name="OgrenciSayisi">Sınava giren (puanlanan) öğrenci sayısı.</param>
/// <param name="DevamsizSayi">Sınıf listesinde olup sınava girmeyen öğrenci sayısı.</param>
public record SinavBilgiDto(
    Guid Id, string DersKodu, string DersAdi, string Ad, DateOnly SinavTarihi, string Tur, string Durum,
    int SoruSayisi, decimal EnFazlaPuan, int OgrenciSayisi,
    string Bicim = "CokluSecim", int DevamsizSayi = 0, string? AkademikYil = null,
    string? BolumAdi = null, string? FakulteAdi = null);

public record PuanOzetDto(
    decimal Ortalama, decimal Medyan, decimal StdSapmaDev, decimal EnAz, decimal EnFazla,
    decimal BasariOrani, decimal GecmeEsigi);

public record HistogramKutuDto(decimal Kimden, decimal Kime, int Sayi);

/// <param name="AyirtEdicilik">Ayırt edicilik: üst %27 ile alt %27 grubun doğru oranı farkı (-1..1). 0.30 üstü iyi kabul edilir.
/// Yeterli veri yoksa (en az <see cref="ReportService.MinItemAnalysisStudents"/> öğrenci) null.</param>
/// <param name="Gucluk">5.1 Madde güçlük indeksi p (0..1): doğru cevaplayanların oranı; açık uçluda ortalama puan / soru puanı.
/// Yeterli veri yoksa null.</param>
/// <param name="GuclukDuzeyi">Çok zor, Zor, Orta, Kolay, Çok kolay; yeterli veri yoksa "Yetersiz veri".</param>
/// <param name="AyirtEdicilikDuzeyi">Çok iyi, İyi, Düzeltilmeli, Zayıf, Negatif; yeterli veri yoksa "Yetersiz veri".</param>
public record SoruIstatistikDto(
    int Numara, string? Konu, string? Metin, decimal EnYuksekPuan, bool Iptal,
    decimal DogruOran, decimal YanlisOran, decimal BosOran,
    string? EnCokOrtakYanlisSecenek, decimal EnCokOrtakYanlisOran,
    decimal? AyirtEdicilik, List<string> CiktiKodlari,
    Dictionary<string, decimal>? SecenekOranlari = null, List<PuanKutuDto>? PuanKutulari = null,
    decimal? Gucluk = null, string? GuclukDuzeyi = null, string? AyirtEdicilikDuzeyi = null);

/// <param name="BasariOrani">Kazanıma bağlı sorulardan alınan puanın, alınabilecek puana oranı.</param>
/// <param name="EsikOraniAltindaOgrenciler">Bu kazanımda başarısı eşiğin (Threshold) altında kalan öğrenci oranı.</param>
/// <param name="Duzey">Yetersiz, Gelişmeli, Yeterli (eşikler Dekanlık not kurallarından); hiç soru yoksa "Ölçülmedi",
/// soru var ama değerlendirilebilecek sonuç yoksa "Yetersiz veri".</param>
/// <param name="OgrenciSayisi">5.2 İlişkili öğrenci sayısı: çıktının sorularında puanı değerlendirilen öğrenci.</param>
public record CiktiIstatistikDto(
    Guid CiktiId, int Numara, string Kod, string Aciklama,
    List<int> SoruNumaralari, decimal? BasariOrani, decimal? EsikOraniAltindaOgrenciler,
    string Duzey, List<ZayifSoruDto> EnZayifSorular, decimal Puan = 0,
    List<CiktiKatkiDto>? Katkilar = null, decimal Esik = 50, int OgrenciSayisi = 0);

public record ZayifSoruDto(int Numara, string? Konu, decimal YanlisVeyaBosOran);

public record KonuIstatistikDto(string Konu, List<int> SoruNumaralari, decimal BasariOrani);

public record AiAnalizDto(
    string Ozet, List<AiBulguDto> Bulgular, List<string> Tavsiyeler, string Model, DateTime OlusturmaZamani)
{
    /// <summary>§10 Yorumun düz metni: öğretim elemanı genel değerlendirmeye aktarıp düzenler.</summary>
    public string DuzMetin()
    {
        var s = new System.Text.StringBuilder(Ozet.Trim());
        if (Bulgular.Count > 0)
        {
            s.Append("\n\n");
            foreach (var b in Bulgular)
                s.Append("- ").Append(b.Baslik).Append(": ").Append(b.Ayrinti).Append('\n');
        }
        if (Tavsiyeler.Count > 0)
        {
            s.Append("\nÖneriler:\n");
            foreach (var t in Tavsiyeler)
                s.Append("- ").Append(t).Append('\n');
        }
        return s.ToString().TrimEnd();
    }
}

public record AiBulguDto(string Baslik, string Ayrinti, List<string> CiktiKodlari, List<int> SoruNumaralari);

/// <summary>Öğrenci × soru puan tablosu (Excel analiz formunun "Liste" sayfası). Sınava girmeyenler dahil değildir.</summary>
public record SinavPuanSayfaDto(List<int> SoruNumaralari, List<decimal> SoruEnYuksekPuan, List<OgrenciPuanSatirDto> Ogrenciler);

/// <param name="SoruPuanlari">Soru sırasına göre alınan puan; soru bazında puan yoksa null.</param>
public record OgrenciPuanSatirDto(string OgrenciNo, string TamAd, decimal Puan, string Harf, List<decimal?> SoruPuanlari);

/// <summary>
/// 5.2 Öğrenci bazında çıktı başarısı ve 5.3 örnek kâğıtlar. Anonymized: toplu raporda öğrenci kimliği gizlenir
/// (numara ve ad yerine "Öğrenci 1, 2, ..."). Örnek kâğıtlar her zaman kimliksizdir.
/// </summary>
public record OgrenciAnalizDto(Guid SinavId, bool Anonimlestirilmis, List<string> CiktiKodlari, List<OgrenciCiktiSatirDto> Ogrenciler,
    List<OrnekKagitDto> Ornekler, decimal Esik);

/// <param name="Oranlar">Çıktı kodu → bu öğrencinin çıktı başarısı (%); ölçülmediyse null.</param>
public record OgrenciCiktiSatirDto(string OgrenciNo, string TamAd, decimal Puan, Dictionary<string, decimal?> Oranlar, int ZayifSayi);

/// <param name="Aralik">Yüksek, Orta ya da Düşük başarı.</param>
public record OrnekKagitDto(string Aralik, string Etiket, decimal Puan, List<OrnekCevapDto> Cevaplar);

/// <summary>5.3 Bir öğrencinin çıktı başarısı (sonuç sayfası). Level: eşiklere göre düzey; puanı yoksa "Yetersiz veri".</summary>
public record OgrenciCiktiDto(string Kod, string Aciklama, decimal? BasariOrani, string Duzey);

public record OrnekCevapDto(int Numara, string? Verilen, string? Dogru, decimal Puan, decimal EnYuksekPuan);
