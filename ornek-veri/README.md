# Örnek veri: Ayrık Matematik vize sınavı

Sunum ve deneme için hazırlanmış, birbiriyle tutarlı örnek veri. Öğrenci adları ve numaraları uydurmadır.

| Dosya | İçerik |
|---|---|
| `optik-ayrik-matematik-vize.txt` | Optik okuyucu çıktısı: 36 öğrenci, 20 soru, A ve B kitapçığı |
| `sinif-listesi-ayrik-matematik.xlsx` | Sınıf listesi (OGRENCINO, ADSOYAD): 38 öğrenci, 2'si sınava girmedi |
| `cevap-anahtari.txt` | A ve B kitapçıklarının cevap anahtarı ve B'nin soru sırası |
| `ogrenme-ciktilari.txt` | Dersin 4 öğrenme çıktısı |
| `sinav-kagidi-vize.txt` | 20 soruluk sınav kağıdı (yapay zeka eşleştirmesi için) |

## Verinin özellikleri

- Sorular 5'erli gruplar halinde dört konuya ayrılır: 1–5 önermeler (ÖÇ1), 6–10 kümeler (ÖÇ2), 11–15 sayma (ÖÇ3), 16–20 bağıntı ve fonksiyonlar (ÖÇ4).
- **Sayma konusu bilerek zor yapıldı.** Raporda ÖÇ3 yaklaşık %33 başarıyla "Yetersiz" çıkar; en çok yanlış yapılan sorular 15, 12 ve 11'dir.
- Sınıf ortalaması yaklaşık 56, başarı oranı yaklaşık %74.
- 8. satırda (Merve Aydın) öğrenci numarasının bir hanesi boş: sistem bu satırı "elle eşleştirilmeli" olarak gösterir.
- 4. satırda (Zeynep Çelik) 6. soruda iki şık işaretli: çoklu işaret yanlış sayılır.
- Bazı sorular boş bırakılmıştır; 13. soruda en çok seçilen yanlış şık B'dir.

## Sunumda adım adım

**1. Optik şablon:** kurulumda "Standart Optik Form" adıyla otomatik eklenir ve yeni sınavda hazır seçili gelir. Biçimi (Yönetim → Optik şablonlar):

| Alan | Başlangıç | Bitiş |
|---|---|---|
| Öğrenci no | 1 | 12 |
| Ad soyad | 13 | 30 |
| Kitapçık | 31 | 31 |
| Cevaplar başlangıcı | 32 | |

Seçenek sayısı 5, boş işareti boşluk, çoklu işaret `*`, kodlama UTF-8. Kaydetmeden önce "Önizleme"de dosyanın ilk satırlarını yapıştırıp doğru okunduğunu gösterebilirsiniz.

**2. Ders** (Yönetim → Dersler → Yeni): "Ayrık Matematik", Bilgisayar Mühendisliği. Kendinizi öğretim üyesi olarak atayın.

**3. Öğrenme çıktıları:** ders sayfasında "Dosyadan aktar" ile `ogrenme-ciktilari.txt`.

**4. Sınav:** Vize, 20 soru, 100 puan, 2 kitapçık. Ardından sınav sayfasında `sinav-kagidi-vize.txt`'i yükleyin; 20 sorunun metni otomatik okunur.

**5. Optik dosya:** `optik-ayrik-matematik-vize.txt`'i yükleyin. 8. satırı `203301017` numarasıyla elle eşleştirin.

**6. Cevap anahtarı:** her kitapçıkta "Optikten seç" listesinden bir satır seçince şıklar otomatik işaretlenir; `cevap-anahtari.txt`'e göre düzeltip kaydedin. Kaydedince öğrenciler puanlanır. Sonra sınavı "Tamamla".

**7. Kazanım eşleştirme:** `sinav-kagidi-vize.txt`'i sınav kağıdı olarak yükleyip yapay zekadan öneri alın (yapay zeka anahtarı tanımlıysa). Ya da elle bağlayın: 1–5 → ÖÇ1, 6–10 → ÖÇ2, 11–15 → ÖÇ3, 16–20 → ÖÇ4.

**8. Rapor:** ÖÇ3'ün zayıf çıktığını, 15, 12 ve 11. soruların öne çıktığını gösterin. PDF'i indirin.

## Sınıf listesi

Sınıf listesi yüklenince sistem, listede olup optik dosyada olmayan öğrencileri (bu örnekte 2 kişi) devamsız sayar. 8. satır için de adı benzeyen öğrenciyi önerir. Bu özelliğin arka ucu hazır, ama arayüzü yeni tasarımla gelecek. Şimdilik API üzerinden (Swagger) yüklenebilir:
`POST /api/exams/{sinavId}/class-list`, alan adı `file`.

Önerilen sıra: **önce sınıf listesi, sonra optik dosya.** Liste olmadan optik dosya yüklenirse, numarası listede olmayan öğrenciler yeni öğrenci olarak kaydedilir.

## Bologna ders listesi

`bologna-dersler.xlsx`: "Bologna'dan Dersleri Getir" (Dersler → Bologna'dan Dersleri Getir, Bölüm Başkanlığı) için örnek.
Üç ders (BM101, BM203 Ayrık Matematik, BM205) ve öğrenme çıktıları. Biçim: tek sayfa, her satır bir çıktı —
Ders Kodu | Ders Adı | Yarıyıl | Kredi | AKTS | ÖÇ No | Öğrenme Çıktısı. Sistem önce mevcut derslerle karşılaştırır,
onaylanınca uygular; soruya bağlı çıktı değiştirilmez.

`bologna-bilgisayar-muhendisligi.xlsx`: Selçuk Üniversitesi Bologna sayfasındaki Bilgisayar Mühendisliği lisans
programının bütün dersleri — 118 ders, 1–8. yarıyıl (zorunlu ve seçmeli), ders kodu, adı, yarıyılı ve AKTS'si.
Bologna listesinde kredi ve öğrenme çıktısı olmadığı için bu sütunlar boş; "Tür" ve "Koordinatör" bilgi amaçlıdır,
sistem okumaz. Aynı ekrandan yüklenince 118 ders yeni ders olarak önizlemede görünür.
