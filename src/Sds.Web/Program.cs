using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application;
using Sds.Application.Abstractions;
using Sds.Core.Enums;
using Sds.DataAccess;
using Sds.DataAccess.Seeding;
using Sds.Infrastructure;
using Sds.Web.Infrastructure;
using Sds.Web.Security;

var olusturucu = WebApplication.CreateBuilder(args);

// Barındırma platformları (Render vb.) veritabanını DATABASE_URL olarak "postgres://..." biçiminde verir.
var baglantiString = olusturucu.Configuration.GetConnectionString("Default")
    ?? BaglantiDizeleri.VeritabaniUrldenOlustur(olusturucu.Configuration["DATABASE_URL"])
    ?? throw new InvalidOperationException("ConnectionStrings:Default tanımlı değil.");

// TLS'i önündeki vekil sunucu sonlandırır; gerçek şema/IP başlıklardan okunur.
olusturucu.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                         | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

// Web çerezle oturum açar; girişte üretilen JWT burada kullanılmaz. Anahtar verilmemişse (ör. Render) giriş
// çökmesin diye her açılışta rastgele bir anahtar üretilir. API ayrı çalışıyorsa kendi Jwt:SigningKey'ini ister.
if ((olusturucu.Configuration["Jwt:SigningKey"] ?? "").Length < 32)
    olusturucu.Configuration["Jwt:SigningKey"] = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));

olusturucu.Services.VeriErisimiEkle(baglantiString);
olusturucu.Services.UygulamaEkle();
olusturucu.Services.AltyapiEkle(olusturucu.Configuration);

olusturucu.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Hesap/Giris";
        o.LogoutPath = "/Hesap/Cikis";
        o.AccessDeniedPath = "/Hesap/ErisimEngellendi";
        o.ReturnUrlParameter = "donusUrl";
        o.Cookie.Name = "sds.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        // Şifre değişti, iptal edildi ya da hesap pasife alındıysa açık oturum kapanır.
        o.Events.OnValidatePrincipal = async baglam =>
        {
            var db = baglam.HttpContext.RequestServices.GetRequiredService<IUygulamaDbBaglami>();
            if (!Guid.TryParse(baglam.Principal?.FindFirst(Talepler.Konu)?.Value, out var id)
                || !await Sds.Application.Auth.OturumServisi.OturumGecerliMiAsync(db, id, baglam.Principal?.FindFirst(Talepler.Damga)?.Value, baglam.HttpContext.RequestAborted))
            {
                baglam.RejectPrincipal();
                await baglam.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });

// Çerez/form şifreleme anahtarları veritabanında: yeniden dağıtımda ve birden çok örnekte oturumlar düşmez.
olusturucu.Services.AddDataProtection()
    .SetApplicationName("sds")
    .PersistKeysToDbContext<UygulamaDbBaglami>();

static bool SifreMiGuncel(AuthorizationHandlerContext baglam) =>
    baglam.User.FindFirst(Talepler.SifreDegisikligi)?.Value != "true";

olusturucu.Services.AddAuthorization(o =>
{
    var aktifKullanici = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireAssertion(SifreMiGuncel)
        .Build();

    o.DefaultPolicy = aktifKullanici;
    o.FallbackPolicy = aktifKullanici; // hiçbir şey yazılmayan yerler: giriş yapmış + şifresi güncel

    o.AddPolicy(Politikalar.KimligiDogrulanmis, p => p.RequireAuthenticatedUser());
    o.AddPolicy(Politikalar.Dekan, p => p
        .RequireRole(nameof(KullaniciRolleri.Dekan))
        .RequireAssertion(SifreMiGuncel));
    o.AddPolicy(Politikalar.BolumBaskani, p => p
        .RequireRole(nameof(KullaniciRolleri.BolumBaskani))
        .RequireAssertion(SifreMiGuncel));
    o.AddPolicy(Politikalar.HesapYoneticisi, p => p
        .RequireRole(nameof(KullaniciRolleri.Dekan), nameof(KullaniciRolleri.BolumBaskani))
        .RequireAssertion(SifreMiGuncel));
});

olusturucu.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", baglam => RateLimitPartition.GetFixedWindowLimiter(
        baglam.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = olusturucu.Configuration.GetValue("RateLimiting:LoginPerMinute", 10), Window = TimeSpan.FromMinutes(1) }));
});

olusturucu.Services.AddControllersWithViews(o =>
{
    o.Filters.Add<UygulamaHataFiltresi>();
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    o.Filters.Add<Sds.Web.Infrastructure.FormSuresiFiltresi>();
    TurkceDogrulamaMesajlari.Yapilandir(o);
});
olusturucu.Services.AddHttpContextAccessor();
olusturucu.Services.AddSingleton<Sds.Web.Infrastructure.ExcelFormlari>();
olusturucu.Services.AddScoped<IGuncelKullanici, GuncelKullanici>();

var uygulama = olusturucu.Build();

// Formlar kültürden bağımsız okunur: tarayıcı sayı kutuları ondalığı her zaman "12.5" gönderir; Türkçe kültürde
// nokta binlik ayırıcı sayılıp 125 okunurdu. Ekranda gösterim Ui yardımcılarıyla Türkçe biçimlenir.
uygulama.UseRequestLocalization(new Microsoft.AspNetCore.Builder.RequestLocalizationOptions
{
    DefaultRequestCulture = new Microsoft.AspNetCore.Localization.RequestCulture(
        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.CultureInfo.GetCultureInfo("tr-TR")),
    SupportedCultures = [System.Globalization.CultureInfo.InvariantCulture],
    SupportedUICultures = [System.Globalization.CultureInfo.GetCultureInfo("tr-TR")],
    RequestCultureProviders = []
});

uygulama.UseForwardedHeaders();

if (uygulama.Configuration.GetValue<bool>("Database:AutoMigrate"))
    await DbTohumlayicisi.GocetAsync(uygulama.Services, uygulama.Configuration.GetConnectionString("Migrations"));

await DbTohumlayicisi.TohumOrganizasyonuAsync(uygulama.Services, uygulama.Configuration["Seed:OrganizationFile"]);
// Ders kataloğu kurum verisinden sonra yüklenir (bölümler ve koordinatörler hazır olmalı). Yalnız Web yükler; API ile yarışmasın.
await BolognaDersAktarici.YukleAsync(uygulama.Services, uygulama.Configuration["Seed:CourseCatalogFile"]);
await DbTohumlayicisi.TohumYoneticisiAsync(
    uygulama.Services,
    uygulama.Configuration["Seed:AdminEmail"],
    uygulama.Configuration["Seed:AdminPassword"],
    uygulama.Configuration["Seed:FacultyName"],
    uygulama.Configuration["Seed:DepartmentName"]);
await DbTohumlayicisi.TohumBaslangicHesaplariAsync(uygulama.Services, uygulama.Configuration.GetSection("Seed:InitialAccounts").Get<string[]>());
// Sentetik demo verisi canlı ortama hiçbir zaman yüklenmez; demo hesaplarının hazır şifresi yoktur.
var demoVeri = uygulama.Configuration.GetValue<bool>("Seed:DemoData") && !uygulama.Environment.IsProduction();
await DbTohumlayicisi.TohumDemoHesaplariAsync(uygulama.Services, uygulama.Configuration["Seed:AdminEmail"], demoVeri);
await DemoVeriTohumlayicisi.TohumAsync(uygulama.Services, demoVeri);
await DemoVeriTohumlayicisi.TohumDersKataloguAsync(uygulama.Services, demoVeri);
await DbTohumlayicisi.TohumVarsayilanSablonAsync(uygulama.Services);

if (!uygulama.Environment.IsDevelopment())
{
    uygulama.UseExceptionHandler("/Anasayfa/Hata");
    uygulama.UseHsts();
    uygulama.UseHttpsRedirection();
}
uygulama.UseStatusCodePagesWithReExecute("/Anasayfa/Durum/{0}");

uygulama.UseStaticFiles();
uygulama.UseRouting();
uygulama.UseRateLimiter();
uygulama.UseAuthentication();
// Beklenmeyen hata Dekanlığın izlediği hata kaydına yazılır (denetim kaydı, işlem "Hata"); sonra hata sayfası gösterilir.
uygulama.Use(async (baglam, sonraki) =>
{
    try
    {
        await sonraki();
    }
    catch (Exception ex) when (ex is not Sds.Application.Common.UygulamaHatasi and not OperationCanceledException)
    {
        await Sds.Application.Audit.HataGunlugu.KayitAsync(baglam.RequestServices, ex, baglam.Request.Method, baglam.Request.Path,
            baglam.Connection.RemoteIpAddress?.ToString());
        throw;
    }
});
uygulama.UseAuthorization();

// Barındırma sağlık denetimi (Render healthCheckPath): veritabanına bağlanabiliyor mu.
uygulama.MapGet("/health", async (UygulamaDbBaglami db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok("ok") : Results.StatusCode(503)).AllowAnonymous();
uygulama.MapControllerRoute("default", "{controller=Anasayfa}/{action=Liste}/{id?}");

uygulama.Run();
