namespace Sds.Web.Infrastructure;

/// <param name="Sayfa">Adımda gidilecek sayfa; "ders" = ana sayfadaki ilk dersin sayfası. Boşsa sayfa değişmez.</param>
/// <param name="Hedefler">Vurgulanacak öğelerin CSS seçicileri; sayfada olmayan sessizce atlanır.</param>
public record TurAdimi(string Baslik, string Metin, string? Sayfa = null, string[]? Hedefler = null);

/// <summary>
/// Hızlı tur: seçili panele göre sayfaları gezdiren adım adım kılavuz. İlk girişte kendiliğinden açılır,
/// üst menüdeki "Hızlı Tur" düğmesiyle istenince yeniden başlatılır (wwwroot/js/tur.js).
/// </summary>
public static class HizliTur
{
    private static readonly TurAdimi Son = new("Tur her zaman açık",
        "Üst menüdeki \"Hızlı Tur\" düğmesiyle bu turu istediğiniz zaman yeniden açabilirsiniz.", null, ["#tour-start"]);

    private static readonly TurAdimi PanelDegistir = new("Panel değiştirme",
        "Birden çok rolünüz var. Girişte seçtiğiniz paneli üst menüdeki bu düğmeyle değiştirirsiniz; menü ve ana sayfa seçili panele göre düzenlenir.",
        null, ["#switch-panel"]);

    public static List<TurAdimi> Adimlar(PanelTuru panel, bool cokPanelli)
    {
        var adimlar = panel switch
        {
            PanelTuru.Dekanlik => Dekanlik(),
            PanelTuru.BolumBaskanligi => BolumBaskanligi(),
            _ => OgretimElemani()
        };
        if (cokPanelli)
            adimlar.Add(PanelDegistir);
        adimlar.Add(Son);
        return adimlar;
    }

    private static List<TurAdimi> OgretimElemani() =>
    [
        new("Hoş geldiniz", "Bu sistem sınav sonuçlarınızı yükler, öğrenme çıktılarına göre analiz eder ve değerlendirme raporunu hazırlar. " +
            "Ana sayfada verdiğiniz dersler listelenir; bir derse tıklayarak içine girersiniz. Başka fakültede verdiğiniz dersler de aynı hesapta görünür.",
            "/Anasayfa/Liste", [".course-card"]),
        new("Ders açma talebi", "Listede olmayan bir ders için sağ alttaki \"Ders Açma Talebi\" ile talep açarsınız. Bölüm başkanı onaylayınca ders listenize gelir.",
            "/Anasayfa/Liste", [".fab-request"]),
        new("Ders sayfası ve sınavlar", "Dersin sayfasında Vize, Final, Bütünleme gibi sınav kutucukları vardır. Kutucuğa tıklayınca yeni sınav girişi, " +
            "düzenleme ve rapor seçenekleri açılır. Sınav sihirbazı optik dosyası ya da ekrandan cevap girişiyle adım adım ilerler.",
            "ders", ["#type-cards"]),
        new("Bölüm Başkanlığına gönderim", "Raporlar taslak olarak başlar; bölüm başkanı dersin içeriğini (sınavlar, notlar, raporlar) ancak " +
            "siz \"Bölüm Başkanlığına Gönder\" dedikten sonra görür. Bölüm başkanı revizyon isterse rapor size döner; düzeltip yeniden gönderirsiniz.",
            "ders", ["#report-status"]),
        new("Öğrenciler, soru bankası, geçmiş yıllar", "Dersin öğrencileri dönem sonuçlarıyla listelenir; Soru Bankası dersin yıllar içindeki sorularını " +
            "başarılarıyla gösterir; Geçmiş Yıllar aynı dersin önceki dönemleriyle karşılaştırma yapar.",
            "ders", ["#course-students", "#question-bank", "#course-history"]),
        new("MÜDEK örnek kâğıtları", "Her sınavın yüksek, orta ve düşük başarılı kâğıtlarından seçtiğiniz sayıda örnek, soru bazında cevap ve puanlarıyla buradadır. " +
            "Akreditasyon dosyası için PDF, Word ya da Excel olarak indirirsiniz.", "ders", ["#mudek-samples"]),
        new("Sınavlar", "Tüm derslerinizin sınavları tek listede durumlarıyla görünür; buradan sınava ve raporuna geçersiniz.", "/Sinavlar/Liste", ["main h1"]),
        new("Onaylar / Talepler", "Açtığınız ders, yardımcı ve optik form talepleri burada izlenir; sonuçlandığında bildirimi görürsünüz.",
            "/Onaylar/Liste", ["#nav-approvals", "#tab-mine"]),
    ];

    private static List<TurAdimi> BolumBaskanligi() =>
    [
        new("Hoş geldiniz", "Genel Bakış sayfasında bölümünüzün derslerini, değerlendirmesi tamamlanan ders sayısını ve başarı oranlarını görürsünüz. " +
            "Toplu rapor olduğu için öğrenci kimliği içermez.", "/KurumRaporlari/Bolum", ["#nav-overview", ".kpi"]),
        new("Bölüm Dersleri", "Bölümün tüm dersleri burada listelenir. Bir dersin içeriğini (sınav, not, rapor) ancak dersin öğretim elemanı izin verirse görürsünüz.",
            "/Anasayfa/Liste", [".course-card"]),
        new("Ders tanımlama ve atama", "Yönetim › Dersler sayfasında ders açar, Bologna'dan aktarır ve öğretim elemanı atarsınız. " +
            "Başka fakültedeki öğretim elemanını da atayabilirsiniz; aday listesinde \"bölüm · fakülte\" adıyla görünür.", "/Dersler/Liste", ["main h1"]),
        new("Öğretim elemanı hesapları", "Bölümünüzün öğretim elemanı hesaplarını siz açarsınız; şifre sıfırlama talepleri de \"Şifre talepleri\" sayfasında onayınızı bekler.",
            "/Kullanicilar/Liste", ["main h1"]),
        new("Onay Talepleri", "Öğretim elemanlarının ders açma ve yardımcı talepleri burada onayınızı bekler. Bekleyen sayısı menüde kırmızı rozetle görünür.",
            "/Onaylar/Liste", ["#nav-approvals", "#tab-inbox"]),
    ];

    private static List<TurAdimi> Dekanlik() =>
    [
        new("Hoş geldiniz", "Genel Bakış sayfasında fakültenizin bölümlerini ve derslerin değerlendirme durumunu izlersiniz. " +
            "Dekanlık ders ve öğrenci notlarını görmez; yalnız toplu raporları görür.", "/KurumRaporlari/Fakulte", ["#nav-overview", "#org-filter"]),
        new("Dönemler", "Akademik dönemleri açar, kapatır ve arşivlersiniz. Kapalı dönemin dersleri salt okunur olur.", "/Donemler/Liste", ["main h1"]),
        new("Not kuralları", "Vize/final ağırlıkları, geçme eşiği ve harf notu ölçeği burada düzenlenir; her değişiklik sürüm olarak saklanır.",
            "/NotKurallari/Liste", ["main h1"]),
        new("Bölümler", "Fakültenin bölümlerini tanımlarsınız.", "/Bolumler/Liste", ["main h1"]),
        new("Kullanıcılar", "Fakültenizdeki bütün hesaplar (öğretim elemanları, araştırma görevlileri, yöneticiler) bölüme göre listelenir. " +
            "Bir öğretim elemanını düzenleyip bölüm başkanı ya da Dekanlık yaparsınız; öğretim elemanı hesaplarını bölüm başkanlığı açar.",
            "/Kullanicilar/Liste", ["main h1"]),
        new("Optik şablonlar", "Optik okuyucu dosyasındaki alanların konumlarını tanımlar, örnek satırlarla denersiniz.", "/OptikSablonlar/Liste", ["main h1"]),
        new("Denetim kayıtları", "Yapılan tüm değişiklikler kim, ne zaman ve hangi gerekçeyle yaptı bilgisiyle burada kayıtlıdır.",
            "/DenetimKayitlari/Liste", ["main h1"]),
    ];
}
