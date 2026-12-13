using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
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

var builder = WebApplication.CreateBuilder(args);

// Barındırma platformları (Render vb.) veritabanını DATABASE_URL olarak "postgres://..." biçiminde verir.
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? ConnectionStrings.FromDatabaseUrl(builder.Configuration["DATABASE_URL"])
    ?? throw new InvalidOperationException("ConnectionStrings:Default tanımlı değil.");

// TLS'i önündeki vekil sunucu sonlandırır; gerçek şema/IP başlıklardan okunur.
builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                         | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

builder.Services.AddDataAccess(connectionString);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.LogoutPath = "/Account/Logout";
        o.AccessDeniedPath = "/Account/AccessDenied";
        o.Cookie.Name = "sds.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
    });

static bool PasswordIsCurrent(AuthorizationHandlerContext ctx) =>
    ctx.User.FindFirst(Claims.PasswordChange)?.Value != "true";

builder.Services.AddAuthorization(o =>
{
    var activeUser = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireAssertion(PasswordIsCurrent)
        .Build();

    o.DefaultPolicy = activeUser;
    o.FallbackPolicy = activeUser; // hiçbir şey yazılmayan yerler: giriş yapmış + şifresi güncel

    o.AddPolicy(Policies.Authenticated, p => p.RequireAuthenticatedUser());
    o.AddPolicy(Policies.Dean, p => p
        .RequireRole(nameof(UserRoles.Dean))
        .RequireAssertion(PasswordIsCurrent));
    o.AddPolicy(Policies.DepartmentHead, p => p
        .RequireRole(nameof(UserRoles.DepartmentHead))
        .RequireAssertion(PasswordIsCurrent));
    o.AddPolicy(Policies.AccountManager, p => p
        .RequireRole(nameof(UserRoles.Dean), nameof(UserRoles.DepartmentHead))
        .RequireAssertion(PasswordIsCurrent));
});

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = builder.Configuration.GetValue("RateLimiting:LoginPerMinute", 10), Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddControllersWithViews(o =>
{
    o.Filters.Add<AppExceptionFilter>();
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    TurkishValidationMessages.Configure(o);
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<Sds.Web.Infrastructure.ExcelForms>();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

var app = builder.Build();

// Formlar kültürden bağımsız okunur: tarayıcı sayı kutuları ondalığı her zaman "12.5" gönderir; Türkçe kültürde
// nokta binlik ayırıcı sayılıp 125 okunurdu. Ekranda gösterim Ui yardımcılarıyla Türkçe biçimlenir.
app.UseRequestLocalization(new Microsoft.AspNetCore.Builder.RequestLocalizationOptions
{
    DefaultRequestCulture = new Microsoft.AspNetCore.Localization.RequestCulture(
        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.CultureInfo.GetCultureInfo("tr-TR")),
    SupportedCultures = [System.Globalization.CultureInfo.InvariantCulture],
    SupportedUICultures = [System.Globalization.CultureInfo.GetCultureInfo("tr-TR")],
    RequestCultureProviders = []
});

app.UseForwardedHeaders();

if (app.Configuration.GetValue<bool>("Database:AutoMigrate"))
    await DbSeeder.MigrateAsync(app.Services, app.Configuration.GetConnectionString("Migrations"));

await DbSeeder.SeedOrganizationAsync(app.Services, app.Configuration["Seed:OrganizationFile"]);
// Ders kataloğu kurum verisinden sonra yüklenir (bölümler ve koordinatörler hazır olmalı). Yalnız Web yükler; API ile yarışmasın.
await BolognaDersAktarici.YukleAsync(app.Services, app.Configuration["Seed:CourseCatalogFile"]);
await DbSeeder.SeedAdminAsync(
    app.Services,
    app.Configuration["Seed:AdminEmail"],
    app.Configuration["Seed:AdminPassword"],
    app.Configuration["Seed:FacultyName"],
    app.Configuration["Seed:DepartmentName"]);
await DbSeeder.SeedDemoAccountsAsync(app.Services, app.Configuration["Seed:AdminEmail"], app.Configuration["Seed:DemoPassword"]);
await DemoDataSeeder.SeedAsync(app.Services, app.Configuration.GetValue<bool>("Seed:DemoData"));
await DemoDataSeeder.SeedCourseCatalogAsync(app.Services, app.Configuration.GetValue<bool>("Seed:DemoData"));
await DbSeeder.SeedDefaultTemplateAsync(app.Services);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStatusCodePagesWithReExecute("/Home/Status/{0}");

app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
// Beklenmeyen hata Dekanlığın izlediği hata kaydına yazılır (denetim kaydı, işlem "Hata"); sonra hata sayfası gösterilir.
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex) when (ex is not Sds.Application.Common.AppException and not OperationCanceledException)
    {
        await Sds.Application.Audit.ErrorLog.RecordAsync(context.RequestServices, ex, context.Request.Method, context.Request.Path,
            context.Connection.RemoteIpAddress?.ToString());
        throw;
    }
});
app.UseAuthorization();

app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

app.Run();
