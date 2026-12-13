using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Core.Enums;

namespace Sds.Application.Recovery;

/// <param name="Cesit">Course ya da Exam.</param>
public record SilinenOgeDto(Guid Id, string Cesit, string Baslik, string? DersKodu, DateTime? SilinmeZamani, string? Silen);

/// <summary>
/// 7.5 Veri kurtarma ve işlem geri alma. Silme kalıcı değildir (soft delete); silinen ders ve sınav "Geri dönüşüm"
/// listesinden geri yüklenir: ders bölüm başkanlığınca, sınav dersi yöneten öğretim elemanı ya da bölüm başkanlığınca.
/// Girilmiş bir puan değişikliği (<see cref="Core.Entities.ScoreChange"/>) geri alınabilir; puan sonradan yeniden
/// değiştiyse geri alma reddedilir. Her işlem denetim kaydına yazılır. Kapalı dönemde geri yükleme yapılmaz.
/// Veritabanının tamamı için yedekleme: <c>scripts/yedek-al.sh</c> ve <c>scripts/yedekten-don.sh</c>.
/// </summary>
public class KurtarmaServisi(IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, KurumKapsami kurum, DersKapsami kapsam,
    PuanTabloServisi tablo, AcikBitenPuanServisi acikBiten)
{
    public async Task<List<SilinenOgeDto>> SilinenAsync(CancellationToken ct)
    {
        var me = await kurum.BenAsync(ct);
        var dersler = db.Dersler.IgnoreQueryFilters().AsNoTracking();
        IQueryable<Core.Entities.Ders> izinli = kurum.DekanMi && me.FakulteId is { } f ? dersler.Where(c => c.Bolum.FakulteId == f)
            : kurum.BolumBaskaniMi && me.BolumId is { } d ? dersler.Where(c => c.BolumId == d)
            : dersler.Where(c => c.OgretimElemanlari.Any(i => i.KullaniciId == guncelKullanici.KullaniciId && i.Rol == DersRolu.Sorumlu));

        var silinenDersler = await izinli.Where(c => c.SilindiMi)
            .Select(c => new { c.Id, c.Kod, c.Ad, c.SilinmeZamani, c.SilenKullaniciId }).ToListAsync(ct);
        var silinenSinavlar = await db.Sinavlar.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.SilindiMi && !e.Ders.SilindiMi && izinli.Any(c => c.Id == e.DersId))
            .Select(e => new { e.Id, e.Ad, e.Ders.Kod, e.SilinmeZamani, e.SilenKullaniciId }).ToListAsync(ct);
        var kullaniciIdler = silinenDersler.Select(c => c.SilenKullaniciId).Concat(silinenSinavlar.Select(e => e.SilenKullaniciId)).ToList();
        var adlar = await db.Kullanicilar.AsNoTracking().Where(u => kullaniciIdler.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.TamAd, ct);
        string? Kim(Guid? id) => id is { } x ? adlar.GetValueOrDefault(x) : null;

        return silinenDersler.Select(c => new SilinenOgeDto(c.Id, "Course", $"{c.Kod} {c.Ad}", c.Kod, c.SilinmeZamani, Kim(c.SilenKullaniciId)))
            .Concat(silinenSinavlar.Select(e => new SilinenOgeDto(e.Id, "Exam", e.Ad, e.Kod, e.SilinmeZamani, Kim(e.SilenKullaniciId))))
            .OrderByDescending(x => x.SilinmeZamani).ToList();
    }

    public async Task DersGeriYukleAsync(Guid id, CancellationToken ct)
    {
        var ders = await db.Dersler.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == id && c.SilindiMi, ct)
            ?? throw new BulunamadiHatasi("Silinmiş ders bulunamadı.");
        if (!await kurum.BaskaniMiAsync(ders.BolumId, ct)
            && !(kurum.DekanMi && await kurum.DekaniMiAsync(await kurum.BolumunFakultesiAsync(ders.BolumId, ct), ct)))
            throw new YasakHatasi("Dersi yalnız bölümün Bölüm Başkanlığı ya da fakültenin Dekanlığı geri yükler.");
        await DonemAcikDogrulaAsync(ders.AkademikDonemId, ct);
        if (await db.Dersler.AnyAsync(c => c.Kod == ders.Kod && c.AkademikDonemId == ders.AkademikDonemId && c.Id != id, ct))
            throw new CakismaHatasi($"Bu dönemde {ders.Kod} kodlu başka bir ders var; geri yüklenemez.");
        ders.SilindiMi = false;
        ders.SilinmeZamani = null;
        ders.SilenKullaniciId = null;
        await db.SaveChangesAsync(ct);
    }

    public async Task SinavGeriYukleAsync(Guid id, CancellationToken ct)
    {
        var sinav = await db.Sinavlar.IgnoreQueryFilters().Include(e => e.Ders).FirstOrDefaultAsync(e => e.Id == id && e.SilindiMi, ct)
            ?? throw new BulunamadiHatasi("Silinmiş sınav bulunamadı.");
        if (sinav.Ders.SilindiMi)
            throw new CakismaHatasi("Sınavın dersi de silinmiş; önce dersi geri yükleyin.");
        if (!await kapsam.YonetYetkisiAsync(sinav.DersId, ct) && !await kurum.BaskaniMiAsync(sinav.Ders.BolumId, ct))
            throw new YasakHatasi("Sınavı yalnız dersi yöneten öğretim elemanı ya da Bölüm Başkanlığı geri yükler.");
        await DonemAcikDogrulaAsync(sinav.Ders.AkademikDonemId, ct);
        sinav.SilindiMi = false;
        sinav.SilinmeZamani = null;
        sinav.SilenKullaniciId = null;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Bir puan değişikliğini geri alır: puan eski değerine döner, geri alma da gerekçesiyle kaydedilir.</summary>
    public async Task PuanDegisikligiGeriAlAsync(Guid sinavId, Guid degisiklikId, CancellationToken ct)
    {
        var degisiklik = await db.PuanDegisiklikleri.AsNoTracking().FirstOrDefaultAsync(c => c.Id == degisiklikId && c.SinavId == sinavId, ct)
            ?? throw new BulunamadiHatasi("Puan değişikliği bulunamadı.");
        var gerekce = $"Geri alındı ({degisiklik.OlusturmaZamani:dd.MM.yyyy HH:mm} değişikliği)";
        if (degisiklik.SoruNumarasi is { } numara)
        {
            var guncel = await tablo.GetirAsync(sinavId, ct);
            var satir = guncel.Satirlar.FirstOrDefault(r => r.OgrenciId == degisiklik.OgrenciId)
                ?? throw new BulunamadiHatasi("Öğrenci sınavda yok.");
            var dizin = guncel.Sorular.FindIndex(q => q.Numara == numara);
            if (dizin < 0)
                throw new CakismaHatasi("Soru artık açık uçlu değil; geri alınamaz.");
            if (satir.Puanlar[dizin] != degisiklik.YeniPuan)
                throw new CakismaHatasi("Puan bu değişiklikten sonra yeniden değiştirildi; önce son değişikliği geri alın.");
            var puanlar = satir.Puanlar.ToList();
            puanlar[dizin] = degisiklik.EskiPuan;
            await tablo.KaydetAsync(sinavId, new PuanTabloIstegi
            {
                Satirlar = [new PuanTabloSatirIstegi { OgrenciId = degisiklik.OgrenciId, Puanlar = puanlar }], Gerekce = gerekce
            }, ct);
        }
        else
        {
            var sonuc = await db.SinavSonuclari.AsNoTracking().FirstOrDefaultAsync(r => r.SinavId == sinavId && r.OgrenciId == degisiklik.OgrenciId, ct);
            var simdi = sonuc?.Katilim == KatilimDurumu.Katildi ? sonuc.HamPuan : null;
            if (simdi != degisiklik.YeniPuan)
                throw new CakismaHatasi("Not bu değişiklikten sonra yeniden değiştirildi; önce son değişikliği geri alın.");
            await acikBiten.PuanAyarlaAsync(sinavId, degisiklik.OgrenciId, new AcikBitenPuanIstegi { HamPuan = degisiklik.EskiPuan, Gerekce = gerekce }, ct);
        }
    }

    private async Task DonemAcikDogrulaAsync(Guid donemId, CancellationToken ct)
    {
        if (await db.AkademikDonemler.Where(t => t.Id == donemId).Select(t => t.Durum).FirstAsync(ct) != DonemDurumu.Acik)
            throw new CakismaHatasi("Kapalı ya da arşivlenmiş dönemde geri yükleme yapılamaz.");
    }
}
