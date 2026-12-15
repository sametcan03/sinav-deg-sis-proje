---
title: "Sınav Değerlendirme Sistemi — Dekanlık Kullanım Kılavuzu"
subtitle: "Selçuk Üniversitesi Teknoloji Fakültesi"
lang: tr
toc-title: "İçindekiler"
---

# Dekanlık

Dekanlık Yönetimi fakülte genelindeki ayarları yürütür: akademik dönemler, not kuralları, bölümler, bölüm başkanı
hesapları ve optik form şablonları. Dekanlık **ders, sınav ve öğrenci notu görmez**; fakülteyi öğrenci bilgisi
içermeyen özet raporlardan izler. Ders tanımı ve ders–öğretim elemanı eşleştirmesi Bölüm Başkanlığının işidir.
Her Dekanlık yalnız **kendi fakültesini** görür.

| Menü | İşlev |
| --- | --- |
| Genel Bakış | Fakültenin özet raporu (dönem seçilir) |
| Yönetim ▸ Dönemler | Akademik dönem açma, kapatma, arşivleme |
| Yönetim ▸ Not kuralları | Harf notu aralıkları, geçme notu, final alt sınırı, varsayılan değerlendirme planı, çıktı eşikleri |
| Yönetim ▸ Fakülte / Bölümler | Fakülte bilgisi, bölüm ekleme |
| Yönetim ▸ Kullanıcılar | Fakültenin tüm hesapları; bölüm başkanı ve Dekanlık atama |
| Yönetim ▸ Optik şablonlar | Optik okuyucu dosyasının alan konumları |
| Yönetim ▸ Bölüm / Fakülte raporu, Geri dönüşüm, İşlem kayıtları | Raporlar; silinenleri geri yükleme; kayıtlar |
| Onaylar / Talepler | Optik form talepleri |

<!-- ORTAK -->

## Genel bakış (fakülte raporu)

Kartlar fakültedeki ders sayısını, değerlendirmesi tamamlanan dersleri, ders kaydı olan öğrenci sayısını ve yetersiz
öğrenme çıktısı olan dersleri gösterir. Rapor öğrenci kimliği içermez.

![Genel Bakış](img/dekanlik-genel-bakis.png)

#### İşlem sırası

1. Sağ üstten dönemi seçin.
2. **Bölümler** tablosunda bölüm adına tıklayınca bölüm raporu açılır.
3. **Derslerin değerlendirme durumu** tablosunda "Eksik" işaretli dersleri izleyin (sınavı girilmemiş, finali olmayan,
   önlemi yazılmamış ders).
4. Raporu **PDF / Excel / Word** olarak indirin.

::: dikkat
**Dikkat edilmesi gerekenler**

- Dekanlık dersin sınav ve notlarını açamaz; yalnız özet sayılar görünür.
:::

## Akademik dönemler

**Yönetim ▸ Dönemler**. Tablo her dönemin durumunu ve ders sayısını gösterir.

![Dönemler](img/dekanlik-donemler.png)

#### İşlem sırası

1. Sayfanın altındaki **Yeni dönem aç** bölümünde akademik yılı (ör. 2026-2027) ve dönemi (Güz / Bahar / Yaz) seçip
   **Aç**'a basın.
2. Dönem bitince satırdaki **Kapat**'a basın.
3. Kapalı dönem gerekirse **Yeniden aç** ile açılır; işi biten dönem **Arşivle** ile arşivlenir.

#### Düğmeler ve görevleri

| Düğme | Görevi |
| --- | --- |
| **Aç** | Yeni akademik dönem açar. |
| **Kapat** | Dönemi kapatır: ders eklenmez, sınav ve not değiştirilmez; raporlar görünür. |
| **Yeniden aç** | Kapalı dönemi yeniden açar. |
| **Arşivle** | Dönemi kalıcı olarak arşivler. |

::: dikkat
**Dikkat edilmesi gerekenler**

- Arşiv kalıcıdır; arşivdeki dönem yeniden açılmaz.
- Ders eklenmiş bir dönem silinmez; kapatılıp arşivlenir.
:::

#### Olası hata mesajları

::: hata
| Mesaj | Ne yapmalı? |
| --- | --- |
| "Akademik yıl art arda iki yıl olmalı (ör. 2026-2027)." | Yıl biçimini düzeltin. |
| "Bu akademik yıl ve dönem fakültede zaten açılmış." | Aynı dönem ikinci kez açılamaz; mevcut dönemi kullanın. |
| "Dersi olan dönem silinemez; kapatılıp arşivlenebilir." | Dönemi silmek yerine kapatın. |
:::

## Not kuralları

**Yönetim ▸ Not kuralları**. Kurallar **sürüm** olarak yayımlanır; yayımlanan sürüm değiştirilmez, değişiklik yeni
sürümdür. Yeni sürüm seçilen yürürlük dönemine ve sonraki açık dönemlere uygulanır; kapalı ve arşivdeki dönemler eski
sürümde kalır, böylece kesinleşmiş notlar değişmez.

![Not kuralları](img/dekanlik-not-kurallari.png)

#### İşlem sırası

1. Harf tablosunda her harfin alt sınırını (100 üzerinden) ve katsayısını girin. Satırı silmek için harfini boşaltın.
2. **En düşük geçer harf**, **Sınav geçme puanı** ve **Final/bütünleme alt sınırı**nı girin.
3. **Yeni derslerin varsayılan değerlendirme planı**na vize, kısa sınav, ödev, uygulama, proje ve final için adet ve
   yüzde ağırlık yazın (toplam 100).
4. Öğrenme çıktısı **Yetersiz** ve **Yeterli** eşiklerini (%) girin.
5. Yürürlük dönemini seçip **Yeni sürümü yayımla**'ya basın ve onaylayın.

#### Düğmeler ve görevleri

| Düğme | Görevi |
| --- | --- |
| **Yeni sürümü yayımla** | Kuralları yeni sürüm olarak yürürlüğe koyar. |

::: dikkat
**Dikkat edilmesi gerekenler**

- Puan tam sayıya yukarı yuvarlanır (89,5 → 90).
- Finalde (ya da bütünlemede) alt sınırın altında kalan öğrenci en düşük harfi alır.
- Varsayılan plan yalnız yeni derslere uygulanır; sorumlu öğretim elemanı kendi dersinin planını açık dönemde
  değiştirebilir.
:::

#### Olası hata mesajları

::: hata
| Mesaj | Ne yapmalı? |
| --- | --- |
| "Aynı harf notu birden fazla kez kullanılamaz." | Harf tablosunu düzeltin. |
| "Alt sınırlar 0-100 arasında ve farklı olmalı." | Alt sınırları düzeltin. |
| "En düşük harfin alt sınırı 0 olmalı." | Son satırın alt sınırını 0 yapın. |
| "Geçer harf, harf aralıklarından biri olmalı." | Tabloda olan bir harf seçin. |
| "Ağırlıkların toplamı 100 olmalı (şu an N)." | Plan ağırlıklarını 100'e tamamlayın. |
| "Yürürlük dönemi açık olmalı; kapalı ve arşivdeki dönemlerin kuralları değişmez." | Açık bir dönem seçin. |
:::

## Bölümler ve fakülte

**Yönetim ▸ Bölümler**. Kurulumda fakültenin bölümleri kurum verisinden hazır gelir; yeni bölüm buradan eklenir.
**Yönetim ▸ Fakülte** sayfasında fakülte adı düzenlenir.

![Bölümler](img/dekanlik-bolumler.png)

#### İşlem sırası

1. Alttaki **Yeni bölüm** bölümünde bölüm adını yazın.
2. **Ekle**'ye basın.

#### Düğmeler ve görevleri

| Düğme | Görevi |
| --- | --- |
| **Ekle** | Fakülteye yeni bölüm ekler. |
| **Kaydet** (Fakülte) | Fakülte adını kaydeder. |

## Kullanıcılar: bölüm başkanı atama

**Yönetim ▸ Kullanıcılar** fakültenin bütün hesaplarını (öğretim elemanları, araştırma görevlileri, yöneticiler)
bölüme göre sıralı listeler; sayfa başına 100 kişi gösterilir. Dekanlık **bölüm başkanı ve Dekanlık** rolünü verir;
öğretim elemanı hesaplarını bölümün Bölüm Başkanlığı açar.

![Kullanıcılar](img/dekanlik-kullanicilar.png)

![Yeni kullanıcı](img/dekanlik-kullanici-olustur.png)

#### İşlem sırası

1. Mevcut bir öğretim elemanını bölüm başkanı yapmak için: bölüm kutusuyla süzün ya da adı arayın, kişinin düzenle
   düğmesine basın, **Bölüm Başkanlığı** (ya da **Dekanlık**) rolünü işaretleyip **Kaydet**'e basın.
2. Listede olmayan biri için **Yeni kullanıcı**: kurum e-postası, ad soyad (isteğe bağlı sicil no), rol ve bölüm
   seçip **Oluştur**'a basın. Ders de verecekse **Öğretim Elemanı** rolünü de işaretleyin.
3. Rolü kaldırmak için işareti kaldırıp kaydedin; hesabı kapatmak için **Aktif (giriş yapabilir)** anahtarını kapatın.
4. Kişiye yalnız sistem adresini bildirin; şifresini e-posta koduyla kendisi belirler.

#### Düğmeler ve görevleri

| Düğme | Görevi |
| --- | --- |
| **Yeni kullanıcı** | Yeni hesap formunu açar. |
| **Oluştur / Kaydet** | Hesabı açar ya da değişiklikleri kaydeder. |
| **Şifreyi iptal et** | Mevcut şifreyi geçersiz kılar; kişi bir sonraki girişte e-posta koduyla yeni şifre belirler. |
| **‹ Önceki / Sonraki ›** | Listede sayfalar arasında gezinir. |

::: dikkat
**Dikkat edilmesi gerekenler**

- Hesaplar şifresiz açılır; kimseye şifre gönderilmez.
- Pasif hesap giriş yapamaz; kayıtları ve geçmişi korunur.
:::

#### Olası hata mesajları

::: hata
| Mesaj | Ne yapmalı? |
| --- | --- |
| "Bu e-posta ile kayıtlı bir kullanıcı var." | Hesap zaten var; listeden bulup düzenleyin. |
| "Dekanlık yalnız bölüm başkanı tanımlar; öğretim elemanı hesabını bölümün Bölüm Başkanlığı açar." | Yalnız Öğretim Elemanı rolüyle hesabı Bölüm Başkanlığına açtırın. |
| "En az bir rol seçilmeli." / "Bölüm seçilmeli." | Formu tamamlayın. |
| "Fakültede en az bir aktif Dekanlık Yönetimi hesabı kalmalı." | Önce başka bir Dekanlık hesabı atayın. |
:::

## Optik şablonlar ve optik form talepleri

Optik şablon, optik okuyucunun ürettiği metin dosyasında her alanın (öğrenci no, ad soyad, kitapçık, cevaplar) satırdaki
konumunu tanımlar. Öğretim elemanları sınav sihirbazında bu şablonlarla dosya yükler; yeni bir form için **optik
form talebi** gönderebilirler.

![Optik şablonlar](img/dekanlik-optik-sablonlar.png)

![Yeni optik şablon](img/dekanlik-optik-sablon-olustur.png)

#### İşlem sırası

1. **Yönetim ▸ Optik şablonlar ▸ Yeni şablon**.
2. Şablon adını, alanların başlangıç–bitiş konumlarını (1'den başlar, bitiş dahil), şık sayısını, boş ve çoklu işaret
   karakterlerini ve karakter kodlamasını (Türkçe Windows dosyaları için windows-1254) girin.
3. **Satır önizlemesi**ne optik dosyanızdan bir satır yapıştırın; renkli bloklar alanları gösterir. Blokları
   kenarlarından sürükleyerek konumları ayarlayabilirsiniz.
4. **Aktif** işaretli olarak **Oluştur**'a basın.
5. Gelen optik form taleplerini **Onaylar / Talepler**'de inceleyin: **Onayla** şablonu oluşturur, **Reddet**
   gerekçeyle reddeder.

![Onaylar](img/dekanlik-onaylar.png)

#### Düğmeler ve görevleri

| Düğme | Görevi |
| --- | --- |
| **Yeni şablon** | Şablon formunu açar. |
| **Oluştur / Kaydet** | Şablonu kaydeder; düzenlemede eski sürüm geçmişte kalır. |
| **Onayla / Reddet** | Optik form talebini onaylar (şablon oluşur) ya da reddeder. |
| **Şablona git** | Onaylanan talepten oluşan şablonu açar. |

::: dikkat
**Dikkat edilmesi gerekenler**

- Kilitli sınavda kullanılan şablonun alan düzeni değiştirilemez; yeni şablon açın.
- Pasif şablon sihirbazda seçilemez.
:::

#### Olası hata mesajları

::: hata
| Mesaj | Ne yapmalı? |
| --- | --- |
| "Optik şablon bulunamadı ya da aktif değil." | Şablonu aktif yapın ya da başka şablon seçin. |
| Önizlemede alanlar kayık | Başlangıç/bitiş konumlarını önizlemeye göre düzeltin; kodlamayı kontrol edin. |
:::

## İşlem kayıtları ve geri dönüşüm

**Yönetim ▸ İşlem kayıtları** fakültenizdeki tüm kullanıcıların işlemlerini ve kullanıcısız sistem kayıtlarını
(hatalar, başarısız girişler) listeler. Silinen ders ve sınavlar kalıcı olarak silinmez; **Yönetim ▸ Geri dönüşüm**'de
listelenir.

![İşlem kayıtları](img/dekanlik-islem-kayitlari.png)

![Geri dönüşüm](img/dekanlik-geri-donusum.png)

#### İşlem sırası

1. İşlem kayıtlarında kullanıcı e-postası, işlem türü, kayıt türü ve tarih aralığı seçip **Filtrele**'ye basın.
2. Satırın sağındaki ok önceki/sonraki değerleri gösterir.
3. **Filtrelenenleri indir (CSV)** ile listeyi Excel'de açılabilen dosya olarak indirin.
4. Geri dönüşümde geri alınacak kaydın yanındaki **Geri yükle**'ye basın.

#### Düğmeler ve görevleri

| Düğme | Görevi |
| --- | --- |
| **Filtrele / (temizle)** | Listeyi süzer / süzgeci kaldırır. |
| **Filtrelenenleri indir (CSV)** | Süzülen kayıtları indirir. |
| **Geri yükle** | Silinen ders ya da sınavı geri getirir. |
