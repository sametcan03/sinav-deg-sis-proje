---
title: "Sınav Değerlendirme Sistemi — Bölüm Başkanlığı Kullanım Kılavuzu"
subtitle: "Selçuk Üniversitesi Teknoloji Fakültesi"
lang: tr
toc-title: "İçindekiler"
---

# Bölüm Başkanlığı

Bölüm Başkanlığı kendi bölümünde dersleri tanımlar (Bologna'dan aktararak ya da elle), derslere öğretim elemanı atar,
bölümündeki öğretim elemanı hesaplarını yönetir ve öğretim elemanlarının gönderdiği değerlendirme raporlarını inceler.
Dersin sınavlarını, notlarını ve raporlarını bölüm başkanı **ancak sorumlu öğretim elemanı "Bölüm Başkanlığına
Gönder" dedikten sonra** görür. Bölüm başkanı ders de veriyorsa girişte **Öğretim Elemanı Paneli**'ni seçerek kendi
derslerinde Öğretim Elemanı bölümündeki adımları izler.

| Menü | İşlev |
| --- | --- |
| Genel Bakış | Bölüm raporu: derslerin değerlendirme durumu, başarı, eksik işler |
| Bölüm Dersleri | Bölümün dersleri (kartlar) ve öğretim elemanı atama |
| Yönetim ▸ Dersler | Ders listesi, her dersin **rapor durumu**, Bologna aktarımı, yeni ders |
| Yönetim ▸ Kullanıcılar | Bölümün öğretim elemanı hesapları |
| Yönetim ▸ Bölüm raporu, Geri dönüşüm, İşlem kayıtları | Rapor, silinenleri geri yükleme, bölümün işlem kayıtları |
| Onaylar / Talepler | Öğretim elemanlarının ders açma talepleri |

<!-- ORTAK -->

## Genel bakış (bölüm raporu)

**Derslerin değerlendirme durumu** tablosu her ders için sınav, öğrenci, başarı, yetersiz öğrenme çıktısı ve önlem
sayısını ve eksikleri ("Sınav yok", "Derste final sınavı yok", "Değerlendirme/önlem yazılmadı") gösterir. Rapor yalnız
özet içerir; öğrenci kimliği yoktur.

![Bölüm raporu](img/bolum-baskanligi-genel-bakis.png)

#### İşlem sırası

1. Sağ üstten dönemi seçin.
2. Eksik işi olan dersleri tablodan izleyin; dersin sorumlusuyla iletişime geçin.
3. Raporu **PDF / Excel / Word** olarak indirin.

## Dersleri Bologna'dan aktarma

Ders bilgileri (ders kodu/adı, yarıyıl, kredi, AKTS, öğrenme çıktıları ve koordinatör) elle girilmez, Bologna'dan
aktarılır. Kurulumda üniversitenin Bologna kataloğu yüklüdür; güncelleme bu ekrandan yapılır.

![Bologna aktarımı](img/bolum-baskanligi-bologna-aktarim.png)

#### İşlem sırası

1. **Yönetim ▸ Dersler** sayfasında **Bologna'dan Dersleri Getir**'e basın.
2. Bölümü ve dönemi seçin; Bologna ders listesi dosyasını (Excel ya da CSV; her satır bir öğrenme çıktısı) seçip
   **Karşılaştır**'a basın.
3. Eklenecek, değişecek ve aynı kalacak dersleri ve çıktıları **eski / yeni** olarak inceleyin.
4. **Değişiklikleri onayla ve uygula**'ya basın; vazgeçmek için **Vazgeç**.

#### Düğmeler ve görevleri

| Düğme | Görevi |
| --- | --- |
| **Bologna'dan Dersleri Getir** | Aktarım ekranını açar. |
| **Karşılaştır** | Dosyayı mevcut derslerle karşılaştırır; hiçbir şey kaydetmez. |
| **Değişiklikleri onayla ve uygula** | Karşılaştırmadaki değişiklikleri kaydeder. |

::: dikkat
**Dikkat edilmesi gerekenler**

- Onaylamadan hiçbir şey kaydedilmez.
- Soruya bağlanmış bir öğrenme çıktısı değişirse yeni sürümü açılır; eski sınavlar eski sürümde kalır. Bologna'da
  artık olmayan çıktı silinmez.
:::

#### Olası hata mesajları

::: hata
| Mesaj | Ne yapmalı? |
| --- | --- |
| "Aktarım yalnızca açık döneme yapılır." | Dekanlıktan dönemi açmasını isteyin. |
| "Dosyada ders bulunamadı." | Dosya biçimini sayfadaki örnek sütunlara göre düzeltin. |
:::

## Elle ders tanımlama ve ders açma talepleri

Bologna'da olmayan bir ders elle tanımlanır. Öğretim elemanlarının **ders açma talepleri** de Bölüm Başkanlığının
onayına gelir.

![Yeni ders](img/bolum-baskanligi-ders-tanimla.png)

![Ders açma talepleri](img/bolum-baskanligi-onaylar.png)

#### İşlem sırası

1. **Yönetim ▸ Dersler ▸ Yeni ders**: ders kodu, adı, dönem, yarıyıl, kredi ve AKTS girip **Oluştur**'a basın.
2. Talepler için **Onaylar / Talepler ▸ Onayıma düşenler**: **Onayla** ile ders açılır, **Reddet** ile gerekçeli
   reddedilir. Onaylanan talepte **Açılan derse git** dersi açar.

#### Düğmeler ve görevleri

| Düğme | Görevi |
| --- | --- |
| **Yeni ders** | Ders formunu açar. |
| **Oluştur / Kaydet** | Dersi açar ya da değişikliği kaydeder. |
| **Onayla / Reddet** | Ders açma talebini onaylar ya da reddeder. |

::: dikkat
**Dikkat edilmesi gerekenler**

- Değerlendirme planı fakültenin not kurallarından gelir; dersin sorumlusu değiştirebilir.
:::

#### Olası hata mesajları

::: hata
| Mesaj | Ne yapmalı? |
| --- | --- |
| "Bu kod ve dönemde bir ders zaten var (silinmiş olabilir)." | Ders listesine ya da Geri dönüşüm'e bakın. |
| "Ders yalnızca açık döneme eklenebilir." | Açık bir dönem seçin. |
:::

## Derse öğretim elemanı atama

Bologna'da öğretim elemanı bilgisi yalnız koordinatör adıdır; kesin eşleştirmeyi bölüm başkanı yapar. Başka bölüm ya da
fakültedeki öğretim elemanları da "bölüm · fakülte" adıyla listelenir; bir hoca başka bölümün dersine girebilir.

![Bölüm dersleri](img/bolum-baskanligi-bolum-dersleri.png)

#### İşlem sırası

1. **Bölüm Dersleri**'nden dersi açın.
2. **Öğretim elemanları** kutusunda listeden kişiyi seçin, görevini (**Sorumlu** ya da **Yardımcı**) seçip **Ata**'ya
   basın.
3. Atamayı kaldırmak için kişinin yanındaki **×** düğmesine basın.

#### Düğmeler ve görevleri

| Düğme | Görevi |
| --- | --- |
| **Ata** | Seçilen kişiyi seçilen görevle derse atar. |
| **×** | Atamayı kaldırır. |

#### Olası hata mesajları

::: hata
| Mesaj | Ne yapmalı? |
| --- | --- |
| "Bu öğretim elemanı derse zaten atanmış." | Mevcut atamayı kullanın. |
| "Kullanıcı aktif bir öğretim elemanı olmalı." | Hesabı aktif ve Öğretim Elemanı rollü bir kişi seçin. |
:::

## Öğretim elemanı hesapları

Kurulumda bölümün öğretim elemanları kurum verisinden hazır gelir. Yeni gelen öğretim elemanının hesabı buradan
açılır.

![Öğretim elemanı hesabı](img/bolum-baskanligi-ogretim-elemani-hesabi.png)

![Kullanıcılar](img/bolum-baskanligi-kullanicilar.png)

#### İşlem sırası

1. **Yönetim ▸ Kullanıcılar ▸ Yeni kullanıcı**: kurum e-postası, ad soyad; rol **Öğretim Elemanı**; **Oluştur**.
2. Kişiye sistem adresini bildirin; şifresini "İlk giriş / Şifremi unuttum" ile kendisi belirler.
3. Hesabı pasife almak ya da şifresini iptal etmek için kullanıcıya tıklayın.

#### Düğmeler ve görevleri

| Düğme | Görevi |
| --- | --- |
| **Yeni kullanıcı / Oluştur** | Öğretim elemanı hesabı açar. |
| **Şifreyi iptal et** | Mevcut şifreyi geçersiz kılar. |
| **Aktif (giriş yapabilir)** | Hesabı açar / kapatır. |

#### Olası hata mesajları

::: hata
| Mesaj | Ne yapmalı? |
| --- | --- |
| "Bölüm Başkanlığı yalnızca öğretim elemanı hesabı açabilir; bölüm başkanını Dekanlık atar." | Bölüm başkanı / Dekanlık rolünü Dekanlıktan isteyin. |
| "Bu bölümde hesap yönetme yetkiniz yok." | Yalnız kendi bölümünüzün hesaplarını yönetebilirsiniz. |
:::

## Değerlendirme raporlarını inceleme ve revizyon

Her dersin rapor durumu **Yönetim ▸ Dersler** listesinde rozetle görünür:

| Durum | Anlamı |
| --- | --- |
| **Taslak** | Öğretim elemanı hazırlıyor; dersin içeriğini göremezsiniz. |
| **Gönderildi** | Öğretim elemanı "Bölüm Başkanlığına Gönder" dedi; sınavlar, notlar ve raporlar size açıktır. |
| **Revizyon istendi** | Düzeltme istediniz; rapor öğretim elemanına döndü, yeniden gönderilene kadar kapalıdır. |

![Ders listesi ve rapor durumu](img/bolum-baskanligi-dersler-rapor-durumu.png)

![Gönderilmiş ders](img/bolum-baskanligi-gonderilmis-ders.png)

#### İşlem sırası

1. Durumu **Gönderildi** olan dersi açın; sınav raporlarını, dönem değerlendirmesini, MÜDEK örnek kâğıtlarını ve geçmiş
   yılları inceleyin.
2. Düzeltilmesi gereken bir şey varsa **Revizyon gerekçesi** kutusuna neyin düzeltileceğini yazın.
3. **Revizyon iste**'ye basın. Rapor öğretim elemanına döner; öğretim elemanı notunuzu görür, düzeltip yeniden gönderir.

![Revizyon isteme](img/bolum-baskanligi-revizyon-iste.png)

#### Düğmeler ve görevleri

| Düğme | Görevi |
| --- | --- |
| **Revizyon iste** | Raporu gerekçeyle öğretim elemanına geri gönderir. |

::: dikkat
**Dikkat edilmesi gerekenler**

- Gönderilmiş dersin hiçbir verisini değiştiremezsiniz; yalnız inceler ve revizyon istersiniz.
:::

#### Olası hata mesajları

::: hata
| Mesaj | Ne yapmalı? |
| --- | --- |
| "Revizyon gerekçesi zorunludur." | Gerekçe yazın. |
| "Yalnızca gönderilmiş raporlar için revizyon istenir." | Rapor henüz gönderilmemiş ya da zaten revizyonda. |
:::

## İşlem kayıtları ve geri dönüşüm

**Yönetim ▸ İşlem kayıtları** bölümünüzdeki kullanıcıların ve bölüm derslerinin işlemlerini gösterir; filtreleyip
**Filtrelenenleri indir (CSV)** ile indirebilirsiniz. Silinen bölüm dersleri **Yönetim ▸ Geri dönüşüm**'den
**Geri yükle** ile döndürülür.

![İşlem kayıtları](img/bolum-baskanligi-islem-kayitlari.png)
