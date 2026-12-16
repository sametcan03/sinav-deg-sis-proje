# sinav-deg-sis-proje

Sınav değerlendirme sistemi: optik okuyucu verisini cevap anahtarıyla puanlar, soruları dersin öğrenme
çıktılarıyla (kazanımlarla) yapay zeka yardımıyla eşleştirir ve hangi kazanımda, hangi konuda,
hangi sorularda eksik olunduğunu gösteren grafikli bir rapor üretir.

- **Canlı sistem:** https://sinav-degerlendirme-mgyt.onrender.com (ilk açılış ~1 dk sürebilir)
- **Tanıtım videosu:** https://youtu.be/XbQ5k7Ak5eY (12 dk, Türkçe seslendirmeli ve altyazılı)
- **Kullanım kılavuzu:** [docs/kilavuzlar](docs/kilavuzlar) (bkz. [Kullanım kılavuzu](#kullanım-kılavuzu))

## Mimari

| Katman | Proje | İçerik |
|---|---|---|
| Çekirdek | `Sds.Core` | Entity'ler ve enum'lar; başka projeye bağımlı değil |
| İş katmanı | `Sds.Application` | Servisler, DTO'lar, yetki kuralları, arayüzler (`IUygulamaDbBaglami`, `IAiIstemcisi`, ...) |
| Veri erişimi | `Sds.DataAccess` | EF Core (PostgreSQL), migration'lar, denetim kaydı (audit) |
| Altyapı | `Sds.Infrastructure` | JWT, BCrypt, belge okuma (PDF/DOCX/TXT), yapay zeka (Claude), PDF rapor (QuestPDF) |
| Sunum (API) | `Sds.Api` | REST API: controller'lar (ince), JWT kimlik doğrulama, hata yönetimi |
| Sunum (Web) | `Sds.Web` | ASP.NET Core MVC (Razor Views) arayüzü: çerez oturumu, aynı servisleri doğrudan kullanır |

### Adlandırma

Sınıf, metot, özellik ve değişken adları Türkçedir (ör. `SinavServisi`, `NotlandirmaServisi.PuanlaAsync`); proje ve
ad alanı adları (`Sds.*`) değişmez. API yolları İngilizce kalır (`/api/exams/...`), JSON alanları Türkçedir
(`{"mesaj": ...}`, `sinavId`). Web adresleri Türkçedir (`/Sinavlar/Ayrinti/{id}`, `/Hesap/Giris`).

- Ayar anahtarları (`Ai:Provider`, `Jwt:SigningKey`, `Seed:...`) İngilizce kalır; mevcut user-secrets ve `.env` dosyaları değişmez.
- Yapay zekâ sözleşmesi (JSON şeması ve sistem talimatındaki alanlar) İngilizcedir; C# kayıtları `JsonPropertyName` ile eşlenir.
- `TurkceAdlandirma` migration'ı veritabanındaki enum değerlerini (`Fall` → `Guz`, `Midterm` → `Vize` ...) ve saklanan JSON
  anahtarlarını Türkçeye çevirir; geri alınabilir. Denetim kaydı değiştirilmez: eski kayıtlarda varlık türü İngilizce
  (`Exam`), yenilerde Türkçedir (`Sinav`); filtre iki adı da bulur.

## Kurulum

```bash
cp .env.example .env   # şifreyi değiştirin
docker compose up -d   # PostgreSQL: localhost:5433
```

Gizli ayarlar `appsettings.json`'a yazılmaz; user-secrets ile verilir:

```bash
cd src/Sds.Api
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5433;Database=sds;Username=sds_user;Password=..."
dotnet user-secrets set "Jwt:SigningKey" "en-az-32-karakterlik-rastgele-bir-anahtar"
dotnet user-secrets set "Seed:AdminEmail" "admin@ornek.edu.tr"
```

```bash
dotnet tool restore
dotnet ef database update --project src/Sds.DataAccess --startup-project src/Sds.Api
dotnet run --project src/Sds.Web   # Arayüz: http://localhost:5180
dotnet run --project src/Sds.Api   # API (isteğe bağlı), Swagger: http://localhost:5174/swagger
```

Web ve API aynı user-secrets'ı kullanır; ayarları bir kez girmeniz yeterlidir. Seed ile verilen hesap fakültenin
ilk **Dekanlık Yönetimi** hesabıdır ve şifresiz açılır: giriş ekranındaki **İlk giriş / Şifremi unuttum** ile
e-postanıza gelen 6 haneli kodu girip şifrenizi belirlersiniz (geliştirmede kod `src/Sds.Web/mail-outbox/` klasörüne yazılır). Fakülte ve bölüm yoksa
`Seed:FacultyName` / `Seed:DepartmentName` adlarıyla (varsayılan "Teknoloji Fakültesi / Bilgisayar Mühendisliği")
oluşturulur.

### Roller

Roller yönergeye göredir (`docs/gereksinim-yonergesi.docx` §2); teknik bir yönetici rolü yoktur.

| Rol | Kapsam | Yapabilecekleri |
| --- | --- | --- |
| Dekanlık Yönetimi | Kendi fakültesi | Dönem açar/kapatır/arşivler, not kurallarını (harf aralıkları, geçme notu, final alt sınırı, varsayılan ağırlık, çıktı eşikleri) sürüm olarak yayımlar, bölüm tanımlar, yalnız bölüm başkanı (ve dekanlık) hesaplarını açar, optik şablonlar, fakültesinin işlem kayıtları, kilitli sınavın kilidini açar/arşivler. Dersleri görmez; fakülteyi "Genel Bakış"taki özet raporlardan izler. |
| Bölüm Başkanlığı | Kendi bölümü | Ders tanımlar, derse öğretim elemanı atar, bölümündeki öğretim elemanı hesaplarını ve şifrelerini yönetir. Dersin içeriğini (sınav, not, rapor) ancak sorumlu öğretim elemanı "Bölüm Başkanlığına Gönder" dedikten sonra görür; gerekirse gerekçeyle revizyon ister (rapor durumu Taslak → Gönderildi → Revizyon istendi; `POST /api/courses/{id}/report/submit`, `/withdraw`, `/revision`). |
| Öğretim Elemanı (sorumlu) | Atandığı dersler | Sınav, cevap anahtarı, optik, not, eşleştirme, rapor; ders ayarları (ağırlık, öğrenme çıktıları); dersine yardımcı atar ve kaldırır; raporları "Bölüm Başkanlığına Gönder"ir ya da geri çeker; kendi ve yardımcılarının işlem kayıtlarını görür. |
| Yardımcı öğretim elemanı | Atandığı dersler | Sorumluyla aynı sınav, puanlama, eşleştirme ve rapor işleri; yardımcı atayamaz, ders ayarını değiştiremez. |

Fakülteler kurulumda (kurum verisi dosyası ya da ilk Dekanlık hesabı ayarı) oluşur.

Arayüzde her panelin **Hızlı Tur**'u vardır: sayfaları adım adım gezdirip ilgili öğeyi vurgular. İlk girişte
kendiliğinden açılır, sonra üst menüdeki "Hızlı Tur" düğmesiyle yeniden başlatılır.

### Kurum kimliği

Giriş ekranındaki logo, kurum adı ve e-posta örneği `src/Sds.Web/appsettings.json` içindeki `Branding`
bölümünden okunur. Logoyu değiştirmek için dosyayı `src/Sds.Web/wwwroot/img/logo.png` olarak koyun
(kare, en az 256 px önerilir).

### Kurum verisi (fakülte, bölüm, öğretim elemanları)

`Seed:OrganizationFile` ayarı bir JSON dosyası gösteriyorsa uygulama açılırken oradaki fakülte, bölüm ve
öğretim elemanlarından eksik olanları ekler. Geliştirme ortamında (`appsettings.Development.json`)
Selçuk Üniversitesi Teknoloji Fakültesi Bilgisayar Mühendisliği Bölümü'nün 2026-2027 görev dağılımı ve
akademik kadro sayfasından alınan 23 öğretim elemanı yüklenir: `src/Sds.DataAccess/Seeding/Data/selcuk-teknoloji-bilgisayar-2026.json`.
Üretimde ayar kapalıdır; açmak için:

```bash
dotnet user-secrets set "Seed:OrganizationFile" "Seeding/Data/selcuk-teknoloji-bilgisayar-2026.json"
```

Tüm üniversitenin birimleri için `src/Sds.DataAccess/Seeding/Data/selcuk-bologna-2026.json` da vardır: Bologna Bilgi
Sistemi'ndeki (bologna.selcuk.edu.tr) 534 programın ders listelerinden çıkarılan 58 birim (fakülte, enstitü, yüksekokul,
meslek yüksekokulu, konservatuvar), 347 bölüm/anabilim dalı ve 1.719 ders koordinatörü. Her kişi en çok ders koordine ettiği
bölüme yazılır (enstitü dersleri yalnızca başka birimde dersi olmayanlar için sayılır). Birden çok dosya `;` ile verilir:

```bash
dotnet user-secrets set "Seed:OrganizationFile" "Seeding/Data/selcuk-teknoloji-bilgisayar-2026.json;Seeding/Data/selcuk-bologna-2026.json"
```

Aynı kaynaktan çıkarılan ders kataloğu (`selcuk-bologna-dersler-2026.json`, 19.877 ders) `Seed:CourseCatalogFile` ile
yüklenir (yalnız Web uygulaması yükler; kurum verisinden sonra çalışır). Tek yarıyıl dersleri fakültenin 2026-2027 Güz,
çift yarıyıl dersleri 2026-2027 Bahar dönemine eklenir; dönem yoksa açılır. Dersin koordinatörü dersin sorumlusu olur.
İlk yükleme birkaç dakika sürer.

```bash
dotnet user-secrets set "Seed:CourseCatalogFile" "Seeding/Data/selcuk-bologna-dersler-2026.json"
```

- Her dosya bir kez uygulanır (denetim kaydına işlenir). Kişi aynı e-postayla ya da bölümde aynı ad soyadla
  zaten kayıtlıysa atlanır; sonradan arayüzde yapılan düzeltmeler yeniden başlatmada geri alınmaz.
- Görev dağılımında e-posta yoktur; dosyadaki adresler `ad.soyad@selcuk.edu.tr` biçiminde **tahmindir**.
  Yönetici bunları **Kullanıcılar → Düzenle** ekranından gerçek adreslerle değiştirmelidir.
- Bölüm başkanına `BolumBaskani`, dekana `Dekan`, diğerlerine `OgretimElemani` rolü verilir. Hesaplar **şifresiz**
  açılır; kişi **İlk giriş / Şifremi unuttum** ile kurum e-postasına gelen kodla şifresini kendisi belirler.
- Dersler ve hoca–ders atamaları görev dağılımında olmadığı için **Yönetim → Dersler** ekranından girilir.

### Tam sistem (Docker) ve demo verisi

Veritabanı ve web arayüzü birlikte:

```bash
cp .env.example .env   # POSTGRES_PASSWORD ve SEED_* alanlarını doldurun
docker compose --profile tam up -d --build   # Arayüz: http://localhost:8080
```

Profilsiz `docker compose up -d` yalnızca PostgreSQL'i başlatır; `--profile posta` yerel e-posta yakalayıcı
Mailpit'i (<http://localhost:8025>) başlatır. Geliştirmede `Seed:DemoData=true` ise şifresiz demo hesapları
(`demo.bolumbaskani@sds.local`, `demo.ogretim@sds.local` …; şifre kodla belirlenir) açılır ve bir kez dolu demo verisi yüklenir: açık ve kapanmış dönem, DEMO101/DEMO205 dersleri,
öğrenciler, kazanımlar, puanlanmış sınavlar, iyileştirme eylemleri ve bekleyen onay talepleri. Ayrıca açık döneme örnek bir ders kataloğu (BM kodlu ~20 ders) açılır ve demo hesaplarıyla bölümdeki öğretim elemanlarına atanır; her açılışta yalnız eksik dersler eklenir.

### E-posta

İlk giriş / şifre sıfırlama kodu e-postayla gider. `Email:Provider` = `Brevo` (`Email:Brevo:ApiKey`), `Smtp`
(`Email:Smtp:Host`, `Port`, `EnableSsl`, `UserName`, `Password`) ya da boş (ayara göre seçilir); verilmezse iletiler
`Email:PickupDirectory` klasörüne `.eml` olarak yazılır (geliştirmede `mail-outbox/`). Sağlayıcı seçimi ve canlı
ortam kurulumu: [docs/canliya-alma.md](docs/canliya-alma.md).

### Yapay zeka

Soru–kazanım eşleştirmesi ve rapor yorumu için kullanılır; kapalıyken de sistem çalışır
(eşleştirme elle yapılır, rapor yorumsuz üretilir). `Claude` ve `Gemini` desteklenir; yalnız sağlayıcının
anahtarı verilince o sağlayıcı kendiliğinden seçilir (`Ai:Provider` ile açıkça da seçilebilir). Gemini'nin
Google AI Studio'da ücretsiz kullanım kotası vardır. Başka bir sağlayıcı için `IAiIstemcisi` arayüzünün yeni bir uygulaması eklenir.
Komutlar `src/Sds.Web` (ve API kullanılıyorsa `src/Sds.Api`) klasöründe çalıştırılır; ayar açılışta okunur.

```bash
# Claude
dotnet user-secrets set "Ai:Claude:ApiKey" "sk-ant-api03-..."   # console.anthropic.com
# ya da Gemini
dotnet user-secrets set "Ai:Gemini:ApiKey" "AIza..."            # aistudio.google.com › Get API key
```

İsteğe bağlı: `Ai:Claude:Model` (varsayılan `claude-opus-5-5`), `Ai:Claude:Effort` (`low`…`max`, varsayılan `high`),
`Ai:Gemini:Model` (varsayılan `gemini-flash-latest`).

## Kullanım akışı

Arayüzde (`Sds.Web`) adımlar menülerden yürütülür: **Yönetim** (fakülte, bölüm, kullanıcı, optik şablon, ders
ve hoca ataması), **Dersler** (kazanımlar, yeni sınav) ve sınav sayfasındaki sekmeler (genel ve sorular, cevap
anahtarı, optik veri, sonuçlar, kazanım eşleştirme, rapor). API'yi doğrudan kullanmak için uçlar:

1. **Optik şablon** (Dekanlık Yönetimi): `POST /api/optical-templates` — optik okuyucu dosyasındaki alanların konumları.
   `POST /api/optical-templates/{id}/preview` ile örnek satırların nasıl okunacağı denenir.
2. **Kazanımlar**: `POST /api/courses/{id}/outcomes/import` (metin) ya da `.../import-file` (PDF, DOCX, TXT).
3. **Sınav**: `POST /api/exams` → `PUT /api/exams/{id}/answer-keys/{kitapçık}` → `POST /api/exams/{id}/complete`.
4. **Optik veri**: `POST /api/exams/{id}/optical-file` — öğrenciler eşleştirilir ve puanlanır.
   Okunamayan satırlar `PUT /api/exams/{id}/optical-records/{kayıtId}` ile elle eşleştirilir.
5. **Sınav kağıdı**: `POST /api/exams/{id}/paper` (PDF, DOCX, TXT) ya da `PUT /api/exams/{id}/paper/text`.
6. **Eşleştirme**: `POST /api/exams/{id}/outcome-mapping/suggest` (yapay zeka önerir) →
   `PUT /api/exams/{id}/questions/{no}/outcomes` (düzelt) ya da `.../outcome-mapping/approve-all`.
7. **Rapor**: `GET /api/exams/{id}/report` (JSON), `POST /api/exams/{id}/report/analysis` (yapay zeka yorumu),
   `GET /api/exams/{id}/report/pdf` (grafikli PDF).
8. **MÜDEK örnek kâğıtları**: `GET /api/courses/{id}/mudek-samples?yuksek=2&orta=2&dusuk=2` — her sınavın yüksek,
   orta (ortalamaya en yakın) ve düşük başarı gruplarından öğretim elemanının seçtiği sayıda (0–20, varsayılan 1)
   kâğıt; soru bazında cevap, puan, doğru/yanlış/kısmi/boş ve öğrenme çıktısı. Arayüzde PDF/Word/Excel indirilir.
9. **İşlem kayıtları**: `GET /api/audit-logs` (filtre: kullanıcı, işlem, kayıt türü, tarih), `GET /api/audit-logs/export`
   (filtrelenenler CSV). Dekanlık fakültesini, Bölüm Başkanlığı bölümünü, öğretim elemanı kendini ve yardımcılarını görür.

### İlk giriş / Şifremi unuttum

Geçici şifre ve yönetici şifre talebi yoktur. Kişi giriş ekranındaki **İlk giriş / Şifremi unuttum** ile kurum
e-postasını yazar, gelen 6 haneli kodu girer (10 dakika, 5 deneme; adres başına dakikada 1, saatte 5 kod) ve
**Yeni şifre belirle** ekranında şifresini kaydeder. Hesabın var olup olmadığı belli edilmez; yalnız
`Auth:AllowedEmailDomains` alan adlarına kod gider. API: `POST /api/auth/code`, `POST /api/auth/code/verify`,
`POST /api/auth/code/set-password`. Yönetici şifreyi yalnız iptal edebilir (`POST /api/users/{id}/revoke-password`;
açık oturumlar kapanır). Ayrıntı: [docs/canliya-alma.md §3.6](docs/canliya-alma.md#36-e-posta-koduyla-ilk-giriş-ve-şifre-sıfırlama).

### Onay akışları

Öğretim elemanı **Onaylar → Ders açma talebi** ile ders ister; talep bölüm başkanının onay sayfasına düşer.
Optik form ekleme/değiştirme talebi dekanın onay sayfasına düşer. Onaylayan talebi onaylar (ders açılır ve isteyen
derse atanır / şablon kaydedilir) ya da gerekçe yazarak reddeder. API: `/api/approvals` (`inbox`, `mine`, `course`,
`optical-template`, `{id}/approve`, `{id}/reject`, `{id}/cancel`).

### Ekrandan cevap girme

Optik okuyucunun okumadığı öğrencinin cevapları sihirbazın optik adımında ya da sınavın **Optik veri** sekmesinde
elle girilir ve puanlanır (`POST /api/exams/{id}/optical-records/manual`).

## Kullanım kılavuzu

- Tek parça kılavuz: [`docs/kilavuzlar/Sinav-Degerlendirme-Sistemi-Kullanim-Kilavuzu.pdf`](docs/kilavuzlar/Sinav-Degerlendirme-Sistemi-Kullanim-Kilavuzu.pdf)
  (sisteme giriş, kurulum sorumlusu, Dekanlık, Bölüm Başkanlığı, Öğretim Elemanı, Yardımcı Öğretim Elemanı).
- Rol başına: [Dekanlık](docs/kilavuzlar/1-dekanlik.pdf), [Bölüm Başkanlığı](docs/kilavuzlar/2-bolum-baskanligi.pdf),
  [Öğretim Elemanı](docs/kilavuzlar/3-ogretim-elemani.pdf), [Yardımcı](docs/kilavuzlar/4-yardimci.pdf).
- Kaynak `docs/kilavuzlar/*.md`; PDF'ler `bash scripts/kilavuz-pdf.sh` ile yeniden üretilir (pandoc + Chromium).
  Uygulamada her panelde **Hızlı Tur** da vardır.

## Testler

`scripts/` altındaki betikler çalışan API'ye karşı uçtan uca test yapar (ör. `bash scripts/test-grading.sh`).
Yapay zeka gerektiren testler (`test-mapping.sh`, `test-report.sh`) gerçek anahtar yerine
`scripts/fake-claude.py` sahte sunucusunu kullanır; kullanım betiklerin başında yazılıdır.
Giriş sınırı dakikada 10 olduğu için betikler arasında bir dakika bekleyin (test ortamında
`RateLimiting:LoginPerMinute` ayarıyla yükseltilebilir). Betikler fakültenin Dekanlık Yönetimi hesabıyla
çalışır; dersleri betiğin açtığı bir Bölüm Başkanı tanımlar. Birim testleri: `dotnet test Sds.slnx`.

Arayüz testi gerçek tarayıcıyla bütün akışı (Dekanlık → Bölüm Başkanı → öğretim elemanı → vize sihirbazı
`ornek-veri/` dosyalarıyla → rapor → e-posta koduyla ilk giriş / şifremi unuttum) dener (`npm i playwright` ve `npx playwright install chromium` gerekir):

```bash
node scripts/test-web.js <dekanlik-eposta> <şifre> [ekran-görüntüsü-klasörü]
```
