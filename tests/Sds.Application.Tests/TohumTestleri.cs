using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Abstractions;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.DataAccess;
using Sds.DataAccess.Seeding;
using Sds.Infrastructure.Auth;

namespace Sds.Application.Tests;

/// <summary>İlk Dekanlık hesabı: kurum verisi dosyası yüklenmiş olsa da açılır, ama yalnız bir kez.</summary>
public class TohumTestleri
{
    private static ServiceProvider Servisler()
    {
        var ad = Guid.NewGuid().ToString();
        return new ServiceCollection()
            .AddDbContext<UygulamaDbBaglami>(o => o.UseInMemoryDatabase(ad))
            .AddSingleton<ISifreOzetleyicisi, BcryptSifreOzetleyicisi>()
            .BuildServiceProvider();
    }

    [Fact]
    public async Task Yonetici_mi_tohumlanan_bile_sonra_organizasyon_dosya_ve_yalniz_birKez()
    {
        await using var sp = Servisler();
        using (var kapsam = sp.CreateScope())
        {
            var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDbBaglami>();
            // Kurum verisi dosyası gibi: "system" adına açılmış öğretim elemanı ve Dekanlık hesapları.
            var fakulte = new Fakulte { Ad = "Teknoloji Fakültesi" };
            var bolum = new Bolum { Ad = "Bilgisayar Mühendisliği", Fakulte = fakulte };
            var dekan = new Kullanici { Eposta = "dekan@kurum.edu.tr", TamAd = "Kurum Dekanı", Roller = KullaniciRolleri.Dekan, Bolum = bolum, SifreKarmasi = "x" };
            db.AddRange(fakulte, bolum, dekan);
            db.DenetimKayitlari.Add(new DenetimGunlugu { GerceklesmeZamani = DateTime.UtcNow, KullaniciEpostasi = "system", Islem = "Create", VarlikTuru = "User", VarlikId = dekan.Id.ToString(), Ozet = "Kurum verisi" });
            await db.SaveChangesAsync();
        }

        await DbTohumlayicisi.TohumYoneticisiAsync(sp, "dekan@sds.local", "GeciciSifre123");
        await DbTohumlayicisi.TohumYoneticisiAsync(sp, "ikinci@sds.local", "GeciciSifre123");

        using var kontrolEtme = sp.CreateScope();
        var kullanicilar = await kontrolEtme.ServiceProvider.GetRequiredService<UygulamaDbBaglami>().Kullanicilar.Select(u => u.Eposta).ToListAsync();
        Assert.Contains("dekan@sds.local", kullanicilar);
        Assert.DoesNotContain("ikinci@sds.local", kullanicilar);
    }
}
