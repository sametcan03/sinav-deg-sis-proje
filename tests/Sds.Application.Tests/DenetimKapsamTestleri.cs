using System.Text;
using Sds.Application.Audit;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Xunit;

namespace Sds.Application.Tests;

/// <summary>İşlem kayıtlarında yetki hiyerarşisi (yönerge §8) ve CSV indirme.</summary>
public class DenetimKapsamTestleri
{
    private readonly TestKurumu _kurum = new();

    private DenetimGunlukServisi Servis => new(_kurum.Db, _kurum.Guncel);

    private void Kayit(Kullanici? kim, string ozet, string tur = "Kullanici", string? varlikId = null) =>
        _kurum.Db.DenetimKayitlari.Add(new DenetimGunlugu
        {
            KullaniciId = kim?.Id, KullaniciEpostasi = kim?.Eposta ?? "system", Islem = "Update",
            VarlikTuru = tur, VarlikId = varlikId, Ozet = ozet
        });

    private async Task<List<string>> GorulenAsync(Kullanici kim)
    {
        _kurum.Olarak(kim);
        return (await Servis.ListeleAsync(new DenetimGunlukSorgusu { SayfaBoyutu = 100 }, default)).Ogeler
            .Select(a => a.Ozet!).Order().ToList();
    }

    [Fact]
    public async Task Dekan_fakulteyi_baskan_bolumu_hoca_kendini_ve_yardimcisini_gorur()
    {
        // CS dersi: sorumlu CsOgretmeni, yardımcı CsOgretmen2. EE'deki dersin hocası Mühendislik'ten (başka fakülte).
        var cs = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        _kurum.Yardimci(cs, _kurum.CsOgretmen2);
        var ee = _kurum.Ders(_kurum.Ee, null, _kurum.BenOgretmeni);
        Kayit(_kurum.CsOgretmeni, "cs-hoca");
        Kayit(_kurum.CsOgretmen2, "cs-yardimci");
        Kayit(_kurum.CsBaskani, "cs-baskan");
        Kayit(_kurum.EeOgretmeni, "ee-hoca");
        Kayit(_kurum.BenOgretmeni, "ee-dersi-muh-hocasi", "Ders", ee.Id.ToString());
        Kayit(_kurum.BenOgretmeni, "muh-hoca");
        Kayit(null, "sistem");
        _kurum.Db.SaveChanges();

        Assert.Equal(["cs-baskan", "cs-hoca", "cs-yardimci", "ee-dersi-muh-hocasi", "ee-hoca", "sistem"], await GorulenAsync(_kurum.TeknikDekani));
        Assert.Equal(["cs-baskan", "cs-hoca", "cs-yardimci"], await GorulenAsync(_kurum.CsBaskani));
        Assert.Equal(["ee-dersi-muh-hocasi", "ee-hoca"], await GorulenAsync(_kurum.EeBaskani));
        Assert.Equal(["cs-hoca", "cs-yardimci"], await GorulenAsync(_kurum.CsOgretmeni));
        Assert.Equal(["cs-yardimci"], await GorulenAsync(_kurum.CsOgretmen2)); // yardımcı sorumluyu görmez
        Assert.Equal(["ee-dersi-muh-hocasi", "muh-hoca"], await GorulenAsync(_kurum.BenOgretmeni));

        // Kapsam dışındaki tek kayıt da açılmaz.
        _kurum.Olarak(_kurum.CsOgretmen2);
        var hocaninKaydi = _kurum.Db.DenetimKayitlari.Single(a => a.Ozet == "cs-hoca").Id;
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => Servis.GetirAsync(hocaninKaydi, default));
    }

    [Fact]
    public async Task Csv_filtreye_uyar_ve_formul_kacisi_yapar()
    {
        Kayit(_kurum.CsOgretmeni, "=HYPERLINK(\"x\";\"y\")");
        Kayit(_kurum.CsOgretmeni, "sıradan; ayraçlı");
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsBaskani);

        var csv = Encoding.UTF8.GetString(await Servis.CsvAsync(new DenetimGunlukSorgusu { KullaniciEpostasi = "hoca.bil" }, default));

        Assert.StartsWith("﻿Kayıt no;", csv);
        Assert.Equal(3, csv.Trim().Split('\n').Length);
        Assert.Contains("\"'=HYPERLINK(\"\"x\"\";\"\"y\"\")\"", csv);
        Assert.Contains("\"sıradan; ayraçlı\"", csv);
    }
}
