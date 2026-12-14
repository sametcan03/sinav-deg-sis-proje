using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// §9 Kitapçıklar arası soru ve şık eşleştirmesi: B kitapçığında şıklar karıştırıldığında şık dağılımı ve en çok
/// seçilen yanlış şık asıl (A) şıklara göre toplanır; puanlama her kitapçığın kendi anahtarıyla yapılır.
/// </summary>
public class KitapcikSecenekTestleri
{
    private readonly TestKurumu _kurum = new();
    private readonly Sinav _sinav;
    private readonly List<Ogrenci> _s = [];

    public KitapcikSecenekTestleri()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        _sinav = new Sinav
        {
            DersId = ders.Id, Ad = "Vize", Tur = SinavTuru.Vize, Bicim = SinavBicimi.CokluSecim, SoruSayisi = 4,
            EnFazlaPuan = 100, KitapcikSayisi = 2, PuanlariDinamikDagit = true, OlusturanKullaniciId = _kurum.CsOgretmeni.Id
        };
        _kurum.Db.Sinavlar.Add(_sinav);
        for (var n = 1; n <= 4; n++)
            _kurum.Db.SinavSorulari.Add(new SinavSorusu { SinavId = _sinav.Id, Numara = n, EnYuksekPuan = 25 });
        for (var i = 0; i < 3; i++)
        {
            var st = new Ogrenci { OgrenciNo = $"90000000{i}", TamAd = $"Öğrenci {i}" };
            _s.Add(st);
            _kurum.Db.SinavOgrencileri.Add(new SinavOgrencisi { SinavId = _sinav.Id, OgrenciId = st.Id });
        }
        _kurum.Db.Ogrenciler.AddRange(_s);
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
    }

    private NotlandirmaServisi Notlandirma => new(_kurum.Db);
    private CevapAnahtarServisi Anahtarlar => new(_kurum.Db, _kurum.Erisim, Notlandirma, _kurum.Guncel);
    private RaporServisi Raporlar => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Notlandirma, new KaydedenAi("{}"), _kurum.Kurallar);

    private void Sayfa(int ogrenci, string kitapcik, string cevaplar) => _kurum.Db.OptikKayitlar.Add(new OptikKayit
    {
        SinavId = _sinav.Id, SatirNumarasi = ogrenci + 1, Kitapcik = kitapcik, HamCevaplar = cevaplar,
        EslestirmeDurumu = EslestirmeDurumu.OtomatikEslesen, OnerilenOgrenciId = _s[ogrenci].Id
    });

    [Fact]
    public async Task Karisik_siklar_asil_siklara_cevrilerek_analiz_edilir()
    {
        // A: 1=A. B kitapçığında 1. sorunun şıkları "CABDE": B'nin A'sı asıl C, B'si asıl A → B'de doğru şık B.
        await Anahtarlar.AyarlaAsync(_sinav.Id, "A", new CevapAnahtarIstegi { Cevaplar = ["A", "B", "C", "D"] }, default);
        var b = await Anahtarlar.AyarlaAsync(_sinav.Id, "B", new CevapAnahtarIstegi
            { Cevaplar = ["B", "B", "C", "D"], SecenekSiralari = ["cabde", "", "ABCDE", ""] }, default);
        Assert.Equal(["CABDE", "", "", ""], b.SecenekSiralari);
        Assert.Equal([1, 2, 3, 4], b.SoruSirasi);

        Sayfa(0, "A", "CBCD"); // 1. soruda asıl C (yanlış)
        Sayfa(1, "B", "ABCD"); // 1. soruda B'nin A'sı = asıl C (yanlış)
        Sayfa(2, "B", "BBCD"); // 1. soruda B'nin B'si = asıl A (doğru)
        await _kurum.Db.SaveChangesAsync();
        await Notlandirma.NotAsync(_sinav, default);

        var s1 = (await Raporlar.KurAsync(_sinav.Id, default)).Sorular.Single(q => q.Numara == 1);
        Assert.Equal(33.3m, s1.DogruOran);
        Assert.Equal("C", s1.EnCokOrtakYanlisSecenek);
        Assert.Equal(66.7m, s1.SecenekOranlari!["C"]);
        Assert.Equal(33.3m, s1.SecenekOranlari["A"]);
        Assert.Equal(0m, s1.SecenekOranlari["B"]);
    }

    [Fact]
    public async Task Sik_sirasi_kaydi_korunur_dogrulanir_ve_silinir()
    {
        await Anahtarlar.AyarlaAsync(_sinav.Id, "A", new CevapAnahtarIstegi { Cevaplar = ["A", "B", "C", "D"] }, default);
        await Anahtarlar.AyarlaAsync(_sinav.Id, "B", new CevapAnahtarIstegi
            { Cevaplar = ["B", "B", "C", "D"], SecenekSiralari = ["CABDE", "", "", ""] }, default);

        // Yalnız anahtar kaydı (şık sırası verilmeden) kayıtlı şık sırasını silmez.
        var b = await Anahtarlar.AyarlaAsync(_sinav.Id, "B", new CevapAnahtarIstegi { Cevaplar = ["B", "B", "C", "A"] }, default);
        Assert.Equal("CABDE", b.SecenekSiralari![0]);

        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Anahtarlar.AyarlaAsync(_sinav.Id, "B",
            new CevapAnahtarIstegi { Cevaplar = ["B", "B", "C", "D"], SecenekSiralari = ["CABDD", "", "", ""] }, default));
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Anahtarlar.AyarlaAsync(_sinav.Id, "A",
            new CevapAnahtarIstegi { Cevaplar = ["A", "B", "C", "D"], SecenekSiralari = ["CABDE", "", "", ""] }, default));

        b = await Anahtarlar.AyarlaAsync(_sinav.Id, "B", new CevapAnahtarIstegi { Cevaplar = ["B", "B", "C", "D"], SecenekSiralari = [] }, default);
        Assert.Null(b.SecenekSiralari);
        Assert.Empty(_kurum.Db.KitapcikSoruHaritalari.AsNoTracking().Where(m => m.SinavId == _sinav.Id));
    }
}
