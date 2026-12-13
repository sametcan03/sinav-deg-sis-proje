using System.Text.Json;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Mapping;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 4.2 Yapay zekâ soru–çıktı eşleştirmesinde birincil/ikincil ilişki ve gerekçe önerir; öğretim elemanı öneriyi
/// tek tek kabul eder, düzenler veya siler; çok çıktılı soruda puan dağılımı açık kalır.
/// </summary>
public class EslestirmeRolTestleri
{
    private readonly TestKurumu _kurum = new();
    private readonly Sinav _sinav;
    private readonly OgrenmeCiktisi _o1, _o2, _o3;

    private class BosCikarici : IBelgeMetinCikaricisi
    {
        public CikarilanBelge Cikar(string dosyaAdi, byte[] veri) => new("", "text/plain");
    }

    public EslestirmeRolTestleri()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        _sinav = new Sinav
        {
            DersId = ders.Id, Ad = "Vize", Bicim = SinavBicimi.CokluSecim, SoruSayisi = 3, EnFazlaPuan = 90, KitapcikSayisi = 1
        };
        _kurum.Db.Sinavlar.Add(_sinav);
        for (var n = 1; n <= 3; n++)
            _kurum.Db.SinavSorulari.Add(new SinavSorusu { SinavId = _sinav.Id, Numara = n, EnFazlaSkorlar = 30 });
        _o1 = new OgrenmeCiktisi { DersId = ders.Id, Numara = 1, Aciklama = "Bir" };
        _o2 = new OgrenmeCiktisi { DersId = ders.Id, Numara = 2, Aciklama = "İki" };
        _o3 = new OgrenmeCiktisi { DersId = ders.Id, Numara = 3, Aciklama = "Üç" };
        _kurum.Db.OgrenmeCiktilari.AddRange(_o1, _o2, _o3);
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
    }

    private SinavKagitServisi Kagitlar => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new BosCikarici());
    private CiktiEslestirmeServisi Eslestirme(params string[] cevaplar) => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Kagitlar, new KaydedenAi(cevaplar));

    private static object O(string kod, double guven, string rol) =>
        new { code = kod, confidence = guven, role = rol, rationale = $"{kod} gerekçesi" };

    /// <summary>S1 → ÖÇ2 birincil (güveni düşük), ÖÇ3 ikincil (güveni yüksek); S2 iki "birincil"; S3 rol yok.</summary>
    private static string Cevap() => JsonSerializer.Serialize(new
    {
        questions = new object[]
        {
            new { number = 1, text = "S1", topic = "", outcomes = new[] { O("ÖÇ2", 0.7, "primary"), O("ÖÇ3", 0.95, "secondary") } },
            new { number = 2, text = "S2", topic = "", outcomes = new[] { O("ÖÇ1", 0.6, "primary"), O("ÖÇ2", 0.8, "primary") } },
            new { number = 3, text = "S3", topic = "", outcomes = new[] { new { code = "ÖÇ1", confidence = 0.9, rationale = "eski biçim" } } }
        }
    });

    private static string Roller(SinavEslestirmeDto m, int n) => string.Join(",", m.Sorular.Single(q => q.Numara == n).Ciktilar
        .Where(l => l.Durum != nameof(BaglantiDurumu.Reddedilen)).OrderBy(l => l.CiktiNumarasi)
        .Select(l => $"{l.Kod}:{(l.BirincilMi ? "B" : "İ")}"));

    [Fact]
    public async Task Ai_onerir_birincil_ve_ikincil_ile_dayanak()
    {
        await Kagitlar.MetinAyarlaAsync(_sinav.Id, new SinavKagitMetinIstegi { Metin = "1. Soru 2. Soru 3. Soru" }, default);
        var ai = new KaydedenAi(Cevap());
        var m = await new CiktiEslestirmeServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Kagitlar, ai)
            .OnerAsync(_sinav.Id, new EslestirmeOnermeIstegi(), default);

        Assert.Equal("ÖÇ2:B,ÖÇ3:İ", Roller(m, 1)); // güven değil yapay zekânın rolü
        Assert.Equal("ÖÇ1:İ,ÖÇ2:B", Roller(m, 2)); // iki birincil: güveni yüksek olan
        Assert.Equal("ÖÇ1:B", Roller(m, 3));       // rol yoksa en güvenli
        Assert.Equal("ÖÇ3 gerekçesi", m.Sorular[0].Ciktilar.Single(l => l.Kod == "ÖÇ3").Dayanak);
        Assert.Equal(50, m.Sorular[0].Ciktilar.Single(l => l.Kod == "ÖÇ3").Pay); // pay eşit, açık
        // İstem ve şema rolü istiyor.
        Assert.Contains("primary", ai.Istekler[0].SistemIstemi + ai.Istekler[0].KullaniciIstemi);
        Assert.Contains("\"role\"", ai.Istekler[0].JsonSemasi);
    }

    [Fact]
    public async Task Tek_oneri_yetki_be_kabulEdilen_veya_silinen()
    {
        await Kagitlar.MetinAyarlaAsync(_sinav.Id, new SinavKagitMetinIstegi { Metin = "1. Soru 2. Soru 3. Soru" }, default);
        var eslestirme = Eslestirme(Cevap(), Cevap());
        await eslestirme.OnerAsync(_sinav.Id, new EslestirmeOnermeIstegi(), default);

        var m = await eslestirme.OneriKararVerAsync(_sinav.Id, 1, _o3.Id, kabulEtme: true, default);
        var s1 = m.Sorular[0].Ciktilar;
        Assert.Equal(nameof(BaglantiDurumu.Onayli), s1.Single(l => l.Kod == "ÖÇ3").Durum);
        Assert.Equal(nameof(BaglantiDurumu.Onerilen), s1.Single(l => l.Kod == "ÖÇ2").Durum); // diğeri onay bekliyor
        Assert.False(s1.Single(l => l.Kod == "ÖÇ3").BirincilMi); // kabul rolü değiştirmez

        // Birincil öneri silinirse kalan çıktı birincil olur ve puanın tamamını alır.
        m = await eslestirme.OneriKararVerAsync(_sinav.Id, 1, _o2.Id, kabulEtme: false, default);
        Assert.Equal("ÖÇ3:B", Roller(m, 1));
        Assert.Equal(100, m.Sorular[0].Ciktilar.Single(l => l.Kod == "ÖÇ3").Pay);
        Assert.Equal(nameof(BaglantiDurumu.Reddedilen), m.Sorular[0].Ciktilar.Single(l => l.Kod == "ÖÇ2").Durum);

        // Silinen öneri yeniden önerilmez; onaylı korunur.
        m = await eslestirme.OnerAsync(_sinav.Id, new EslestirmeOnermeIstegi(), default);
        Assert.Equal("ÖÇ3:B", Roller(m, 1));

        await Assert.ThrowsAsync<BulunamadiHatasi>(() => eslestirme.OneriKararVerAsync(_sinav.Id, 3, _o3.Id, true, default));
        _kurum.Olarak(_kurum.EeOgretmeni);
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => eslestirme.OneriKararVerAsync(_sinav.Id, 1, _o3.Id, true, default));
    }

    [Fact]
    public async Task Ogretmen_birincil_ve_paylar_kal_yenidenOner_but_degil_a_degisen_cikti_ayarla()
    {
        await Kagitlar.MetinAyarlaAsync(_sinav.Id, new SinavKagitMetinIstegi { Metin = "1. Soru 2. Soru 3. Soru" }, default);
        var eslestirme = Eslestirme(Cevap(), Cevap());
        await eslestirme.OnerAsync(_sinav.Id, new EslestirmeOnermeIstegi(), default);

        // Öğretim elemanı düzenler: S1'de ÖÇ3 birincil, %70/%30.
        await eslestirme.SoruCiktilariAyarlaAsync(_sinav.Id, 1, new SoruCiktilariIstegi
        {
            CiktiIdler = [_o2.Id, _o3.Id], BirincilCiktiId = _o3.Id, Agirliklar = new() { [_o2.Id] = 30, [_o3.Id] = 70 }
        }, default);
        var m = await eslestirme.OnerAsync(_sinav.Id, new EslestirmeOnermeIstegi(), default);
        Assert.Equal("ÖÇ2:İ,ÖÇ3:B", Roller(m, 1)); // yeniden öneri öğretim elemanının birincilini ezmez
        Assert.Equal(70, m.Sorular[0].Ciktilar.Single(l => l.Kod == "ÖÇ3").Pay);

        // Tablo üzerinden S1'in çıktı kümesi değişince eski paylar geçersiz: eşit bölünür, birincil kalır.
        m = await eslestirme.MatrisAyarlaAsync(_sinav.Id, new() { [1] = [_o1.Id, _o3.Id], [2] = [_o1.Id, _o2.Id], [3] = [_o1.Id] }, default);
        Assert.Equal("ÖÇ1:İ,ÖÇ3:B", Roller(m, 1));
        Assert.All(m.Sorular[0].Ciktilar.Where(l => l.Durum != nameof(BaglantiDurumu.Reddedilen)), l => Assert.Equal(50, l.Pay));
        Assert.All(m.Sorular, q => Assert.Single(q.Ciktilar, l => l.BirincilMi && l.Durum != nameof(BaglantiDurumu.Reddedilen)));

        // Elle kayıt birincil belirtmezse mevcut birincil korunur.
        m = await eslestirme.SoruCiktilariAyarlaAsync(_sinav.Id, 1, new SoruCiktilariIstegi { CiktiIdler = [_o1.Id, _o3.Id] }, default);
        Assert.Equal("ÖÇ1:İ,ÖÇ3:B", Roller(m, 1));
    }
}
