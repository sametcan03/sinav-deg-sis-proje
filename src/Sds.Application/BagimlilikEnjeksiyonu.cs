using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Audit;
using Sds.Application.Auth;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Mapping;
using Sds.Application.OpticalTemplates;
using Sds.Application.Outcomes;
using Sds.Application.Reports;
using Sds.Application.Organization;
using Sds.Application.Users;

namespace Sds.Application;

public static class BagimlilikEnjeksiyonu
{
    public static IServiceCollection UygulamaEkle(this IServiceCollection servisler)
    {
        servisler.AddScoped<OturumServisi>();
        servisler.AddScoped<PuanTabloServisi>();
        servisler.AddScoped<CevapAnahtarAyristirmaServisi>();
        servisler.AddScoped<DonemKarsilastirmaServisi>();
        servisler.AddScoped<OrganizasyonRaporServisi>();
        servisler.AddScoped<RaporUstBilgiServisi>();
        servisler.AddScoped<SoruBankaServisi>();
        servisler.AddScoped<Sds.Application.Recovery.KurtarmaServisi>();
        servisler.AddScoped<Sds.Application.Improvements.IyilestirmeServisi>();
        servisler.AddScoped<FakulteServisi>();
        servisler.AddScoped<BolumServisi>();
        servisler.AddScoped<KullaniciServisi>();
        servisler.AddScoped<SifreSifirlamaIstekServisi>();
        servisler.AddScoped<KurumKapsami>();
        servisler.AddScoped<DersKapsami>();
        servisler.AddScoped<DersServisi>();
        servisler.AddScoped<DersBasarisizlikServisi>();
        servisler.AddScoped<Auth.SifreSifirlamaKodServisi>();
        servisler.AddScoped<Approvals.OnayServisi>();
        servisler.AddScoped<Terms.AkademikDonemServisi>();
        servisler.AddScoped<SinavErisimi>();
        servisler.AddScoped<SinavServisi>();
        servisler.AddScoped<NotlandirmaServisi>();
        servisler.AddScoped<NotKurallariServisi>();
        servisler.AddScoped<CevapAnahtarServisi>();
        servisler.AddScoped<OptikIceAktarmaServisi>();
        servisler.AddScoped<SonucServisi>();
        servisler.AddScoped<SinifListesiServisi>();
        servisler.AddScoped<DuzeltmeServisi>();
        servisler.AddScoped<AcikBitenPuanServisi>();
        servisler.AddScoped<CiktiServisi>();
        servisler.AddScoped<Bologna.BolognaIceAktarmaServisi>();
        servisler.AddScoped<SinavKagitServisi>();
        servisler.AddScoped<CiktiEslestirmeServisi>();
        servisler.AddScoped<RaporServisi>();
        servisler.AddScoped<DonemRaporServisi>();
        servisler.AddScoped<OptikSablonServisi>();
        servisler.AddScoped<DenetimGunlukServisi>();
        servisler.AddScoped<Sds.Application.Audit.DisaaktarmaDenetimi>();
        return servisler;
    }
}
