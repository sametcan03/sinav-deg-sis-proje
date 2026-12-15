# Bildirilen eksiklikler ve yapılan düzeltmeler

Kaynaklar: proje incelemesinde grubumuza iletilen el yazısı notlar (2026-12-13, ayrıntısı
[yapilacaklar.md](yapilacaklar.md)) ve tüm gruplara gönderilen "Nihai Düzeltmeler ve Teslim Süreci" yazısı (§1–§12).
Her satır **Tespit edilen eksiklik – Yapılan düzeltme – Son durum** düzenindedir. Testler: birim testleri
(`tests/Sds.Application.Tests`), API betikleri (`scripts/test-*.sh`) ve tarayıcıyla uçtan uca test (`scripts/test-web.js`).

## A. Grubumuza özel iletilen eksiklikler

| Tespit edilen eksiklik | Yapılan düzeltme | Son durum |
| --- | --- | --- |
| Arayüz tasarımı sade, örnek projeye göre zayıf | Üst menü ikonlu ve rozetli, ders kartları, üç sütunlu sınav kutucukları, "Genel Bakış" sayfaları | Tamamlandı |
| MÜDEK için en iyi / ortalama / kötü kâğıt yok | "MÜDEK Örnek Kâğıtları" sayfası, PDF/Word/Excel indirme; §6 ile grup başına sayı seçilebilir hâle getirildi | Tamamlandı |
| Devamsızlık ve imza eksikliği gereksiz | Ekran, API ucu, rapor alanı ve tablo kaldırıldı ("sınava girmedi" kaydı duruyor) | Tamamlandı |
| Sistemi tanıtan bir kılavuz yok | Her panelde "Hızlı Tur" (ilk girişte açılır) ve rol başına kullanım kılavuzları (`docs/kilavuzlar`) | Tamamlandı |
| Dekanlık dersleri görmemeli | Dekanlık ders, sınav ve not görmez; fakülteyi özet raporlardan izler (API'de de 404) | Tamamlandı |
| Bölüm başkanı dersin içeriğini kendiliğinden görmemeli | Önce hoca izni ile, son hâlinde §11'deki "Bölüm Başkanlığına Gönder" akışıyla | Tamamlandı |
| Birden çok rolü olan kullanıcı | Girişte panel seçimi, üst menüden panel değiştirme | Tamamlandı |
| Hoca başka fakültede de ders verebilmeli | Atamada fakülte sınırı kaldırıldı; aynı hesapla iki fakültenin dersi yürütülür | Tamamlandı |
| Geçici şifrelerin iletilmesi güvensiz | E-posta koduyla ilk giriş ve "Şifremi unuttum" (ayrıntı: B-2) | Tamamlandı |

## B. Ortak hususlar (yazıdaki §1–§12)

| § | Tespit edilen eksiklik / istek | Yapılan düzeltme | Son durum |
| --- | --- | --- | --- |
| 1 | Rol sınırları; ekranda gizlemek yetki değildir | Yetki uygulama katmanında (`DersKapsami`, `KurumKapsami`) denetlenir; Web ve API aynı servisleri kullanır. Yetkisiz istek API'de 403/404 alır (`test-mixed`, `test-audit`, `test-assistants`, `RolTestleri`). Bölüm başkanı kendi bölümü dışını yönetemez; yardımcı öğretim elemanı yalnız atandığı dersi yönetir, yardımcı atayamaz. | Tamamlandı |
| 2 | Kendi hesap yönetimi, ilk girişte şifre değiştirme, tahmin edilemeyen ilk şifre | Hesaplar **şifresiz** açılır; kimseye şifre gönderilmez. Kullanıcı ilk girişte kurum e-postasına gelen 6 haneli, 10 dakika geçerli, tek kullanımlık kodla kimliğini doğrular ve **şifresini kendisi belirler** (güç kuralı var). Şifre sıfırlama da aynı yoldan yapılır; yönetici "şifreyi geçersiz kıl" deyince kullanıcı yine kodla yeni şifre belirler. Kod denemesi ve gönderimi sınırlıdır (5 deneme; dakikada 1, saatte 5 kod). Bu yol, "geçici şifre + ilk girişte değiştir" kuralının amacını, geçici şifreyi hiç üretmeden karşılar. | Tamamlandı |
| 3 | Soru kitapçığı yükleme; cevap anahtarı üç yoldan; onaysız değerlendirme yok | PDF, Word (.docx) ya da metin yükleme (taranmış kâğıt PDF olarak, kişisel veri onayıyla); anahtar (a) yapay zekâ ile kitapçıktan, (b) elle, (c) optik dosyadaki anahtar satırından. Anahtar öğretim elemanı kaydetmeden puanlama başlamaz; değişiklikler sürümlenir. | Tamamlandı |
| 4 | Yapay zekâ entegrasyonu; anahtar kodda olmamalı; servis yokken manuel işlemler sürmeli | Claude ve Gemini (Google AI Studio'nun ücretsiz kotasıyla) desteklenir; anahtar yalnız ortam değişkeninde (Render paneli), depoda yok. Yapay zekâ kapalı/erişilemezken tüm işlemler elle yapılır (`test-ai`). Yapay zekâya kişisel veri gitmez (kimliksizleştirme testi). | Tamamlandı |
| 5 | Ders bilgileri Bologna'dan aktarılmalı | Bölüm başkanı "Bologna'dan aktar" ekranıyla ders kodu/adı, dönem, tür, kredi/AKTS ve öğrenme çıktılarını alır; değişiklikleri eski/yeni karşılaştırmasıyla gösterir. Bologna'da öğretim elemanı bilgisi yalnız koordinatör adı olduğundan eşleştirme bölüm başkanınca yapılır. | Tamamlandı |
| 6 | Başarı gruplarında yalnız birer örnek olmamalı | Öğretim elemanı yüksek, orta, düşük gruplarının her birinden 0–20 öğrenci seçer; kâğıtlarda soru bazında cevap, puan, doğru/yanlış/kısmi/boş; seçimle PDF/Word/Excel indirilir (`MudekOrnekTestleri`, `test-report`, `test-web`). | Tamamlandı |
| 7 | Bileşen grupları ve grup içi ağırlıklar; bonusun sınırı aşmaması | Değerlendirme planında **yarıyıl içi grubu**: bileşenler grup içi paylarla girilir (ör. vize %70, proje %20, kısa sınav %10; toplam 100), grup dönem notuna seçilen oranla (ör. %40), final kalan oranla katılır; etkin ağırlıklar (vize %28, proje %8, kısa sınav %4) formda canlı gösterilir ve dönem notu bunlarla hesaplanır. Bonus/ek puan sonrası puan sınavın toplam puanını aşamaz; tavana takılan öğrenci sayısı bildirilir. | Tamamlandı |
| 8 | İşlem kayıtları: görüntüleme, filtre, indirme; Dekanlık → Bölüm → Öğretim elemanı hiyerarşisi | Tüm değişiklikler önce/sonra değerleriyle kaydedilir. Dekanlık fakültesini, bölüm başkanı bölümünü, öğretim elemanı kendini ve yardımcılarını görür; yardımcının işlemi kendi kimliğiyle yazılır. Filtrelenen kayıtlar CSV olarak indirilir (`DenetimKapsamTestleri`, `test-audit`). | Tamamlandı |
| 9 | Kitapçıklar arası soru **ve seçenek** eşleştirmesi | Soru sırası eşleştirmesine ek olarak her kitapçık sorusu için **şık sırası** girilir (ör. CABDE: bu kitapçığın A şıkkı A kitapçığındaki C). Şık dağılımı, en çok seçilen yanlış şık ve örnek kâğıtlar asıl şıklara çevrilerek kitapçıklar arasında doğru toplanır; puanlama her kitapçığın kendi anahtarıyla yapılır. Şık sırası anahtar sürümlerine de yazılır. | Tamamlandı |
| 10 | Sınavın genel değerlendirmesi; öğretim elemanı metni düzenleyebilmeli | Rapor sayfasında **Sınavın genel değerlendirmesi**: öğretim elemanı kendi metnini yazar ya da yapay zekâ yorumunu tek tıkla aktarıp düzenler; kaydedilen metin PDF, Word ve Excel raporlarına yapay zekâ yorumunun yerine girer. Kilitli/arşivlenmiş sınavda değiştirilemez. | Tamamlandı |
| 11 | Raporlar bölüm başkanına kendiliğinden açılmamalı; taslak / gönderildi / revizyon | Rapor durumu: Taslak → "Bölüm Başkanlığına Gönder" → Gönderildi; bölüm başkanı gerekçeyle revizyon ister, rapor hocaya döner ve yeniden gönderilene kadar kapanır. Hoca gönderimi geri çekebilir (`RolTestleri`, `test-mixed`, `test-web`). | Tamamlandı |
| 12 | İsteğe bağlı sistem admini | Eklenmedi (isteğe bağlı). İlk Dekanlık hesabı kurulumda ortam ayarından açılır; API anahtarları Render panelinde tutulur. | Yapılmadı (isteğe bağlı) |

## C. Teslim maddeleri

| Madde | Durum |
| --- | --- |
| GitHub, README, kurulum | README ve `docs/canliya-alma.md` |
| Canlı sistem | Render + Neon PostgreSQL; e-posta Brevo ([canliya-alma.md](canliya-alma.md)) |
| Sesli tanıtım videosu | Ekip tarafından çekilecek |
| Kullanıcı kılavuzları | Tek parça kılavuz `docs/kilavuzlar/Sinav-Degerlendirme-Sistemi-Kullanim-Kilavuzu.pdf` (kapak, içindekiler; giriş, kurulum sorumlusu, Dekanlık, Bölüm Başkanlığı, Öğretim Elemanı, Yardımcı bölümleri; her işlemde ekran görüntüsü, işlem sırası, düğmeler, dikkat edilmesi gerekenler ve olası hata mesajları) ve rol başına ayrı PDF'ler. Kaynak Markdown; `scripts/kilavuz-pdf.sh` ile yeniden üretilir |
| Temiz sistem | Canlıda demo verisi kapalı (`Seed__DemoData` yok); yalnız kurum yapısı ve Bologna ders kataloğu yüklenir |
| İlk yönetici hesapları | Dekanlık ve Bölüm Başkanlığı başlangıç hesapları **geçici şifreyle** açılır (`Seed__InitialAccounts`, yalnız Render panelinde); ilk girişte şifre değiştirilmeden hiçbir sayfa açılmaz, geçici şifre bir daha kullanılamaz. Kullanıcı adları ve geçici şifreler teslim e-postasında |
| Öğretim elemanı hesapları | Bologna ve personel rehberinden; 1.742 kişinin 1.710'u gerçek kurum adresiyle, kalan 32 kişinin adresini Bölüm Başkanlığı düzeltir (liste: `scripts/selcuk-eposta-uygula.py` raporu) |
| Fakülte kapsamı | Her Dekanlık yalnız kendi fakültesini görür; kurulum sorumlusu (`Seed__AdminEmail`) tüm fakülteleri görür ve "Yönet" ile seçtiği fakülteyi yönetir. Dekanlık, fakültedeki mevcut öğretim elemanını aratıp bölüm başkanı/Dekanlık yapabilir |
| Bölümler/fakülteler arası ders | Başka bölümün ya da fakültenin öğretim elemanı derse atanabilir ve dersi görür; atama listesi "Bu fakülte / Diğer fakülteler" diye gruplu ve aranabilir |
| Canlıda yavaşlık | Fakülte genel bakışı her ders için ayrı rapor kuruyordu (195 ders → 790 sorgu; uzak veritabanında dakikalar). Sınavı olmayan derste rapor kurulmaz → 10 sorgu |
| Girişte "400" hatası | Düğmeye iki kez basınca ikinci gönderim geçersiz sayılıyordu. Gönderilen form yanıt gelene kadar yeniden gönderilmez; süresi dolmuş form da 400 yerine uyarıyla sayfaya döner |
| Dekanlık kullanıcı listesi | Fakültenin bütün hesapları (araştırma görevlileri dâhil) bölüme göre sıralı listelenir; bölüm süzgeci eklendi |
| Optik şablon satır önizlemesi | Renkli alan blokları çizilmiyordu (alan adları Türkçeleştirilince betik eski adları arıyordu); düzeltildi |
| Bonus penceresi | Seçili öğrenci sayısı gösterilmiyordu (aynı ad değişikliği); düzeltildi |
| Yapay zekâ canlıda | Yalnız `Ai__Claude__ApiKey` girilince açılır; uzun süren yapay zekâ işlemlerinde düğme "…okuyor" yazısıyla kilitli kalır, ikinci istek gitmez |
| Hızlı tur | Bölüm Başkanlığı turu ilk adımda Genel Bakış sayfasını açar; Dekanlık turundaki Kullanıcılar adımı güncellendi |
| Panel seçimi | Birden çok rolü olan kullanıcıda hızlı tur panel seçimi ekranında kendiliğinden açılıp sayfayı değiştiriyordu; artık panel seçildikten sonra açılır. İlk girişte şifre değişince de panel seçimi gelir |
| Fakülte raporunda bölüm bağlantısı | Bölüm adına tıklayınca bölüm raporu açılmıyordu (bölüm kimliği boş gidiyordu, 400); düzeltildi. Dekanlık panelinde ders kodları bağlantı olmaktan çıkarıldı (Dekanlık dersi açamaz; 404 veriyordu). Bütün panellerde tüm bağlantılar ve indirmeler gezilerek denendi |
