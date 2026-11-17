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

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default tanımlı değil.");

builder.Services.AddDataAccess(connectionString);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>()
    ?? throw new InvalidOperationException("Jwt ayarları tanımlı değil.");
if (jwt.SigningKey.Length < 32)
    throw new InvalidOperationException("Jwt:SigningKey en az 32 karakter olmalı (user-secrets ile ayarlayın).");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // "sub", "role" isimleri olduğu gibi kalsın
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "name",
            RoleClaimType = "role"
        };
    });

static bool PasswordIsCurrent(AuthorizationHandlerContext ctx) =>
    ctx.User.FindFirst("pwd_change")?.Value != "true";

builder.Services.AddAuthorization(o =>
{
    var activeUser = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireAssertion(PasswordIsCurrent)
        .Build();

    o.DefaultPolicy = activeUser;   // [Authorize] yazılan yerler
    o.FallbackPolicy = activeUser;  // hiçbir şey yazılmayan yerler (güvenli varsayılan)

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
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimiting:LoginPerMinute", 10),
            Window = TimeSpan.FromMinutes(1)
        }));
});

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(
        new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi(o => o.AddDocumentTransformer<BearerSecurityTransformer>());

var app = builder.Build();

await DbSeeder.SeedOrganizationAsync(app.Services, app.Configuration["Seed:OrganizationFile"]);
await DbSeeder.SeedAdminAsync(
    app.Services,
    app.Configuration["Seed:AdminEmail"],
    app.Configuration["Seed:AdminPassword"],
    app.Configuration["Seed:FacultyName"],
    app.Configuration["Seed:DepartmentName"]);
await DbSeeder.SeedDefaultTemplateAsync(app.Services);

app.UseExceptionHandler();

if (!app.Environment.IsDevelopment())
    app.UseHttpsRedirection();

if (app.Environment.IsDevelopment())
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "SDS API v1"));

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}
app.Run();
