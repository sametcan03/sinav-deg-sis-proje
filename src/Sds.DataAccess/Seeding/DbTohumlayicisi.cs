using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Sds.Application.Abstractions;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.DataAccess.Seeding;

public static class DbTohumlayicisi
{
    /// <summary>
    /// Bekleyen migration'ları uygular (canlı ortamda açılışta çalışır). 7.6: <paramref name="migrationConnection"/>
    /// verilirse şema değişikliği bu (tablo sahibi) hesapla yapılır; uygulama kısıtlı hesapla (yalnız veri okuma/yazma,
    /// DDL yok) çalışır. Bkz. scripts/kisitli-kullanici.sql.
    /// </summary>
    public static async Task GocetAsync(IServiceProvider servisler, string? gocBaglantisi = null, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(gocBaglantisi))
        {
            var secenekler = new DbContextOptionsBuilder<UygulamaDbBaglami>().UseNpgsql(gocBaglantisi).UseSnakeCaseNamingConvention().Options;
            await using var sahip = new UygulamaDbBaglami(secenekler);
            await sahip.Database.MigrateAsync(ct);
            return;
        }
        using var kapsam = servisler.CreateScope();
        await kapsam.ServiceProvider.GetRequiredService<UygulamaDbBaglami>().Database.MigrateAsync(ct);
    }

    /// <summary>
    /// İlk Dekanlık Yönetimi hesabını oluşturur (geçici şifre, ilk girişte değişmek zorunda). Yönergede teknik yönetici
    /// rolü yoktur; kurulumdaki ilk hesap fakültenin Dekanlığıdır. Hesap, verilen bölüme (yoksa ilk bölüme) bağlanır;
    /// hiç fakülte/bölüm yoksa ayardaki adlarla oluşturulur. Daha önce bu yolla hesap oluşturulduysa ya da e-posta
    /// kayıtlıysa bir şey yapmaz. Kurum verisi dosyasından sonra çağrılır.
    /// </summary>
    public const string YoneticiTohumOzeti = "İlk Dekanlık Yönetimi hesabı oluşturuldu (seed)";

    public static async Task TohumYoneticisiAsync(IServiceProvider servisler, string? eposta, string? sifre,
        string? fakulteAdi = null, string? bolumAdi = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(eposta) || string.IsNullOrWhiteSpace(sifre)) return;

        using var kapsam = servisler.CreateScope();
        var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDbBaglami>();
        var ozetleyici = kapsam.ServiceProvider.GetRequiredService<ISifreOzetleyicisi>();

        eposta = eposta.Trim().ToLowerInvariant();
        if (await db.Kullanicilar.AnyAsync(u => u.Eposta == eposta, ct)) return;
        // Yalnız bu yolla (ilk Dekanlık) açılmış hesap varsa durulur; kurum verisi dosyasının ve demo hesaplarının
        // "system" kayıtları bunu engellemez.
        if (await db.DenetimKayitlari.AnyAsync(l => l.KullaniciEpostasi == "system" && l.VarlikTuru == "User" && l.Ozet == YoneticiTohumOzeti, ct)) return;

        var bolum = await BolumBulVeyaOlusturAsync(db, fakulteAdi, bolumAdi, ct);
        var dekan = new Kullanici
        {
            Eposta = eposta,
            SifreKarmasi = ozetleyici.Karma(sifre),
            TamAd = "Dekanlık Yönetimi",
            Roller = KullaniciRolleri.Dekan,
            Bolum = bolum,
            AktifMi = true,
            SifreDegistirmesiGerekir = true
        };
        db.Kullanicilar.Add(dekan);
        db.DenetimKayitlari.Add(new DenetimGunlugu
        {
            GerceklesmeZamani = DateTime.UtcNow,
            KullaniciEpostasi = "system",
            Islem = DenetimIslemleri.Olusturma,
            VarlikTuru = "User",
            VarlikId = dekan.Id.ToString(),
            Ozet = YoneticiTohumOzeti
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>E-posta → (ad, roller) — demo hesapları. Yardımcılık derse göre atanır (rol değil).</summary>
    public static readonly IReadOnlyList<(string Eposta, string Ad, KullaniciRolleri Roller)> DemoHesaplari =
    [
        ("demo.bolumbaskani@sds.local", "Demo Bölüm Başkanı", KullaniciRolleri.BolumBaskani | KullaniciRolleri.OgretimElemani),
        ("demo.ogretim@sds.local", "Demo Öğretim Elemanı", KullaniciRolleri.OgretimElemani),
        ("demo.yardimci@sds.local", "Demo Yardımcı Öğretim Elemanı", KullaniciRolleri.OgretimElemani)
    ];

    /// <summary>
    /// Tanıtım için isteğe bağlı demo hesapları (Seed:DemoPassword verilirse): ilk Dekanlık hesabının bölümünde bir
    /// Bölüm Başkanı ve iki öğretim elemanı; hepsi aynı şifreyle, şifre değiştirme zorunluluğu olmadan. Şifre depoda
    /// değil ayarda/gizli anahtarda durur; 12 karakterden kısaysa hesap açılmaz. Var olan e-postaya dokunulmaz.
    /// Yalnız sentetik veriyle çalışan tanıtım ortamında kullanılır.
    /// </summary>
    public static async Task TohumDemoHesaplariAsync(IServiceProvider servisler, string? yoneticiEpostasi, string? sifre,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(sifre) || sifre.Length < 12)
            return;
        using var kapsam = servisler.CreateScope();
        var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDbBaglami>();
        var ozetleyici = kapsam.ServiceProvider.GetRequiredService<ISifreOzetleyicisi>();
        // Verilen Dekanlık hesabının bölümü; yoksa (ör. daha önce başka adresle kurulmuşsa) ilk Dekanlık hesabının bölümü.
        var yoneticiAdresi = yoneticiEpostasi?.Trim().ToLowerInvariant();
        var bolumId = await db.Kullanicilar.Where(u => u.Eposta == yoneticiAdresi).Select(u => u.BolumId).FirstOrDefaultAsync(ct)
            ?? await db.Kullanicilar.Where(u => u.BolumId != null && ((int)u.Roller & (int)KullaniciRolleri.Dekan) != 0)
                .OrderBy(u => u.OlusturmaZamani).Select(u => u.BolumId).FirstOrDefaultAsync(ct);
        if (bolumId is null)
            return;
        foreach (var (eposta, ad, roller) in DemoHesaplari)
        {
            if (await db.Kullanicilar.AnyAsync(u => u.Eposta == eposta, ct))
                continue;
            var kullanici = new Kullanici
            {
                Eposta = eposta, SifreKarmasi = ozetleyici.Karma(sifre), TamAd = ad, Roller = roller,
                BolumId = bolumId, AktifMi = true, SifreDegistirmesiGerekir = false
            };
            db.Kullanicilar.Add(kullanici);
            db.DenetimKayitlari.Add(new DenetimGunlugu
            {
                GerceklesmeZamani = DateTime.UtcNow, KullaniciEpostasi = "system", Islem = DenetimIslemleri.Olusturma, VarlikTuru = "User",
                VarlikId = kullanici.Id.ToString(), Ozet = $"Demo hesabı oluşturuldu (seed): {ad}"
            });
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task<Bolum> BolumBulVeyaOlusturAsync(
        UygulamaDbBaglami db, string? fakulteAdi, string? bolumAdi, CancellationToken ct)
    {
        fakulteAdi = string.IsNullOrWhiteSpace(fakulteAdi) ? null : fakulteAdi.Trim();
        bolumAdi = string.IsNullOrWhiteSpace(bolumAdi) ? null : bolumAdi.Trim();

        var mevcut = await db.Bolumler.Include(d => d.Fakulte)
            .Where(d => (fakulteAdi == null || d.Fakulte.Ad == fakulteAdi) && (bolumAdi == null || d.Ad == bolumAdi))
            .OrderBy(d => d.OlusturmaZamani)
            .FirstOrDefaultAsync(ct);
        if (mevcut is not null)
            return mevcut;

        var fakulte = await db.Fakulteler.FirstOrDefaultAsync(f => f.Ad == (fakulteAdi ?? VarsayilanFakulte), ct)
                      ?? new Fakulte { Ad = fakulteAdi ?? VarsayilanFakulte };
        if (db.Entry(fakulte).State == EntityState.Detached)
            db.Fakulteler.Add(fakulte);
        var bolum = new Bolum { Fakulte = fakulte, Ad = bolumAdi ?? VarsayilanBolum };
        db.Bolumler.Add(bolum);
        return bolum;
    }

    private const string VarsayilanFakulte = "Teknoloji Fakültesi";
    private const string VarsayilanBolum = "Bilgisayar Mühendisliği";

    /// <summary>
    /// Hiç optik şablon yoksa standart bir şablon ekler (öğrenci no 1-12, ad soyad 13-30, kitapçık 31,
    /// cevaplar 32. karakterden itibaren, 5 şık). Yönetici bunu düzenleyebilir ya da yenisini ekleyebilir.
    /// </summary>
    public static async Task TohumVarsayilanSablonAsync(IServiceProvider servisler, CancellationToken ct = default)
    {
        using var kapsam = servisler.CreateScope();
        var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDbBaglami>();
        if (await db.OptikSablonlar.AnyAsync(ct))
            return;
        var sablon = new OptikSablon
        {
            Ad = "Standart Optik Form",
            OgrenciNoBaslatma = 1, OgrenciNoBitis = 12,
            TamAdBaslatmasi = 13, TamAdBitisi = 30,
            KitapcikBaslatmasi = 31, KitapcikBitisi = 31,
            CevaplarBaslatmasi = 32, SecenekSayisi = 5,
            BosIsaret = " ", CokluIsaret = "*",
            Kodlama = "UTF-8",
            AktifMi = true
        };
        db.OptikSablonlar.Add(sablon);
        // 3.5: kurulumdaki şablonun da 1. sürümü olur (kaydeden: sistem).
        await Sds.Application.Common.Surumleme.EkleAsync(db, Sds.Application.Common.Surumleme.OptikSablon, sablon.Id, "",
            Sds.Application.OpticalTemplates.OptikSablonServisi.AnlikIcerigi(sablon), null, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Kurum verisi dosyasındaki fakülte, bölüm ve öğretim elemanlarından eksik olanları ekler; var olanlara dokunmaz.
    /// Her dosya bir kez uygulanır (audit_logs'a işlenir); sonraki düzeltmeler (ör. e-posta) arayüzden yapılır ve
    /// yeniden başlatmada geri alınmaz. Kişi, aynı e-posta ya da bölümde aynı ad soyadla kayıtlıysa atlanır.
    /// Hesaplar tahmin edilemeyen bir şifreyle açılır: yönetici "Şifreyi sıfırla" ile geçici şifre verir
    /// ya da kişi "Şifremi Unuttum" ile talep gönderir.
    /// </summary>
    public static async Task TohumOrganizasyonuAsync(IServiceProvider servisler, string? dosya, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dosya)) return;
        // Birden çok dosya ";" ile verilebilir (ör. bölüm görev dağılımı ve Bologna'dan çıkarılan kurum verisi).
        var dosyalar = dosya.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (dosyalar.Length > 1)
        {
            foreach (var f in dosyalar)
                await TohumOrganizasyonuAsync(servisler, f, ct);
            return;
        }

        var yol = YolCoz(dosya)
            ?? throw new FileNotFoundException($"Kurum verisi dosyası bulunamadı (Seed:OrganizationFile): {dosya}");
        await using var akis = File.OpenRead(yol);
        var veri = await JsonSerializer.DeserializeAsync<OrganizasyonTohumu>(akis,
                       new JsonSerializerOptions(JsonSerializerDefaults.Web), ct)
                   ?? throw new InvalidDataException($"Kurum verisi dosyası boş: {yol}");

        using var kapsam = servisler.CreateScope();
        var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDbBaglami>();
        var ozetleyici = kapsam.ServiceProvider.GetRequiredService<ISifreOzetleyicisi>();
        var gunlukcu = kapsam.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DbTohumlayicisi));

        var dosyaAdi = Path.GetFileName(yol);
        if (await db.DenetimKayitlari.AnyAsync(l => l.VarlikTuru == OrganizasyonTohumVarligi && l.VarlikId == dosyaAdi, ct)) return;

        var epostalar = (await db.Kullanicilar.Select(u => u.Eposta).ToListAsync(ct)).ToHashSet();
        // Tüm yeni hesaplara, kimsenin bilmediği tek bir rastgele şifrenin özeti verilir (bin kişilik dosyada
        // her hesap için ayrı bcrypt hesaplamak açılışı dakikalarca uzatırdı). Giriş için yönetici şifre sıfırlar.
        string? kullanilamazKarma = null;
        int fakulteler = 0, bolumler = 0, kullanicilar = 0;

        foreach (var f in veri.Fakulteler)
        {
            var fakulte = await db.Fakulteler.Include(x => x.Bolumler)
                .FirstOrDefaultAsync(x => x.Ad == f.Ad.Trim(), ct);
            if (fakulte is null)
            {
                fakulte = new Fakulte { Ad = f.Ad.Trim() };
                db.Fakulteler.Add(fakulte);
                fakulteler++;
            }

            foreach (var d in f.Bolumler)
            {
                var bolum = fakulte.Bolumler.FirstOrDefault(x => x.Ad == d.Ad.Trim());
                if (bolum is null)
                {
                    bolum = new Bolum { Fakulte = fakulte, Ad = d.Ad.Trim() };
                    db.Bolumler.Add(bolum);
                    bolumler++;
                }

                var adlar = db.Entry(bolum).State == EntityState.Added
                    ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    : (await db.Kullanicilar.Where(u => u.BolumId == bolum.Id).Select(u => u.TamAd).ToListAsync(ct))
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (var s in d.Kadro)
                {
                    var eposta = s.Eposta.Trim().ToLowerInvariant();
                    if (epostalar.Contains(eposta) || !adlar.Add(s.TamAd.Trim())) continue;
                    epostalar.Add(eposta);

                    db.Kullanicilar.Add(new Kullanici
                    {
                        Eposta = eposta,
                        TamAd = s.TamAd.Trim(),
                        KadroNumarasi = s.KadroNumarasi?.Trim() ?? string.Empty,
                        Roller = RollerAyristir(s.Roller, eposta),
                        Bolum = bolum,
                        SifreKarmasi = kullanilamazKarma ??= ozetleyici.Karma(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))),
                        AktifMi = true,
                        SifreDegistirmesiGerekir = true
                    });
                    kullanicilar++;
                }
            }
        }

        var ozet = $"Kurum verisi yüklendi: {fakulteler} fakülte, {bolumler} bölüm, {kullanicilar} kullanıcı eklendi.";
        db.DenetimKayitlari.Add(new DenetimGunlugu
        {
            GerceklesmeZamani = DateTime.UtcNow,
            KullaniciEpostasi = "system",
            Islem = DenetimIslemleri.Olusturma,
            VarlikTuru = OrganizasyonTohumVarligi,
            VarlikId = dosyaAdi,
            Ozet = ozet
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is DbUpdateException or Sds.Application.Common.CakismaHatasi)
        {
            // Web ve API aynı veritabanıyla birlikte açılınca dosyayı ikisi birden yüklemeye çalışabilir;
            // önce bitiren yazar, diğeri işi tamamlanmış sayar.
            if (!await BaskasiUyguladiMiAsync(servisler, dosyaAdi, ct))
                throw;
            gunlukcu.LogInformation("Kurum verisi başka bir süreç tarafından yüklendi ({File}).", dosyaAdi);
            return;
        }
        gunlukcu.LogInformation("{Summary} ({File})", ozet, dosyaAdi);
    }

    private const string OrganizasyonTohumVarligi = "OrganizationSeed";

    private static async Task<bool> BaskasiUyguladiMiAsync(IServiceProvider servisler, string dosyaAdi, CancellationToken ct)
    {
        for (var deneme = 0; deneme < 30; deneme++)
        {
            using var kapsam = servisler.CreateScope();
            var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDbBaglami>();
            if (await db.DenetimKayitlari.AnyAsync(l => l.VarlikTuru == OrganizasyonTohumVarligi && l.VarlikId == dosyaAdi, ct))
                return true;
            await Task.Delay(1000, ct);
        }
        return false;
    }

    private static string? YolCoz(string dosya)
    {
        if (Path.IsPathRooted(dosya)) return File.Exists(dosya) ? dosya : null;
        return new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() }
            .Select(klasor => Path.Combine(klasor, dosya))
            .FirstOrDefault(File.Exists);
    }

    private static KullaniciRolleri RollerAyristir(string[]? adlar, string eposta)
    {
        if (adlar is null || adlar.Length == 0) return KullaniciRolleri.OgretimElemani;
        var roller = KullaniciRolleri.Yok;
        foreach (var ad in adlar)
        {
            if (!Enum.TryParse<KullaniciRolleri>(ad, ignoreCase: true, out var rol) || rol == KullaniciRolleri.Yok || !Enum.IsDefined(rol))
                throw new InvalidDataException($"Kurum verisinde geçersiz rol ({eposta}): {ad}");
            roller |= rol;
        }
        return roller;
    }

    private sealed record OrganizasyonTohumu(List<FakulteTohumu> Fakulteler);
    private sealed record FakulteTohumu(string Ad, List<BolumTohumu> Bolumler);
    private sealed record BolumTohumu(string Ad, List<KadroTohumu> Kadro);
    private sealed record KadroTohumu(string TamAd, string Eposta, string? KadroNumarasi, string[]? Roller);
}
