using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Abstractions;
using Sds.DataAccess.Auditing;
using Sds.DataAccess.Repositories;

namespace Sds.DataAccess;

public static class BagimlilikEnjeksiyonu
{
    public static IServiceCollection VeriErisimiEkle(this IServiceCollection servisler, string baglantiString)
    {
        servisler.AddScoped<DenetimKayitYakalayicisi>();

        servisler.AddDbContext<UygulamaDbBaglami>((servisSaglayicisi, secenekler) =>
            secenekler
                .UseNpgsql(baglantiString)
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(servisSaglayicisi.GetRequiredService<DenetimKayitYakalayicisi>())
                .ConfigureWarnings(w => w.Ignore(
                    CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)));

        servisler.AddScoped<IUygulamaDbBaglami>(sp => sp.GetRequiredService<UygulamaDbBaglami>());
        servisler.AddScoped<IDenetimGunlukYazicisi, DenetimGunlukYazicisi>();

        return servisler;
    }
}
