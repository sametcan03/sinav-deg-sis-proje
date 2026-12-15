# Canlıya Alma (Neon + Render) ve E-posta Koduyla Giriş

Bu belge sistemi öğretim elemanlarının deneyeceği canlı ortama almayı anlatır. Geçici şifre ve hazır test hesabı
yoktur: **her öğretim elemanı kendi kurum e-postasıyla, e-postasına gelen 6 haneli kodla şifresini kendisi belirler.**

| Bölüm | İçerik |
|---|---|
| §1 | Ön koşullar |
| §2 | Veritabanı: Neon |
| §3 | Uygulama: Render |
| §3.6 | E-posta koduyla ilk giriş ve şifre sıfırlama |
| §4 | E-posta gönderim sağlayıcıları (kodları kim gönderir?) |
| §5 | Güvenlik kontrol listesi |
| §6 | Canlıya alma sonrası kontrol |
| §7 | Süre tahmini |

---

## 1. Ön koşullar

- **Bologna aktarımı öğretim elemanlarının e-posta adreslerini getirmeli.** Hesaplar
  `src/Sds.DataAccess/Seeding/Data/selcuk-bologna-2026.json` ve `selcuk-teknoloji-bilgisayar-2026.json` dosyalarından
  **şifresiz** açılır; kod bu dosyadaki adrese gider.
  Adresler üniversitenin personel rehberinden (`www.selcuk.edu.tr` birim personel sayfaları) alınan listeyle
  ad-soyad üzerinden eşleştirildi (`scripts/selcuk-personel-cek.py` → `selcuk-personel.csv`,
  `scripts/selcuk-eposta-uygula.py` ile uygulanır): **1.742 öğretim elemanının 1.710'u gerçek adresiyle** kayıtlı.
  Bulunamayan 32 kişi (rehberde yok ya da aynı ada birden çok adres var) `scripts/selcuk-eposta-rapor.csv`
  dosyasına yazılır (betik çalışınca yerelde üretilir, depoya girmez); bunların adresini Bölüm Başkanlığı **Kullanıcılar → Düzenle** ekranından düzeltir (adres
  değişince eski şifre iptal olur). Yanlış adrese kod gitmez (adres kayıtlı değilse "kayıtlıysa gönderildi"
  iletisi görünür ama kod gönderilmez); kimse başkasının hesabına giremez. Tohumlama yalnız eksik hesapları
  eklediği için güncel JSON **ilk canlı açılıştan önce** dağıtılmalıdır.
- Bir e-posta gönderim hesabı (§4): hızlı deneme için **Brevo**, gerçek kullanım için **üniversite SMTP (BİDB)**.
- Neon ve Render hesapları (ikisi de ücretsiz planla başlar), GitHub deposu.
- İlk Dekanlık hesabı için gerçek bir kurum adresi (ör. `dekanlik@selcuk.edu.tr` ya da dekan yardımcısının adresi).

## 2. Veritabanı: Neon

1. <https://neon.tech> → **New project** → bölge olarak Render servisine yakın bir bölge (ör. Frankfurt, `aws-eu-central-1`).
2. Veritabanı adı `sds`. **Connection string** penceresinde **Pooled connection** seçeneğini kapatın (havuzsuz,
   "direct" uç: EF Core göçleri oturum düzeyinde kilit kullanır, PgBouncer işlem havuzunda sorun çıkarabilir).
3. Adres `postgres://kullanici:sifre@ep-xxx.eu-central-1.aws.neon.tech/sds?sslmode=require` biçimindedir; Render'da
   `DATABASE_URL` olarak verilir. Uygulama bu adresi kendisi Npgsql bağlantı dizesine çevirir (SSL ile bağlanır).
4. Tablolar elle oluşturulmaz: uygulama açılışta göçleri uygular (`Database__AutoMigrate=true`, Dockerfile'da açık),
   ardından Bologna kurum verisini ve ders kataloğunu yükler. Tohumlama yalnız **eksik** kayıtları ekler; her yeniden
   başlatmada mevcut kullanıcıların şifresine dokunmaz.
5. Yedek: Neon ücretsiz planda geçmişe dönük geri yükleme penceresi sınırlıdır; deneme süresince haftada bir
   `pg_dump "$DATABASE_URL" -Fc -f sds-YYYYMMDD.dump` alın.

> Render'ın kendi ücretsiz PostgreSQL'i süreli olduğundan (belirli bir süre sonra silinir) Neon tercih edildi;
> güncel koşulları sağlayıcı sitelerinden doğrulayın.

## 3. Uygulama: Render

1. Render → **New → Blueprint** → bu depo seçilir; `render.yaml` okunur (Docker ile derlenir, `plan: free`).
2. `sync: false` olan değişkenler ilk kurulumda sorulur:

   | Değişken | Değer |
   |---|---|
   | `DATABASE_URL` | Neon adresi (§2) |
   | `Seed__AdminEmail` | İlk Dekanlık hesabının kurum adresi (şifre verilmez). Bu hesap **kurulum sorumlusudur**: tüm fakülteleri görür, "Yönet" ile seçtiği fakültenin Dekanlığını atar. Ek kurulum sorumluları: `Auth__SystemAdmins__0`, `__1`… |
   | `Seed__InitialAccounts__0`, `__1`… | (İsteğe bağlı) inceleme için başlangıç hesapları: `eposta;geçici şifre;Dekan+OgretimElemani`. Yalnız hiç şifre belirlememiş hesaba geçici şifre verilir; ilk girişte şifre değiştirmek zorunludur. Örnek rol adları: `Dekan`, `BolumBaskani`, `OgretimElemani` |
   | `Email__Brevo__ApiKey` | Brevo API anahtarı (§4.2) |
   | `Email__From` | Gönderen adres, Brevo'da doğrulanmış olmalı (§4.2) |
   | `Ai__Claude__ApiKey` ya da `Ai__Gemini__ApiKey` | (İsteğe bağlı) yapay zekâ özellikleri için (Gemini'nin ücretsiz kotası var); yalnız Render panelinde girilir. Anahtar girilince yapay zekâ kendiliğinden açılır (`Ai__Provider` gerekmez); girilmezse yapay zekâ düğmeleri pasif görünür |

   `render.yaml`'da sabit olanlar: `Seed__OrganizationFile` (Bologna kurum/kadro), `Seed__CourseCatalogFile`
   (ders kataloğu), `Auth__AllowedEmailDomains__0=selcuk.edu.tr` ve `__1=ogr.selcuk.edu.tr` (öğrenci adresleri), `Email__Provider=Brevo`, sağlık denetimi `/health`.
3. Gizli değerler (API anahtarları, veritabanı şifresi) **depoya yazılmaz**, yalnız Render panelinde tutulur.
4. İlk açılışta göçler ve tohumlama 1–2 dakika sürebilir; `https://<servis>.onrender.com/health` `200` dönünce hazırdır.
5. Veri koruma anahtarları (çerez ve TempData şifrelemesi) veritabanında (`veri_koruma_anahtarlari`) saklanır; yeniden
   dağıtımda oturumlar ve yarım kalan şifre belirleme adımları düşmez.
6. Ücretsiz planda servis 15 dakika boşta kalınca uyur; ilk istek ~30–60 sn sürebilir. Deneme haftasında kesintisiz
   kullanım gerekiyorsa ücretli plana geçin.
7. Demo verisi canlıda hiçbir zaman yüklenmez (`ASPNETCORE_ENVIRONMENT=Production`).

### 3.1 Alternatif: MonsterASP (mevcut iş akışı)

`.github/workflows/deploy.yml` `main`'e her gönderimde `appsettings.Production.json` dosyasını GitHub Secrets'tan
üretir. Gerekli gizli değerler: `ADMIN_EMAIL`, `EMAIL_FROM` ve **ya** `BREVO_API_KEY` **ya da** `SMTP_HOST`,
`SMTP_USER`, `SMTP_PASSWORD` (üniversite SMTP'si). Bu ortamda giden SMTP açıksa BİDB SMTP doğrudan kullanılabilir.

---

## 3.6 E-posta koduyla ilk giriş ve şifre sıfırlama

### Akış

```
Giriş ekranı → "İlk giriş / Şifremi unuttum"
  1) E-posta     : kurum adresi yazılır → "Kod Gönder"
  2) Kod         : e-postaya gelen 6 haneli kod girilir (10 dk geçerli, en fazla 5 deneme)
  3) Yeni şifre  : "Yeni şifre belirle" ekranı → şifre + tekrarı → bcrypt özeti veritabanına kaydedilir
  → Giriş ekranı: "Şifreniz kaydedildi" → yeni şifreyle giriş
```

- **İlk giriş:** Bologna'dan gelen ve Dekanlık/Bölüm Başkanlığınca açılan hesapların şifresi yoktur
  (`sifre_ozeti` boş). Bu hesaplar yalnız bu akışla açılır; şifreyle giriş denemesi "E-posta veya şifre hatalı" alır.
- **Şifremi unuttum:** aynı akış. Yönetici onaylı şifre talebi ekranı kaldırıldı; yöneticiler şifre görmez/üretmez.
- Kod **yalnız şifre belirlemek içindir**; her girişte istenmez (normal girişte e-posta + şifre yeter).
- Yönetici bir hesabın şifresini **iptal edebilir** (Kullanıcılar → Düzenle → "Şifreyi iptal et"): açık oturumlar
  kapanır, kişi yeni şifresini yine kodla belirler. E-posta adresi değiştirilirse şifre kendiliğinden iptal olur.

### Güvenlik kuralları

| Kural | Uygulama |
|---|---|
| Kod veritabanında açık tutulmaz | bcrypt özeti (`kod_ozeti`) |
| Tek kullanımlık | Doğrulanan kod tekrar doğrulanamaz; şifre belirleme belirteci bir kez kullanılır |
| Yeni kod eskisini geçersiz kılar | Aynı hesabın açık kodları yeni kod üretilince kapatılır |
| Kod ömrü / deneme | 10 dakika, en fazla 5 hatalı deneme; sonra yeni kod istenir |
| Gönderim sınırı | Adres başına dakikada 1, saatte en fazla 5 kod; ayrıca IP başına giriş hız sınırı |
| Hesap varlığı sızdırılmaz | Kayıtlı/kayıtsız/pasif her adres **aynı** iletiyi alır; e-posta arka planda kuyruktan gönderildiği için yanıt süresi de aynıdır |
| Yalnız kurum adresi | `Auth:AllowedEmailDomains` (canlıda yalnız `selcuk.edu.tr`; alt alan adı ve benzer adlar reddedilir) |
| Belirteç adres çubuğunda değil | Kod doğrulanınca 32 baytlık rastgele belirteç üretilir; veritabanında SHA-256 özeti tutulur, tarayıcıda şifreli TempData çerezinde taşınır, 10 dk geçerlidir |
| Eski oturumlar kapanır | Şifre belirleme/değiştirme/iptal ve pasife alma `guvenlik_damgasi` değerini yeniler; çerez ve JWT her istekte damgayla doğrulanır |
| Şifre politikası | En az 12 karakter, büyük/küçük harf, rakam, özel karakter (hatalı şifre belirteci harcamaz) |
| Denetim | Kod isteği (gönderildi / sınıra takıldı / kayıtsız adres), hatalı deneme, doğrulama ve şifre belirleme `denetim_kayitlari`'na yazılır; kodun kendisi hiçbir zaman günlüğe yazılmaz |

### Veritabanı: `dogrulama_kodlari`

| Sütun | Açıklama |
|---|---|
| `id`, `olusturma_zamani` | Birincil anahtar, oluşturma zamanı |
| `kullanici_id` | `kullanicilar.id` (silinince kod da silinir) |
| `amac` | `IlkGiris` / `SifreSifirlama` |
| `kod_ozeti` | 6 haneli kodun bcrypt özeti |
| `gecerlilik_bitis` | Oluşturma + 10 dk |
| `deneme_sayisi` | Hatalı deneme sayısı (≤ 5) |
| `dogrulanma_zamani` | Kod doğrulandığında |
| `belirtec_ozeti` | Şifre belirleme belirtecinin SHA-256 özeti |
| `kullanilma_zamani` | Şifre kaydedildiğinde ya da kod geçersiz kılındığında |
| `ip_adresi` | İsteğin geldiği IP |

`kullanicilar` tablosuna `guvenlik_damgasi` eklendi; `sifre_ozeti` boş ise hesabın şifresi yoktur. Eski
`kul_sifre_kodlari` ve `kul_sifre_talepleri` tabloları `DogrulamaKodlari` göçüyle kaldırıldı; göç, geçici şifreli
(henüz şifresini değiştirmemiş) hesapların şifresini siler, bu kişiler de kodla şifre belirler.

### Katmanlar

| Katman | Dosya |
|---|---|
| Core | `Entities/DogrulamaKodu.cs`, `Enums/DogrulamaAmaci.cs`, `Kullanici.GuvenlikDamgasi` |
| DataAccess | `ExtraConfigurations.cs` (DogrulamaKoduYapilandirmasi), `TurkceAdlari.cs`, göç `*_DogrulamaKodlari` |
| Application | `Auth/DogrulamaKoduServisi.cs` (KodGonderAsync, DogrulaAsync, SifreBelirleAsync), `OturumServisi` (damga kontrolü) |
| Infrastructure | `Email/EmailSenders.cs`: `IEpostaGonderici` → kuyruk → Brevo / SMTP / klasör |
| Api | `POST /api/auth/code`, `POST /api/auth/code/verify`, `POST /api/auth/code/set-password`, `POST /api/users/{id}/revoke-password` |
| Web | `Hesap/KodIste`, `Hesap/KodDogrula`, `Hesap/SifreBelirle` ekranları |

### Testler

- Birim: `tests/Sds.Application.Tests/DogrulamaKoduTestleri.cs` (ilk giriş, şifremi unuttum, kayıtsız/pasif adres,
  alan adı, gönderim sınırları, 5 hatalı deneme, süre aşımı, zayıf şifre, şifresiz giriş, oturum damgası).
- API: `scripts/test-password-reset.sh`, `scripts/test-admin.sh` (kodlar `mail-outbox` klasöründen okunur).
- Web: `scripts/test-web.js` (üç ekran, hatalı kod, ilk giriş, şifremi unuttum, şifre iptali).

### Örnek e-posta

```
Konu: Sınav Değerlendirme Sistemi ilk giriş kodunuz: 482915

Sayın Dr. Öğr. Üyesi Ayşe Yılmaz,

Sınav Değerlendirme Sistemi'ne ilk girişiniz ve şifrenizi belirlemeniz için doğrulama kodunuz:

    482915

Kod 10 dakika geçerlidir ve yalnız bir kez kullanılabilir. Kodu kimseyle paylaşmayın; sistem görevlileri
kodunuzu hiçbir zaman sormaz.

Bu isteği siz yapmadıysanız bu iletiyi dikkate almayın; hesabınızda bir değişiklik olmaz.

Sınav Değerlendirme Sistemi
(Bu ileti otomatik gönderilmiştir, yanıtlamayın.)
```

Şifresi olan hesaba konu "… şifre sıfırlama kodunuz: NNNNNN" olur.

### Hocalara gönderilecek kısa duyuru

> Sınav Değerlendirme Sistemi: `https://<adres>`. Giriş ekranında **İlk giriş / Şifremi unuttum** bağlantısına
> tıklayın, `@selcuk.edu.tr` adresinizi yazın, e-postanıza gelen 6 haneli kodu girin ve şifrenizi belirleyin.
> Kod gelmezse istenmeyen (spam) klasörüne bakın; 1 dakika sonra yeni kod isteyebilirsiniz.

---

## 4. E-posta gönderim sağlayıcıları (kodları kim gönderir?)

Uygulama tek bir `IEpostaGonderici` arayüzü kullanır; **sağlayıcı değiştirmek yalnız ayar değişikliğidir**, kod
değişmez. Gönderim arka plandaki kuyruktan yapılır (3 deneme); hata olursa günlüğe adresle birlikte yazılır, kod yazılmaz.

| Sağlayıcı | Ne zaman | Ücret (özet, güncelini doğrulayın) | Ayar |
|---|---|---|---|
| **Mailpit** | Yalnız geliştirme/test. Gerçek e-posta göndermez, yakalar; `http://localhost:8025` | Ücretsiz, açık kaynak | `Email__Provider=Smtp`, `Email__Smtp__Host=mailpit`, `Port=1025`, `EnableSsl=false` (docker-compose'da hazır) |
| **Klasör** | Ayarsız geliştirme; ileti `mail-outbox/*.eml` dosyasına yazılır | — | `Email__PickupDirectory=mail-outbox` |
| **Brevo** (eski Sendinblue) | Hızlı değerlendirme / deneme haftası; Render ücretsiz planında çalışır (HTTP API) | Ücretsiz planda günde ~300 ileti; hocalar için yeterli | `Email__Provider=Brevo`, `Email__Brevo__ApiKey`, `Email__From` |
| **Üniversite SMTP (BİDB)** | Gerçek kullanım; kurum adından, SPF/DKIM uyumlu, istenmeyene düşme riski en düşük | Ücretsiz (kurum) | `Email__Provider=Smtp`, `Email__Smtp__Host`, `Port=587`, `UserName`, `Password`, `EnableSsl=true` |
| Amazon SES | Ticari alternatif, yüksek hacim | Çok düşük birim ücret; başta "sandbox" kısıtı | SMTP bilgileriyle `Provider=Smtp` |
| SendGrid / Mailgun / Postmark / Resend | Ticari alternatifler | Küçük ücretsiz/deneme kotaları | SMTP bilgileriyle `Provider=Smtp` (HTTP API gerekirse Brevo gönderici örnek alınarak eklenir) |
| Gmail / Outlook SMTP | Yalnız kısa deneme | Ücretsiz; uygulama şifresi gerekir, günlük sınır ve hesap kilitlenme riski var | `Provider=Smtp`, `smtp.gmail.com:587` / `smtp.office365.com:587` |

### 4.1 Hangi ortamda hangisi?

| Ortam | Sağlayıcı |
|---|---|
| Yerel geliştirme | Klasör (`mail-outbox`) ya da Mailpit (`docker compose --profile posta up`) |
| Render (ücretsiz plan) | **Brevo HTTP API** – Render ücretsiz planda giden SMTP portlarını (25/465/587) engeller; güncel durumu Render belgelerinden doğrulayın |
| Kurum sunucusu / MonsterASP / ücretli Render | **BİDB SMTP** (önerilen) ya da Brevo |

### 4.2 Brevo kurulumu (≈ 30–60 dk)

1. <https://www.brevo.com> → ücretsiz hesap.
2. **Senders, Domains & Dedicated IPs → Senders → Add a sender:** gönderen adı "Sınav Değerlendirme Sistemi",
   adres olarak gelen kutusuna erişebildiğiniz bir adres (Brevo doğrulama e-postası gönderir).
   - `@selcuk.edu.tr` adresiyle göndermek için ideal olan **alan adı doğrulamasıdır** (BİDB'nin DNS'e Brevo'nun
     SPF/DKIM kayıtlarını eklemesi). Bu yapılmadan `@selcuk.edu.tr` adına gönderim, alan adının DMARC politikası
     nedeniyle istenmeyen klasörüne düşebilir ya da reddedilebilir; deneme için doğrulanmış tek bir gönderen
     adresi yeterlidir.
3. **SMTP & API → API keys → Generate a new API key:** erişim **Restricted**, yalnız **Transactional email = All**, diğer yetkiler **None**.
   Anahtar 1 yıl geçerlidir ve **90 gün kullanılmazsa kendiliğinden düşer**; uzun aradan sonra kod gelmiyorsa anahtarı yenileyin.
   Anahtar yalnız Render panelinde `Email__Brevo__ApiKey`
   olarak girilir; depoya, sohbete, e-postaya yazılmaz.
4. `Email__From` = 2. adımdaki doğrulanmış adres.
5. Deneme: kendi kurum adresinizle **İlk giriş / Şifremi unuttum** → kod gelmeli. Brevo panelinde
   **Transactional → Logs** iletinin teslim durumunu gösterir.

### 4.3 Üniversite SMTP (BİDB) kurulumu

BİDB'den istenecekler: SMTP sunucusu ve portu (genellikle 587 + STARTTLS), uygulama için bir gönderen hesabı
(ör. `sds@selcuk.edu.tr`) ve şifresi, gerekiyorsa sunucu IP'sinin izinli listeye alınması.

```
Email__Provider=Smtp
Email__From=sds@selcuk.edu.tr
Email__FromName=Sınav Değerlendirme Sistemi
Email__Smtp__Host=<BİDB SMTP sunucusu>
Email__Smtp__Port=587
Email__Smtp__EnableSsl=true
Email__Smtp__UserName=sds@selcuk.edu.tr
Email__Smtp__Password=<yalnız sunucu ortam değişkeninde>
```

### 4.4 Yerelde Mailpit

```bash
docker compose --profile posta up -d
```

Kodlar <http://localhost:8025> adresindeki gelen kutusunda görünür; dış dünyaya ileti çıkmaz.

---

## 5. Güvenlik kontrol listesi

- [ ] `ASPNETCORE_ENVIRONMENT=Production` (Dockerfile'da varsayılan); demo verisi ve demo hesapları yüklenmez.
- [ ] `Auth__AllowedEmailDomains__0=selcuk.edu.tr` (test alan adları yalnız `appsettings.Development.json`'da).
- [ ] Hiçbir varsayılan şifre yok: `Seed__AdminPassword` verilmez; Dekanlık hesabı da kodla açılır.
- [ ] API anahtarları ve veritabanı şifresi yalnız Render/GitHub gizli değerlerinde; depoda yok.
- [ ] HTTPS: Render sertifikayı kendisi sağlar; çerezler `Secure` + `HttpOnly`.
- [x] Bologna e-posta adresleri doğrulandı (§1; 1.710 / 1.742, kalan 32 Bölüm Başkanlığınca düzeltilecek).
- [ ] Gönderen adres doğrulandı; ilk kod kendi adresinizle denendi ve istenmeyen klasörüne düşmedi.
- [ ] Neon yedeği alındı.
- [ ] Denetim kayıtları ekranında kod istekleri ve şifre belirlemeler görünüyor.

## 6. Canlıya alma sonrası kontrol

1. `/health` → `200`.
2. Dekanlık adresinizle ilk giriş: kod → şifre belirle → giriş → Hızlı tur açılır.
3. Bir öğretim elemanı adresiyle ilk giriş; şifremi unuttum ile ikinci kez şifre değiştirme; eski şifrenin
   geçmediğini görün.
4. Kayıtsız bir `@selcuk.edu.tr` adresi ile istek: aynı ileti görünmeli, e-posta gitmemeli.
5. `@gmail.com` adresiyle istek: "Yalnız kurum e-posta adresiyle…" uyarısı.
6. **Denetim Kayıtları** → `DogrulamaKodu` kayıtları.

## 7. Süre tahmini

| İş | Süre |
|---|---|
| Kod akışı (tablo, servis, üç ekran, API uçları, testler) | ~6–8 saat (tamamlandı) |
| E-posta sağlayıcı kurulumu (Brevo hesabı, gönderen doğrulama, deneme) | 1–2 saat |
| Neon + Render kurulumu, ilk dağıtım, kontroller | ~6–7,5 saat |
| **Toplam (Neon + Render)** | **13,5–17,5 saat (~2 iş günü)** |

BİDB'nin SMTP hesabı ya da DNS kaydı (alan adı doğrulaması) için bekleme süresi bu tahmine dahil değildir.
