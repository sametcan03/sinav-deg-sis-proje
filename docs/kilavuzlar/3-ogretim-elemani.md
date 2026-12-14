---
title: "Sınav Değerlendirme Sistemi — Öğretim Elemanı Kullanım Kılavuzu"
subtitle: "Selçuk Üniversitesi Teknoloji Fakültesi"
lang: tr
toc-title: "İçindekiler"
---

# Öğretim Elemanı kılavuzu

Öğretim elemanı, Bölüm Başkanlığının kendisini atadığı derslerin sınavlarını değerlendirir: optik okuyucu dosyasını
ve sınıf listesini yükler, cevap anahtarını girer, notları düzenler, soruları öğrenme çıktılarına bağlar, raporları
alır ve hazır olunca raporları **Bölüm Başkanlığına Gönder**ir.

Derste iki görev vardır:

| Görev | Yapabildikleri |
| --- | --- |
| **Sorumlu** | Dersin tüm işleri; değerlendirme planı ve öğrenme çıktıları; yardımcı atama/kaldırma; raporu gönderme/geri çekme |
| **Yardımcı** | Sınav, puanlama, eşleştirme ve rapor işleri; ders ayarlarını değiştiremez, yardımcı atayamaz, rapor gönderemez |

Başka bir bölüm ya da fakültede de ders veriyorsanız aynı hesapla o derslerinizi de görürsünüz.

<!-- ORTAK -->

## Menü

| Menü | İşlev |
| --- | --- |
| Derslerim | Atandığınız dersler (dönem dönem); **Ders Açma Talebi** |
| Sınavlar | Derslerinizin tüm sınavları; **Yeni sınav** |
| Onaylar / Talepler | Ders açma ve optik form talepleriniz |
| İşlem kayıtları | Sizin ve derslerinizdeki yardımcıların işlem kayıtları |

## 1. Derslerim ve ders sayfası

**Derslerim** sayfası derslerinizi kartlar halinde gösterir; kartın altındaki rozetler girilmiş sınavlardır (Vize,
Final…). Listede olmayan bir ders için **Ders Açma Talebi** gönderin; talep Bölüm Başkanlığının onayına düşer.

![Derslerim](img/ogretim-elemani-derslerim.png)

Ders kartına tıklayınca ders sayfası açılır:

- **Rapor durumu** (en üstte): Taslak / Gönderildi / Revizyon istendi (bkz. bölüm 8).
- **Sınav kutuları**: değerlendirme planındaki her sınav (Vize %40, Final…) için "Sınav girilmedi" ya da sınavın
  durumu. Final vizeden, bütünleme final ve vizeden sonra girilebilir. Plan dışı sınavlar (proje, ödev, uygulama,
  kısa sınav) da girilebilir; dönem notuna katılmaz.
- **Dönem Değerlendirme**, **Dersin Öğrencileri**, **Soru Bankası**, **MÜDEK Örnek Kâğıtları**, **Geçmiş Yıllar**.
- **Öğrenme çıktıları**: Bologna'dan gelir. Eksikse **Tek ekle**, **Metinden aktar** ya da **Dosyadan aktar** ile eklenir.
- **Değerlendirme planı**: bileşen ağırlıkları (Vize, Kısa Sınav, Ödev, Uygulama, Proje, Final; toplam 100).
  Ağırlığı 0 olan bileşen plana girmez; aynı türden sınavlar eşit ağırlıkla ortalanır; bütünleme yalnız finalin
  yerine geçer. **Planı kaydet** (yalnız sorumlu).
  **Grup içi ağırlık:** "Yarıyıl içi bileşenleri grup içi paylarla gir" seçilirse vize, kısa sınav, ödev, uygulama ve
  proje kendi aralarında 100'e tamamlanan paylarla girilir (ör. vize 70, proje 20, kısa sınav 10) ve grup dönem notuna
  **Yarıyıl içi grubu %** kutusundaki oranla (ör. 40) katılır; final kalan payı (60) otomatik alır. Formun altında
  dönem notuna etkin ağırlıklar gösterilir (vize %28, proje %8, kısa sınav %4, final %60).
- **Öğretim elemanları**: sorumlu, listeden **Yardımcı öğretim elemanı seçin** ile yardımcı atar, **×** ile kaldırır.

![Ders sayfası](img/ogretim-elemani-ders-sayfasi.png)

## 2. Sınav oluşturma

**Sınavlar ▸ Yeni sınav** (ya da ders sayfasındaki sınav kutusu): ders, **Sınav adı**, **Tarih**, **Tür** (Vize, Final,
Bütünleme, Proje, Ödev, Uygulama, Kısa Sınav), **Biçim** (Çoktan seçmeli, Açık uçlu, Karma), **Soru sayısı**,
**Toplam puan**, **Optik şablon** ve **Kitapçık** sayısı girilip **Oluştur**'a basılır. Toplam puan sorulara eşit
dağıtılır. Sınav kâğıdını (PDF, Word, metin) yüklerseniz numaralı sorular okunup soru metinleri doldurulur; puanlama
için gerekli değildir.

![Sınavlar](img/ogretim-elemani-sinavlar.png)

Sınav durumları: **Taslak** (düzenleniyor) → **Tamamlandı** (sonuçlar hesaplandı, raporlar açık) → **Kilitli**
(hiçbir değişiklik yapılamaz). Tamamlanmış sınavı **Taslağa döndür** ile yeniden düzenleyebilir, **Kilitle** ile
kesinleştirebilirsiniz. Kilidi yalnız Dekanlık açar.

## 3. Değerlendirme sihirbazı (5 adım)

Çoktan seçmeli sınav sihirbazla değerlendirilir. Üstteki adım çubuğu nerede olduğunuzu gösterir; **Geri / İleri** ile
adımlar arasında gezinir, **Sıfırla** ile adımı temizlersiniz.

### Adım 1 — Dosya Yükleme

- **Optik Okuyucu Dosyası (.txt)**: optik okuyucunun ürettiği dosya. Dekanlığın tanımladığı güncel optik format
  kullanılır; soru ve kitapçık sayısı dosyadan otomatik belirlenir.
- **Sınıf Listesi (.xlsx)**: öğrenci no ve ad soyad. Biçim için **Sınıf Listesi Formatı Nasıl Olmalı?** bağlantısına bakın.

![Adım 1](img/ogretim-elemani-sihirbaz-1.png)

### Adım 2 — Cevap Anahtarı

Maksimum puan, soru ve kitapçık sayısını kontrol edin (**Uygula**). Her kitapçık için şıkları işaretleyin ya da
**Optikten seç** ile cevap anahtarı formunu veya tam puan alan bir öğrencinin satırını seçin; şıklar otomatik
işaretlenir, sonra düzeltebilirsiniz. Soru ya da kitapçık sayısını değiştirirseniz girilmiş anahtarlar silinir.

![Adım 2](img/ogretim-elemani-sihirbaz-2.png)

### Adım 3 — Veri Eşleştirme

Optikteki satırlar sınıf listesiyle eşleştirilir ("38 / 38 satır eşleşti"). Sınıf listesinde olup optikte çıkmayan
öğrenciler ayrıca listelenir. Kâğıdı okutulamayan öğrenci için **Optikte okunmayan öğrenci için cevap gir**: öğrenci
no ve cevapları soru sırasıyla yazın (A–E, boş için -), **Kaydet ve puanla**. Bu kayıt yeni optik dosya yüklense de korunur.

![Adım 3](img/ogretim-elemani-sihirbaz-3.png)

### Adım 4 — Not Düzenleme

Ham puan, eklemeler, düzeltilmiş puan ve harf notu tablosu. **Proje Notları Yükle** ve **Bonus Ekle** ile puana
ekleme yapılır. Ek puanla düzeltilmiş puan sınavın toplam puanını aşamaz; tavana takılan öğrenci sayısı bildirilir.
Sınava girmeyen öğrenci **G** görünür. Harf notu dönem notuna (değerlendirme planına) göredir.
Altta özet istatistikler (giren, ortalama, medyan, standart sapma, en yüksek/düşük) ve **Excel'e Aktar** vardır.

![Adım 4](img/ogretim-elemani-sihirbaz-4.png)

### Adım 5 — Öğrenme Çıktıları

Her soruyu ilgili öğrenme çıktılarına bağlayın (tablodaki kutucuklar). **Öğrenme Çıktılarını Getir** dersin
çıktılarını getirir; **Yeni Öğrenme Çıktısı Ekle** ile eklenebilir. **Kağıdı yükle, yapay zeka ile eşle**
sınav kâğıdına göre öneri yapar; öneriyi kontrol edip düzeltin. **Kaydet ve Analizi Gör** ile sınav tamamlanır ve
rapora geçilir.

Birden çok kitapçık varsa bu adımda **Kitapçık Soru Eşleştirme** tablosu da çıkar: B (ve sonraki) kitapçığın her
sırasındaki sorunun A kitapçığındaki numarasını seçin. Şıklar da karıştırıldıysa **Şık sırası** satırına o kitapçığın
A, B, C... şıklarının A kitapçığındaki karşılığını yazın (ör. **CABDE**: bu kitapçığın A şıkkı A kitapçığındaki C'dir);
boş bırakılan soru aynı sıradadır. Şık sırası, şık dağılımı ve en çok seçilen yanlış şık analizinin kitapçıklar
arasında doğru toplanması içindir; puanlama her kitapçığın kendi cevap anahtarıyla yapılır.

![Adım 5](img/ogretim-elemani-sihirbaz-5.png)

## 4. Sınav sayfası sekmeleri

Tamamlanmış sınavın sayfasında sekmeler: **Genel ve sorular**, **Optik veri**, **Cevap anahtarı**, **Sonuçlar**,
**Kazanım eşleştirme**, **Rapor**, **Öğrenci analizi**, **Sürümler**.

![Sınav ayrıntısı](img/ogretim-elemani-sinav-ayrinti.png)

- **Optik veri / Cevap anahtarı / Sonuçlar**: okunan satırlar, anahtar ve öğrenci puanları.

  ![Optik kayıtlar](img/ogretim-elemani-optik-kayitlar.png)

  ![Sonuçlar](img/ogretim-elemani-sonuclar.png)

  ![Cevap anahtarı](img/ogretim-elemani-cevap-anahtari.png)

  ![Puan tablosu](img/ogretim-elemani-puan-tablosu.png)

- **Kazanım eşleştirme**: soru–öğrenme çıktısı tablosu (sihirbazın 5. adımıyla aynı).

  ![Kazanım eşleştirme](img/ogretim-elemani-cikti-eslestirme.png)

- **Sürümler**: cevap anahtarı ve not değişikliklerinin geçmişi; kim, ne zaman, ne değiştirdi.

  ![Sürüm geçmişi](img/ogretim-elemani-surum-gecmisi.png)

## 5. Sınav raporu

**Rapor** sekmesi: öğrenci sayısı, ortalama, medyan, standart sapma, en düşük/yüksek, başarı oranı ve
**güvenirlik (KR-20)**. **Kazanım analizi** tablosu her öğrenme çıktısı için soruları, başarı yüzdesini, %50 altında
kalan öğrenci oranını, düzeyi ve en zayıf soruları gösterir; satırın altındaki "Hesap" satırı yüzdenin nasıl
hesaplandığını açıkça yazar.

- **Yapay zeka değerlendirmesi ▸ Yorum oluştur**: istatistiklere dayanarak eksik kalınan kazanım ve konuları yazar.
- **Sınavın genel değerlendirmesi**: kendi metninizi yazın ya da **Yapay zeka yorumunu aktar** ile yorumu kutuya alıp
  düzenleyin, **Kaydet**. Kaydedilen metin PDF, Word ve Excel raporlarında yapay zekâ yorumunun yerine yer alır; boş
  kaydederseniz kaldırılır. Kilitli sınavda değiştirilemez.
- **Öğretim elemanı değerlendirmesi**: alınacak önlemi ve dayanağını (ÖÇ, sorular) yazıp **Ekle**.
- **İndir**: PDF, Word, Excel; **Kimlikli Excel** öğrenci kimlikli listedir (indirme işlem kaydına yazılır).
  **İyileştirme raporu** önlemleri ayrıca PDF/Excel/Word verir.

![Sınav raporu](img/ogretim-elemani-sinav-raporu.png)

## 6. Dönem değerlendirmesi, soru bankası, geçmiş yıllar

- **Dönem Değerlendirme** (ders sayfasından): plana göre ağırlıklı ortalama, harf notu dağılımı, başarı özeti ve
  öğrenci notları. Eksik bileşen varsa uyarı yazar (ör. "Derste final sınavı yok; harf notları kesinleşmedi").
  Final ya da bütünleme puanı fakültenin final alt sınırının altında kalan öğrenci FF alır.

  ![Dönem değerlendirmesi](img/ogretim-elemani-donem-degerlendirmesi.png)

- **Soru Bankası**: dersin sınavlarında sorulmuş sorular.

  ![Soru bankası](img/ogretim-elemani-soru-bankasi.png)

- **Geçmiş Yıllar**: aynı kodlu dersin önceki dönem sonuçları.

  ![Geçmiş yıllar](img/ogretim-elemani-gecmis-yillar.png)

## 7. MÜDEK örnek kâğıtları

Ders sayfasındaki **Örnek Kâğıtları Göster**: her sınav için yüksek, orta ve düşük başarılı öğrencilerin kâğıtları.
Üstteki kutulara her gruptan kaç kâğıt istediğinizi yazın (0–20) ve **Uygula**'ya basın. Orta grup ortalamaya en
yakın kâğıtlardır; bir kâğıt iki grupta yer almaz. Her kâğıtta soru, öğrencinin cevabı, **Sonuç** (Doğru / Kısmi /
Yanlış / Boş), puan ve ilgili ÖÇ ile doğru/yanlış/boş sayıları görünür. Belge olarak indirilebilir.

![MÜDEK örnek kâğıtları](img/ogretim-elemani-mudek-ornek-kagitlar.png)

## 8. Raporu Bölüm Başkanlığına gönderme

Bölüm başkanı dersinizin sınavlarını, notlarını ve raporlarını **siz gönderene kadar göremez**.

1. Değerlendirme bitince ders sayfasının üstündeki **Bölüm Başkanlığına Gönder**'e basın. Durum **Gönderildi** olur.

   ![Taslak](img/ogretim-elemani-rapor-durumu-taslak.png)

2. Düzeltme yapmanız gerekirse **Geri çek** ile raporu taslağa alıp yeniden gönderebilirsiniz.

   ![Gönderildi](img/ogretim-elemani-rapor-durumu-gonderildi.png)

3. Bölüm başkanı revizyon isterse durum **Revizyon istendi** olur ve **Bölüm başkanının revizyon notu** ders
   sayfasında görünür. Düzeltip yeniden **Bölüm Başkanlığına Gönder**'e basın.

Yalnız dersin sorumlusu gönderebilir ve geri çekebilir; dönem kapandıktan sonra durum değiştirilemez.

## 9. Talepler ve işlem kayıtları

- **Onaylar / Talepler**: **Ders açma talebi** (Bölüm Başkanlığına) ve **Optik form talebi** (Dekanlığa; okuyucunun
  alan konumlarıyla). Onay bekleyen talebi **Talebi geri çek** ile geri alabilirsiniz.

  ![Talepler](img/ogretim-elemani-onaylar.png)

- **İşlem kayıtları**: sizin ve sorumlusu olduğunuz derslerdeki yardımcıların işlemleri; **CSV** olarak indirilebilir.

  ![İşlem kayıtları](img/ogretim-elemani-islem-kayitlari.png)
