using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <param name="Eksik">Tamamlanmamışsa eksik adımlar.</param>
public record DersTamamlanmaDto(Guid DersId, string Kod, string Ad, string Bolum, string OgretimElemanlari,
    int SinavSayisi, int TaslakSayisi, int OgrenciSayisi, decimal AgirlikliOrtalama, decimal BasariOrani, int ZayifCiktilar, int Olcerme,
    bool Tamamlanan, List<string> Eksik, Guid BolumId = default);

public record BolumOzetDto(Guid BolumId, string Ad, int DersSayisi, int TamamlananSayi, int OgrenciSayisi,
    decimal? OrtalamaBasariOrani, int ZayifCiktiliDersler);

/// <param name="Kapsam">Department (bölüm raporu) ya da Faculty (fakülte raporu).</param>
/// <param name="AkademikYil">6.2 Rapor üst bilgisi: akademik yıl, dönem, bölüm (fakülte raporunda boş) ve fakülte.</param>
public record OrganizasyonRaporDto(string Kapsam, string Baslik, string DonemEtiketi, List<BolumOzetDto> Bolumler,
    List<DersTamamlanmaDto> Dersler, string AkademikYil = "", string Donem = "", string? Bolum = null, string Fakulte = "",
    Guid? DonemId = null, List<KurumSecenekDto>? DonemSecenekleri = null, Guid? BolumId = null, List<KurumSecenekDto>? BolumSecenekleri = null);

/// <summary>7.2 Rapor seçicisi: geçmiş dönemler ve (Dekanlık için) fakültenin bölümleri.</summary>
public record KurumSecenekDto(Guid Id, string Etiket);

/// <summary>
/// 7.2 Bölüm ve fakülte raporları, değerlendirmelerin tamamlanma takibi. Bölüm Başkanı kendi bölümünü, Dekanlık
/// kendi fakültesini görür. Bir dersin değerlendirmesi tamamlanmış sayılır: sınavı var, taslakta sınav yok, plandaki
/// her bileşenin sınavı ve sonucu var, çıktı başarısı ölçülmüş ve en az bir değerlendirme (önlem/karar) yazılmış.
/// Yalnız özet değerler gösterilir; öğrenci bilgisi yoktur.
/// </summary>
public class OrganizasyonRaporServisi(IUygulamaDbBaglami db, KurumKapsami kurum, DonemRaporServisi donemler)
{
    public async Task<OrganizasyonRaporDto> BolumAsync(Guid? bolumId, Guid? donemId, CancellationToken ct)
    {
        var me = await kurum.BenAsync(ct);
        var id = bolumId ?? me.BolumId ?? throw new HataliIstekHatasi("Bölüm belirtilmeli.");
        if (!await kurum.BaskaniMiAsync(id, ct) && !(kurum.DekanMi && await kurum.DekaniMiAsync(await kurum.BolumunFakultesiAsync(id, ct), ct)))
            throw new YasakHatasi("Bölüm raporunu yalnız bölümün Bölüm Başkanlığı ve fakültenin Dekanlığı görür.");
        var bolum = await db.Bolumler.AsNoTracking().Where(d => d.Id == id)
            .Select(d => new { d.Ad, d.FakulteId, Fakulte = d.Fakulte.Ad }).FirstAsync(ct);
        var donem = await DonemAsync(bolum.FakulteId, donemId, ct);
        var dersler = await DerslerKurAsync(db.Dersler.Where(c => c.BolumId == id && c.AkademikDonemId == donem.Id), ct);
        var bolumler = kurum.DekanMi && await kurum.DekaniMiAsync(bolum.FakulteId, ct)
            ? await db.Bolumler.AsNoTracking().Where(d => d.FakulteId == bolum.FakulteId).OrderBy(d => d.Ad)
                .Select(d => new KurumSecenekDto(d.Id, d.Ad)).ToListAsync(ct)
            : [new KurumSecenekDto(id, bolum.Ad)];
        return new OrganizasyonRaporDto("Department", $"{bolum.Ad} Bölüm Raporu", donem.Etiket, Ozetler(dersler), dersler,
            donem.Yil, donem.Sezon, bolum.Ad, bolum.Fakulte, donem.Id, donem.Secenekler, id, bolumler);
    }

    public async Task<OrganizasyonRaporDto> FakulteAsync(Guid? donemId, CancellationToken ct)
    {
        var fakulteId = await kurum.DekanFakultesiGerektirAsync(ct);
        var ad = await db.Fakulteler.AsNoTracking().Where(f => f.Id == fakulteId).Select(f => f.Ad).FirstAsync(ct);
        var donem = await DonemAsync(fakulteId, donemId, ct);
        var dersler = await DerslerKurAsync(db.Dersler.Where(c => c.Bolum.FakulteId == fakulteId && c.AkademikDonemId == donem.Id), ct);
        return new OrganizasyonRaporDto("Faculty", $"{ad} Fakülte Raporu", donem.Etiket, Ozetler(dersler), dersler,
            donem.Yil, donem.Sezon, null, ad, donem.Id, donem.Secenekler);
    }

    private async Task<(Guid Id, string Etiket, string Yil, string Sezon, List<KurumSecenekDto> Secenekler)> DonemAsync(Guid fakulteId, Guid? donemId, CancellationToken ct)
    {
        var donemler = await db.AkademikDonemler.AsNoTracking().Where(t => t.FakulteId == fakulteId)
            .Select(t => new { t.Id, t.Yil, t.Sezon, t.Durum }).ToListAsync(ct);
        var donem = donemId is { } tid ? donemler.FirstOrDefault(t => t.Id == tid)
            : donemler.Where(t => t.Durum == DonemDurumu.Acik).OrderByDescending(t => t.Yil).ThenByDescending(t => t.Sezon).FirstOrDefault()
              ?? donemler.OrderByDescending(t => t.Yil).ThenByDescending(t => t.Sezon).FirstOrDefault();
        if (donem is null)
            throw new BulunamadiHatasi("Fakültenin akademik dönemi yok.");
        var sezon = RaporBicimi.Sezon(donem.Sezon.ToString());
        var secenekler = donemler.OrderByDescending(t => t.Yil).ThenByDescending(t => t.Sezon)
            .Select(t => new KurumSecenekDto(t.Id, $"{t.Yil} {RaporBicimi.Sezon(t.Sezon.ToString())}")).ToList();
        return (donem.Id, $"{donem.Yil} {sezon}", donem.Yil, sezon, secenekler);
    }

    private async Task<List<DersTamamlanmaDto>> DerslerKurAsync(IQueryable<Core.Entities.Ders> sorgu, CancellationToken ct)
    {
        var dersler = await sorgu.AsNoTracking().OrderBy(c => c.Kod)
            .Select(c => new { c.Id, c.Kod, c.Ad, Bolum = c.Bolum.Ad, c.BolumId, c.DegerlendirmePlani, c.VizeAgirligi }).ToListAsync(ct);
        var idler = dersler.Select(c => c.Id).ToList();
        var ogretimElemanlari = (await db.DersOgretimElemanlari.AsNoTracking().Where(i => idler.Contains(i.DersId))
                .Join(db.Kullanicilar, i => i.KullaniciId, u => u.Id, (i, u) => new { i.DersId, i.Rol, u.TamAd }).ToListAsync(ct))
            .ToLookup(i => i.DersId);
        var sinavlar = (await db.Sinavlar.AsNoTracking().Where(e => idler.Contains(e.DersId)).Select(e => new { e.DersId, e.Durum }).ToListAsync(ct))
            .ToLookup(e => e.DersId);
        var olcerme = (await db.IyilestirmeIslemleri.AsNoTracking()
                .Where(a => idler.Contains(a.DersId) && (a.Durum == "Accepted" || a.Durum == "Edited" || a.Durum == "Own"))
                .GroupBy(a => a.DersId).Select(g => new { g.Key, Sayi = g.Count() }).ToListAsync(ct))
            .ToDictionary(x => x.Key, x => x.Sayi);

        var sonuc = new List<DersTamamlanmaDto>();
        foreach (var c in dersler)
        {
            var dersSinavlari = sinavlar[c.Id].ToList();
            if (dersSinavlari.Count == 0)
            {
                // Sınavı olmayan derste rapor kurulmaz (uzak veritabanında her ders için ayrı sorgu sayfayı çok yavaşlatıyordu);
                // sonuç yoktur, eksikler planın bileşenlerinden okunur.
                var plan = DegerlendirmePlani.Oku(c.DegerlendirmePlani, c.VizeAgirligi);
                var eksikler = new List<string> { "Sınav yok" };
                eksikler.AddRange(DonemRaporServisi.EksikBilesenUyarilari(plan, []));
                if (olcerme.GetValueOrDefault(c.Id) == 0)
                    eksikler.Add("Değerlendirme/önlem yazılmadı");
                sonuc.Add(new DersTamamlanmaDto(c.Id, c.Kod, c.Ad, c.Bolum,
                    string.Join(", ", ogretimElemanlari[c.Id].OrderBy(i => i.Rol).Select(i => i.TamAd)),
                    0, 0, 0, 0, 0, 0, olcerme.GetValueOrDefault(c.Id), false, eksikler.Distinct().ToList(), c.BolumId));
                continue;
            }
            var rapor = await donemler.HedefIcinKurAsync(db.Dersler.AsNoTracking(), c.Id, ct);
            var taslaklar = dersSinavlari.Count(e => e.Durum == SinavDurumu.Taslak);
            var zayif = rapor.Ciktilar.Where(o => o.Duzey == "Yetersiz").Select(o => o.Kod).Distinct().Count();
            var eksik = new List<string>();
            if (taslaklar > 0)
                eksik.Add($"{taslaklar} sınav taslakta");
            eksik.AddRange(rapor.Uyarilar.Where(w => w.Contains("sınav yok") || w.Contains("final sınavı yok")));
            if (rapor.Ozet.OgrenciSayisi == 0)
                eksik.Add("Sonuç yok");
            if (rapor.Ciktilar.All(o => o.BasariOrani is null))
                eksik.Add("Çıktı başarısı ölçülmedi (eşleştirme yok)");
            var m = olcerme.GetValueOrDefault(c.Id);
            if (m == 0)
                eksik.Add("Değerlendirme/önlem yazılmadı");
            sonuc.Add(new DersTamamlanmaDto(c.Id, c.Kod, c.Ad, c.Bolum,
                string.Join(", ", ogretimElemanlari[c.Id].OrderBy(i => i.Rol).Select(i => i.TamAd)),
                dersSinavlari.Count, taslaklar, rapor.Ozet.OgrenciSayisi, rapor.Ozet.AgirlikliOrtalama, rapor.Ozet.BasariOrani,
                zayif, m, eksik.Count == 0, eksik.Distinct().ToList(), c.BolumId));
        }
        return sonuc;
    }

    private List<BolumOzetDto> Ozetler(List<DersTamamlanmaDto> dersler) => dersler
        .GroupBy(c => (c.BolumId, c.Bolum))
        .Select(g => new BolumOzetDto(g.Key.BolumId, g.Key.Bolum, g.Count(), g.Count(c => c.Tamamlanan), g.Sum(c => c.OgrenciSayisi),
            g.Any(c => c.OgrenciSayisi > 0) ? decimal.Round(g.Where(c => c.OgrenciSayisi > 0).Average(c => c.BasariOrani), 1) : null,
            g.Count(c => c.ZayifCiktilar > 0)))
        .OrderBy(d => d.Ad).ToList();
}
