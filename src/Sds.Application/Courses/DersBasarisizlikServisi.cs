using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Courses;

public record DersBasarisizlikDto(Guid Id, Guid OgrenciId, string OgrenciNo, string TamAd, string Cesit, string CesitMetni,
    string? Not, string Kaynak, DateTime OlusturmaZamani);

public class DersBasarisizlikIstegi
{
    [Required, StringLength(20)]
    public string OgrenciNo { get; init; } = string.Empty;

    /// <summary>Attendance (devamsızlık) ya da MissingSignature (imza kağıdında eksik).</summary>
    public DersKalmaTuru Cesit { get; init; } = DersKalmaTuru.Katilim;

    [StringLength(500)]
    public string? Not { get; init; }
}

/// <summary>Devamsızlık sisteminden toplu aktarım: aynı öğrenci varsa türü ve açıklaması güncellenir.</summary>
public class DersBasarisizlikIceAktarmaIstegi
{
    [Required, MinLength(1), MaxLength(2000)]
    public List<DersBasarisizlikIstegi> Ogeler { get; init; } = [];

    /// <summary>Kaynak sistemin adı (ör. "Devamsızlık API").</summary>
    [StringLength(50)]
    public string? Kaynak { get; init; }
}

public record DersBasarisizlikIceAktarmaSonucDto(int Isaretli, List<string> DegilBulunan);

/// <summary>
/// Dersten devamsızlık ya da imza eksikliği nedeniyle kalma işaretleri. İşaretli öğrencinin dönem harfi en düşük harftir
/// (<see cref="Reports.TermReportService"/>). Okuma dersi görebilen herkese; işaretleme dersin sorumlu öğretim elemanına
/// (dönemi açıkken). Öğrenci dersin bir sınavında (sınıf listesinde ya da sonuçlarda) bulunmalıdır.
/// </summary>
public class DersBasarisizlikServisi(IUygulamaDbBaglami db, DersKapsami kapsam, IGuncelKullanici guncelKullanici, IDenetimGunlukYazicisi? denetim = null)
{
    public static string CesitMetni(DersKalmaTuru cesit) => cesit switch
    {
        DersKalmaTuru.Katilim => "Devamsızlıktan kaldı",
        DersKalmaTuru.EksikImza => "İmza kağıdında eksik",
        _ => cesit.ToString()
    };

    public async Task<List<DersBasarisizlikDto>> ListeleAsync(Guid dersId, CancellationToken ct)
    {
        var gorunur = await kapsam.GorunurDerslerAsync(ct);
        if (!await gorunur.AnyAsync(c => c.Id == dersId, ct))
            throw new BulunamadiHatasi("Ders bulunamadı.");
        return await KapsamdakileriListeleAsync(dersId, ct);
    }

    /// <summary>Yetki denetimi çağırana aittir (dönem raporu kendi kapsamıyla çağırır).</summary>
    internal async Task<List<DersBasarisizlikDto>> KapsamdakileriListeleAsync(Guid dersId, CancellationToken ct) =>
        (await db.DersOgrenciBasarisizliklari.AsNoTracking()
            .Where(f => f.DersId == dersId)
            .OrderBy(f => f.Ogrenci.OgrenciNo)
            .Select(f => new { f.Id, f.OgrenciId, f.Ogrenci.OgrenciNo, f.Ogrenci.TamAd, f.Cesit, f.Not, f.Kaynak, f.OlusturmaZamani })
            .ToListAsync(ct))
        .Select(f => new DersBasarisizlikDto(f.Id, f.OgrenciId, f.OgrenciNo, f.TamAd, f.Cesit.ToString(), CesitMetni(f.Cesit),
            f.Not, f.Kaynak, f.OlusturmaZamani))
        .ToList();

    public async Task<DersBasarisizlikDto> IsaretleAsync(Guid dersId, DersBasarisizlikIstegi istek, CancellationToken ct)
    {
        await DuzenlemeYetkisiDogrulaAsync(dersId, ct);
        var sonuc = await EkleYaDaGuncelleAsync(dersId, istek, "Elle", ct)
            ?? throw new HataliIstekHatasi($"{istek.OgrenciNo.Trim()} numaralı öğrenci bu dersin sınavlarında yok.", nameof(istek.OgrenciNo));
        await db.SaveChangesAsync(ct);
        await DenetimYazAsync(dersId, $"{sonuc.Ogrenci.OgrenciNo} işaretlendi: {CesitMetni(sonuc.Cesit)}.", ct);
        return (await KapsamdakileriListeleAsync(dersId, ct)).First(f => f.Id == sonuc.Id);
    }

    /// <summary>Toplu işaretleme: devamsızlık sisteminin (API) ya da yapıştırılan numara listesinin girişi.</summary>
    public async Task<DersBasarisizlikIceAktarmaSonucDto> IceAktarAsync(Guid dersId, DersBasarisizlikIceAktarmaIstegi istek, CancellationToken ct)
    {
        await DuzenlemeYetkisiDogrulaAsync(dersId, ct);
        var kaynak = istek.Kaynak?.Trim() is { Length: > 0 } s ? s : "Elle";
        var degilBulunan = new List<string>();
        var isaretli = 0;
        foreach (var oge in istek.Ogeler.Where(i => !string.IsNullOrWhiteSpace(i.OgrenciNo)))
        {
            if (await EkleYaDaGuncelleAsync(dersId, oge, kaynak, ct) is null)
                degilBulunan.Add(oge.OgrenciNo.Trim());
            else
                isaretli++;
        }
        await db.SaveChangesAsync(ct);
        await DenetimYazAsync(dersId, $"{isaretli} öğrenci toplu işaretlendi (kaynak: {kaynak}).", ct);
        return new DersBasarisizlikIceAktarmaSonucDto(isaretli, degilBulunan);
    }

    public async Task KaldirAsync(Guid dersId, Guid id, CancellationToken ct)
    {
        await DuzenlemeYetkisiDogrulaAsync(dersId, ct);
        var oge = await db.DersOgrenciBasarisizliklari.Include(f => f.Ogrenci).FirstOrDefaultAsync(f => f.Id == id && f.DersId == dersId, ct)
            ?? throw new BulunamadiHatasi("İşaret bulunamadı.");
        db.DersOgrenciBasarisizliklari.Remove(oge);
        await db.SaveChangesAsync(ct);
        await DenetimYazAsync(dersId, $"{oge.Ogrenci.OgrenciNo} için kalma işareti kaldırıldı.", ct);
    }

    private async Task<DersOgrenciBasarisizligi?> EkleYaDaGuncelleAsync(Guid dersId, DersBasarisizlikIstegi istek, string kaynak, CancellationToken ct)
    {
        var no = istek.OgrenciNo.Trim();
        // Öğrenci dersin herhangi bir sınavının sınıf listesinde ya da sonuçlarında olmalı.
        var ogrenci = await db.Ogrenciler
            .Where(s => s.OgrenciNo == no
                        && (db.SinavOgrencileri.Any(x => x.OgrenciId == s.Id && x.Sinav.DersId == dersId)
                            || db.SinavSonuclari.Any(x => x.OgrenciId == s.Id && x.Sinav.DersId == dersId)))
            .FirstOrDefaultAsync(ct);
        if (ogrenci is null)
            return null;
        if (!Enum.IsDefined(istek.Cesit))
            throw new HataliIstekHatasi("Kalma türü geçersiz.", nameof(istek.Cesit));

        var oge = db.DersOgrenciBasarisizliklari.Local.FirstOrDefault(f => f.DersId == dersId && f.OgrenciId == ogrenci.Id)
                   ?? await db.DersOgrenciBasarisizliklari.FirstOrDefaultAsync(f => f.DersId == dersId && f.OgrenciId == ogrenci.Id, ct);
        if (oge is null)
        {
            oge = new DersOgrenciBasarisizligi { DersId = dersId, OgrenciId = ogrenci.Id };
            db.DersOgrenciBasarisizliklari.Add(oge);
        }
        else
            oge.GuncellemeZamani = DateTime.UtcNow;
        oge.Ogrenci = ogrenci;
        oge.Cesit = istek.Cesit;
        oge.Not = istek.Not?.Trim() is { Length: > 0 } n ? n : null;
        oge.Kaynak = kaynak.Kisalt(50);
        oge.IsaretleyenKullaniciId = guncelKullanici.KullaniciId;
        return oge;
    }

    private async Task DuzenlemeYetkisiDogrulaAsync(Guid dersId, CancellationToken ct)
    {
        await kapsam.SorumluDogrulaAsync(dersId, ct, "Devamsızlık işaretini yalnızca dersin sorumlu öğretim elemanı yapar.");
    }

    private Task DenetimYazAsync(Guid dersId, string ozet, CancellationToken ct) => denetim is null
        ? Task.CompletedTask
        : denetim.YazAsync(new DenetimGirdisi(guncelKullanici.KullaniciId, guncelKullanici.Eposta ?? "system", DenetimIslemleri.Guncelleme, nameof(DersOgrenciBasarisizligi),
            dersId, "Devamsızlık/imza: " + ozet, guncelKullanici.IpAdresi), ct);
}
