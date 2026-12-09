using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Abstractions;
using Sds.Infrastructure.Ai;
using Sds.Infrastructure.Auth;
using Sds.Infrastructure.Documents;
using Sds.Application.Grading;
using Sds.Infrastructure.Reports;
using Sds.Infrastructure.Spreadsheets;

namespace Sds.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<JwtOptions>(config.GetSection("Jwt"));
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        var emailOptions = config.GetSection("Email").Get<Email.EmailOptions>() ?? new Email.EmailOptions();
        services.AddSingleton(emailOptions);
        if (string.IsNullOrWhiteSpace(emailOptions.Smtp.Host))
            services.AddSingleton<IEmailSender, Email.PickupEmailSender>();
        else
            services.AddSingleton<IEmailSender, Email.SmtpEmailSender>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IDocumentTextExtractor, DocumentTextExtractor>();
        services.AddSingleton<IReportPdfRenderer, QuestPdfReportRenderer>();
        services.AddSingleton<ISpreadsheetReader, ClosedXmlSpreadsheetReader>();
        services.AddSingleton<IExcelExporter, ClosedXmlExcelExporter>();
        services.AddSingleton<IWordReportRenderer, Word.OpenXmlWordRenderer>();
        services.AddSingleton<Sds.Application.Reports.IReportDocumentRenderer, Reports.ReportDocumentRenderer>();
        services.AddSingleton(config.GetSection("Grading").Get<GradingPolicy>() ?? new GradingPolicy());

        // Yapay zeka sağlayıcısı yapılandırmadan seçilir; yeni sağlayıcı için IAiClient uygulaması eklenir.
        var ai = config.GetSection("Ai");
        services.Configure<AiOptions>(ai);
        switch (ai["Provider"]?.Trim().ToLowerInvariant())
        {
            case "claude":
                services.AddSingleton<IAiClient, ClaudeAiClient>();
                break;
            case "gemini":
                services.AddSingleton<IAiClient, GeminiAiClient>();
                break;
            default:
                services.AddSingleton<IAiClient, DisabledAiClient>();
                break;
        }
        return services;
    }
}
