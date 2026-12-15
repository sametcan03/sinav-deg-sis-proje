# Kurulum sorumlusu

Sistemi kuran ve ilk Dekanlık hesaplarını atayan kişidir; ayrı bir rol değildir, **Dekanlık yetkisiyle tüm
fakülteleri** görür. Canlı ortamda kurulum sorumlusu, sunucu ayarlarındaki `Seed__AdminEmail` adresidir (birden çok
kişi için `Auth__SystemAdmins`). Kurulum ayarlarının ayrıntısı depodaki `docs/canliya-alma.md` belgesindedir.

## Fakülteler ve ilk Dekanlık hesabı

**Yönetim ▸ Fakülte** sayfası kurulum sorumlusuna tüm fakülteleri listeler. Fakülteler ve bölümleri kurulumda kurum
verisinden (Bologna) gelir; öğretim elemanı hesapları da hazırdır.

![Fakülteler (kurulum sorumlusu)](img/kurulum-fakulteler.png)

#### İşlem sırası

1. Kurulum sorumlusu e-postasıyla **İlk giriş / Şifremi unuttum** üzerinden şifre belirleyip girin.
2. **Yönetim ▸ Fakülte** sayfasında fakültenin yanındaki **Yönet**'e basın; o fakültenin Dekanlık sayfalarına
   (bölümler, dönemler, kullanıcılar, raporlar) geçersiniz.
3. **Yönetim ▸ Kullanıcılar**'da dekanı bulun (ya da **Yeni kullanıcı** ile açın), **Dekanlık** rolünü işaretleyip
   kaydedin. Dekan ders de veriyorsa **Öğretim Elemanı** rolü de işaretli kalır.
4. Dekana sistem adresini bildirin; dekan şifresini e-posta koduyla kendisi belirler.

#### Düğmeler ve görevleri

| Düğme | Görevi |
| --- | --- |
| **Yönet** | Seçilen fakültenin Dekanlık işlemlerine geçer. |
| **Kaydet** (Fakülte düzenle) | Fakülte adını kaydeder. |

::: dikkat
**Dikkat edilmesi gerekenler**

- Diğer Dekanlık hesapları yalnız kendi fakültelerini görür; tüm fakülteleri yalnız kurulum sorumlusu görür.
- Fakültede en az bir aktif Dekanlık hesabı kalmalıdır.
:::

## Geçici şifreli başlangıç hesapları

E-posta koduna gerek kalmadan ilk Dekanlık / Bölüm Başkanlığı hesaplarına **geçici şifre** verilebilir (ör. teslim
ve deneme için). Bu, sunucu ayarıyla yapılır; şifre depoya yazılmaz.

#### İşlem sırası

1. Sunucu ortam değişkenlerine (Render ▸ Environment) her hesap için bir satır ekleyin:
   `Seed__InitialAccounts__0` = `eposta;GeçiciŞifre;Dekan+OgretimElemani`,
   `Seed__InitialAccounts__1` = `eposta;GeçiciŞifre;BolumBaskani+OgretimElemani`.
2. Uygulamayı yeniden başlatın (Render'da kayıt yeniden dağıtım başlatır).
3. Kişiye e-posta adresini ve geçici şifreyi iletin. Kişi ilk girişte şifresini değiştirir (bkz. bölüm 1).

::: dikkat
**Dikkat edilmesi gerekenler**

- Hesap sistemde (kurum verisinde) bulunmalıdır; geçici şifre en az 8 karakter olmalıdır.
- Şifresi zaten belirlenmiş hesaba dokunulmaz; kişi şifresini değiştirdikten sonra ayar satırı silinebilir.
- Geçici şifreyi kişi dışında kimse kullanmamalıdır: bir kez değiştirildiğinde geçersiz olur.
:::
