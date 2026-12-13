using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// Aşama 5: 5.1 şık dağılımı, açık uçlu puan dağılımı, KR-20; 5.2 çıktı hesabının gösterimi ve öğrenci bazında
/// çıktı başarısı; 5.3 örnek kâğıtlar ve kimlik gizleme; 5.4 önceki dönemlerle karşılaştırma.
/// </summary>
public class AnalizTestleri
{
    private readonly TestKurumu _kurum = new();

    private RaporServisi Raporlar => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new NotlandirmaServisi(_kurum.Db), new KaydedenAi("{}"), _kurum.Kurallar);

    /// <summary>3 soruluk çoktan seçmeli sınav (anahtar A A A), dört öğrenci: 3, 2, 1, 0 doğru.</summary>
    private (Ders Ders, Sinav Sinav, List<SinavSorusu> Sorular) CoktanSecmeliSinavi(AkademikDonem? donem = null, string kod = "BM101")
    {
        var ders = _kurum.Ders(_kurum.Cs, donem, _kurum.CsOgretmeni);
        ders.Kod = kod;
        var sinav = new Sinav { DersId = ders.Id, Ad = "Vize", Tur = SinavTuru.Vize, Bicim = SinavBicimi.CokluSecim, SoruSayisi = 3, EnFazlaPuan = 3, KitapcikSayisi = 1 };
        _kurum.Db.Sinavlar.Add(sinav);
        var qs = Enumerable.Range(1, 3).Select(n => new SinavSorusu { SinavId = sinav.Id, Numara = n, EnFazlaSkorlar = 1 }).ToList();
        _kurum.Db.SinavSorulari.AddRange(qs);
        var anahtar = new CevapAnahtari { SinavId = sinav.Id, Kitapcik = "A" };
        for (var i = 1; i <= 3; i++)
            anahtar.Ogeler.Add(new CevapAnahtarOgesi { CevapAnahtarId = anahtar.Id, Konum = i, DogruSecenekler = "A" });
        _kurum.Db.CevapAnahtarlari.Add(anahtar);
        var o1 = new OgrenmeCiktisi { DersId = ders.Id, Numara = 1, Aciklama = "Önermeleri açıklar" };
        _kurum.Db.OgrenmeCiktilari.Add(o1);
        foreach (var q in qs)
            _kurum.Db.SoruCiktilari.Add(new SoruCiktisi { SinavSoruId = q.Id, OgrenmeCiktiId = o1.Id });
        string[][] sayfalar = [["A", "A", "A"], ["A", "A", "B"], ["A", "C", null!], ["B", "B", "*"]];
        for (var s = 0; s < sayfalar.Length; s++)
        {
            var ogrenci = new Ogrenci { OgrenciNo = $"20330100{s}", TamAd = $"Öğrenci Adı {s}" };
            _kurum.Db.Ogrenciler.Add(ogrenci);
            var sonuc = new SinavSonucu { SinavId = sinav.Id, OgrenciId = ogrenci.Id, Katilim = KatilimDurumu.Katildi };
            for (var i = 0; i < 3; i++)
                sonuc.Cevaplar.Add(new SinavCevabi { SinavSoruId = qs[i].Id, VerilenSecenek = sayfalar[s][i], Puan = sayfalar[s][i] == "A" ? 1 : 0 });
            sonuc.HamPuan = sonuc.Cevaplar.Sum(a => a.Puan);
            _kurum.Db.SinavSonuclari.Add(sonuc);
        }
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
        return (ders, sinav, qs);
    }

    [Fact]
    public async Task Kr20_secenek_dagilim_ve_cikti_dokum()
    {
        var (_, sinav, _) = CoktanSecmeliSinavi();
        var r = await Raporlar.KurAsync(sinav.Id, default);

        Assert.Equal("KR-20", r.Guvenirlik!.Yontem);
        Assert.Equal(0.75m, r.Guvenirlik.Katsayi); // 3/2 · (1 - 0,625 / 1,25)
        Assert.Equal("Yeterli", r.Guvenirlik.Yorum);

        var q3 = r.Sorular.Single(q => q.Numara == 3).SecenekOranlari!;
        Assert.Equal(25m, q3["A"]);
        Assert.Equal(25m, q3["B"]);
        Assert.Equal(25m, q3["Boş"]);
        Assert.Equal(25m, q3["Çoklu/geçersiz"]);
        Assert.Equal(0m, q3["E"]);

        var oc = r.Ciktilar.Single();
        Assert.Equal(3, oc.Katkilar!.Count);
        Assert.Equal([75m, 50m, 25m], oc.Katkilar.Select(c => c.BasariOrani));
        Assert.Equal(50m, oc.BasariOrani);
        Assert.Equal(50m, oc.Esik);
    }

    [Fact]
    public async Task Acik_biten_puan_kutular_ve_alfa()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        var sinav = new Sinav { DersId = ders.Id, Ad = "Ödev", Bicim = SinavBicimi.AcikBiten, SoruSayisi = 2, EnFazlaPuan = 20, KitapcikSayisi = 1, SkorlarDagitmaDinamik = false };
        _kurum.Db.Sinavlar.Add(sinav);
        var q1 = new SinavSorusu { SinavId = sinav.Id, Numara = 1, EnFazlaSkorlar = 10 };
        var q2 = new SinavSorusu { SinavId = sinav.Id, Numara = 2, EnFazlaSkorlar = 10 };
        _kurum.Db.SinavSorulari.AddRange(q1, q2);
        decimal[][] puanlar = [[10, 9], [6, 5], [2, 3], [0, 0]];
        foreach (var (s, i) in puanlar.Select((s, i) => (s, i)))
        {
            var st = new Ogrenci { OgrenciNo = $"30000000{i}", TamAd = "X Y" };
            _kurum.Db.Ogrenciler.Add(st);
            var sonuc = new SinavSonucu { SinavId = sinav.Id, OgrenciId = st.Id, Katilim = KatilimDurumu.Katildi, HamPuan = s.Sum() };
            sonuc.Cevaplar.Add(new SinavCevabi { SinavSoruId = q1.Id, Puan = s[0] });
            sonuc.Cevaplar.Add(new SinavCevabi { SinavSoruId = q2.Id, Puan = s[1] });
            _kurum.Db.SinavSonuclari.Add(sonuc);
        }
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);

        var r = await Raporlar.KurAsync(sinav.Id, default);

        var kutular = r.Sorular.Single(q => q.Numara == 1).PuanKutulari!.ToDictionary(b => b.Etiket, b => b.Sayi);
        Assert.Equal((1, 1, 0, 1, 0, 1), (kutular["0"], kutular["%1–25"], kutular["%26–50"], kutular["%51–75"], kutular["%76–99"], kutular["Tam puan"]));
        Assert.Equal("Cronbach alfa", r.Guvenirlik!.Yontem);
        Assert.True(r.Guvenirlik.Katsayi > 0.9m);
    }

    [Fact]
    public async Task Ogrenci_ciktilar_ve_anonim_ornekler()
    {
        var (_, sinav, _) = CoktanSecmeliSinavi();

        var adli = await Raporlar.OgrenciAnaliziKurAsync(sinav.Id, anonimlestirme: false, default);
        Assert.Equal(["ÖÇ1"], adli.CiktiKodlari);
        Assert.Equal([100m, 66.7m, 33.3m, 0m], adli.Ogrenciler.Select(s => s.Oranlar["ÖÇ1"]!.Value));
        Assert.Equal("203301000", adli.Ogrenciler[0].OgrenciNo);
        Assert.Equal(2, adli.Ogrenciler.Count(s => s.ZayifSayi == 1)); // %50 altı

        var anonim = await Raporlar.OgrenciAnaliziKurAsync(sinav.Id, anonimlestirme: true, default);
        Assert.All(anonim.Ogrenciler, s => Assert.StartsWith("Ö-", s.OgrenciNo));
        Assert.DoesNotContain(anonim.Ogrenciler, s => s.TamAd.Contains("Adı"));

        Assert.Equal(["Yüksek", "Orta", "Düşük"], adli.Ornekler.Select(s => s.Aralik));
        Assert.Equal([3m, 1m, 0m], adli.Ornekler.Select(s => s.Puan));
        Assert.Equal(("A", "A"), (adli.Ornekler[0].Cevaplar[0].Verilen, adli.Ornekler[0].Cevaplar[0].Dogru));
        Assert.DoesNotContain(adli.Ornekler, s => s.Etiket.Contains("Adı") || s.Etiket.Contains("2033"));
    }

    [Fact]
    public async Task Onceki_donemler_are_karsilastirilan_ve_degisen_ciktilar_isaretlenen()
    {
        var eski = new AkademikDonem { FakulteId = _kurum.Teknik.Id, Yil = "2025-2026", Sezon = Donem.Bahar, NotlandirmaKuralSetId = _kurum.TeknikKurallari.Id, Durum = DonemDurumu.Kapali };
        _kurum.Db.AkademikDonemler.Add(eski);
        _kurum.Db.SaveChanges();
        var (eskiDers, _, _) = CoktanSecmeliSinavi(eski);
        var (yeniDers, _, _) = CoktanSecmeliSinavi();
        // Bu dönemde ÖÇ1'in tanımı değişti.
        var guncel = _kurum.Db.OgrenmeCiktilari.Single(o => o.DersId == yeniDers.Id);
        guncel.Aciklama = "Önermeleri ve niceleyicileri açıklar";
        _kurum.Db.SaveChanges();

        var cmp = await new DonemKarsilastirmaServisi(_kurum.Db, _kurum.Kapsam, new DonemRaporServisi(_kurum.Db, _kurum.Kapsam, _kurum.Kurallar, Raporlar))
            .KarsilastirAsync(yeniDers.Id, default);

        Assert.Equal(["2025-2026 Bahar", "2026-2027 Güz"], cmp.Donemler.Select(t => t.Etiket));
        Assert.True(cmp.Donemler[1].GuncelMi);
        var satir = cmp.Ciktilar.Single();
        Assert.Equal(("Changed", (string?)null), (satir.Hucreler[0].Degisiklik, satir.Hucreler[1].Degisiklik));
        Assert.Equal(50m, satir.Hucreler[0].BasariOrani);
        Assert.Equal(50m, satir.Hucreler[1].BasariOrani);
        Assert.Contains(cmp.Notlar, n => n.Contains("tanım farklıydı"));
        Assert.NotEqual(eskiDers.Id, yeniDers.Id);
    }

    [Fact]
    public async Task Ogrenci_sonuc_gosterir_cikti_basari_ile_duzeyler()
    {
        var (_, sinav, _) = CoktanSecmeliSinavi();
        var sonuclar = _kurum.Db.SinavSonuclari.Where(r => r.SinavId == sinav.Id).Select(r => new { r.Id, r.HamPuan }).ToList();

        var enIyi = await Raporlar.OgrenciCiktilariAsync(sinav.Id, sonuclar.Single(r => r.HamPuan == 3).Id, default);
        var iki = await Raporlar.OgrenciCiktilariAsync(sinav.Id, sonuclar.Single(r => r.HamPuan == 2).Id, default);

        Assert.Equal(("ÖÇ1", 100m, "Yeterli"), (enIyi.Single().Kod, enIyi.Single().BasariOrani, enIyi.Single().Duzey));
        Assert.Equal("Önermeleri açıklar", enIyi.Single().Aciklama);
        Assert.Equal((66.7m, "Gelişmeli"), (iki.Single().BasariOrani, iki.Single().Duzey));
        await Assert.ThrowsAsync<Sds.Application.Common.BulunamadiHatasi>(() => Raporlar.OgrenciCiktilariAsync(sinav.Id, Guid.NewGuid(), default));
    }

    [Fact]
    public async Task Toplu_raporlar_gizle_kimlikler_unless_istenen()
    {
        var (ders, sinav, _) = CoktanSecmeliSinavi();

        var sayfa = await Raporlar.PuanSayfasiKurAsync(sinav.Id, default);
        Assert.Equal(["Ö-001", "Ö-002", "Ö-003", "Ö-004"], sayfa.Ogrenciler.Select(s => s.OgrenciNo));
        Assert.DoesNotContain(sayfa.Ogrenciler, s => s.TamAd.StartsWith("Öğrenci Adı"));
        Assert.Equal([3m, 2m, 1m, 0m], sayfa.Ogrenciler.Select(s => s.Puan)); // değerler aynı
        var adli = await Raporlar.PuanSayfasiKurAsync(sinav.Id, anonimlestirme: false, default);
        Assert.Equal("203301000", adli.Ogrenciler[0].OgrenciNo);

        var donem = await new DonemRaporServisi(_kurum.Db, _kurum.Kapsam, _kurum.Kurallar, Raporlar).KurAsync(ders.Id, default);
        var anonim = DonemRaporServisi.Anonimlestir(donem);
        Assert.Equal(donem.Ogrenciler.Count, anonim.Ogrenciler.Count);
        Assert.All(anonim.Ogrenciler, s => Assert.StartsWith("Ö-", s.OgrenciNo));
        Assert.DoesNotContain(anonim.Ogrenciler, s => donem.Ogrenciler.Any(t => t.TamAd == s.TamAd || t.OgrenciNo == s.OgrenciNo));
        Assert.Equal(donem.Ogrenciler.Select(s => s.Agirlikli).OrderDescending(), anonim.Ogrenciler.Select(s => s.Agirlikli));
        Assert.Equal(donem.Ozet, anonim.Ozet);
    }
}
