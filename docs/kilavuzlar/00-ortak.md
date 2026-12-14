## Sisteme giriş

Sınav Değerlendirme Sistemi'ne tarayıcıdan, size iletilen adresle girilir. Hesabınızı yetkili birim açar:
Dekanlık hesaplarını kurulum, bölüm başkanı hesaplarını Dekanlık, öğretim elemanı hesaplarını Bölüm Başkanlığı.
Hesaplar **şifresiz** açılır; kimse size şifre göndermez. Şifrenizi ilk girişte e-posta koduyla kendiniz belirlersiniz.

![Giriş ekranı](img/dekanlik-giris.png)

### İlk giriş (ve "Şifremi unuttum")

1. Giriş ekranında **İlk giriş / Şifremi unuttum** bağlantısına tıklayın.
2. Kurum e-posta adresinizi (@selcuk.edu.tr) yazıp **Kod Gönder**'e basın.

   ![Kod isteme](img/ogretim-elemani-ilk-giris-1-kod-iste.png)

3. E-postanıza gelen **6 haneli kodu** yazıp **Doğrula**'ya basın. Kod 10 dakika geçerlidir ve yalnız bir kez kullanılır.
   E-posta gelmezse istenmeyen (spam) klasörüne bakın.

   ![Kod doğrulama](img/ogretim-elemani-ilk-giris-2-kod-dogrula.png)

4. **Yeni şifre belirle** ekranında şifrenizi iki kez yazıp **Şifreyi Kaydet**'e basın. Şifre en az 12 karakter olmalı;
   en az bir büyük harf, bir rakam ve bir özel karakter (. ! @ # * - gibi) içermelidir. Kutunun altındaki göstergeler
   eksik kuralı gösterir; kurallar sağlanınca düğme etkinleşir.

   ![Yeni şifre belirleme](img/ogretim-elemani-ilk-giris-3-sifre-belirle.png)

5. Giriş ekranına dönülür; e-posta ve yeni şifrenizle girin.

Şifrenizi unutursanız aynı adımları izleyin. Yönetici şifrenizi "geçersiz kılarsa" da yeni şifreyi bu yolla belirlersiniz.

### Olası mesajlar

| Mesaj | Anlamı / yapılacak |
| --- | --- |
| "Yalnız kurum e-posta adresiyle ... kod istenebilir." | Kurum dışı adres yazıldı; @selcuk.edu.tr adresinizi yazın. |
| "E-posta adresiniz sistemde kayıtlıysa 6 haneli doğrulama kodu gönderildi..." | Güvenlik gereği her durumda aynı mesaj gösterilir. Kod gelmezse hesabınızın açıldığını birim yöneticinize sorun. |
| "Kod hatalı. Kalan deneme: N." | Kodu yeniden yazın; 5 hatalı denemede kod geçersiz olur. |
| "Kod geçersiz ya da süresi dolmuş. Yeni kod isteyin." | 10 dakika geçmiş ya da kod kullanılmış; yeni kod isteyin. |
| Kod gelmiyor | Aynı adrese dakikada en fazla 1, saatte en fazla 5 kod gönderilir; bir dakika bekleyin. |
| "Şifrede eksik: ..." | Şifre kurallarından biri sağlanmıyor; listelenen eksikleri tamamlayın. |
| "Şifreler eşleşmiyor." | İki kutuya aynı şifreyi yazın. |

### Birden çok rolü olan kullanıcılar ve paneller

Bir hesabın birden çok rolü olabilir (ör. bölüm başkanı aynı zamanda ders veren öğretim elemanıdır). Böyle bir
kullanıcı girişte **panelini seçer**; üst menüdeki panel düğmesiyle (⇄) istediği zaman diğer panele geçer. Menüler
seçili panele göre değişir; yetkiler ise her zaman sunucu tarafında, rolünüze göre denetlenir.

![Panel seçimi](img/bolum-baskanligi-panel-secimi.png)

### Ortak öğeler

- **Hızlı Tur** (yol levhası simgesi): bulunduğunuz panelin sayfalarını adım adım tanıtır; ilk girişte kendiliğinden açılır.
- **Ay/güneş simgesi**: açık / koyu tema.
- **Sağ üstte adınız**: şifre değiştirme ve çıkış.
- **Onaylar / Talepler**: size gelen ve sizin açtığınız talepler (ör. ders açma talebi). Kırmızı rozet bekleyen talep sayısıdır.
- **İşlem kayıtları**: yetkinizin kapsadığı kullanıcıların sistemde yaptığı işlemler (kim, ne zaman, hangi kayıtta,
  önceki/sonraki değer). Filtrelenip **CSV** olarak indirilebilir; kayıtlar değiştirilemez ve silinemez.
- Rapor ekranlarındaki **PDF / Excel / Word** düğmeleri raporu indirir. Öğrenci kimliği içeren indirmeler işlem kaydına yazılır.
