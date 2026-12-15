using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Sds.Api.OpenApi;
using Sds.Api.Errors;
using Sds.Api.Security;
using Sds.Application;
using Sds.Application.Abstractions;
using Sds.Core.Enums;
using Sds.DataAccess;
using Sds.DataAccess.Seeding;
using Sds.Infrastructure;
using Sds.Infrastructure.Auth;

var olusturucu = WebApplication.CreateBuilder(args);

var baglantiString = olusturucu.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default tanımlı değil.");

olusturucu.Services.VeriErisimiEkle(baglantiString);
olusturucu.Services.UygulamaEkle();
olusturucu.Services.AltyapiEkle(olusturucu.Configuration);

var jwt = olusturucu.Configuration.GetSection("Jwt").Get<JwtSecenekleri>()
    ?? throw new InvalidOperationException("Jwt ayarları tanımlı değil.");
if (jwt.ImzalamaAnahtari.Length < 32)
    throw new InvalidOperationException("Jwt:SigningKey en az 32 karakter olmalı (user-secrets ile ayarlayın).");

olusturucu.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // "sub", "role" isimleri olduğu gibi kalsın
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Yayinci,
            ValidateAudience = true,
            ValidAudience = jwt.Hedef,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.ImzalamaAnahtari)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "name",
            RoleClaimType = "role"
        };
        // Şifre değişti, iptal edildi ya da hesap pasife alındıysa önceki belirteçler geçersizdir.
        o.Events = new Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerEvents
        {
            OnTokenValidated = async baglam =>
            {
                var db = baglam.HttpContext.RequestServices.GetRequiredService<Sds.Application.Abstractions.IUygulamaDbBaglami>();
                if (!Guid.TryParse(baglam.Principal?.FindFirst("sub")?.Value, out var id)
                    || !await Sds.Application.Auth.OturumServisi.OturumGecerliMiAsync(db, id, baglam.Principal?.FindFirst("stamp")?.Value, baglam.HttpContext.RequestAborted))
                    baglam.Fail("Oturum geçersiz.");
            }
        };
    });

static bool SifreMiGuncel(AuthorizationHandlerContext baglam) =>
    baglam.User.FindFirst("pwd_change")?.Value != "true";

olusturucu.Services.AddAuthorization(o =>
{
    var aktifKullanici = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireAssertion(SifreMiGuncel)
        .Build();

    o.DefaultPolicy = aktifKullanici;   // [Authorize] yazılan yerler
    o.FallbackPolicy = aktifKullanici;  // hiçbir şey yazılmayan yerler (güvenli varsayılan)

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
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = olusturucu.Configuration.GetValue("RateLimiting:LoginPerMinute", 10),
            Window = TimeSpan.FromMinutes(1)
        }));
});

olusturucu.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(
        new System.Text.Json.Serialization.JsonStringEnumConverter()));
olusturucu.Services.AddHttpContextAccessor();
olusturucu.Services.AddScoped<IGuncelKullanici, GuncelKullanici>();
olusturucu.Services.AddProblemDetails();
olusturucu.Services.AddExceptionHandler<ApiHataIsleyicisi>();
olusturucu.Services.AddOpenApi(o => o.AddDocumentTransformer<TasiyiciGuvenlikDonusturucusu>());

var uygulama = olusturucu.Build();

await DbTohumlayicisi.TohumOrganizasyonuAsync(uygulama.Services, uygulama.Configuration["Seed:OrganizationFile"]);
await DbTohumlayicisi.TohumYoneticisiAsync(
    uygulama.Services,
    uygulama.Configuration["Seed:AdminEmail"],
    uygulama.Configuration["Seed:AdminPassword"],
    uygulama.Configuration["Seed:FacultyName"],
    uygulama.Configuration["Seed:DepartmentName"]);
await DbTohumlayicisi.TohumBaslangicHesaplariAsync(uygulama.Services, uygulama.Configuration.GetSection("Seed:InitialAccounts").Get<string[]>());
await DbTohumlayicisi.TohumVarsayilanSablonAsync(uygulama.Services);

uygulama.UseExceptionHandler();

if (!uygulama.Environment.IsDevelopment())
    uygulama.UseHttpsRedirection();

if (uygulama.Environment.IsDevelopment())
    uygulama.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "SDS API v1"));

uygulama.UseRateLimiter();
uygulama.UseAuthentication();
uygulama.UseAuthorization();
uygulama.MapControllers();

if (uygulama.Environment.IsDevelopment())
{
    uygulama.MapOpenApi().AllowAnonymous();
}
uygulama.Run();
