using Sds.Application.Abstractions;
using Sds.Application.Bologna;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>2.1–2.2 Bologna aktarımı. Kabul kriteri 3: Bologna değişiklikleri eski kayıtları bozmaz.</summary>
public class BolognaTestleri
{
    private readonly TestKurumu _kurum = new();

    /// <summary>Dosyayı okumak yerine verilen satırları döner.</summary>
    private class SatirOkuyucu(List<string[]> satirlar) : ITabloOkuyucusu
    {
        public IReadOnlyList<IReadOnlyList<string>> SatirlarOku(string dosyaAdi, byte[] veri) => satirlar;
    }

    private static readonly string[] UstBilgi = ["Ders Kodu", "Ders Adı", "Yarıyıl", "Kredi", "AKTS", "ÖÇ No", "Öğrenme Çıktısı"];

    private BolognaIceAktarmaServisi Servis(params string[][] satirlar) =>
        new(_kurum.Db, _kurum.Kurum, new SatirOkuyucu([UstBilgi, .. satirlar]), _kurum.Kurallar);

    private static readonly string[][] Ornek =
    [
        ["BM203", "Ayrık Matematik", "3", "3", "5", "1", "Önerme mantığını kavrar."],
        ["BM203", "", "", "", "", "2", "Küme işlemlerini uygular."],
        ["BM205", "Veri Yapıları", "3", "3", "5,5", "1", "Bağlı listeleri uygular."]
    ];

    private Task<BolognaOnizlemeDto> OnizlemeAsync(BolognaIceAktarmaServisi s, AkademikDonem? donem = null) =>
        s.OnizlemeAsync(_kurum.Cs.Id, (donem ?? _kurum.TeknikDonemi).Id, "b.xlsx", [1], default);

    private Task<BolognaUygulamaSonucDto> UygulaAsync(BolognaIceAktarmaServisi s) =>
        s.UygulaAsync(_kurum.Cs.Id, _kurum.TeknikDonemi.Id, "b.xlsx", [1], default);

    public BolognaTestleri() => _kurum.Olarak(_kurum.CsBaskani);

    [Fact]
    public async Task Onizleme_listeler_yeni_dersler_ve_kaydeder_hicbir()
    {
        var onizleme = await OnizlemeAsync(Servis(Ornek));

        Assert.Equal(2, onizleme.YeniSayi);
        Assert.Equal(["Added", "Added"], onizleme.Dersler.Single(c => c.Kod == "BM203").Ciktilar.Select(o => o.Cesit));
        Assert.Empty(_kurum.Db.Dersler);
    }

    [Fact]
    public async Task Uygula_olusturur_dersler_ile_krediler_ve_ciktilar()
    {
        var sonuc = await UygulaAsync(Servis(Ornek));

        Assert.Equal(2, sonuc.DerslerOlusturulan);
        Assert.Equal(3, sonuc.CiktilarEklenen);
        var ders = _kurum.Db.Dersler.Single(c => c.Kod == "BM205");
        Assert.Equal(3, ders.Yariyil);
        Assert.Equal(5.5m, ders.Akts);
        Assert.Equal(_kurum.TeknikDonemi.Id, ders.AkademikDonemId);
        Assert.All(_kurum.Db.OgrenmeCiktilari, o => Assert.Equal(CiktiKaynagi.Bologna, o.Kaynak));
    }

    [Fact]
    public async Task YenidenUygulama_the_ayni_dosya_degisiklikler_hicbir()
    {
        await UygulaAsync(Servis(Ornek));

        var onizleme = await OnizlemeAsync(Servis(Ornek));

        Assert.False(onizleme.DegisikliklerVarMi);
        Assert.All(onizleme.Dersler, c => Assert.Equal("Same", c.Durum));
    }

    [Fact]
    public async Task Degisiklikler_yap_degil_kir_mevcut_kayitlar()
    {
        await UygulaAsync(Servis(Ornek));
        // ÖÇ1 bir soruya bağlı (geçmiş sınav), ÖÇ2 bağlı değil.
        var ders = _kurum.Db.Dersler.Single(c => c.Kod == "BM203");
        var oc1 = _kurum.Db.OgrenmeCiktilari.Single(o => o.DersId == ders.Id && o.Numara == 1);
        var sinav = _kurum.Sinav(ders);
        var soru = new SinavSorusu { SinavId = sinav.Id, Numara = 1, EnFazlaSkorlar = 10 };
        _kurum.Db.SinavSorulari.Add(soru);
        _kurum.Db.SoruCiktilari.Add(new SoruCiktisi { SinavSoruId = soru.Id, OgrenmeCiktiId = oc1.Id });
        _kurum.Db.SaveChanges();

        string[][] degisen =
        [
            ["BM203", "Ayrık Matematik ve Mantık", "3", "3", "6", "1", "Önerme mantığını ve ispat yöntemlerini kavrar."],
            ["BM203", "", "", "", "", "3", "Çizgeleri tanır."]
        ];
        var onizleme = await OnizlemeAsync(Servis(degisen));
        var bm203 = onizleme.Dersler.Single(c => c.Kod == "BM203");
        Assert.Equal("Changed", bm203.Durum);
        Assert.Contains("Ad: Ayrık Matematik → Ayrık Matematik ve Mantık", bm203.AlanDegisiklikleri);
        Assert.Equal("Versioned", bm203.Ciktilar.Single(o => o.Numara == 1).Cesit); // soruya bağlı: yeni sürüm
        Assert.Equal("Removed", bm203.Ciktilar.Single(o => o.Numara == 2).Cesit); // Bologna'da yok: silinmez
        Assert.Equal("Added", bm203.Ciktilar.Single(o => o.Numara == 3).Cesit);

        var sonuc = await UygulaAsync(Servis(degisen));

        Assert.Equal(1, sonuc.CiktilarSurumlu);
        _kurum.Db.ChangeTracker.Clear();
        // Eski sürüm eski sınava bağlı ve metni değişmedi; güncel sürüm yeni metinle.
        var eski = _kurum.Db.OgrenmeCiktilari.Single(o => o.Id == oc1.Id);
        Assert.Equal("Önerme mantığını kavrar.", eski.Aciklama);
        Assert.NotNull(eski.DegistirenId);
        var guncel = _kurum.Db.OgrenmeCiktilari.Where(o => o.DersId == ders.Id && o.DegistirenId == null).ToDictionary(o => o.Numara);
        Assert.Equal("Önerme mantığını ve ispat yöntemlerini kavrar.", guncel[1].Aciklama);
        Assert.Equal(2, guncel[1].Surum);
        Assert.True(guncel.ContainsKey(2));
        Assert.True(guncel.ContainsKey(3));
        Assert.Equal("Ayrık Matematik ve Mantık", _kurum.Db.Dersler.Single(c => c.Id == ders.Id).Ad);
        Assert.Equal(oc1.Id, _kurum.Db.SoruCiktilari.Single().OgrenmeCiktiId);
    }

    [Fact]
    public async Task Yalniz_bolum_baskan_iceAktarimlar()
    {
        foreach (var kullanici in new[] { _kurum.TeknikDekani, _kurum.CsOgretmeni, _kurum.EeBaskani })
        {
            _kurum.Olarak(kullanici);
            await Assert.ThrowsAsync<YasakHatasi>(() => OnizlemeAsync(Servis(Ornek)));
        }
    }

    [Fact]
    public async Task Kapali_donem_mi_reddedilen()
    {
        var kapali = new AkademikDonem
        {
            FakulteId = _kurum.Teknik.Id, Yil = "2025-2026", Sezon = Donem.Bahar, Durum = DonemDurumu.Kapali,
            NotlandirmaKuralSetId = _kurum.TeknikKurallari.Id
        };
        _kurum.Db.AkademikDonemler.Add(kapali);
        _kurum.Db.SaveChanges();

        await Assert.ThrowsAsync<HataliIstekHatasi>(() => OnizlemeAsync(Servis(Ornek), kapali));
    }

    [Fact]
    public async Task Satirlar_olmadan_kod_are_bildirilen()
    {
        var onizleme = await OnizlemeAsync(Servis([.. Ornek, ["", "Kodsuz", "", "", "", "1", "x"]]));

        Assert.Contains(onizleme.Uyarilar, w => w.Contains("ders kodu boş"));
    }

    [Fact]
    public async Task Ders_listele_verir_the_ayni_onizleme_olarak_the_dosya()
    {
        // Okunmuş ders listesi dosyayla aynı karşılaştırmayı ve onay akışını kullanır.
        var dosyadan = await OnizlemeAsync(Servis(Ornek));
        List<BolognaDersi> api =
        [
            new("BM203", "Ayrık Matematik", 3, 3, 5, [new(1, "Önerme mantığını kavrar."), new(2, "Küme işlemlerini uygular.")]),
            new("BM205", "Veri Yapıları", 3, 3, 5.5m, [new(1, "Bağlı listeleri uygular.")])
        ];
        var apiden = await Servis().OnizlemeAsync(_kurum.Cs.Id, _kurum.TeknikDonemi.Id, api, [], default);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(dosyadan), System.Text.Json.JsonSerializer.Serialize(apiden));
        var uygulanan = await Servis().UygulaAsync(_kurum.Cs.Id, _kurum.TeknikDonemi.Id, api, [], default);
        Assert.Equal(2, uygulanan.DerslerOlusturulan);
    }
}
