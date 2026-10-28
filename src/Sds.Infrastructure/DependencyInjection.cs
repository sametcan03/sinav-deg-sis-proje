using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Abstractions;
using Sds.Infrastructure.Ai;
using Sds.Infrastructure.Auth;
using Sds.Infrastructure.Documents;

namespace Sds.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<JwtOptions>(config.GetSection("Jwt"));
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IDocumentTextExtractor, DocumentTextExtractor>();

        // Yapay zeka sağlayıcısı yapılandırmadan seçilir; yeni sağlayıcı için IAiClient uygulaması eklenir.
        var ai = config.GetSection("Ai");
        services.Configure<AiOptions>(ai);
        switch (ai["Provider"]?.Trim().ToLowerInvariant())
        {
            case "claude":
                services.AddSingleton<IAiClient, ClaudeAiClient>();
                break;
            default:
                services.AddSingleton<IAiClient, DisabledAiClient>();
                break;
        }
        return services;
    }
}
