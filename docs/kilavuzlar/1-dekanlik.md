---
title: "Sınav Değerlendirme Sistemi — Dekanlık Kullanım Kılavuzu"
subtitle: "Selçuk Üniversitesi Teknoloji Fakültesi"
lang: tr
toc-title: "İçindekiler"
---

# Dekanlık Yönetimi kılavuzu

Dekanlık Yönetimi fakülte genelindeki ayarları yürütür: akademik dönemler, not kuralları, bölümler, bölüm başkanı
hesapları ve optik form şablonları. Dekanlık **ders, sınav ve öğrenci notu görmez**; fakülteyi öğrenci bilgisi
içermeyen özet raporlardan izler. Ders tanımı ve ders–öğretim elemanı eşleştirmesi Bölüm Başkanlığının işidir.

<!-- ORTAK -->

## Menü

| Menü | İşlev |
| --- | --- |
| Genel Bakış | Fakültenin özet raporu (dönem seçilir): ders sayısı, değerlendirmesi tamamlanan ders, bölüm karşılaştırması |
| Yönetim ▸ Dönemler | Akademik dönem açma, kapatma, arşivleme |
| Yönetim ▸ Not kuralları | Harf notu aralıkları, geçme notu, final alt sınırı, varsayılan değerlendirme planı, çıktı eşikleri |
| Yönetim ▸ Fakülte / Bölümler | Fakülte bilgisi, bölüm ekleme |
| Yönetim ▸ Kullanıcılar | Bölüm başkanı ve Dekanlık hesapları |
| Yönetim ▸ Optik şablonlar | Optik okuyucu dosyasının alan konumları |
| Yönetim ▸ Bölüm / Fakülte raporu, Geri dönüşüm | Raporlar; silinen ders ve sınavları geri yükleme |
| Yönetim ▸ İşlem kayıtları | Fakültedeki tüm kullanıcıların işlem kayıtları |
| Onaylar / Talepler | Optik form talepleri |

## 1. Genel Bakış (fakülte raporu)

Sağ üstten dönemi seçin. Kartlar fakültedeki ders sayısını, değerlendirmesi tamamlanan dersleri, ders kaydı olan
öğrenci sayısını ve yetersiz öğrenme çıktısı olan dersleri gösterir. **Bölümler** tablosunda bölüm adına tıklayınca
bölüm raporu açılır. **Derslerin değerlendirme durumu** tablosu eksik kalan işleri (sınavı girilmemiş, finali
olmayan, önlemi yazılmamış ders) "Eksik" olarak işaretler. Rapor **PDF / Excel / Word** olarak indirilir.

![Genel Bakış](img/dekanlik-genel-bakis.png)

## 2. Akademik dönemler

**Yönetim ▸ Dönemler**. Tablo her dönemin durumunu ve ders sayısını gösterir.

1. Yeni dönem için sayfanın altındaki **Yeni dönem aç** bölümünde akademik yılı (ör. 2026-2027) ve dönemi
   (Güz / Bahar / Yaz) seçip **Aç**'a basın.
2. Dönem bitince satırdaki **Kapat**'a basın. Kapalı dönemde ders eklenmez, sınav ve not değiştirilmez; raporlar görünür.
3. Kapalı dönem gerekirse **Yeniden aç** ile açılır. **Arşivle** kalıcıdır; arşivdeki dönem yeniden açılmaz.

![Dönemler](img/dekanlik-donemler.png)

**Dikkat:** Ders eklenmiş bir dönem silinmez; kapatılıp arşivlenir.

| Mesaj | Anlamı |
| --- | --- |
| "Akademik yıl art arda iki yıl olmalı (ör. 2026-2027)." | Yıl biçimi hatalı. |
| "Bu akademik yıl ve dönem fakültede zaten açılmış." | Aynı dönem ikinci kez açılamaz. |
| "Dersi olan dönem silinemez; kapatılıp arşivlenebilir." | Dönemi silmek yerine kapatın. |

## 3. Not kuralları

**Yönetim ▸ Not kuralları**. Kurallar **sürüm** olarak yayımlanır; yayımlanan sürüm değiştirilmez, değişiklik yeni
sürümdür. Yeni sürüm seçilen yürürlük dönemine ve sonraki açık dönemlere uygulanır; kapalı ve arşivdeki dönemler
eski sürümde kalır, böylece kesinleşmiş notlar değişmez.

1. Harf tablosunda her harfin alt sınırını (100 üzerinden) ve katsayısını girin. Satırı silmek için harfini boşaltın.
   Puan tam sayıya yukarı yuvarlanır (89,5 → 90).
2. **En düşük geçer harf**, **Sınav geçme puanı** ve **Final/bütünleme alt sınırı**nı girin (finalde bu puanın
   altında kalan öğrenci en düşük harfi alır).
3. **Yeni derslerin varsayılan değerlendirme planı**: vize, kısa sınav, ödev, uygulama, proje, final için adet ve yüzde
   ağırlık. Toplam 100 olmalıdır. Sorumlu öğretim elemanı kendi dersinin planını açık dönemde değiştirebilir.
4. Öğrenme çıktısı **Yetersiz** ve **Yeterli** eşiklerini (%) girin.
5. Yürürlük tarihini ve dönemini seçip **Yeni sürümü yayımla**'ya basın ve onaylayın.

![Not kuralları](img/dekanlik-not-kurallari.png)

| Mesaj | Anlamı |
| --- | --- |
| "Aynı harf notu birden fazla kez kullanılamaz." / "Alt sınırlar 0-100 arasında ve farklı olmalı." | Harf tablosunu düzeltin. |
| "En düşük harfin alt sınırı 0 olmalı." | Son satırın alt sınırı 0 olmalı. |
| "Geçer harf, harf aralıklarından biri olmalı." | Tabloda olmayan harf seçildi. |
| "Yürürlük dönemi açık olmalı; kapalı ve arşivdeki dönemlerin kuralları değişmez." | Açık bir dönem seçin. |

## 4. Bölümler ve fakülte

**Yönetim ▸ Bölümler**: alttaki **Yeni bölüm** bölümünde adı yazıp **Ekle**'ye basın. Kurulumda fakültenin bölümleri
kurum verisinden hazır gelir.

![Bölümler](img/dekanlik-bolumler.png)

Her Dekanlık yalnız **kendi fakültesini** görür ve yönetir. **Kurulum sorumlusu** (canlı ortamda `Seed__AdminEmail`
adresi) **Yönetim ▸ Fakülte** sayfasında tüm fakülteleri görür; bir fakültenin yanındaki **Yönet** düğmesiyle o
fakültenin Dekanlık sayfalarına (bölümler, dönemler, kullanıcılar, raporlar) geçer ve ilk Dekanlık hesabını atar.

## 5. Kullanıcılar: bölüm başkanı atama

Dekanlık **bölüm başkanı ve Dekanlık** hesaplarını açar; öğretim elemanı hesaplarını bölümün Bölüm Başkanlığı açar.

1. **Yönetim ▸ Kullanıcılar ▸ Yeni kullanıcı**.
2. Kurum e-postasını, ad soyadı (isteğe bağlı sicil no) yazın; **Bölüm Başkanlığı** rolünü işaretleyin (bölüm başkanı
   aynı zamanda ders veriyorsa **Öğretim Elemanı** da işaretlenir) ve bölümü seçin. **Oluştur**'a basın.
3. Hesap **şifresiz** açılır. Kişiye yalnız sistem adresini ve e-postasını bildirin; kişi "İlk giriş / Şifremi
   unuttum" ile şifresini kendisi belirler.

**Mevcut öğretim elemanını bölüm başkanı yapmak:** Fakültedeki öğretim elemanlarının hesapları kurulumda hazırdır
(Bologna). Listede fakültenin bütün hesapları (öğretim elemanları, araştırma görevlileri, yöneticiler) bölüme göre
sıralı görünür; bölüm kutusuyla süzebilir ya da adı arayabilirsiniz. Kişinin düzenle düğmesine basın,
**Bölüm Başkanlığı** (ya da **Dekanlık**) rolünü işaretleyip kaydedin. Rolü kaldırmak için işareti kaldırın.

![Kullanıcılar](img/dekanlik-kullanicilar.png)

![Yeni kullanıcı](img/dekanlik-kullanici-olustur.png)

Listede kullanıcıya tıklayınca düzenleme formu açılır: roller, bölüm ve **Aktif (giriş yapabilir)** anahtarı buradan
değiştirilir (pasif hesap giriş yapamaz). **Şifreyi iptal et** düğmesi mevcut şifreyi geçersiz kılar; kişi bir
sonraki girişte e-posta koduyla yeni şifre belirler.

| Mesaj | Anlamı |
| --- | --- |
| "Bu e-posta ile kayıtlı bir kullanıcı var." | Hesap zaten var; listeden düzenleyin. |
| "Dekanlık yalnız bölüm başkanı tanımlar; öğretim elemanı hesabını bölümün Bölüm Başkanlığı açar." | Yalnız Öğretim Elemanı rolüyle hesap açılamaz. |
| "En az bir rol seçilmeli." / "Bölüm seçilmeli." | Formu tamamlayın. |
| "Fakültede en az bir aktif Dekanlık Yönetimi hesabı kalmalı." | Son Dekanlık hesabı pasife alınamaz. |

## 6. Optik şablonlar

Optik okuyucunun ürettiği metin dosyasında her alanın (öğrenci no, ad soyad, kitapçık, cevaplar) satırdaki
konumunu tanımlar. Öğretim elemanları sınav sihirbazında bu şablonlarla dosya yükler.

1. **Yönetim ▸ Optik şablonlar ▸ Yeni şablon**.
2. Şablon adını, alanların başlangıç–bitiş konumlarını (1'den başlar, bitiş dahil), şık sayısını, boş ve çoklu işaret
   karakterlerini ve karakter kodlamasını (Türkçe Windows dosyaları için windows-1254) girin.
3. **Satır önizlemesi**ne optik dosyanızdan bir satır yapıştırın; renkli bloklar alanları gösterir, kenarlarından
   sürükleyerek konumları ayarlayabilirsiniz.
4. **Aktif** işaretli olarak **Oluştur**'a basın.

![Optik şablonlar](img/dekanlik-optik-sablonlar.png)

![Yeni optik şablon](img/dekanlik-optik-sablon-olustur.png)

**Dikkat:** Kilitli sınavda kullanılan şablonun alan düzeni değiştirilemez; yeni şablon açın. Öğretim elemanları yeni
form için **Onaylar / Talepler** üzerinden "optik form talebi" gönderebilir; talebi buradan onaylarsınız.

![Onaylar](img/dekanlik-onaylar.png)

## 7. İşlem kayıtları

**Yönetim ▸ İşlem kayıtları**. Fakültenizdeki tüm kullanıcıların işlemleri ve kullanıcısız sistem kayıtları (hatalar,
başarısız girişler) listelenir. Kullanıcı e-postası, işlem türü, kayıt türü ve tarih aralığıyla filtreleyin; satırın
sağındaki ok önceki/sonraki değerleri gösterir. **Filtrelenenleri indir (CSV)** düğmesi listeyi Excel'de açılabilen
dosya olarak indirir.

![İşlem kayıtları](img/dekanlik-islem-kayitlari.png)

## 8. Geri dönüşüm

Silinen ders ve sınavlar kalıcı olarak silinmez; **Yönetim ▸ Geri dönüşüm**'de listelenir ve **Geri yükle** ile
döndürülür.

![Geri dönüşüm](img/dekanlik-geri-donusum.png)
