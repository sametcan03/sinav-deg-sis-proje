using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 5.4 "Dersin değerlendirme planına göre birleşik sonuçlar (tek final veya proje ağırlıklı dersler dâhil) ve önceki
/// dönemlerle karşılaştırma; değişen çıktı tanımları belirtilir." Her dönem kendi planıyla hesaplanır; plan farklıysa
/// karşılaştırmada belirtilir.
/// </summary>
public class DonemKarsilastirmaTestleri
{
    private readonly TestKurumu _kurum = new();

    private DonemKarsilastirmaServisi Karsilastir()
    {
        var raporlar = new RaporServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new NotlandirmaServisi(_kurum.Db), new KaydedenAi("{}"), _kurum.Kurallar);
        return new DonemKarsilastirmaServisi(_kurum.Db, _kurum.Kapsam, new DonemRaporServisi(_kurum.Db, _kurum.Kapsam, _kurum.Kurallar, raporlar));
    }

    [Fact]
    public async Task Her_donem_gosterir_its_kendi_plan_ve_farklar_are_notlu()
    {
        var eski = new AkademikDonem { FakulteId = _kurum.Teknik.Id, Yil = "2025-2026", Sezon = Donem.Bahar, NotlandirmaKuralSetId = _kurum.TeknikKurallari.Id, Durum = DonemDurumu.Kapali };
        _kurum.Db.AkademikDonemler.Add(eski);
        _kurum.Db.SaveChanges();
        var eskiDers = _kurum.Ders(_kurum.Cs, eski, _kurum.CsOgretmeni);
        var yeniDers = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        eskiDers.Kod = yeniDers.Kod = "BM201";
        eskiDers.DegerlendirmePlani = DegerlendirmePlani.Serilestir(DegerlendirmePlani.Eski(40));              // vize %40, final %60
        yeniDers.DegerlendirmePlani = DegerlendirmePlani.Serilestir([new(SinavTuru.Proje, 60), new(SinavTuru.Final, 40)]); // proje ağırlıklı
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);

        var cmp = await Karsilastir().KarsilastirAsync(yeniDers.Id, default);

        Assert.Equal(["Vize %40 · Final %60", "Proje %60 · Final %40"], cmp.Donemler.Select(t => t.Plan));
        Assert.Contains(cmp.Notlar, n => n.Contains("2025-2026 Bahar döneminin değerlendirme planı farklıydı")
                                        && n.Contains("Vize %40 · Final %60") && n.Contains("bu dönem Proje %60 · Final %40"));
    }

    [Fact]
    public async Task Ayni_plan_ekler_yok_not()
    {
        var eski = new AkademikDonem { FakulteId = _kurum.Teknik.Id, Yil = "2025-2026", Sezon = Donem.Bahar, NotlandirmaKuralSetId = _kurum.TeknikKurallari.Id, Durum = DonemDurumu.Kapali };
        _kurum.Db.AkademikDonemler.Add(eski);
        _kurum.Db.SaveChanges();
        var eskiDers = _kurum.Ders(_kurum.Cs, eski, _kurum.CsOgretmeni);
        var yeniDers = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        eskiDers.Kod = yeniDers.Kod = "BM202";
        eskiDers.DegerlendirmePlani = yeniDers.DegerlendirmePlani = DegerlendirmePlani.Serilestir([new(SinavTuru.Vize, 30, 2), new(SinavTuru.Final, 70)]);
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);

        var cmp = await Karsilastir().KarsilastirAsync(yeniDers.Id, default);

        Assert.All(cmp.Donemler, t => Assert.Equal("Vize (2) %30 · Final %70", t.Plan));
        Assert.DoesNotContain(cmp.Notlar, n => n.Contains("planı farklıydı"));
    }
}
