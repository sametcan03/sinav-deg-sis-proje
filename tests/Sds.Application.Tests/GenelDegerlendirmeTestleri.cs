using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>§10 Sınavın genel değerlendirmesi: öğretim elemanı yazar ya da yapay zekâ yorumunu düzenler.</summary>
public class GenelDegerlendirmeTestleri
{
    private readonly TestKurumu _kurum = new();

    private RaporServisi Raporlar() =>
        new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new NotlandirmaServisi(_kurum.Db), new KaydedenAi("{}"), _kurum.Kurallar);

    [Fact]
    public async Task Ogretim_elemani_yazar_duzenler_ve_bos_metinle_kaldirir()
    {
        var sinav = _kurum.Sinav(_kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni));
        _kurum.Olarak(_kurum.CsOgretmeni);

        var rapor = await Raporlar().GenelDegerlendirmeKaydetAsync(sinav.Id, "  Sınav genel olarak başarılı.\r\nÖÇ4 zayıf.  ", default);
        Assert.Equal("Sınav genel olarak başarılı.\nÖÇ4 zayıf.", rapor.GenelDegerlendirme!.Metin);
        Assert.NotNull(rapor.GenelDegerlendirme.Zaman);

        rapor = await Raporlar().GenelDegerlendirmeKaydetAsync(sinav.Id, "Düzeltilmiş metin.", default);
        Assert.Equal("Düzeltilmiş metin.", (await Raporlar().KurAsync(sinav.Id, default)).GenelDegerlendirme!.Metin);

        rapor = await Raporlar().GenelDegerlendirmeKaydetAsync(sinav.Id, "   ", default);
        Assert.Null(rapor.GenelDegerlendirme);
    }

    [Fact]
    public async Task Kilitli_sinavda_ve_yetkisiz_kullanicida_degistirilemez()
    {
        var sinav = _kurum.Sinav(_kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni));
        _kurum.Olarak(_kurum.EeOgretmeni);
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => Raporlar().GenelDegerlendirmeKaydetAsync(sinav.Id, "x", default));

        sinav.Durum = SinavDurumu.Kilitli;
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
        await Assert.ThrowsAsync<CakismaHatasi>(() => Raporlar().GenelDegerlendirmeKaydetAsync(sinav.Id, "x", default));
    }

    [Fact]
    public async Task Cok_uzun_metin_reddedilir()
    {
        var sinav = _kurum.Sinav(_kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni));
        _kurum.Olarak(_kurum.CsOgretmeni);
        await Assert.ThrowsAsync<HataliIstekHatasi>(() =>
            Raporlar().GenelDegerlendirmeKaydetAsync(sinav.Id, new string('a', 8001), default));
    }

    [Fact]
    public void Yapay_zeka_yorumu_duz_metne_cevrilir()
    {
        var ai = new AiAnalizDto("Özet.", [new AiBulguDto("ÖÇ1", "zayıf", ["ÖÇ1"], [1])], ["Uygulama ekleyin."], "m", DateTime.UtcNow);
        Assert.Equal("Özet.\n\n- ÖÇ1: zayıf\n\nÖneriler:\n- Uygulama ekleyin.", ai.DuzMetin());
    }
}
