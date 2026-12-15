using System.Globalization;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Application.Improvements;
using Sds.Application.Recovery;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.Infrastructure.Word;

namespace Sds.Application.Tests;

/// <summary>
/// Aşama 7: 7.1 Word raporu, 7.2 bölüm/fakülte raporu ve tamamlanma, 7.3 MÜDEK önlemi ve sonraki dönem etkisi,
/// 7.4 soru bankası, 7.5 geri dönüşüm ve puan değişikliğini geri alma.
/// </summary>
public class OrganizasyonTestleri
{
    private readonly TestKurumu _kurum = new();
    private readonly AkademikDonem _eski;

    public OrganizasyonTestleri()
    {
        _eski = new AkademikDonem { FakulteId = _kurum.Teknik.Id, Yil = "2025-2026", Sezon = Donem.Bahar, NotlandirmaKuralSetId = _kurum.TeknikKurallari.Id };
        _kurum.Db.AkademikDonemler.Add(_eski);
        _kurum.Db.SaveChanges();
    }

    private RaporServisi Raporlar => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new NotlandirmaServisi(_kurum.Db), new KaydedenAi("{}"), _kurum.Kurallar);
    private DonemRaporServisi Donemler => new(_kurum.Db, _kurum.Kapsam, _kurum.Kurallar, Raporlar);

    /// <summary>BM101 dersi, 2 soruluk vize (S1 metni sabit), ÖÇ1'e bağlı; <paramref name="dogru"/> öğrenci S1'i doğru yapar (4 öğrenciden).</summary>
    private (Ders Ders, Sinav Sinav) Ders(AkademikDonem donem, int dogru, SinavDurumu durum = SinavDurumu.Tamamlanan)
    {
        var ders = new Ders { Kod = "BM101", Ad = "Ayrık", BolumId = _kurum.Cs.Id, AkademikDonemId = donem.Id };
        _kurum.Db.Dersler.Add(ders);
        _kurum.Db.DersOgretimElemanlari.Add(new DersOgretimElemani { DersId = ders.Id, KullaniciId = _kurum.CsOgretmeni.Id });
        var sinav = new Sinav { DersId = ders.Id, Ad = "Vize", Tur = SinavTuru.Vize, Bicim = SinavBicimi.CokluSecim, SoruSayisi = 2, EnFazlaPuan = 100, KitapcikSayisi = 1, Durum = durum };
        _kurum.Db.Sinavlar.Add(sinav);
        var q1 = new SinavSorusu { SinavId = sinav.Id, Numara = 1, EnYuksekPuan = 50, Metin = "Önerme  nedir?" };
        var q2 = new SinavSorusu { SinavId = sinav.Id, Numara = 2, EnYuksekPuan = 50, Metin = $"Soru {Guid.NewGuid()}" };
        _kurum.Db.SinavSorulari.AddRange(q1, q2);
        var o = new OgrenmeCiktisi { DersId = ders.Id, Numara = 1, Aciklama = "Önermeleri açıklar" };
        _kurum.Db.OgrenmeCiktilari.Add(o);
        _kurum.Db.SoruCiktilari.AddRange(new SoruCiktisi { SinavSoruId = q1.Id, OgrenmeCiktiId = o.Id },
            new SoruCiktisi { SinavSoruId = q2.Id, OgrenmeCiktiId = o.Id });
        for (var s = 0; s < 4; s++)
        {
            var st = new Ogrenci { OgrenciNo = $"40000{donem.Yil[..4]}{s}", TamAd = "A B" };
            _kurum.Db.Ogrenciler.Add(st);
            var r = new SinavSonucu { SinavId = sinav.Id, OgrenciId = st.Id, Katilim = KatilimDurumu.Katildi };
            r.Cevaplar.Add(new SinavCevabi { SinavSoruId = q1.Id, VerilenSecenek = s < dogru ? "A" : "B", Puan = s < dogru ? 50 : 0 });
            r.Cevaplar.Add(new SinavCevabi { SinavSoruId = q2.Id, VerilenSecenek = "B", Puan = 0 });
            r.HamPuan = r.Cevaplar.Sum(a => a.Puan);
            _kurum.Db.SinavSonuclari.Add(r);
        }
        _kurum.Db.SaveChanges();
        return (ders, sinav);
    }

    [Fact]
    public async Task Olc_etki_mi_olculen_icinde_sonraki_donem_ve_banka_izler_yenidenKullan()
    {
        var (eskiDers, eskiSinav) = Ders(_eski, dogru: 1);   // ÖÇ1 %12,5
        var (yeniDers, yeniSinav) = Ders(_kurum.TeknikDonemi, dogru: 3); // ÖÇ1 %37,5
        _kurum.Olarak(_kurum.CsOgretmeni);
        var iyilestirmeler = new IyilestirmeServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Raporlar);
        await iyilestirmeler.KendiEkleAsync(eskiSinav.Id, new KendiDegerlendirmeIstegi { Metin = "Önermeler için ek uygulama", CiktiNumarasi = 1 }, default);
        _eski.Durum = DonemDurumu.Kapali;
        await _kurum.Db.SaveChangesAsync();

        var cmp = await new DonemKarsilastirmaServisi(_kurum.Db, _kurum.Kapsam, Donemler).KarsilastirAsync(yeniDers.Id, default);
        var m = cmp.Olcerme!.Single();
        Assert.Equal(("2025-2026 Bahar", 12.5m, "2026-2027 Güz", 37.5m, 25m), (m.DonemEtiketi, m.Taban!.Value, m.SonrakiDonemEtiketi, m.SonrakiOran!.Value, m.Etki!.Value));
        Assert.Equal("25 puan arttı", m.EtkiNotu);

        var banka = await new SoruBankaServisi(_kurum.Db, _kurum.Kapsam, Raporlar).BankaAsync(yeniDers.Id, default);
        var yenidenKullanilan = banka.Sorular.Single(q => q.Kullanimlar.Count == 2);
        Assert.Equal([25m, 75m], yenidenKullanilan.Kullanimlar.Select(u => u.DogruOran)); // "Önerme nedir?" iki dönemde
        Assert.Equal(50m, yenidenKullanilan.OrtalamaOrani);
        Assert.Equal(["ÖÇ1"], yenidenKullanilan.CiktiKodlari);
        var gecmis = await new SoruBankaServisi(_kurum.Db, _kurum.Kapsam, Raporlar).SinavGecmisiAsync(yeniSinav.Id, default);
        Assert.Equal(25m, gecmis[1].Single().DogruOran);
        Assert.False(gecmis.ContainsKey(2));
        Assert.NotEqual(eskiDers.Id, yeniDers.Id);
    }

    [Fact]
    public async Task Olc_etki_mi_listelenen_icin_her_sonraki_donem()
    {
        var dahaEski = new AkademikDonem { FakulteId = _kurum.Teknik.Id, Yil = "2024-2025", Sezon = Donem.Bahar, NotlandirmaKuralSetId = _kurum.TeknikKurallari.Id };
        _kurum.Db.AkademikDonemler.Add(dahaEski);
        _kurum.Db.SaveChanges();
        var (_, dahaEskiSinav) = Ders(dahaEski, dogru: 0);        // ÖÇ1 %0
        Ders(_eski, dogru: 1);                               // %12,5
        var (guncel, _) = Ders(_kurum.TeknikDonemi, dogru: 3);   // %37,5
        _kurum.Olarak(_kurum.CsOgretmeni);
        await new IyilestirmeServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Raporlar)
            .KendiEkleAsync(dahaEskiSinav.Id, new KendiDegerlendirmeIstegi { Metin = "Ek uygulama", CiktiNumarasi = 1 }, default);
        dahaEski.Durum = DonemDurumu.Kapali;
        _eski.Durum = DonemDurumu.Kapali;
        await _kurum.Db.SaveChangesAsync();

        var m = (await new DonemKarsilastirmaServisi(_kurum.Db, _kurum.Kapsam, Donemler).KarsilastirAsync(guncel.Id, default)).Olcerme!.Single();
        Assert.Equal(("2025-2026 Bahar", 12.5m), (m.SonrakiDonemEtiketi, m.SonrakiOran!.Value));
        Assert.Equal([("2025-2026 Bahar", (decimal?)12.5m, (decimal?)12.5m), ("2026-2027 Güz", 37.5m, 37.5m)],
            m.Etkiler!.Select(e => (e.DonemEtiketi, e.Oran, e.Etki)));
    }

    [Fact]
    public async Task Karsilastir_yetki_sec_a_gecmis_donem_den_the_veritabani()
    {
        var bos = new AkademikDonem { FakulteId = _kurum.Teknik.Id, Yil = "2023-2024", Sezon = Donem.Guz, NotlandirmaKuralSetId = _kurum.TeknikKurallari.Id };
        var dahaEski = new AkademikDonem { FakulteId = _kurum.Teknik.Id, Yil = "2024-2025", Sezon = Donem.Bahar, NotlandirmaKuralSetId = _kurum.TeknikKurallari.Id };
        _kurum.Db.AkademikDonemler.AddRange(bos, dahaEski);
        _kurum.Db.SaveChanges();
        var (dahaEskiDers, _) = Ders(dahaEski, dogru: 0);
        Ders(_eski, dogru: 1);
        var (guncel, _) = Ders(_kurum.TeknikDonemi, dogru: 3);
        _kurum.Olarak(_kurum.CsOgretmeni);
        var servis = new DonemKarsilastirmaServisi(_kurum.Db, _kurum.Kapsam, Donemler);

        var tum = await servis.KarsilastirAsync(guncel.Id, default);
        Assert.Equal(3, tum.Donemler.Count);
        Assert.Equal(["2026-2027 Güz", "2025-2026 Bahar", "2024-2025 Bahar", "2023-2024 Güz"], tum.DonemSecenekleri!.Select(o => o.Etiket));
        Assert.Equal(dahaEskiDers.Id, tum.DonemSecenekleri!.Single(o => o.DonemId == dahaEski.Id).DersId);

        var secilen = await servis.KarsilastirAsync(guncel.Id, default, dahaEski.Id);
        Assert.Equal(["2024-2025 Bahar", "2026-2027 Güz"], secilen.Donemler.Select(t => t.Etiket));
        Assert.Equal(dahaEski.Id, secilen.SeciliDonemId);
        Assert.Equal(2, secilen.Ciktilar.Single().Hucreler.Count);
        Assert.Equal([0m, 37.5m], secilen.Ciktilar.Single().Hucreler.Select(c => c.BasariOrani!.Value));

        var hic = await servis.KarsilastirAsync(guncel.Id, default, bos.Id);
        Assert.Equal(["2026-2027 Güz"], hic.Donemler.Select(t => t.Etiket));
        Assert.Contains(hic.Notlar, n => n.Contains("2023-2024 Güz döneminde bu ders"));
    }

    [Fact]
    public async Task Soru_banka_gizler_diger_bolumler_taslak_sinavlar()
    {
        var (benim, _) = Ders(_kurum.TeknikDonemi, dogru: 2);
        var diger = new Ders { Kod = "BM101", Ad = "Ayrık", BolumId = _kurum.Cs.Id, AkademikDonemId = _kurum.TeknikDonemi.Id };
        _kurum.Db.Dersler.Add(diger);
        var taslak = new Sinav { DersId = diger.Id, Ad = "Final", Tur = SinavTuru.Final, SoruSayisi = 1, EnFazlaPuan = 100, Durum = SinavDurumu.Taslak };
        _kurum.Db.Sinavlar.Add(taslak);
        _kurum.Db.SinavSorulari.Add(new SinavSorusu { SinavId = taslak.Id, Numara = 1, EnYuksekPuan = 100, Metin = "Gizli final sorusu" });
        _kurum.Db.DersOgretimElemanlari.Add(new DersOgretimElemani { DersId = diger.Id, KullaniciId = _kurum.CsOgretmeni.Id });
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
        var servis = new SoruBankaServisi(_kurum.Db, _kurum.Kapsam, Raporlar);

        Assert.DoesNotContain((await servis.BankaAsync(benim.Id, default)).Sorular, q => q.Metin.Contains("Gizli"));
        Assert.Contains((await servis.BankaAsync(diger.Id, default)).Sorular, q => q.Metin.Contains("Gizli")); // kendi taslağı görünür
    }

    [Fact]
    public async Task Bolum_ve_fakulte_raporlar_izle_tamamlanma_ile_kapsam()
    {
        var (biten, bitenSinav) = Ders(_kurum.TeknikDonemi, 2);
        var taslakDersi = new Ders { Kod = "BM102", Ad = "Taslak", BolumId = _kurum.Cs.Id, AkademikDonemId = _kurum.TeknikDonemi.Id };
        _kurum.Db.Dersler.Add(taslakDersi);
        _kurum.Db.Sinavlar.Add(new Sinav { DersId = taslakDersi.Id, Ad = "Vize", Tur = SinavTuru.Vize, SoruSayisi = 1, EnFazlaPuan = 100 });
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
        await new IyilestirmeServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Raporlar)
            .KendiEkleAsync(bitenSinav.Id, new KendiDegerlendirmeIstegi { Metin = "Değerlendirme yazıldı" }, default);
        // Planı yalnız vize olan ders (final yok uyarısı çıkmasın).
        biten.DegerlendirmePlani = DegerlendirmePlani.Serilestir([new DegerlendirmeBileseni(SinavTuru.Vize, 100)]);
        await _kurum.Db.SaveChangesAsync();

        _kurum.Olarak(_kurum.CsBaskani);
        var bolum = await new OrganizasyonRaporServisi(_kurum.Db, _kurum.Kurum, Donemler).BolumAsync(null, null, default);
        Assert.Equal("2026-2027 Güz", bolum.DonemEtiketi);
        var satir = bolum.Dersler.Single(c => c.Kod == "BM101");
        Assert.True(satir.Tamamlanan, string.Join("; ", satir.Eksik));
        var taslak = bolum.Dersler.Single(c => c.Kod == "BM102");
        Assert.False(taslak.Tamamlanan);
        Assert.Contains("1 sınav taslakta", taslak.Eksik);
        Assert.Contains("Değerlendirme/önlem yazılmadı", taslak.Eksik);
        // Geçmiş dönem seçilebilir (7.2 geçmiş dönemlerin karşılaştırılması); Bölüm Başkanı yalnız kendi bölümünü seçer.
        Assert.Equal(["2026-2027 Güz", "2025-2026 Bahar"], bolum.DonemSecenekleri!.Select(t => t.Etiket));
        Assert.Equal([_kurum.Cs.Id], bolum.BolumSecenekleri!.Select(d => d.Id));
        var gecmis = await new OrganizasyonRaporServisi(_kurum.Db, _kurum.Kurum, Donemler).BolumAsync(null, _eski.Id, default);
        Assert.Equal(("2025-2026 Bahar", _eski.Id), (gecmis.DonemEtiketi, gecmis.DonemId!.Value));
        Assert.Empty(gecmis.Dersler);

        await Assert.ThrowsAsync<YasakHatasi>(() =>
            new OrganizasyonRaporServisi(_kurum.Db, _kurum.Kurum, Donemler).BolumAsync(_kurum.Ee.Id, null, default));
        await Assert.ThrowsAsync<YasakHatasi>(() => new OrganizasyonRaporServisi(_kurum.Db, _kurum.Kurum, Donemler).FakulteAsync(null, default));

        _kurum.Olarak(_kurum.TeknikDekani);
        var fakulte = await new OrganizasyonRaporServisi(_kurum.Db, _kurum.Kurum, Donemler).FakulteAsync(null, default);
        Assert.True((await new OrganizasyonRaporServisi(_kurum.Db, _kurum.Kurum, Donemler).BolumAsync(_kurum.Cs.Id, null, default)).BolumSecenekleri!.Count > 1);
        Assert.Equal((2, 1), (fakulte.Bolumler.Single().DersSayisi, fakulte.Bolumler.Single().TamamlananSayi));
        // Bölüm satırı bölüm raporuna bağlantı verir; kimliği boş olmamalı.
        Assert.Equal(_kurum.Cs.Id, fakulte.Bolumler.Single().BolumId);
        _kurum.Olarak(_kurum.EngDekani);
        Assert.Empty((await new OrganizasyonRaporServisi(_kurum.Db, _kurum.Kurum, Donemler).FakulteAsync(null, default)).Dersler);
    }

    [Fact]
    public async Task Silinen_sinav_mi_geriYuklenen_ve_puan_degisiklik_geriAlinan()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        var sinav = new Sinav { DersId = ders.Id, Ad = "Ödev", Tur = SinavTuru.Odev, Bicim = SinavBicimi.AcikBiten, SoruSayisi = 1, EnFazlaPuan = 10, KitapcikSayisi = 1 };
        _kurum.Db.Sinavlar.Add(sinav);
        _kurum.Db.SinavSorulari.Add(new SinavSorusu { SinavId = sinav.Id, Numara = 1, EnYuksekPuan = 10 });
        var st = new Ogrenci { OgrenciNo = "500000001", TamAd = "C D" };
        _kurum.Db.Ogrenciler.Add(st);
        _kurum.Db.SinavOgrencileri.Add(new SinavOgrencisi { SinavId = sinav.Id, OgrenciId = st.Id });
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
        var notlandirma = new NotlandirmaServisi(_kurum.Db);
        var tablo = new PuanTabloServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, notlandirma);
        var acikBiten = new AcikBitenPuanServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, null!, notlandirma);
        var kurtarma = new KurtarmaServisi(_kurum.Db, _kurum.Guncel, _kurum.Kurum, _kurum.Kapsam, tablo, acikBiten);
        PuanTabloIstegi Satir(decimal v) => new() { Satirlar = [new PuanTabloSatirIstegi { OgrenciId = st.Id, Puanlar = [v] }], Gerekce = "Yeniden okundu" };

        await tablo.KaydetAsync(sinav.Id, Satir(6), default);
        await tablo.KaydetAsync(sinav.Id, Satir(9), default);
        var degisiklik = (await tablo.GecmisAsync(sinav.Id, default)).Single();
        await kurtarma.PuanDegisikligiGeriAlAsync(sinav.Id, degisiklik.Id, default);
        Assert.Equal(6m, (await tablo.GetirAsync(sinav.Id, default)).Satirlar.Single().Puanlar[0]);
        Assert.Contains(await tablo.GecmisAsync(sinav.Id, default), h => h.Gerekce!.StartsWith("Geri alındı"));
        await Assert.ThrowsAsync<CakismaHatasi>(() => kurtarma.PuanDegisikligiGeriAlAsync(sinav.Id, degisiklik.Id, default)); // artık 9 değil

        // Sil, listede gör, başkası geri yükleyemez, sahibi geri yükler.
        sinav.SilindiMi = true;
        sinav.SilinmeZamani = DateTime.UtcNow;
        sinav.SilenKullaniciId = _kurum.CsOgretmeni.Id;
        await _kurum.Db.SaveChangesAsync();
        Assert.Contains(await kurtarma.SilinenAsync(default), d => d.Id == sinav.Id && d.Cesit == "Exam");
        _kurum.Olarak(_kurum.EeOgretmeni);
        await Assert.ThrowsAsync<YasakHatasi>(() => new KurtarmaServisi(_kurum.Db, _kurum.Guncel, _kurum.Kurum, _kurum.Kapsam, tablo, acikBiten).SinavGeriYukleAsync(sinav.Id, default));
        _kurum.Olarak(_kurum.CsOgretmeni);
        await kurtarma.SinavGeriYukleAsync(sinav.Id, default);
        Assert.True(await _kurum.Db.Sinavlar.AnyAsync(e => e.Id == sinav.Id));
    }

    [Fact]
    public async Task Kelime_rapor_tasir_ekran_degerler()
    {
        var (_, sinav) = Ders(_kurum.TeknikDonemi, 2);
        _kurum.Olarak(_kurum.CsOgretmeni);
        var rapor = await Raporlar.KurAsync(sinav.Id, default);
        var baytlar = new OpenXmlWordCizicisi().SinavRaporu(rapor, []);
        using var belge = WordprocessingDocument.Open(new MemoryStream(baytlar), false);
        var metin = belge.MainDocumentPart!.Document.Body!.InnerText;
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        Assert.Contains(rapor.Ozet.Ortalama.ToString("0.##", tr), metin);
        Assert.Contains($"%{rapor.Ciktilar.Single().BasariOrani!.Value.ToString("0.##", tr)}", metin);
        Assert.Contains("Sınav Analiz Raporu", metin);
        Assert.DoesNotContain("400002026", metin); // sınav raporunda öğrenci numarası yok

        var donem = new OpenXmlWordCizicisi().DonemRaporu(await Donemler.KurAsync(sinav.DersId, default));
        using var tdoc = WordprocessingDocument.Open(new MemoryStream(donem), false);
        Assert.Contains("Dönem Analiz Raporu", tdoc.MainDocumentPart!.Document.Body!.InnerText);
    }
}
