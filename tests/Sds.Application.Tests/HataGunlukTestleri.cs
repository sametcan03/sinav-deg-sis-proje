using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Abstractions;
using Sds.Application.Audit;

namespace Sds.Application.Tests;

/// <summary>Dekanlığın izlediği hata kaydı: yol ve tür yazılır, kişisel veri maskelenir, kayıt numarası döner.</summary>
public class HataGunlukTestleri
{
    private sealed class Yazici : IDenetimGunlukYazicisi
    {
        public List<DenetimGirdisi> Girdiler { get; } = [];
        public Task YazAsync(DenetimGirdisi girdi, CancellationToken ct) { Girdiler.Add(girdi); return Task.CompletedTask; }
    }

    [Fact]
    public async Task Beklenmeyen_hata_mi_kaydedilen_olmadan_kisisel_veri()
    {
        var yazici = new Yazici();
        var servisler = new ServiceCollection().AddSingleton<IDenetimGunlukYazicisi>(yazici)
            .AddSingleton<IGuncelKullanici>(new SahteGuncelKullanici()).BuildServiceProvider();
        var ex = new InvalidOperationException("Öğrenci 203302001 (ali@ornek.edu.tr) bulunamadı\nyığın satırı");
        var id = await HataGunlugu.KayitAsync(servisler, ex, "POST", "/Exams/Scores/1", "10.0.0.1");

        var e = Assert.Single(yazici.Girdiler);
        Assert.Equal(("Error", "Sistem", id), (e.Islem, e.VarlikTuru, e.VarlikId!.Value));
        Assert.Equal("POST /Exams/Scores/1 · InvalidOperationException: Öğrenci *** (***@***) bulunamadı", e.Ozet);
        Assert.Equal("test@test.local", e.KullaniciEpostasi);
    }

    [Fact]
    public async Task Basarisiz_yazici_does_degil_firlat()
    {
        var servisler = new ServiceCollection().BuildServiceProvider(); // yazıcı yok
        var id = await HataGunlugu.KayitAsync(servisler, new Exception("x"), "GET", "/", null);
        Assert.NotEqual(Guid.Empty, id);
    }
}
