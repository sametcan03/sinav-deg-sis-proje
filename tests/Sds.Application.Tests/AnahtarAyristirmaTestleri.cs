using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Application.Mapping;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 4.1 Yönerge maddesi: yapay zekâ numara, metin, seçenek, cevap ve puanı ayrıştırır; görsel, denklem, kod ve tablolar
/// mümkün olduğunca korunur; okunamayan kısımlar uydurulmaz, bildirilir; anahtar onaysız kesinleşmez (kabul 5);
/// kullanılan model kaydedilir.
/// </summary>
public class AnahtarAyristirmaTestleri
{
    private readonly TestKurumu _kurum = new();
    private readonly Sinav _sinav;

    private class BosCikarici : IBelgeMetinCikaricisi
    {
        public CikarilanBelge Cikar(string dosyaAdi, byte[] veri) => new("", "text/plain");
    }

    public AnahtarAyristirmaTestleri()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        _sinav = new Sinav
        {
            DersId = ders.Id, Ad = "Vize", Bicim = SinavBicimi.CokluSecim, SoruSayisi = 3, EnFazlaPuan = 30,
            KitapcikSayisi = 1, SkorlarDagitmaDinamik = false, OlusturanKullaniciId = _kurum.CsOgretmeni.Id
        };
        _kurum.Db.Sinavlar.Add(_sinav);
        for (var n = 1; n <= 3; n++)
            _kurum.Db.SinavSorulari.Add(new SinavSorusu { SinavId = _sinav.Id, Numara = n, EnFazlaSkorlar = 10 });
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
    }

    private SinavKagitServisi Kagitlar => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new BosCikarici());
    private CevapAnahtarServisi Anahtarlar => new(_kurum.Db, _kurum.Erisim, new NotlandirmaServisi(_kurum.Db), _kurum.Guncel);
    private CevapAnahtarAyristirmaServisi Ayristirici(string json) => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Kagitlar, new KaydedenAi(json), Anahtarlar);

    private static string Json(params object[] q) => JsonSerializer.Serialize(new { questions = q });
    private static object Q(int n, string metin, string cevap, decimal skorlar, string[]? medya = null, string[]? secenekler = null) =>
        new { number = n, text = metin, options = secenekler ?? new[] { "a", "b", "c", "d", "e" }, answer = cevap, points = skorlar, media = medya ?? [] };

    private async Task KagitAsync() =>
        await Kagitlar.MetinAyarlaAsync(_sinav.Id, new SinavKagitMetinIstegi { Metin = "1. ... 2. ... 3. ..." }, default);

    [Fact]
    public async Task Ozel_icerik_mi_korunan_uydurulan_numaralar_dusen_ve_model_kaydedilen()
    {
        await KagitAsync();
        var ayristirici = Ayristirici(Json(
            Q(1, "$\\int_0^1 x\\,dx$ kaçtır?", "B", 10, ["Denklem"]),
            Q(2, "Çıktı nedir?\n```c\nprintf(\"%d\", 2+3);\n```", "E", 10, ["Kod"]),
            Q(3, "[Görsel: üçgen ABC] Tabloya göre\n| x | y |\n|---|---|\n| 1 | 2 |", "C", 10, ["Görsel", "Tablo"]),
            Q(7, "Uydurma", "A", 10),
            Q(2, "Tekrar", "A", 10)));

        var d = await ayristirici.AyristirAsync(_sinav.Id, default);

        Assert.Equal("Fake:fake-1", d.Model);
        Assert.Contains("$\\int_0^1", d.Sorular[0].Metin);
        Assert.Contains("```c", d.Sorular[1].Metin);
        Assert.Equal(["Denklem"], d.Sorular[0].Medya);
        Assert.Equal(["Görsel", "Tablo"], d.Sorular[2].Medya);
        Assert.Contains(d.Sorular[2].Sorunlar, i => i.Contains("görsel")); // kâğıtla karşılaştırılmalı
        Assert.Equal(3, d.Sorular.Count);
        Assert.Equal("E", d.Sorular[1].Cevap);                          // tekrar eden 2'nin ilki alındı
        Assert.Contains(d.Uyarilar, w => w.Contains("olmayan soru numaraları") && w.Contains("7"));
        Assert.Contains(d.Uyarilar, w => w.Contains("birden çok kez") && w.Contains("2"));
        Assert.Empty(_kurum.Db.CevapAnahtarlari);                                  // onaysız kesinleşmez
    }

    [Fact]
    public async Task Yanlis_ayristirilan_secenekler_cevaplar_ve_skorlar_are_duzeltilen_then_onayli()
    {
        await KagitAsync();
        var ayristirici = Ayristirici(Json(Q(1, "Bir", "A", 10, secenekler: ["a", "b"]), Q(2, "İki", "Z", 0), Q(3, "Üç", "", 25)));

        var d = await ayristirici.AyristirAsync(_sinav.Id, default);
        Assert.Equal([1, 2, 3], d.Sorular.Where(q => q.Sorunlar.Count > 0).Select(q => q.Numara)); // 2 şık, Z/puan, boş
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => ayristirici.OnaylaAsync(_sinav.Id, default));

        await ayristirici.GuncelleAsync(_sinav.Id, new CevapAnahtarTaslakIstegi
        {
            Sorular =
            [
                new() { Numara = 1, Cevap = "A", Secenekler = ["a", "b", "c", "d", "e"] },
                new() { Numara = 2, Cevap = "C", Skorlar = 10 },
                new() { Numara = 3, Cevap = "D" }
            ]
        }, default);
        // Sabit puanlı sınav: 10 + 10 + 25 = 45 ≠ 30.
        var toplam = await Assert.ThrowsAsync<HataliIstekHatasi>(() => ayristirici.OnaylaAsync(_sinav.Id, default));
        Assert.Contains("45", toplam.Message);
        var sabitTaslak = await ayristirici.GuncelleAsync(_sinav.Id, new CevapAnahtarTaslakIstegi { Sorular = [new() { Numara = 3, Cevap = "D", Skorlar = 10 }] }, default);
        Assert.Equal(5, sabitTaslak.Sorular[0].Secenekler.Count);
        Assert.Equal("Fake:fake-1", sabitTaslak.Model);                     // düzeltmede model bilgisi korunur

        var onayli = await ayristirici.OnaylaAsync(_sinav.Id, default);
        Assert.Equal(("Onayli", 1), (onayli.Durum, onayli.AnahtarSurumu!.Value));
        Assert.Equal(["A", "C", "D"], (await Anahtarlar.ListeleAsync(_sinav.Id, default)).Single().Cevaplar);
    }

    [Fact]
    public async Task Eski_taslak_yapamaz_be_onayli_sonra_soru_sayi_degisiklikler()
    {
        await KagitAsync();
        var ayristirici = Ayristirici(Json(Q(1, "Bir", "A", 10), Q(2, "İki", "B", 10), Q(3, "Üç", "C", 10)));
        await ayristirici.AyristirAsync(_sinav.Id, default);

        _sinav.SoruSayisi = 4;
        _kurum.Db.SinavSorulari.Add(new SinavSorusu { SinavId = _sinav.Id, Numara = 4, EnFazlaSkorlar = 0 });
        await _kurum.Db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<CakismaHatasi>(() => ayristirici.OnaylaAsync(_sinav.Id, default));
        Assert.Contains("yeniden ayrıştırın", ex.Message);
        Assert.Empty(_kurum.Db.CevapAnahtarlari);
    }
}
