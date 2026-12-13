using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.Infrastructure.Spreadsheets;

namespace Sds.Application.Tests;

/// <summary>
/// 3.4 Açık uçlu puanlar: her öğrenciye soru soru puan; girilmiş bir notun her değişikliği (ekrandan, tek tek ya da
/// Excel'den yeniden yükleyerek) gerekçe ister ve eski/yeni değer, kullanıcı, tarih, gerekçeyle saklanır.
/// </summary>
public class PuanGirdiTestleri
{
    private readonly TestKurumu _kurum = new();
    private readonly Ders _ders;

    public PuanGirdiTestleri()
    {
        _ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        _kurum.Olarak(_kurum.CsOgretmeni);
    }

    private NotlandirmaServisi Notlandirma => new(_kurum.Db);
    private AcikBitenPuanServisi AcikBiten => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new ClosedXmlTabloOkuyucu(), Notlandirma);
    private PuanTabloServisi Tablo => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Notlandirma);

    private Sinav YeniSinav(SinavBicimi bicim, int sorular, int? k = null)
    {
        var sinav = new Sinav
        {
            DersId = _ders.Id, Ad = "Sınav", Tur = SinavTuru.Vize, Bicim = bicim, SoruSayisi = sorular,
            CokluSecimSayisi = k, EnFazlaPuan = sorular * 10, KitapcikSayisi = 1, OlusturanKullaniciId = _kurum.CsOgretmeni.Id
        };
        _kurum.Db.Sinavlar.Add(sinav);
        for (var n = 1; n <= sorular; n++)
            _kurum.Db.SinavSorulari.Add(new SinavSorusu { SinavId = sinav.Id, Numara = n, EnFazlaSkorlar = 10 });
        _kurum.Db.SaveChanges();
        return sinav;
    }

    private static byte[] Xlsx(string[] ustBilgi, params object?[][] satirlar)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Notlar");
        for (var c = 0; c < ustBilgi.Length; c++)
            ws.Cell(1, c + 1).Value = ustBilgi[c];
        for (var r = 0; r < satirlar.Length; r++)
            for (var c = 0; c < satirlar[r].Length; c++)
                ws.Cell(r + 2, c + 1).Value = satirlar[r][c] switch { null => "", string s => s, var v => Convert.ToDouble(v) };
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private SinavSonucu Sonuc(Sinav sinav, string no) =>
        _kurum.Db.SinavSonuclari.Include(r => r.Cevaplar).AsNoTracking().Single(r => r.SinavId == sinav.Id && r.Ogrenci.OgrenciNo == no);

    [Fact]
    public async Task YenidenIceAktar_that_degisiklikler_puanlar_gerektirir_gerekce_ve_kayitlar_her_degisiklik()
    {
        var sinav = YeniSinav(SinavBicimi.AcikBiten, 2);
        string[] h = ["OGRENCINO", "ADSOYAD", "S1", "S2"];
        await AcikBiten.IceAktarAsync(sinav.Id, "n.xlsx", "", Xlsx(h, ["900000001", "Ali", 8, 6], ["900000002", "Veli", 5, 5]), null, default);
        Assert.Empty(_kurum.Db.PuanDegisiklikleri); // ilk yükleme

        // Aynı dosya tekrar: değişiklik yok, gerekçe gerekmez.
        await AcikBiten.IceAktarAsync(sinav.Id, "n.xlsx", "", Xlsx(h, ["900000001", "Ali", 8, 6], ["900000002", "Veli", 5, 5]), null, default);

        // Ali'nin S2'si değişiyor, Veli dosyada yok (notu silinecek): gerekçesiz reddedilir, veri değişmez.
        var degisen = Xlsx(h, ["900000001", "Ali", 8, 9]);
        var ex = await Assert.ThrowsAsync<HataliIstekHatasi>(() => AcikBiten.IceAktarAsync(sinav.Id, "n.xlsx", "", degisen, null, default));
        Assert.Contains("3 girilmiş puan değişiyor", ex.Message);
        Assert.Equal(14m, Sonuc(sinav, "900000001").HamPuan);

        await AcikBiten.IceAktarAsync(sinav.Id, "n.xlsx", "", degisen, "İkinci okuma", default);
        Assert.Equal(17m, Sonuc(sinav, "900000001").HamPuan);
        // Sınıf listesi yok: dosyada olmayanın sonucu kalkar (listede olsaydı "girmedi" kalırdı); silinen puanlar kayıtta.
        Assert.False(_kurum.Db.SinavSonuclari.Any(r => r.SinavId == sinav.Id && r.Ogrenci.OgrenciNo == "900000002"));
        var gunluk = await Tablo.GecmisAsync(sinav.Id, default);
        Assert.Equal(3, gunluk.Count);
        Assert.Contains(gunluk, c => c.OgrenciNo == "900000001" && c.SoruNumarasi == 2 && c.EskiPuan == 6 && c.YeniPuan == 9);
        Assert.Equal(2, gunluk.Count(c => c.OgrenciNo == "900000002" && c.YeniPuan is null));
        Assert.All(gunluk, c => Assert.Equal("İkinci okuma", c.Gerekce));
    }

    [Fact]
    public async Task Toplam_yalniz_puanlar_are_kaydedilen_zaman_degisen()
    {
        var sinav = YeniSinav(SinavBicimi.AcikBiten, 2);
        string[] h = ["OGRENCINO", "ADSOYAD", "SINAVNOTU"];
        await AcikBiten.IceAktarAsync(sinav.Id, "n.xlsx", "", Xlsx(h, ["900000003", "Ayşe", 12]), null, default);
        var id = Sonuc(sinav, "900000003").OgrenciId;

        // Tek tek düzeltme (sihirbaz): gerekçesiz değiştirilemez.
        await Assert.ThrowsAsync<HataliIstekHatasi>(() =>
            AcikBiten.PuanAyarlaAsync(sinav.Id, id, new AcikBitenPuanIstegi { HamPuan = 15 }, default));
        await AcikBiten.PuanAyarlaAsync(sinav.Id, id, new AcikBitenPuanIstegi { HamPuan = 15, Gerekce = "Toplama hatası" }, default);

        // Toplamı girilmiş öğrenciye soru soru puan girmek de toplamı değiştirir (15 → 18).
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Tablo.KaydetAsync(sinav.Id, new PuanTabloIstegi
            { Satirlar = [new PuanTabloSatirIstegi { OgrenciId = id, Puanlar = [10, 8] }] }, default));
        await Tablo.KaydetAsync(sinav.Id, new PuanTabloIstegi
            { Satirlar = [new PuanTabloSatirIstegi { OgrenciId = id, Puanlar = [10, 8] }], Gerekce = "Soru bazında girildi" }, default);

        var gunluk = await Tablo.GecmisAsync(sinav.Id, default);
        Assert.Equal([(15m, 18m), (12m, 15m)], gunluk.Select(c => (c.EskiPuan!.Value, c.YeniPuan!.Value)));
        Assert.All(gunluk, c => Assert.Null(c.SoruNumarasi)); // toplam düzeyinde
        Assert.Equal(18m, Sonuc(sinav, "900000003").HamPuan);
    }

    [Fact]
    public async Task Karma_sinav_acik_parca_mi_iceAktarilan_den_excel_ve_optik_parca_korunan()
    {
        var sinav = YeniSinav(SinavBicimi.Karma, 3, k: 1);
        var anahtar = new CevapAnahtari { SinavId = sinav.Id, Kitapcik = "A" };
        anahtar.Ogeler.Add(new CevapAnahtarOgesi { CevapAnahtarId = anahtar.Id, Konum = 1, DogruSecenekler = "A" });
        _kurum.Db.CevapAnahtarlari.Add(anahtar);
        var st = new Ogrenci { OgrenciNo = "900000004", TamAd = "Can" };
        _kurum.Db.Ogrenciler.Add(st);
        _kurum.Db.OptikKayitlar.Add(new OptikKayit
        {
            SinavId = sinav.Id, SatirNumarasi = 1, Kitapcik = "A", HamCevaplar = "A", EslestirmeDurumu = EslestirmeDurumu.OtomatikEslesen, OnerilenOgrenciId = st.Id
        });
        await _kurum.Db.SaveChangesAsync();
        await Notlandirma.NotAsync(sinav, default);

        // Karmada toplam sütunu yetmez; açık uçlu soruların S sütunları gerekir.
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => AcikBiten.IceAktarAsync(sinav.Id, "n.xlsx", "",
            Xlsx(["OGRENCINO", "SINAVNOTU"], ["900000004", 20]), null, default));

        await AcikBiten.IceAktarAsync(sinav.Id, "n.xlsx", "", Xlsx(["OGRENCINO", "S2", "S3"], ["900000004", 7, 5]), null, default);
        Assert.Equal(22m, Sonuc(sinav, "900000004").HamPuan); // optik 10 + açık uçlu 12

        await Assert.ThrowsAsync<HataliIstekHatasi>(() => AcikBiten.IceAktarAsync(sinav.Id, "n.xlsx", "",
            Xlsx(["OGRENCINO", "S2", "S3"], ["900000004", 9, 5]), "", default));
        await AcikBiten.IceAktarAsync(sinav.Id, "n.xlsx", "", Xlsx(["OGRENCINO", "S2", "S3"], ["900000004", 9, 5]), "Yeniden okundu", default);
        var r = Sonuc(sinav, "900000004");
        Assert.Equal(24m, r.HamPuan);
        Assert.Equal("A", r.Cevaplar.Single(a => a.VerilenSecenek is not null).VerilenSecenek); // optik cevap korunur
        Assert.Single(await Tablo.GecmisAsync(sinav.Id, default));
        // Karmada toplam not tek tek girilmez (puan tablosu kullanılır).
        await Assert.ThrowsAsync<HataliIstekHatasi>(() =>
            AcikBiten.PuanAyarlaAsync(sinav.Id, st.Id, new AcikBitenPuanIstegi { HamPuan = 20, Gerekce = "deneme" }, default));
    }
}
