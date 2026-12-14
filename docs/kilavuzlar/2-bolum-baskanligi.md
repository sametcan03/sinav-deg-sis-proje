---
title: "Sınav Değerlendirme Sistemi — Bölüm Başkanlığı Kullanım Kılavuzu"
subtitle: "Selçuk Üniversitesi Teknoloji Fakültesi"
lang: tr
toc-title: "İçindekiler"
---

# Bölüm Başkanlığı kılavuzu

Bölüm Başkanlığı kendi bölümünde dersleri tanımlar (Bologna'dan aktararak ya da elle), derslere sorumlu öğretim
elemanını atar, bölümündeki öğretim elemanı hesaplarını yönetir ve öğretim elemanlarının gönderdiği değerlendirme
raporlarını inceler. Bölüm dışındaki bilgilere yönetim yetkisiyle erişemez.

Dersin sınavlarını, notlarını ve raporlarını bölüm başkanı **ancak sorumlu öğretim elemanı raporu "Bölüm
Başkanlığına Gönder" dedikten sonra** görür. O zamana kadar dersin yalnız tanımını ve atamalarını görür.

<!-- ORTAK -->

Bölüm başkanı aynı zamanda ders veriyorsa girişte **Bölüm Başkanlığı Paneli** ile **Öğretim Elemanı Paneli** arasında
seçim yapar; kendi dersleri için Öğretim Elemanı kılavuzunu izler.

## Menü

| Menü | İşlev |
| --- | --- |
| Genel Bakış | Bölüm raporu: derslerin değerlendirme durumu, başarı, eksik işler |
| Bölüm Dersleri | Bölümün dersleri (kartlar) |
| Yönetim ▸ Dersler | Ders listesi ve her dersin **rapor durumu** |
| Yönetim ▸ Kullanıcılar | Bölümün öğretim elemanı hesapları |
| Yönetim ▸ Bölüm raporu, Geri dönüşüm, İşlem kayıtları | Rapor, silinenleri geri yükleme, bölümün işlem kayıtları |
| Onaylar / Talepler | Öğretim elemanlarının ders açma talepleri |

## 1. Genel Bakış (bölüm raporu)

Dönemi seçin. Kartlar ders sayısını ve değerlendirmesi tamamlanan dersleri gösterir. **Derslerin değerlendirme durumu**
tablosu her ders için sınav, öğrenci, başarı, yetersiz öğrenme çıktısı ve önlem sayısını ve eksikleri ("Sınav yok",
"Derste final sınavı yok", "Değerlendirme/önlem yazılmadı") gösterir. Rapor yalnız özet içerir; öğrenci kimliği yoktur.

![Bölüm raporu](img/bolum-baskanligi-genel-bakis.png)

## 2. Dersleri Bologna'dan aktarma

Ders bilgileri elle girilmek yerine Bologna'dan aktarılır. Kurulumda üniversitenin Bologna ders kataloğu
(ders kodu/adı, yarıyıl, kredi, AKTS, öğrenme çıktıları ve koordinatör) yüklüdür; dersler bölüme gelir.
Güncelleme için:

1. **Yönetim ▸ Dersler** sayfasındaki **Bologna'dan Dersleri Getir** düğmesi.
2. Bölümü ve dönemi seçin, Bologna'dan alınan ders listesi dosyasını (Excel ya da CSV; her satır bir öğrenme çıktısı)
   yükleyip **Karşılaştır**'a basın.
3. Sistem eklenecek, değişecek ve aynı kalacak dersleri ve öğrenme çıktılarını **eski / yeni** olarak gösterir.
   Onaylamadan hiçbir şey kaydedilmez. **Değişiklikleri onayla ve uygula**'ya basın.

![Bologna aktarımı](img/bolum-baskanligi-bologna-aktarim.png)

**Dikkat:** Soruya bağlanmış bir öğrenme çıktısı değişirse yeni sürümü açılır; eski sınavlar eski sürümde kalır.
Bologna'da artık olmayan çıktı silinmez. Aktarım yalnız açık döneme yapılır.

| Mesaj | Anlamı |
| --- | --- |
| "Aktarım yalnızca açık döneme yapılır." | Dekanlıktan dönemi açmasını isteyin. |
| "Dosyada ders bulunamadı." | Dosya biçimi hatalı; sayfadaki örnek sütunları kullanın. |

## 3. Elle ders tanımlama

Bologna'da olmayan bir ders için **Yönetim ▸ Dersler ▸ Yeni ders**: ders kodu, adı, dönem, yarıyıl, kredi, AKTS girip
**Oluştur**'a basın. Değerlendirme planı fakültenin not kurallarından gelir; dersin sorumlusu değiştirebilir.
Öğretim elemanlarının **ders açma talepleri** de **Onaylar / Talepler ▸ Onayıma düşenler**'e gelir; **Onayla** ile
ders açılır, **Reddet** ile gerekçeli reddedilir.

![Yeni ders](img/bolum-baskanligi-ders-tanimla.png)

![Ders açma talepleri](img/bolum-baskanligi-onaylar.png)

## 4. Derse öğretim elemanı atama

Bologna'da öğretim elemanı bilgisi yalnız koordinatör adıdır; kesin eşleştirmeyi bölüm başkanı yapar.

1. **Bölüm Dersleri**'nden dersi açın.
2. Sağ alttaki **Öğretim elemanları** kutusunda listeden kişiyi seçin, görevini (**Sorumlu** ya da **Yardımcı**)
   seçip **Ata**'ya basın. Başka bölüm ya da fakültedeki öğretim elemanları "bölüm · fakülte" adıyla listelenir.
3. Atamayı kaldırmak için kişinin yanındaki **×** düğmesine basın.

![Bölüm dersleri](img/bolum-baskanligi-bolum-dersleri.png)

## 5. Öğretim elemanı hesapları

**Yönetim ▸ Kullanıcılar ▸ Yeni kullanıcı**: kurum e-postası, ad soyad; rol **Öğretim Elemanı**; **Oluştur**.
![Öğretim elemanı hesabı](img/bolum-baskanligi-ogretim-elemani-hesabi.png)

Hesap şifresiz açılır; kişi şifresini "İlk giriş / Şifremi unuttum" ile kendisi belirler. Kurulumda bölümün
öğretim elemanları kurum verisinden hazır gelir. Hesabı pasife almak ya da **Şifreyi iptal et** için kullanıcıya
tıklayın.

![Kullanıcılar](img/bolum-baskanligi-kullanicilar.png)

| Mesaj | Anlamı |
| --- | --- |
| "Bölüm Başkanlığı yalnızca öğretim elemanı hesabı açabilir; bölüm başkanını Dekanlık atar." | Bölüm başkanı/Dekanlık rolünü Dekanlık verir. |
| "Bu bölümde hesap yönetme yetkiniz yok." | Yalnız kendi bölümünüzün hesaplarını yönetebilirsiniz. |

## 6. Değerlendirme raporlarını inceleme (Gönderildi / Revizyon)

Her dersin rapor durumu **Yönetim ▸ Dersler** listesinde rozetle görünür:

| Durum | Anlamı |
| --- | --- |
| **Taslak** | Öğretim elemanı hazırlıyor; dersin içeriğini göremezsiniz. |
| **Gönderildi** | Öğretim elemanı "Bölüm Başkanlığına Gönder" dedi; sınavlar, notlar ve raporlar size açıktır. |
| **Revizyon istendi** | Düzeltme istediniz; rapor öğretim elemanına döndü, yeniden gönderilene kadar kapalıdır. |

![Ders listesi ve rapor durumu](img/bolum-baskanligi-dersler-rapor-durumu.png)

Gönderilmiş bir dersi açtığınızda sınav raporlarını, dönem değerlendirmesini, MÜDEK örnek kâğıtlarını ve geçmiş
yılları görürsünüz; hiçbirini değiştiremezsiniz. Raporda düzeltilmesi gereken bir şey varsa:

1. Ders sayfasındaki **Revizyon gerekçesi** kutusuna neyin düzeltileceğini yazın.
2. **Revizyon iste**'ye basın. Rapor öğretim elemanına döner; öğretim elemanı ders sayfasında notunuzu görür,
   düzeltip yeniden gönderir.

![Revizyon isteme](img/bolum-baskanligi-revizyon-iste.png)

![Gönderilmiş ders](img/bolum-baskanligi-gonderilmis-ders.png)

| Mesaj | Anlamı |
| --- | --- |
| "Revizyon gerekçesi zorunludur." | Gerekçe yazın. |
| "Yalnızca gönderilmiş raporlar için revizyon istenir." | Rapor henüz gönderilmemiş ya da zaten revizyonda. |

## 7. İşlem kayıtları

**Yönetim ▸ İşlem kayıtları**: bölümünüzdeki kullanıcıların ve bölüm derslerinin işlem kayıtları. Filtreleyip
**Filtrelenenleri indir (CSV)** ile indirebilirsiniz.

![İşlem kayıtları](img/bolum-baskanligi-islem-kayitlari.png)
