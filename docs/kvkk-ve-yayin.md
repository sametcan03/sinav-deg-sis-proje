# KVKK, bilgi güvenliği ve yayın (7.6)

Bu belge sistemin kurum içinde gerçek öğrenci verisiyle nasıl çalıştırılacağını anlatır. Gerçek veri kullanılmadan önce
Bilgi İşlem Daire Başkanlığının (BİDB) onayı alınmalıdır.

## Barındırma

- **Gerçek veri yalnız kurum içi sunucuda** (ya da BİDB'nin onayladığı yurt içi ortamda) tutulur. Render, Neon ve
  MonsterASP gibi yurt dışı bulut ortamları **yalnız sentetik (uydurma) veriyle** tanıtım ve deneme içindir
  (`ornek-veri/` klasörü).
- Uygulama HTTPS arkasında çalışır; ters vekil sunucu `X-Forwarded-*` başlıklarını iletir (`UseForwardedHeaders`).

## Veritabanı hesapları

İki ayrı hesap kullanılır:

| Hesap | Kullanım | Yetki |
| --- | --- | --- |
| `sds_owner` | Yalnız migration (`ConnectionStrings:Migrations`) | Tabloların sahibi; şema değiştirir |
| `sds_app` | Uygulamanın çalışması (`ConnectionStrings:Default`) | Yalnız veri okuma/yazma; DDL yok, veritabanı/rol oluşturamaz |

Kurulum (yönetici olarak):

```bash
psql -d sds -v owner=sds_owner -v app_password="'güçlü-şifre'" -f scripts/kisitli-kullanici.sql
```

- `sds_app` denetim kayıtlarını (`denetim_kayitlari`) **yalnız ekler ve okur**; değiştiremez, silemez, boşaltamaz.
  Ayrıca tablo tetikleyicisi UPDATE/DELETE/TRUNCATE'i her hesap için engeller.
- Migration geçmişi `sds_app` için salt okunurdur.
- Doğrulama: `PGPASSWORD=... bash scripts/test-kvkk.sh` (12 kontrol). Uygulamanın bütün API ve tarayıcı testleri
  `sds_app` hesabıyla geçer.
- Açılışta migration için `Database:AutoMigrate=true` ve `ConnectionStrings:Migrations` birlikte verilir; verilmezse
  migration ayrı bir adımda (`dotnet ef database update`) sahip hesapla çalıştırılır.

## Kişisel verinin işlenmesi

- **Yapay zekâya kişisel veri gitmez** (4.3): öğrenci numarası, adı soyadı, e-posta ve kimlik numarası her istekten
  çıkarılır (`AiPrivacy`). Yapay zekâ kullanılmak istenmezse `Ai:Provider` boş bırakılır; sistem yapay zekâsız çalışır.
- **Toplu raporlarda kimlik yoktur** (5.3): sınav raporu, PDF, Word, bölüm/fakülte raporu, soru bankası ve dönem
  karşılaştırması yalnız özet değer taşır. Öğrenci bazında görünüm "kimliği gizle" seçeneğiyle takma adla verilir.
- **Erişim kapsamı** (1.3): öğretim elemanı yalnız atandığı dersleri, Bölüm Başkanlığı kendi bölümünü, Dekanlık kendi
  fakültesini görür.
- **Denetim**: her ekleme, değişiklik ve silme kimin, ne zaman, eski/yeni değerle yaptığıyla kaydedilir; şifre özeti
  gibi hassas alanlar kayda yazılmaz.
- Şifreler PBKDF2 ile özetlenir; ilk girişte geçici şifre değiştirilir; hatalı girişte hesap geçici kilitlenir ve
  giriş hızı sınırlıdır.

## Yedekleme ve veri kurtarma (7.5)

- Günlük yedek: `bash scripts/yedek-al.sh sds /var/backups/sds` (pg_dump, sağlama toplamı, son 14 yedek tutulur).
  Yedekler kurum yedek sunucusuna, şifreli ortama kopyalanır.
- Geri yükleme: `bash scripts/yedekten-don.sh <yedek.dump> <yeni_veritabani>` yalnız **boş** bir veritabanına yükler,
  satır sayılarını yazar; doğrulandıktan sonra bağlantı ayarı değiştirilir. Canlı veritabanının üzerine yazılmaz.
- Uygulama içi: silinen ders ve sınavlar "Geri dönüşüm"den geri yüklenir; puan değişiklikleri "Sürümler" sekmesinden
  geri alınır. Kapalı dönemde geri yükleme yapılmaz.

## Saklama

Kayıtlar kurumun öğrenci işleri saklama süresine göre tutulur. Arşivlenen dönemin verisi değişmez; süre dolduğunda
yedekten de silinmesi BİDB'nin imha prosedürüne göre yapılır.

## Tanıtım ortamı: rollerin hesapları

Yayında ilk hesap Dekanlık Yönetimidir (`ADMIN_EMAIL` / `ADMIN_PASSWORD` sırları; ilk girişte şifre değiştirilir).
Tanıtım için `DEMO_PASSWORD` sırrı (en az 12 karakter) verilirse, Dekanlığın bölümünde şu hesaplar açılır
(şifre değiştirme zorunluluğu yok):

| Rol | E-posta |
| --- | --- |
| Bölüm Başkanlığı | `demo.bolumbaskani@sds.local` |
| Öğretim elemanı (sorumlu) | `demo.ogretim@sds.local` |
| Yardımcı öğretim elemanı | `demo.yardimci@sds.local` |

Yardımcılık bir rol değil, derse göre atanır: Bölüm Başkanı dersi tanımlayıp `demo.ogretim`'i sorumlu atar, sorumlu
öğretim elemanı da ders sayfasından `demo.yardimci`'yi yardımcı ekler. Gerçek veriyle çalışan ortamda `DEMO_PASSWORD`
verilmez.
