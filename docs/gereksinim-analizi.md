# Gereksinim Analizi ve Yapılacaklar

Kaynak: **"Sınav Başarısı Analiz ve Değerlendirme Sistemi — Yazılım Geliştirme ve Sistem Gereksinimleri Yönergesi"**
(özgün belge: `docs/gereksinim-yonergesi.docx`). Bu belge, yönergeyi 17 Kasım 2026 itibarıyla koddaki durumla
karşılaştırır ve işleri **yapılacak sırayla** listeler. İşler bu sırayla, birer birer yapılır; her iş bitince
burada işaretlenir.

Durum işaretleri: ✓ var · ◐ kısmen · ✗ yok

---

## 1. Karşılaştırma

### Roller ve yönetim (yönerge §2, Aşama 1–2)
| Gereksinim | Durum | Not |
| --- | --- | --- |
| Ders/bölüm bazında erişim kontrolü | ✓ | `CourseService.VisibleCoursesAsync`, test betikleri |
| Dekanlık: akademik yıl ve güz/bahar dönemi açar, kapatır, arşivler | ✓ | `AcademicTerm` + Dönemler sayfası (1.2) |
| Dekanlık: harf notu aralıkları ve varsayılan sınav ağırlıkları | ✓ | Not kuralları ekranı (1.5) |
| Dekanlık: optik form şablonu | ✓ | Optik şablonlar + satır önizlemesi |
| Dekanlık: fakülte/bölüm raporları, işlem ve hata kayıtları | ✓ | Fakülte/bölüm raporu (7.2), denetim kayıtları; beklenmeyen hatalar denetimde "Hata" (`ErrorLog`) |
| Bölüm Başkanlığı: ders tanımlama, öğretim elemanı atama, hesap/şifre sıfırlama | ✓ | 1.3 |
| Bölüm Başkanlığı: değerlendirmelerin tamamlanmasını izleme | ✓ | Bölüm raporu, tamamlanma (7.2) |
| Yardımcı öğretim elemanı (öğretim elemanı atar/kaldırır; başkasını atayamaz, ayar değiştiremez) | ✓ | 1.4 |
| Bologna'dan ders ve öğrenme çıktısı aktarma; eski/yeni karşılaştırma ve onay | ✓ | Excel/CSV'den (2.1, 2.2); doğrudan Bologna bağlantısı yok |
| Merkezi kural değişikliklerinin yürürlük tarihi ve dönemle sürümlenmesi | ✓ | Not kuralları (1.5); çıktı, anahtar, şablon sürümleri 2.3 ve 3.5 |

### Sınav süreci (§3, Aşama 3–4)
| Gereksinim | Durum | Not |
| --- | --- | --- |
| Optik (.txt) ve öğrenci listesi (.xlsx) yükleme | ✓ | |
| Eşleştirme: numara + kitapçık, boş/çift işaret, şüpheli eşleşme onaysız birleşmez | ✓ | Öneri + elle eşleştirme |
| Yeni optik şablonun kod değişikliği olmadan tanımlanması | ✓ | |
| İptal soru, çoklu doğru şık, farklı kitapçık, proje ve bonus puan | ✓ | |
| Not değişikliğinde eski/yeni değer, kullanıcı, tarih, gerekçe | ✓ | `score_adjustments` + denetim kaydı |
| Sınav türü: **karma** | ✓ | 3.3 |
| Bileşenler: proje, ödev, uygulama, kısa sınav | ✓ | 3.1; dönem notuna katkı: değerlendirme planı (3.2) |
| Dersin değerlendirme planı (ağırlıklar, bütünlemenin finalin yerine geçmesi) | ✓ | 3.2 |
| Soru dosyası (PDF/Word) yükleme | ✓ | Soru metinleri okunuyor |
| Yapay zekânın soru dosyasından cevap anahtarı ayrıştırması (numara, metin, şık, cevap, puan) + onay; okunamayan kısmı uydurmaması | ✓ | 4.1 |
| Açık uçlu: öğrenciye soru soru puan girişi | ✓ | Puan tablosu (3.4) |

### Yapay zekâ (§4)
| Gereksinim | Durum | Not |
| --- | --- | --- |
| Soru–çıktı eşleştirme önerisi; kabul/düzenle/sil | ✓ | |
| Birincil/ikincil ilişki, kısa gerekçe | ✓ | 4.2 |
| Çok çıktılı soruda puan dağılımı, çift sayım olmaması | ✓ | 4.2 |
| Gerekçeli iyileştirme önerileri; öğretim elemanının kabul/düzenleme/kendi değerlendirmesi | ✓ | 6.1 |
| Model ve sürümünün kaydı | ✓ | `AiModel` |
| Yapay zekâya kimliksizleştirilmiş veri gönderilmesi | ✓ | 4.3 (test ile) |

### Analizler ve raporlar (§5)
| Gereksinim | Durum | Not |
| --- | --- | --- |
| Sınıf geneli: ortalama, medyan, std, min/maks, katılım, geçme oranı, harf dağılımı | ✓ | |
| Soru bazlı: doğru/yanlış/boş oranı, güçlük, ayırt edicilik | ✓ | |
| Soru bazlı: şık tercihlerinin tam dağılımı | ✓ | 5.1 |
| Soru bazlı: açık uçlu puan dağılımı | ✓ | 5.1 |
| Öğrenme çıktısı: soru sayısı, puan, başarı, "Ölçülmedi" | ✓ | |
| Öğrenme çıktısı: ayarlanabilir başarı eşikleri, hesabın gösterilmesi | ✓ | 1.5, 5.2 |
| Öğrenci bazlı: cevaplar, puanlar, çıktı başarısı | ✓ | 5.2 |
| Yüksek/orta/düşük başarıdan örnek kâğıtlar; toplu raporda kimlik gizleme | ✓ | 5.3 |
| Dönem sonu birleşik sonuç (tek final, proje ağırlıklı dersler dâhil) | ✓ | 3.2 |
| Önceki dönemlerle karşılaştırma, değişen çıktıların belirtilmesi | ✓ | 5.4 |
| PDF ve Excel (yedi rapor türünün hepsi) | ✓ | 6.2 |
| Word | ✓ | 7.1 |
| Bölüm ve fakülte raporları | ✓ | 7.2 |
| Rapor üst bilgisi: yıl, dönem, bölüm, ders, öğretim elemanı, sınav türü, tarih | ✓ | 6.2 `ReportHeaderDto` |
| Raporla ekranın aynı değerleri vermesi | ✓ | 6.2 (test ile) |
| MÜDEK: kararlaştırılan önlemler ve sonraki dönem etkileri | ✓ | 7.3 |
| Soru bankası ve tekrar kullanılan sorunun geçmiş başarısı | ✓ | 7.4 |

### Güvenlik ve veri bütünlüğü (§6)
| Gereksinim | Durum | Not |
| --- | --- | --- |
| Şifreler hash'li; tahmin edilebilir varsayılan şifre yok | ✓ | |
| Kritik işlem ve not değişikliklerinin denetim kaydı | ✓ | Yardımcı atamaları da (görev bilgisiyle) |
| Çıktılar, cevap anahtarı, optik şablon ve not kurallarının sürümlenmesi; arşivdeki dönemin etkilenmemesi | ✓ | 1.5, 2.3, 3.5 |
| Yedekleme, veri kurtarma, işlem geri alma | ✓ | 7.5 |
| KVKK ve kurum bilgi güvenliği | ✓ | Kısıtlı DB hesabı, docs/kvkk-ve-yayin.md (7.6). Gerçek veri için kurum içi barındırma / BİDB onayı |
| Çok fakülteli kullanıma uygunluk | ✓ | |

### Kabul kriterleri (§8)
| # | Kriter | Durum |
| --- | --- | --- |
| 1 | Öğretim elemanı başka derse, bölüm başkanı başka bölüme erişemez | ✓ (`RoleTests`, betik) |
| 2 | Yardımcı öğretim elemanı atanır ve yetkisi kaldırılır | ✓ (`AssistantTests`, `test-assistants.sh`) |
| 3 | Bologna değişiklikleri eski kayıtları bozmaz | ✓ (`BolognaTests`; soruya bağlı çıktı korunur; tam sürümleme 2.3) |
| 4 | Kitapçıklar doğru puanlanır; boş, çift, hatalı numaralı kayıtlar yönetilir | ✓ (`GradingServiceTests`) |
| 5 | Yapay zekânın yanlış ayrıştırdığı cevap anahtarı düzeltilebilir | ✓ (`AiStageTests`, `test-ai.sh`) |
| 6 | Bir soru birden fazla çıktıyla ilişkilendirilebilir | ✓ (puan payı, çift sayım yok: `AiStageTests`, `test-ai.sh`) |
| 7 | Not düzeltmeleri istatistiğe yansır; arşivdeki dönem yeni ayarlardan etkilenmez | ✓ (`GradingRulesTests`, `test-rules.sh`, `GradingServiceTests`) |
| 8 | Yapay zekâ önerileri sayısal analizlerle tutarlı | ✓ (`ImprovementTests`, `test-ai.sh`) |
| 9 | İndirilen raporlar ekranla aynı | ✓ (`ImprovementTests`, `test-ai.sh`) |

Birim testleri `tests/Sds.Application.Tests` altında (1.1); her push'ta GitHub Actions'ta çalışır ve yayın testler
geçmeden yapılmaz. Kabul kriterleri testle kanıtlanmalı.

---

## 2. Yapılacaklar (sırayla)

Her iş: önce veri modeli + servis + **test**, sonra ekran. Bir iş bitmeden sonrakine geçilmez.
Canlı yayın `main`'e her push'ta tetiklendiği için işler ayrı dalda yapılıp bitince birleştirilir.

### Aşama 1 — Temel yapı (kritik)
- [x] **1.1 Test altyapısı ve mevcut kuralların testleri.** Puanlama (yukarı yuvarlama, iptal soru, çoklu doğru,
      kitapçık), harf notu, dönem notu, eşleştirme kuralları. Sonraki her değişiklik bu testlerle korunur.
      *Yapıldı:* `tests/Sds.Application.Tests` (xUnit + EF Core InMemory), 64 test: harf notu ve yuvarlama, dönem notu
      (`TermGrade`, `TermReportService`'ten ayrıldı), soru puanları ve iptal, kitapçık sırası, optik satır ayrıştırma,
      öğrenci eşleştirme, `GradingService` uçtan uca puanlama ve ek puan. CI: `.github/workflows/test.yml`.
      *Yönergeye göre tamamlandı (2026-12-08):* Yönerge test altyapısı istemiyor ama kabul kriterlerinin hepsi testle
      gösteriliyor (sentetik veri): birim 265, API betikleri ve tarayıcı testi CI'da.
- [x] **1.2 Akademik dönem.** `AcademicTerm` (yıl, güz/bahar/yaz, durum: açık/kapalı/arşiv). Dersler döneme bağlanır;
      Dekanlık dönemi açar, kapatır, arşivler. Kapalı ve arşivdeki dönemde veri değişmez.
      *Yapıldı:* `akademik_donemler` tablosu; `AkademikDonemler` migration'ı derslerdeki yıl/dönem metnini veri kaybı
      olmadan taşır (geri alma da denendi). Akış: Açık ⇄ Kapalı → Arşiv (arşiv kalıcı); dersi olmayan dönem silinir.
      Yönetim: Admin ve Dekan (açık soru 2 çözülünce "Dekanlık Yönetimi"ne bağlanacak). Koruma tek yerde:
      `CourseScope.EnsureTermOpenAsync` tüm yazan servislerde yetkiden önce çalışır (409 + neden), açık olmayan
      dönemin dersi kimse için "yönetilebilir" sayılmaz, ders yalnızca açık döneme eklenir. Okuma ve raporlar serbest.
      Web: "Dönemler" sayfası, ders formunda dönem seçimi, kapalı/arşiv dersinde uyarı. API: `/api/terms`.
      Testler: `AcademicTermTests` (25), `scripts/test-terms.sh`.
      *Yönergeye göre tamamlandı (2026-12-08):* "Akademik yıl ve güz/bahar dönemlerini açar, kapatır, arşivler"
      karşılanıyor; arşivdeki dönem yeni ayarlardan etkilenmez (`test-terms.sh`, `test-rules.sh`).
- [x] **1.3 Rol düzeni.** Dekanlık Yönetimi, Bölüm Başkanlığı (kendi bölümünde ders tanımlama, öğretim elemanı atama,
      hesap ve şifre sıfırlama), Öğretim Elemanı. Mevcut Admin, Rektör ve Dekan rollerinin bu düzene nasıl
      karşılık geleceği karara bağlanır (açık soru 2).
      *Yapıldı (karar: yönergeye birebir):* Admin ve Rektör kalktı; bu hesaplar Dekanlık Yönetimi oldu (giriş kaybı
      yok). Her kullanıcı bir bölüme bağlı; Dekanlık kapsamı bölümünün fakültesi. Dönemler fakülteye bağlandı
      (çok fakülteli kullanım). Yetkiler: Dekanlık → dönem, bölüm, bölüm başkanı, hesaplar, optik şablon, denetim,
      sınav kilidi açma/arşiv; Bölüm Başkanlığı → ders tanımı, öğretim elemanı ataması (fakülteden), bölümündeki
      öğretim elemanı hesapları; Öğretim Elemanı → atandığı dersin içeriği. Dekanlık ders içeriğini değiştirmez.
      Yönergede fakülte tanımlayan rol olmadığından fakülteler kurulumda oluşur. Kapsam tek yerde: `OrgScope`,
      `CourseScope`. Migration `RolDuzeni` (geri alma denendi). Testler: `RoleTests` (kabul 1), betikler uyarlandı.
      *Yönergeye göre tamamlandı (2026-12-08):* Yönergedeki dört rol ve yetkileri birebir; "her kullanıcı yalnızca
      yetkili olduğu ders ve bölümlere erişir" (Kabul 1) `RoleTests` ve betiklerle.
- [x] **1.4 Yardımcı öğretim elemanı.** Ders atamasında görev: Sorumlu / Yardımcı. Sorumlu, yardımcı atar ve kaldırır;
      yardımcı aynı sınav işlemlerini yapar ama atama ve ayar değiştiremez. Denetim kaydına yazılır. (Kabul 2)
      *Yapıldı:* Atamada görev (`CourseRole`: Sorumlu/Yardımcı, `drs_ogretim_uyeleri.gorev`; mevcut atamalar sorumlu).
      Sorumlu, fakülteden yardımcı atar ve kaldırır; Bölüm Başkanlığı atarken görevi seçer, yardımcıyı da kaldırabilir.
      Yardımcı sınav, cevap anahtarı, optik, not, eşleştirme ve rapor işlerini yapar; yardımcı atayamaz, ders ayarlarını
      (vize ağırlığı, öğrenme çıktısı tanımları) değiştiremez. Yetkisi kalkınca derse erişemez. Atamalar denetimde.
      API: `POST/DELETE /api/courses/{id}/assistants`. Testler: `AssistantTests` (9), `scripts/test-assistants.sh` (32).
      *Yönergeye göre tamamlandı (2026-12-08):* "Başka yardımcı atayamaz; bölüm ve fakülte ayarlarını değiştiremez",
      atama denetimde (Kabul 2); değişiklik gerekmedi.
- [x] **1.5 Sürümlenen not kuralları ve Dekanlık ayar ekranı.** Harf aralıkları, geçme notu, final/bütünleme alt sınırı,
      varsayılan ağırlıklar, çıktı başarı eşikleri; yürürlük dönemiyle sürümlenir. Sınav kesinleşince kullanılan
      kural sürümü sınava bağlanır; arşivdeki dönem yeni kurallardan etkilenmez. (Kabul 7)
      *Yapıldı:* `not_kurallari` tablosu (fakülte, sürüm, yürürlük dönemi, gerekçe, harf aralıkları, geçer harf, sınav
      geçme puanı, final alt sınırı, varsayılan vize ağırlığı, çıktı eşikleri). Her dönem bir sürüme bağlı
      (`akademik_donemler.not_kurali_id`); yeni dönem son sürümle açılır. Dekanlık yeni sürümü bir açık yürürlük
      dönemiyle yayımlar: o ve sonraki açık dönemler geçer, kapalı/arşiv dönemler eski sürümde kalır; sürümler
      değişmez. Raporlar, sonuç listesi ve dönem raporu dersin döneminin sürümüyle hesaplanır; yeni dersin vize
      ağırlığı boş bırakılırsa sürümden gelir. Migration `NotKurallari` her fakülteye önceki varsayılanlarla 1. sürüm açar
      (sonuçlar değişmez). Kural sürümü sınav yerine döneme bağlandı: kapalı dönemde sınav değişemediğinden aynı
      güvenceyi verir. Web: Yönetim → Not kuralları; API: `/api/grading-rules`. Testler: `GradingRulesTests` (15),
      `scripts/test-rules.sh` (24).
      *Yönergeye göre tamamlandı (2026-12-08):* Eksik kapatıldı: yönerge "yürürlük tarihi ve dönem belirtilerek
      sürümlenir" diyor; sürüme **yürürlük tarihi** eklendi (`not_kurallari.yururluk_tarihi`, formda zorunlu, API'de
      verilmezse yayım günü, listede görünür). Migration `NotKuraliYururlukTarihi` önceki sürümlere yayım gününü
      yazar; gerçek veride 13 sürümden yürürlük dönemi olan 12'sine yazıldı, ilk sürümler boş kaldı. Testler:
      `GradingRulesTests`, `test-rules.sh` (25), `test-web.js`.

### Aşama 2 — Bologna ve dersler (kritik)
- [x] **2.1 Ders bilgileri.** Yarıyıl, kredi, AKTS alanları. *Yapıldı:* `dersler.yariyil/kredi/akts`; ders formu ve sayfası.
      *Yönergeye göre tamamlandı (2026-12-08):* "Kod, ad, yarıyıl, kredi/AKTS bilgilerini kontrol eder" Bologna
      karşılaştırma ekranında; değişiklik gerekmedi.
- [x] **2.2 Bologna'dan aktarım.** Ders ve öğrenme çıktılarının aktarılması (kaynak: açık soru 1), eski/yeni karşılaştırma
      ekranı, onayla uygulama.
      *Yapıldı (kaynak bilinmediği için dosyadan):* Bölüm Başkanlığı Dersler → "Bologna'dan Dersleri Getir" ile Excel/CSV
      yükler (Ders Kodu | Ders Adı | Yarıyıl | Kredi | AKTS | ÖÇ No | Öğrenme Çıktısı). Sistem bölümün seçilen açık
      dönemdeki dersleriyle karşılaştırır (yeni ders, değişen alan, eklenen/değişen/kalkan çıktı); onaylanınca uygular.
      Eski kayıtlar bozulmaz: soruya bağlı çıktının metni değişmez, Bologna'da olmayan çıktı silinmez, başka bölümdeki
      aynı kodlu ders atlanır. Örnek: `ornek-veri/bologna-dersler.xlsx`. Testler: `BolognaTests` (7), `test-web.js`.
      *Yönergeye göre tamamlandı (2026-12-08):* Karşılaştırma ve onayla uygulama yönergedeki gibi; kaynak artık API
      olacak (açık soru 1, `IBolognaSource`).
- [x] **2.3 Öğrenme çıktısı sürümleri.** Değişen çıktı yeni sürüm olur; eski sınavlar eski sürüme bağlı kalır. (Kabul 3)
      *Yapıldı:* `drs_ogrenme_ciktilari.surum/yeni_surum_id/degistirilme_zamani`. Soruya bağlı çıktının metni (elle ya da
      Bologna'dan) değişince yeni sürüm açılır; eski kayıt eski sınavların sorularına bağlı kalır. Ders sayfası, yeni
      eşleştirmeler ve Bologna karşılaştırması yalnız güncel sürümü kullanır; eski sınavın raporu bağlı olduğu sürümün
      metniyle çıkar. Bağlı çıktının numarası değişmez. Numara tekliği yalnız güncel sürümlerde (kısmi benzersiz indeks).
      Testler: `OutcomeVersionTests` (5), `BolognaTests`.
      *Yönergeye göre tamamlandı (2026-12-08):* "Bologna değişiklikleri eski kayıtları bozmaz" (Kabul 3)
      `OutcomeVersionTests`, `BolognaTests` ile.

### Aşama 3 — Sınav ve puanlama (kritik)
- [x] **3.1 Sınav bileşenleri.** Ara sınav, final, bütünleme, proje, ödev, uygulama, kısa sınav.
      *Yapıldı:* `ExamType` yedi bileşen; bir derste aynı türden birden fazla sınav olabilir (final ve bütünlemede en son
      yapılan kullanılır). Ders sayfasındaki kutucuklar plana göre çizilir: plandaki bileşenler ağırlık ve "yapılan/adet"
      ile, finalli planda bütünleme; plan dışı türler kutucukların altındaki bağlantıdan girilir ve dönem notuna katılmaz.
      *Yönergeye göre tamamlandı (2026-12-08):* Üç sınav türü, yedi bileşen; soru dosyası PDF/Word, optik .txt,
      öğrenci listesi .xlsx yüklenir; değişiklik gerekmedi.
- [x] **3.2 Dersin değerlendirme planı.** Bileşen, adet, yüzde ağırlık; ağırlıklar toplamı 100. Bütünlemenin finalin yerine
      geçmesi; tek finalli ve proje ağırlıklı dersler. Dönem notu bu plana göre hesaplanır.
      *Yapıldı:* `dersler.degerlendirme_plani` (jsonb: tür, adet, ağırlık). Varsayılan plan Dekanlığın not kuralları
      sürümünden gelir (`not_kurallari.varsayilan_degerlendirme_plani`, Not kuralları ekranı). Planı yalnız sorumlu öğretim
      elemanı, açık dönemde, ders sayfasındaki "Değerlendirme planı" bölümünden değiştirir; kapalı/arşiv dönemde 409.
      Aynı türden sınavlar eşit ağırlıkla ortalanır (bölen max(adet, yapılan sınav); girilmeyen sınav 0, uyarıyla).
      Bütünleme yalnızca finalin yerine geçer; final/bütünleme alt sınırı ve finale girmeyene FF korunur; finalsiz planda
      (ör. proje + ödev) harf ağırlıklı nota göre. Geçiş: `DegerlendirmePlaniGecisi` migration'ı her dersin
      `vize_agirligi`'ni "vize %X, final %(100−X)" planına yazar; eski dönem notlarının değişmediği hem testle
      (`TermPlanTests.Legacy_courses_keep_their_term_grades`) hem gerçek veriyle (`scripts/test-plan-migration.sh`:
      12 ders, 20 öğrenci notu önce/sonra aynı) kanıtlandı. Testler: `TermPlanTests` (20), `AssessmentPlanTests`, `test-web.js`.
      *Yönergeye göre tamamlandı (2026-12-08):* "Sınav ağırlıkları (bütünlemenin finalin yerine geçmesi dâhil)
      ayarlanabilir" karşılanıyor; değişiklik gerekmedi.
- [x] **3.3 Karma sınav türü.** Aynı sınavda çoktan seçmeli ve açık uçlu sorular.
      *Yapıldı:* `ExamFormat.Mixed` + `sinavlar.coktan_secmeli_soru_sayisi` (k): 1..k optik ve cevap anahtarıyla, k+1..n
      puan tablosundan. Ham not soru puanlarından: optik + açık uçlu; optik yeniden puanlanınca açık uçlu puanlar korunur.
      Yönergedeki kurallar karma sınavda da geçerli: farklı kitapçık (soru sırası çevrilir), birden fazla doğru şık, bonus
      (toplam puanla sınırlı), sınıf listesi (girmeyen devamsız). İptal edilen çoktan seçmeli sorunun puanı herkese tam
      verilir (açık uçlu soruların tavanı ve sınavın toplamı değişmez). Doğru/yanlış/boş yalnız çoktan seçmeli kısımda
      sayılır. Veri yüklendikten sonra soru sayısı ve k değiştirilemez (puanlar başka sorulara kaymasın). Raporda optik
      sorular şık dağılımıyla, açık uçlu sorular puan dağılımıyla; güvenirlik puan üzerinden (Cronbach alfa).
      Testler: `MixedExamRulesTests` (6), `MixedExamTests`, `scripts/test-mixed.sh` (47), `test-web.js`.
      *Yönergeye göre tamamlandı (2026-12-08):* İptal soru, çoklu doğru şık, farklı kitapçık, proje ve bonus karma
      sınavda da destekleniyor; değişiklik gerekmedi.
- [x] **3.4 Açık uçlu puanların ekrandan girilmesi.** Öğrenci × soru tablosu; sonradan değişiklikte gerekçe.
      *Yapıldı:* "Puan tablosu" sekmesi (`GET/PUT /api/exams/{id}/score-grid`): açık uçlu sınavda bütün sorular, karma
      sınavda açık uçlu kısım. Aynı tablo Excel'den de yüklenir (S sütunları; açık uçluda SINAVNOTU da olur). İlk giriş
      serbest; girilmiş bir puanın her değişikliği (ekrandan, sihirbazda tek tek ya da Excel'i yeniden yükleyerek; taslakta
      da tamamlanmışta da) gerekçe ister (en az 5 karakter) ve `snv_puan_degisiklikleri`'ne eski/yeni değer, kullanıcı,
      zaman ve gerekçeyle yazılır. Gerekçe yoksa hiçbir puan değişmez; hata kaç puanın değiştiğini söyler. Dosyada
      olmayan öğrencinin silinen puanı ve yalnız toplamı girilmiş notun değişmesi de kayda geçer. "Sürümler" sekmesinde
      geçmiş, buradan geri alma. Testler: `ScoreEntryTests` (3), `MixedExamTests`, `scripts/test-mixed.sh` (54), `test-web.js`.
      *Yönergeye göre tamamlandı (2026-12-08):* Eksik kapatıldı: yönerge "her değişiklikte eski/yeni değer, kullanıcı,
      tarih ve gerekçe saklanır" diyor; tamamlanmış sınavda ek puan (bonus/proje) kaldırmak notu değiştirdiği hâlde
      gerekçe istemiyordu. Artık gerekçe zorunlu (en az 5 karakter; API `?reason=`, sihirbazda gerekçe alanı);
      eski/yeni değer denetimde, gerekçe ayrı denetim satırında. Testler: `MixedExamRulesTests`, `test-grading.sh`
      (58).
- [x] **3.5 Cevap anahtarı ve optik şablon sürümleri.** Değişiklikler sürüm olarak saklanır.
      *Yapıldı:* `surum_kayitlari` (jsonb içerik): anahtarın her kitapçık kaydı ve şablonun her kaydı yeni sürüm; aynı
      içerik yeni sürüm açmaz, eski sürüm değişmez. Kurulumdaki standart şablonun da 1. sürümü olur (kaydeden "Sistem").
      Her puanlamada kullanılan anahtar sürümleri (`sinavlar.puanlama_anahtar_surumleri`, ör. A v2, B v1) ve optik verinin
      okunduğu şablon sürümü (`optik_sablon_surumu`) sınava yazılır; "Sürümler" sekmesinde görünür. Anahtar eski bir
      sürüme döndürülür (yeni sürüm olarak; tamamlanmış sınav yeniden puanlanır). Arşivdeki/kilitli sınav yeni
      ayarlardan etkilenmez: anahtarı ve sürüm dönüşü 409; kullandığı şablonun alan düzeni değişmez (ad değişebilir).
      Geçiş: `SurumGecisi` migration'ı 3.5'ten önceki anahtar ve şablonlara bugünkü içerikle 1. sürüm yazar. Gerçek
      verinin kopyasında kanıtlandı: 29 anahtar + 22 şablon, sürüm = güncel içerik (`scripts/test-surum-gecisi.py`);
      269 sonuç ve 3860 cevap migration'dan önce/sonra aynı; migration geri alınabilir.
      Testler: `VersionTests` (5), `scripts/test-mixed.sh` (62), `test-web.js`.
      *Yönergeye göre tamamlandı (2026-12-08):* Cevap anahtarı ve optik şablon sürümleri; arşivdeki/kilitli sınav yeni
      ayarlardan etkilenmez; değişiklik gerekmedi.

### Aşama 4 — Yapay zekâ ile ayrıştırma ve eşleştirme (kritik)
- [x] **4.1 Soru dosyasından cevap anahtarı ayrıştırma.** Numara, metin, şıklar, cevap, puan. Okunamayan kısım boş
      bırakılıp bildirilir. Anahtar öğretim elemanı onaylamadan kesinleşmez; yanlış ayrıştırma düzeltilebilir. (Kabul 5)
      *Yapıldı:* `AnswerKeyParseService`: yapay zekâ çıktısı taslaktır, puanlamayı etkilemez. Özel içerik korunur:
      denklem LaTeX, kod blok, tablo Markdown, görsel "[Görsel: açıklama]"; türleri etiketlenir, görselli soru kâğıtla
      karşılaştırılsın diye işaretlenir. Uydurma önlemi: sınavda olmayan ya da tekrar eden soru numaraları alınmaz,
      bildirilir; geçersiz/boş cevap, eksik metin/şık/puan soruda işaretlenir. Öğretim elemanı cevap, puan, metin ve
      şıkları düzeltir (her düzeltme ayrı taslak sürümü); eksik cevapla, soru sayısı değişmiş (bayat) taslakla ya da sabit
      puanlı sınavda toplamı tutmayan puanlarla onay reddedilir. Onayla A kitapçığının anahtarı yazılır; taslakta
      kullanılan model ve yazılan anahtar sürümü saklanır. Testler: `KeyParseTests` (3), `AiStageTests`,
      `scripts/test-ai.sh` (85), `test-web.js`.
      *Yönergeye göre tamamlandı (2026-12-08):* Görsel, denklem, kod ve tablo korunur; okunamayan kısım uydurulmaz,
      bildirilir; onaysız kesinleşmez; yanlış ayrıştırma düzeltilir (Kabul 5). Değişiklik gerekmedi.
- [x] **4.2 Birincil/ikincil çıktı ilişkisi ve puan dağılımı.** Çok çıktılı soruda puan paylaşımı açıkça tanımlanır, genel
      başarıda çift sayım olmaz. (Kabul 6)
      *Yapıldı:* `snv_soru_ciktilari.birincil` ve `puan_payi` (%). Pay girilmezse eşit bölünür, girilirse toplam 100.
      Çıktı başarısı yalnız kendi payıyla hesaplanır; raporda "dağıtılan puan = eşleştirilen puan" toplamı ve genel
      çıktı başarısı. Ekranda eşleştirmede birincil/pay girişi.
      *Yönergeye göre tamamlandı (S3 → ÖÇ2 birincil, ÖÇ3 ikincil):* Yapay zekâ her öneride `role` (primary/secondary)
      ve tek cümlelik gerekçe döner (şema zorunlu kılar, istem "soru başına tam bir birincil" der). Birincil güvenden
      değil rolden gelir; birden çok birincilde güveni yüksek olan, rol yoksa en güvenli öneri. Yeniden öneri öğretim
      elemanının onayladığı birincili ezmez. Öneriler tek tek kabul edilir ya da silinir
      (`POST .../questions/{n}/outcomes/{oc}/decision`, ekranda rozet + "Kabul et / Sil"); silinen birincilin yerine
      kalan çıktı birincil olur, silinen öneri tekrar önerilmez. Sorunun çıktı kümesi değişince (tek soru ya da tablo
      kaydı) eski puan payları sıfırlanır, eşit bölünür; reddedilen bağ birincil/pay taşımaz. Karma sınav istemde
      "karma" olarak belirtilir. Testler: `MappingRoleTests` (3), `scripts/test-mapping.sh` (59), `test-web.js` (79).
- [x] **4.3 Kimliksizleştirme güvencesi.** Yapay zekâya giden verinin kişisel alan içermediğini doğrulayan test.
      *Yapıldı:* `AiPrivacy`: yapay zekâya giden her istekte sınavın öğrenci numaraları ve adları (Türkçe büyük/küçük
      harf farkıyla), e-posta, 11 haneli kimlik ve 9-10 haneli numaralar yer tutucuyla değiştirilir. Test: öğrencinin
      cevap kağıdı yanlışlıkla yüklense de istekte ad/numara/e-posta yok (birim + sahte sunucu kaydı).
      *Yönergeye göre tamamlandı ("onaysız kişisel veri aktarılmaz; kullanılan model ve sürümü kaydedilir; yapay zekâ
      notları kendiliğinden değiştirmez"):* Yapay zekâya giden her istek `AiGateway`'den geçer (eşleştirme, anahtar
      ayrıştırma, rapor yorumu). PDF artık denetlenmeden gitmez: çıkarılan metinde kişisel veri varsa ham PDF yerine
      kimliksizleştirilmiş metin gider; metni çıkarılamayan (taranmış) PDF öğretim elemanının "kişisel veri içermiyor"
      onayı olmadan gönderilmez (API `confirmScannedDocument`, ekranda onay kutusu). Listede olmayan öğrencinin
      kâğıttaki "Ad Soyad: / İsim:" alanı da gizlenir. Her çağrı (başarısızlar dahil) denetim kaydına yazılır: özellik,
      sağlayıcı, model ve sürümü, sınav, kullanıcı, zaman, gönderim biçimi, kimliksizleştirilen alan sayısı
      (işlem "Yapay zekâ çağrısı"). Ayrıştırma, öneri ve yorum sonuçları, anahtarı, puanları değiştirmez; hepsi
      taslak/öneri olarak kalır (test). Ayrıca denetim kayıtları sayfasındaki hata düzeltildi: "Action" filtresi rota
      değerine ("Index") bağlandığı için sayfa hiç kayıt göstermiyordu. Testler: `AiGatewayTests` (5),
      `AiStageTests` (+6), `scripts/test-mapping.sh` (76), `scripts/test-ai.sh` (90), `test-web.js` (83).

### Aşama 5 — Analizler (kritik)
- [x] **5.1 Soru analizi eksikleri.** Şık tercihlerinin tam dağılımı, açık uçlu puan dağılımı, KR-20 güvenirlik.
      *Yapıldı:* `QuestionStatDto.OptionRates` (her şık, boş, çoklu/geçersiz), `ScoreBins` (0, %1–25 … tam puan),
      `ReliabilityDto`: çoktan seçmelide KR-20, puanlıda Cronbach alfa, yorumuyla (≥0,70 yeterli).
      *Yönergeye göre tamamlandı ("yeterli veri varsa madde güçlük ve ayırt edicilik"):* Madde güçlük indeksi p
      (çoktan seçmelide doğru oranı, açık uçluda ortalama puan / soru puanı) ve düzeyi (çok zor … çok kolay); ayırt
      edicilik düzeyi (çok iyi, iyi, düzeltilmeli, zayıf, negatif). Önceden ayırt edicilik 4 öğrenciyle (1'er kişilik
      gruplarla) hesaplanıyordu; artık ikisi de en az 10 öğrenciyle (gruplar ≥3) hesaplanır, azında "Yetersiz veri" ve
      uyarı. Ekran, PDF, Word ve Excel aynı değerleri gösterir. Testler: `ItemAnalysisTests`, `test-report.sh`,
      `test-ai.sh`, `test-web.js`.
- [x] **5.2 Öğrenme çıktısı ayrıntısı.** Ayarlanabilir eşikler, başarının hangi sorulardan nasıl hesaplandığının gösterimi,
      öğrenci bazında çıktı başarısı.
      *Yapıldı:* "%50 altı" eşiği not kurallarındaki yetersiz eşiğinden (Dekanlık ayarlar). Her çıktıda soru soru katkı
      (puan, pay, ortalama, oran) ve raporda "Hesap:" satırı. "Öğrenci analizi" sekmesi ve
      `GET /api/exams/{id}/report/students`: öğrenci × çıktı başarısı, eşik altı sayısı.
      *Yönergeye göre tamamlandı:* Çıktıda ilişkili öğrenci sayısı eklendi (ekran, PDF, Word, Excel). Sorusu olup sonucu
      olmayan çıktı "Sonuç yok" yerine "Yetersiz veri", hiç sorusu olmayan "Ölçülmedi". Eşik başlıkları sabit "%50"
      yerine Dekanlığın ayarladığı eşiği gösterir. Testler: `ItemAnalysisTests` (eşik 75/90 ile düzey ve eşik altı oranı).
- [x] **5.3 Örnek kâğıtlar ve kimlik gizleme.** Yüksek/orta/düşük başarıdan örnekler; toplu raporlarda öğrenci kimliği gizli.
      *Yapıldı:* en yüksek, ortanca ve en düşük puanlı kâğıt (cevap, doğru, puan), her zaman kimliksiz.
      `anonymize=true` (ekranda "Kimliği gizle") öğrencileri "Ö-001, Öğrenci 1" olarak gösterir. Sınav raporu, PDF ve
      yapay zekâya giden veri zaten öğrenci kimliği içermez.
      *Yönergeye göre tamamlandı ("Cevaplar, doğru yanıtlar, puanlar ve çıktı başarısı … Toplu raporlarda öğrenci
      kimlikleri gizlenir"):* Öğrenci sonuç sayfasında (cevap, doğru cevap, puan) artık o öğrencinin çıktı başarısı ve
      düzeyi de var (`GET /api/exams/{id}/report/students/{resultId}/outcomes`, sınav raporuyla aynı paylı hesap).
      Toplu raporlarda kimlikler açıktı: sınav analiz formunun "Liste" sayfası, dönem analizi Excel'i ve dönem raporu
      Word'ü artık varsayılan olarak kimliksiz ("Ö-001, Öğrenci 1", değerler aynı). Kimlikli liste açıkça istenir
      (`identified=true`, ekranda "kimlikli" bağlantısı) ve her kimlikli indirme denetim kaydına "Dışa aktarma"
      olarak yazılır. Testler: `AnalysisTests` (+2), `test-ai.sh` (101), `test-web.js` (87).
- [x] **5.4 Önceki dönemlerle karşılaştırma.** Değişen çıktı tanımları belirtilerek.
      *Yapıldı:* `TermComparisonService`: aynı bölümde aynı kodlu dersin bütün dönemleri; dönem sonu başarı ve çıktı
      başarısı. Tanım o dönemde farklıysa "tanım farklı" ve not; yeni/kaldırılmış çıktı ayrıca belirtilir. Yalnız özet.
      Ekran: Dönem Analizi → "Önceki dönemler". Testler: `AnalysisTests` (4), `test-ai.sh` (+11), `test-web.js` (+3).
      *Yönergeye göre tamamlandı ("Dersin değerlendirme planına göre birleşik sonuçlar … ve önceki dönemlerle
      karşılaştırma"):* Birleşik dönem sonucu 3.1–3.2'deki planla (tek final, proje ağırlıklı dahil) hesaplanır. Her
      dönemin sütununda o dönemin planı gösterilir ("Vize %40 · Final %60"). Plan bu dönemden farklıysa not düşülür,
      çünkü dönem sonu başarıları farklı planlarla hesaplanmıştır. Testler: `TermCompareTests` (2), `test-ai.sh`,
      `test-web.js`.

### Aşama 6 — Değerlendirme ve iyileştirme raporları (kritik)
- [x] **6.1 İyileştirme önerisi akışı.** Her öneri ilgili soru, oran ve çıktıyla gerekçeli; öğretim elemanı kabul eder,
      düzenler ya da kendi değerlendirmesini yazar. (Kabul 8)
      *Yapıldı:* yapay zekâ her öneriyi çıktı, sorular ve dayandığı oranla verir; `ImprovementService.Verify` bunu
      rapordaki sayılarla karşılaştırır (çıktı/soru var mı, soru o çıktıya bağlı mı, oran ±1 puan içinde mi). Tutarsız
      öneri işaretlenir, olduğu gibi kabul edilemez. Kabul / düzenle (özgün metin saklanır) / reddet / kendi değerlendirmesi;
      karar kişi, zaman ve notla `snv_iyilestirme_onerileri`'nde. Raporda "İyileştirme önerileri" bölümü.
      *Yönergeye göre tamamlandı ("aynı yanlış seçeneği işaretleyen öğrenci oranı yüksek sorular", "başarısı düşük
      konular", "Her öneri ilgili soru, oran ve çıktıyla gerekçelendirilir"):*
      - Önceden doğrulama oranı yalnız çıktı başarısı ya da sorunun doğru oranıyla karşılaştırabiliyordu. Bu yüzden
        yönergenin kendi örneği olan yanlış şık oranına ya da konu başarısına dayanan doğru öneri "tutarsız" sayılıyordu.
      - Öneriye oran türü eklendi (`RateKinds`): çıktı başarısı, eşiğin altındaki öğrenci oranı, sorunun doğru / yanlış /
        boş oranı, bir şıkkı seçenlerin oranı (şıkla) ve konu başarısı (konuyla).
      - Doğrulama her türü kendi ölçümüyle karşılaştırır; şık, konu ve sorunun o konuda olup olmadığı da denetlenir.
      - Soru, oran ya da (soru bir çıktıya bağlıysa) çıktı belirtmeyen yapay zekâ önerisi "Gerekçe eksik" diye işaretlenir
        ve olduğu gibi kabul edilemez. Öğretim elemanının kendi değerlendirmesinde gerekçe zorunlu değildir.
      - Ekranda ve Word raporunda dayanak tür adıyla yazılır (ör. "3. soruda B şıkkını seçen öğrenci").
      - Migration `IyilestirmeOranTuru` iki boş sütun ekler (`oran_turu`, `oran_ayrintisi`). Gerçek veride 92 eski kayıt
        aynı kaldı (sayı ve özet aynı); eski kayıtların dayanağı çıktı ya da soru oranı olarak gösterilir.
      - Testler: `ImprovementTests` (+2), `test-ai.sh` (106), `test-web.js` (90).
- [x] **6.2 Rapor–ekran tutarlılığı testleri.** (Kabul 9)
      *Yapıldı:* `ImprovementTests`: Excel formu ve PDF (PdfPig ile okunur) ekrandaki rapor değerlerini (ortalama, medyan,
      başarı, çıktı ve soru oranları, güvenirlik, çıktı toplamı) taşır; PDF'te öğrenci kimliği yoktur. `test-ai.sh`
      gerçek API'den indirilen PDF ve Excel'i JSON raporla karşılaştırır. PDF'e güvenirlik ve çıktı toplamı eklendi.
      *Yönergeye göre tamamlandı ("Sınav, öğrenci performansı, ders öğrenme çıktısı, dönem değerlendirme, iyileştirme,
      bölüm ve fakülte raporları PDF, Excel ve Word olarak indirilebilir. Rapor üst bilgisinde yıl, dönem, bölüm, ders,
      öğretim elemanı, sınav türü ve rapor tarihi bulunur; değerler ekrandakilerle aynı olmalıdır"):*
      - Önceden yalnız sınav raporu üç biçimde iniyordu. Dönem raporunda PDF yoktu. Öğrenci performansı, ders öğrenme
        çıktısı, iyileştirme ve bölüm/fakülte raporları hiç indirilemiyordu.
      - Üst bilgide öğretim elemanı ve rapor tarihi hiçbir raporda yoktu. Dönem ve sınav türü de çoğu raporda eksikti.
      - Ortak belge modeli eklendi (`ReportDocument`, `ReportDocuments`). Tek renderer (`ReportDocumentRenderer`) aynı
        belgeden PDF, Excel ve Word üretir.
      - Tablolar ekrandaki tablolarla aynı sütunlara ve aynı sayı biçimine sahip ("%58,8", girmedi "G").
      - Yedi rapor türünün hepsi üç biçimde iniyor:
        - Öğrenci analizi → öğrenci performansı. Kimliksizdir; kimlikli indirme kayda geçer.
        - Dönem Analizi → dönem (PDF eklendi) ve ders öğrenme çıktısı.
        - Sınav raporu → iyileştirme.
        - Yönetim → bölüm ve fakülte.
      - `ReportHeaderService` üst bilgiyi kurar: akademik yıl, dönem, bölüm, ders, öğretim elemanları (sorumlu önce),
        sınav türü (dönem raporunda dersin bütün türleri) ve rapor tarihi (Türkiye saati). Üst bilgi yeni raporlara ve
        mevcut sınav PDF/Word/Excel ile dönem Word/Excel'e aynı sırayla yazılır.
      - Uç noktalar:
        - API: `report/students/file`, `report/improvements/file`, `term-report/pdf`, `outcomes-report`,
          `reports/department/file`, `reports/faculty/file` (`format=pdf|excel|word`).
        - Ekranda "PDF · Excel · Word" bağlantıları.
      - Testler:
        - `ImprovementTests` (+3): her rapor × her biçimde yedi üst bilgi alanı ve her tablo hücresi dosyada.
        - `test-ai.sh` (+25): 21 indirme; üst bilgi, bugünün tarihi, öğretim elemanı ve ekrandaki değerler; geçersiz biçim
          400, yetkisiz 403, kimlikli indirme kaydı.
        - `test-web.js` (+5).

### Aşama 7 — Karşılaştırma, arşiv, entegrasyon, ek raporlar (yüksek)
- [x] **7.1 Word raporları.**
      *Yapıldı:* `OpenXmlWordRenderer`: sınav raporu (genel durum, güvenirlik, çıktılar ve hesabı, soru analizi, yapay zekâ
      yorumu, öneri kararları) ve dönem raporu. Ekranda "Word İndir", API `report/word`, `term-report/word`.
      *Yönergeye göre tamamlandı (2026-12-08):* Word raporları 6.2'deki ortak rapor altyapısıyla (üst bilgi dâhil) bütün
      rapor türlerinde indirilebilir.
- [x] **7.2 Bölüm ve fakülte raporları**, değerlendirmelerin tamamlanma takibi.
      *Yapıldı:* `OrganizationReportService`: Bölüm Başkanlığı kendi bölümü, Dekanlık fakültesi; ders başına sınav,
      öğrenci, başarı, yetersiz çıktı, önlem sayısı ve "Tamamlandı/Eksik" (eksik adımlarıyla). Yönetim → Bölüm/Fakülte raporu.
      *Yönergeye göre tamamlandı (2026-12-08):* "Geçmiş dönemlerin karşılaştırılması" için raporda dönem seçici (fakültenin
      bütün dönemleri); Dekanlık bölüm seçebilir, fakülte raporunda bölüm adı o bölümün raporuna gider. İndirilen dosya
      seçilen dönem/bölümle aynıdır. Testler: `OrganizationTests`, `test-ai.sh`, `test-web.js`.
- [x] **7.3 MÜDEK önlem kaydı** ve sonraki dönemdeki etkisi.
      *Yapıldı:* kabul edilen/düzenlenen öneri ve öğretim elemanının kendi önlemi MÜDEK önlemidir (o andaki çıktı başarısıyla).
      Dönem karşılaştırmasında her önlemin sonraki dönemdeki aynı çıktı başarısı ve farkı (tanım değiştiyse uyarıyla).
      *Yönergeye göre tamamlandı (2026-12-08):* yönerge "sonraki dönemlerdeki etkileri" dediği için önlemin etkisi yalnız
      bir sonraki dönem değil, sonraki bütün dönemler için listelenir (`MeasureDto.Effects`: dönem, başarı, fark).
      Test: `Measure_effect_is_listed_for_every_later_term`.
- [x] **7.4 Soru bankası** ve tekrar kullanılan soruların geçmiş başarısı.
      *Yapıldı:* `QuestionBankService`: aynı kodlu dersin bütün dönemlerindeki sorular, aynı metin tek satırda; her
      kullanımın doğru oranı ve ağırlıklı ortalaması. Raporda soru satırında "Daha önce: …". Dönem Analizi → Soru bankası.
      *Yönergeye göre tamamlandı (2026-12-08):* "erişim ve gizlilik kurallarına uyulur": banka yalnız erişilebilen dersten
      açılır; aynı kodlu başka ders/şubenin taslak (henüz yapılmamış olabilecek) sınavının soruları gösterilmez, kendi
      taslakları gösterilir. Test: `Question_bank_hides_other_sections_draft_exams`.
- [x] **7.5 Yedekleme, veri kurtarma, işlem geri alma.**
      *Yapıldı:* `scripts/yedek-al.sh` / `yedekten-don.sh` (yalnız boş veritabanına; gerçek veriyle denendi, satır sayıları
      aynı). "Geri dönüşüm": silinen ders/sınav geri yüklenir. Puan değişikliği geri alınır (sonradan değiştiyse reddedilir).
      *Yönergeye göre tamamlandı (2026-12-08):* yedekleme, veri kurtarma (geri dönüşüm) ve işlem geri alma (puan
      değişikliği) yönergedeki üç mekanizmayı karşılıyor; değişiklik gerekmedi.
- [x] **7.6 Yayın ve KVKK.** Ayrı ve kısıtlı veritabanı kullanıcısı, kurum içi barındırma ya da BİDB onayı.
      *Yapıldı:* `scripts/kisitli-kullanici.sql` (sds_app: DDL yok, denetim yalnız ekle/oku), migration ayrı hesapla
      (`ConnectionStrings:Migrations`), `scripts/test-kvkk.sh` (12 kontrol). Bütün API ve tarayıcı testleri sds_app ile geçti.
      `docs/kvkk-ve-yayin.md`: barındırma, hesaplar, kişisel veri, yedekleme, saklama. Testler: `OrganizationTests` (4),
      `test-ai.sh` (+14), `test-web.js` (+5).
      *Yönergeye göre tamamlandı (2026-12-08):* KVKK ve kurum bilgi güvenliği için kısıtlı hesap, kurum içi barındırma ve
      hata kayıtlarının maskelenmesi (Aşama 6 sonrası) yerinde; değişiklik gerekmedi.

---

## 3. Açık sorular
1. ~~**Bologna:** Veri nasıl alınacak?~~ — Karar: **API**. Üniversite her sistem için ayrı API verecek. Hazırlık:
   karşılaştırma ve onay akışı kaynaktan bağımsız (`BolognaImportService.PreviewAsync/ApplyAsync(List<BolognaCourse>)`),
   API istemcisi `IBolognaSource`'u uygulayacak. API gelene kadar dosyadan aktarım çalışır. Üniversiteden istenecek
   alanlar: ders kodu, adı, yarıyıl, kredi, AKTS, öğrenme çıktısı numarası ve metni (bölüm ve dönem bazında).
2. ~~**Roller**~~ — Karar: yönergeye birebir; Admin ve Rektör yok (1.3).
3. **Yayın:** Render / Neon / MonsterASP yalnız sentetik veriyle mi kullanılacak?
4. **Program çıktısı (hocaya sorulacak):** Yönerge "mimari ileride program çıktısı eşleştirmesine uygun olmalıdır"
   diyor. Şu an sistemde yalnız ders öğrenme çıktısı var.
   - Program çıktıları (PÇ) bölüm bazında mı tanımlanır, yoksa fakülte/MÜDEK ortak listesi mi kullanılır?
   - ÖÇ–PÇ ilişkisi Bologna'dan mı gelecek (katkı matrisi), yoksa sistemde mi girilecek? Bologna API'si bunu verecek mi?
   - İlişki ağırlıklı mı (ör. 1–5 katkı düzeyi) yoksa var/yok mu?
   - PÇ başarısı nasıl hesaplanmalı: ÖÇ başarılarının katkı ağırlıklı ortalaması mı, ders kredisine/AKTS'ye göre mi?
   - PÇ raporu hangi düzeyde istenir: ders, bölüm, dönem, mezun olan öğrenci bazında mı?
   - PÇ'ler de sürümlenmeli mi (program güncellenince eski dönemler eski PÇ ile mi kalır)?
   - Bu teslimde yalnız uygun mimari mi bekleniyor, yoksa basit bir PÇ eşleştirme ekranı da isteniyor mu?
