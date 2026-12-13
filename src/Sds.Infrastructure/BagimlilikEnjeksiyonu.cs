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

public static class BagimlilikEnjeksiyonu
{
    public static IServiceCollection AltyapiEkle(this IServiceCollection servisler, IConfiguration ayar)
    {
        servisler.Configure<JwtSecenekleri>(ayar.GetSection("Jwt"));
        servisler.AddSingleton<ISifreOzetleyicisi, BcryptSifreOzetleyicisi>();
        var epostaSecenekleri = ayar.GetSection("Email").Get<Email.EpostaSecenekleri>() ?? new Email.EpostaSecenekleri();
        servisler.AddSingleton(epostaSecenekleri);
        if (string.IsNullOrWhiteSpace(epostaSecenekleri.Smtp.Sunucu))
            servisler.AddSingleton<IEpostaGonderici, Email.KlasorEpostaGonderici>();
        else
            servisler.AddSingleton<IEpostaGonderici, Email.SmtpEpostaGonderici>();
        servisler.AddSingleton<IBelirtecServisi, JwtBelirtecServisi>();
        servisler.AddSingleton<IBelgeMetinCikaricisi, BelgeMetinCikaricisi>();
        servisler.AddSingleton<IRaporPdfCizicisi, QuestPdfRaporCizicisi>();
        servisler.AddSingleton<ITabloOkuyucusu, ClosedXmlTabloOkuyucu>();
        servisler.AddSingleton<IExcelDisaAktarici, ClosedXmlExcelDisaAktarici>();
        servisler.AddSingleton<IWordRaporCizicisi, Word.OpenXmlWordCizicisi>();
        servisler.AddSingleton<Sds.Application.Reports.IRaporBelgeCizicisi, Reports.RaporBelgeCizicisi>();
        servisler.AddSingleton(ayar.GetSection("Grading").Get<NotlandirmaPolitikasi>() ?? new NotlandirmaPolitikasi());

        // Yapay zeka sağlayıcısı yapılandırmadan seçilir; yeni sağlayıcı için IAiIstemcisi uygulaması eklenir.
        var ai = ayar.GetSection("Ai");
        servisler.Configure<AiSecenekleri>(ai);
        switch (ai["Provider"]?.Trim().ToLowerInvariant())
        {
            case "claude":
                servisler.AddSingleton<IAiIstemcisi, ClaudeAiIstemcisi>();
                break;
            case "gemini":
                servisler.AddSingleton<IAiIstemcisi, GeminiAiIstemcisi>();
                break;
            default:
                servisler.AddSingleton<IAiIstemcisi, KapaliAiIstemcisi>();
                break;
        }
        return servisler;
    }
}
