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
        if (string.IsNullOrWhiteSpace(epostaSecenekleri.Kimden))
            epostaSecenekleri.Kimden = "sds@localhost";
        if (string.IsNullOrWhiteSpace(epostaSecenekleri.GonderenAdi))
            epostaSecenekleri.GonderenAdi = "Sınav Değerlendirme Sistemi";
        servisler.AddSingleton(epostaSecenekleri);
        var saglayici = (epostaSecenekleri.Saglayici ?? "").Trim().ToLowerInvariant();
        if (saglayici == "")
            saglayici = !string.IsNullOrWhiteSpace(epostaSecenekleri.Brevo.ApiAnahtari) ? "brevo"
                : !string.IsNullOrWhiteSpace(epostaSecenekleri.Smtp.Sunucu) ? "smtp" : "folder";
        switch (saglayici)
        {
            case "brevo":
                if (string.IsNullOrWhiteSpace(epostaSecenekleri.Brevo.ApiAnahtari))
                    throw new InvalidOperationException("Email:Provider=Brevo için Email:Brevo:ApiKey gerekli.");
                servisler.AddHttpClient("brevo", c => c.Timeout = TimeSpan.FromSeconds(20));
                servisler.AddKeyedSingleton<IEpostaGonderici>("gercek", (sp, _) => new Email.BrevoEpostaGonderici(
                    epostaSecenekleri, sp.GetRequiredService<IHttpClientFactory>().CreateClient("brevo")));
                break;
            case "smtp":
                if (string.IsNullOrWhiteSpace(epostaSecenekleri.Smtp.Sunucu))
                    throw new InvalidOperationException("Email:Provider=Smtp için Email:Smtp:Host gerekli.");
                servisler.AddKeyedSingleton<IEpostaGonderici, Email.SmtpEpostaGonderici>("gercek");
                break;
            default:
                servisler.AddKeyedSingleton<IEpostaGonderici, Email.KlasorEpostaGonderici>("gercek");
                break;
        }
        servisler.AddSingleton<Email.EpostaKuyrugu>();
        servisler.AddSingleton<IEpostaGonderici>(sp => sp.GetRequiredService<Email.EpostaKuyrugu>());
        servisler.AddHostedService<Email.EpostaGondermeHizmeti>();
        servisler.AddSingleton(new Application.Auth.DogrulamaKoduSecenekleri
        {
            IzinliAlanlar = ayar.GetSection("Auth:AllowedEmailDomains").Get<string[]>() ?? ["selcuk.edu.tr"]
        });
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
        switch (AiSaglayicisi(ai))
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

    /// <summary>
    /// Ai:Provider verilmişse o; verilmemiş ya da "None" ise anahtarı girilmiş sağlayıcı seçilir (canlıda yalnız
    /// Ai__Claude__ApiKey girilince yapay zekâ kendiliğinden açılır).
    /// </summary>
    internal static string AiSaglayicisi(IConfiguration ai)
    {
        var secilen = ai["Provider"]?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(secilen) && secilen != "none")
            return secilen;
        if (!string.IsNullOrWhiteSpace(ai["Claude:ApiKey"]))
            return "claude";
        return !string.IsNullOrWhiteSpace(ai["Gemini:ApiKey"]) ? "gemini" : "none";
    }
}
