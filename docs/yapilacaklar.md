# Yapılacaklar

Kaynak: el yazısı notlar (2026-12-13) ve tasarım örneği [Elifranakemal/sds](https://github.com/Elifranakemal/sds).

## 1. Tasarım (önce)

- [x] Üst menü: ikonlu, çerçeveli düğmeler; kırmızı sayaç rozetleri; kullanıcı adının altında rol · birim.
      Üst menüde "Hızlı Tur" düğmesi.
- [x] Ana sayfa (Derslerim): "Güncel Akademik Yıl" başlığı, sarı ikonlu ders kartları, "Ders Açma Talebi" düğmesi.
- [x] Ders sayfası: üç sütunlu, renkli ikonlu sınav kutucukları; başlık altında kod · dönem · bölüm · öğretim elemanı.
- [x] Ders sayfası: "Dersin Öğrencileri", "Soru Bankası", "Geçmiş Yıllar" kartları.
- [x] Dekanlık / bölüm başkanlığı: "Genel Bakış" sayfası (ders, öğretim elemanı, öğrenci, bölüm sayaçları; bölüm karşılaştırması).

## 2. Eksikler

- [x] **MÜDEK**: her sınavın en iyi / ortalama / kötü kâğıdı örnek olarak gösterilip indirilebilsin.
      Ders sayfasında "MÜDEK Örnek Kâğıtları": en yüksek puan, ortalamaya en yakın ve en düşük puanlı kâğıt; soru bazında
      cevap, puan ve öğrenme çıktısı. PDF/Word/Excel indirilir (kimlikli, denetim kaydına yazılır). API: `GET /api/courses/{id}/mudek-samples`.
- [x] **Devamsızlık vb. kaldırılsın**: devamsızlık ve imza eksikliği işaretleme özellikleri gerekmiyor.
      Ekran, API ucu, rapor alanı ve tablo kaldırıldı (göç: DevamsizlikKaldirildi). Sınava girmeme ("girmedi") kaydı duruyor.
- [x] **Hızlı tanıtım / kılavuz**: her rol için adım adım tur.
      Seçili panele (dekanlık, bölüm başkanlığı, öğretim elemanı) göre sayfaları gezdirir, ilgili öğeyi vurgular.
      İlk girişte kendiliğinden açılır; kapatılınca o panel için bir daha açılmaz, "Hızlı Tur" düğmesiyle yeniden başlatılır.
- [x] **Dekan dersleri görmeyecek**: dekanlık yalnız bölüm ve bölüm başkanı tanımlar.
      Dekanlık ders, sınav ve öğrenci notu görmez; fakülteyi "Genel Bakış"taki özet raporlardan izler. Hesap olarak
      yalnız bölüm başkanı/dekanlık hesaplarını yönetir; öğretim elemanı hesabını Bölüm Başkanlığı yürütür.
- [x] **Bölüm başkanı dersleri görmez**: dersin öğretim elemanı izin verirse ("bölüm başkanı görsün") görür.
- [x] **Rol seçimi**: birden çok rolü olan kullanıcı girişte panel seçer, üst menüden paneller arasında geçer.
- [x] **Başka fakültede ders**: öğretim elemanı B fakültesindeki dersini de aynı hesapla, aynı sistemde yürütür.
      Atamada fakülte sınırı kaldırıldı; aday listesinde başka fakültedekiler "bölüm · fakülte" adıyla görünür.
- [x] **E-posta koduyla ilk giriş / şifremi unuttum**: geçici şifre ve yönetici şifre talebi kaldırıldı.
      Hoca kurum e-postasını yazar, gelen 6 haneli kodu girer, "Yeni şifre belirle" ekranında şifresini kaydeder.
      Gönderim Brevo / üniversite SMTP / Mailpit ile; kurulum ve güvenlik kuralları: [canliya-alma.md](canliya-alma.md).
