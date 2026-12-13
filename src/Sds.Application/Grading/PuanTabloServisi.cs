using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>Açık uçlu puan tablosu: sorular ve öğrenci satırları.</summary>
public record PuanTabloDto(
    Guid SinavId, string Bicim, string Durum, bool GerekceZorunlu,
    List<PuanTabloSoruDto> Sorular, List<PuanTabloSatirDto> Satirlar);

public record PuanTabloSoruDto(int Numara, decimal EnFazlaSkorlar);

/// <param name="Scores">Açık uçlu soruların puanı (soru sırasıyla); girilmemişse null.</param>
public record PuanTabloSatirDto(Guid OgrenciId, string OgrenciNo, string TamAd, string Katilim,
    List<decimal?> Puanlar, decimal? Toplam, int DegisiklikSayisi);

public record PuanDegisiklikDto(Guid Id, string OgrenciNo, string TamAd, int? SoruNumarasi, decimal? EskiPuan, decimal? YeniPuan,
    string? Gerekce, string DegistirenKisi, DateTime DegisiklikZamani);

public class PuanTabloSatirIstegi
{
    public Guid OgrenciId { get; init; }

    /// <summary>Açık uçlu soruların puanı (soru sırasıyla); null = girilmedi. Hepsi null: sınava girmedi (açık uçluda).</summary>
    public List<decimal?> Puanlar { get; init; } = [];
}

public class PuanTabloIstegi
{
    public List<PuanTabloSatirIstegi> Satirlar { get; init; } = [];

    /// <summary>Girilmiş puanı değiştirme gerekçesi; girilmiş bir puan değişiyorsa zorunlu.</summary>
    public string? Gerekce { get; init; }
}

/// <summary>
/// 3.4 Açık uçlu puanların ekrandan girilmesi: öğrenci × soru tablosu (açık uçlu sınavda bütün sorular,
/// karma sınavda açık uçlu kısım). İlk giriş serbesttir; girilmiş bir puanın her değişikliği (sınavın durumundan bağımsız)
/// gerekçe ister ve eski/yeni değer, kullanıcı, zaman ve gerekçeyle <see cref="ScoreChange"/> olarak saklanır.
/// </summary>
public class PuanTabloServisi(IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, SinavErisimi erisim, NotlandirmaServisi notlandirma)
{
    public const int EnAzGerekceUzunlugu = 5;

    public async Task<PuanTabloDto> GetirAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await erisim.GorunurGetirAsync(sinavId, ct);
        AcikBitenDogrula(sinav);
        var sorular = await AcikSorularAsync(sinav, ct);
        var idler = sorular.Select(q => q.Id).ToList();

        var sonuclar = await db.SinavSonuclari.AsNoTracking().Where(r => r.SinavId == sinavId)
            .Select(r => new
            {
                r.OgrenciId, r.Katilim, Puan = r.FinalPuani ?? r.HamPuan,
                Cevaplar = r.Cevaplar.Where(a => idler.Contains(a.SinavSoruId)).Select(a => new { a.SinavSoruId, a.Puan }).ToList()
            })
            .ToDictionaryAsync(r => r.OgrenciId, ct);
        var listeIdler = await db.SinavOgrencileri.AsNoTracking().Where(s => s.SinavId == sinavId).Select(s => s.OgrenciId).ToListAsync(ct);
        var ogrenciIdler = listeIdler.Union(sonuclar.Keys).ToList();
        var ogrenciler = await db.Ogrenciler.AsNoTracking().Where(s => ogrenciIdler.Contains(s.Id))
            .OrderBy(s => s.OgrenciNo).ToListAsync(ct);
        var degisiklikler = await db.PuanDegisiklikleri.AsNoTracking().Where(c => c.SinavId == sinavId)
            .GroupBy(c => c.OgrenciId).Select(g => new { g.Key, Sayi = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Sayi, ct);

        var satirlar = ogrenciler.Select(s =>
        {
            var r = sonuclar.GetValueOrDefault(s.Id);
            var puanlar = sorular.Select(q => r?.Cevaplar.FirstOrDefault(a => a.SinavSoruId == q.Id)?.Puan).ToList();
            return new PuanTabloSatirDto(s.Id, s.OgrenciNo, s.TamAd, (r?.Katilim ?? KatilimDurumu.Devamsiz).ToString(),
                puanlar, r?.Puan, degisiklikler.GetValueOrDefault(s.Id));
        }).ToList();

        return new PuanTabloDto(sinav.Id, sinav.Bicim.ToString(), sinav.Durum.ToString(), satirlar.Any(r => r.Katilim == "Katildi"),
            sorular.Select(q => new PuanTabloSoruDto(q.Numara, q.EnFazlaSkorlar)).ToList(), satirlar);
    }

    public async Task<int> KaydetAsync(Guid sinavId, PuanTabloIstegi istek, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        AcikBitenDogrula(sinav);
        SinavKurallari.NotlanabilirDogrula(sinav);
        var kullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi();
        var sorular = await AcikSorularAsync(sinav, ct);
        var gerekce = string.IsNullOrWhiteSpace(istek.Gerekce) ? null : istek.Gerekce.Trim();

        var ogrenciIdler = istek.Satirlar.Select(r => r.OgrenciId).ToList();
        var izinli = (await db.SinavOgrencileri.Where(s => s.SinavId == sinavId && ogrenciIdler.Contains(s.OgrenciId)).Select(s => s.OgrenciId).ToListAsync(ct))
            .Union(await db.SinavSonuclari.Where(r => r.SinavId == sinavId && ogrenciIdler.Contains(r.OgrenciId)).Select(r => r.OgrenciId).ToListAsync(ct))
            .ToHashSet();
        var sonuclar = await db.SinavSonuclari.Include(r => r.Cevaplar)
            .Where(r => r.SinavId == sinavId && ogrenciIdler.Contains(r.OgrenciId)).ToDictionaryAsync(r => r.OgrenciId, ct);

        // 1) Doğrulama ve değişikliklerin listesi (veriye dokunmadan).
        var degisiklikler = new List<PuanDegisikligi>();
        foreach (var satir in istek.Satirlar)
        {
            if (!izinli.Contains(satir.OgrenciId))
                throw new BulunamadiHatasi("Öğrenci bu sınavın listesinde değil.");
            if (satir.Puanlar.Count != sorular.Count)
                throw new HataliIstekHatasi($"Her satırda {sorular.Count} açık uçlu sorunun puanı olmalı.");
            sonuclar.TryGetValue(satir.OgrenciId, out var sonuc);
            var cevaplar = sonuc?.Cevaplar.ToDictionary(a => a.SinavSoruId) ?? [];
            for (var i = 0; i < sorular.Count; i++)
            {
                var q = sorular[i];
                var value = satir.Puanlar[i];
                if (value is { } v && (v < 0 || v > q.EnFazlaSkorlar || decimal.Round(v, 2) != v))
                    throw new HataliIstekHatasi($"{q.Numara}. soru 0 ile {q.EnFazlaSkorlar:0.##} arasında, en fazla 2 ondalık olmalı.");
                var eski = cevaplar.GetValueOrDefault(q.Id)?.Puan;
                if (eski is not null && eski != value)
                    degisiklikler.Add(Degisiklik(sinavId, satir.OgrenciId, q.Numara, eski, value, gerekce, kullaniciId));
            }
            // Açık uçlu sınavda yalnız toplamı girilmiş (Excel'den SINAVNOTU) öğrenci: toplamın değişmesi de değişikliktir.
            if (sinav.Bicim == SinavBicimi.AcikBiten && sonuc is { Katilim: KatilimDurumu.Katildi, HamPuan: { } toplam }
                && sorular.All(q => !cevaplar.ContainsKey(q.Id)))
            {
                var girilen = satir.Puanlar.Where(x => x is not null).ToList();
                decimal? sonraki = girilen.Count == 0 ? null : decimal.Round(girilen.Sum(x => x!.Value), 2);
                if (sonraki != toplam)
                    degisiklikler.Add(Degisiklik(sinavId, satir.OgrenciId, null, toplam, sonraki, gerekce, kullaniciId));
            }
        }

        // 2) Girilmiş bir puan değişiyorsa gerekçe zorunlu (ilk giriş gerekçe istemez).
        GerekceDogrula(degisiklikler.Count, gerekce);

        // 3) Uygulama.
        foreach (var satir in istek.Satirlar)
        {
            if (!sonuclar.TryGetValue(satir.OgrenciId, out var sonuc))
            {
                sonuc = new SinavSonucu { SinavId = sinavId, OgrenciId = satir.OgrenciId };
                db.SinavSonuclari.Add(sonuc);
                sonuclar[satir.OgrenciId] = sonuc;
            }
            for (var i = 0; i < sorular.Count; i++)
            {
                var q = sorular[i];
                var value = satir.Puanlar[i];
                var cevap = sonuc.Cevaplar.FirstOrDefault(a => a.SinavSoruId == q.Id);
                if (cevap?.Puan == value)
                    continue;
                if (value is null)
                {
                    if (cevap is null)
                        continue;
                    db.SinavCevaplari.Remove(cevap);
                    sonuc.Cevaplar.Remove(cevap);
                }
                else if (cevap is null)
                    sonuc.Cevaplar.Add(new SinavCevabi { SinavSonucId = sonuc.Id, SinavSoruId = q.Id, Puan = value.Value });
                else
                    cevap.Puan = value.Value;
            }

            // Açık uçlu sınavda toplam soru puanlarından; hiç puan yoksa girmedi. Karmada toplamı puanlama hesaplar.
            if (sinav.Bicim == SinavBicimi.AcikBiten)
            {
                var girilen = satir.Puanlar.Where(x => x is not null).ToList();
                sonuc.Katilim = girilen.Count == 0 ? KatilimDurumu.Devamsiz : KatilimDurumu.Katildi;
                sonuc.HamPuan = girilen.Count == 0 ? null : decimal.Round(girilen.Sum(x => x!.Value), 2);
                if (girilen.Count == 0)
                    sonuc.FinalPuani = null;
            }
        }

        db.PuanDegisiklikleri.AddRange(degisiklikler);
        await db.SaveChangesAsync(ct);
        await notlandirma.NotAsync(sinav, ct);
        return degisiklikler.Count;
    }

    /// <summary>Girilmiş puanın değişmesi gerekçesiz kabul edilmez (yönerge: her değişiklikte gerekçe saklanır).</summary>
    public static void GerekceDogrula(int degisiklikSayisi, string? gerekce)
    {
        if (degisiklikSayisi > 0 && (gerekce is null || gerekce.Trim().Length < EnAzGerekceUzunlugu))
            throw new HataliIstekHatasi(
                $"{degisiklikSayisi} girilmiş puan değişiyor; değişikliğin gerekçesini yazın (en az {EnAzGerekceUzunlugu} karakter).", "Reason");
    }

    public static PuanDegisikligi Degisiklik(Guid sinavId, Guid ogrenciId, int? soru, decimal? eski, decimal? value, string? gerekce, Guid kullaniciId) => new()
    {
        SinavId = sinavId, OgrenciId = ogrenciId, SoruNumarasi = soru, EskiPuan = eski, YeniPuan = value,
        Gerekce = gerekce?.Trim(), DegistirenKullaniciId = kullaniciId
    };

    public async Task<List<PuanDegisiklikDto>> GecmisAsync(Guid sinavId, CancellationToken ct)
    {
        await erisim.GorunurGetirAsync(sinavId, ct);
        return await db.PuanDegisiklikleri.AsNoTracking().Where(c => c.SinavId == sinavId)
            .OrderByDescending(c => c.OlusturmaZamani)
            .Join(db.Kullanicilar, c => c.DegistirenKullaniciId, u => u.Id, (c, u) => new PuanDegisiklikDto(c.Id,
                c.Ogrenci.OgrenciNo, c.Ogrenci.TamAd, c.SoruNumarasi, c.EskiPuan, c.YeniPuan, c.Gerekce, u.TamAd, c.OlusturmaZamani))
            .ToListAsync(ct);
    }

    private async Task<List<SinavSorusu>> AcikSorularAsync(Sinav sinav, CancellationToken ct) =>
        (await db.SinavSorulari.Where(q => q.SinavId == sinav.Id).OrderBy(q => q.Numara).ToListAsync(ct))
        .Where(q => SinavKurallari.AcikSoruMi(sinav, q.Numara)).ToList();

    private static void AcikBitenDogrula(Sinav sinav)
    {
        if (!SinavKurallari.AcikBitenVarMi(sinav))
            throw new HataliIstekHatasi("Puan tablosu yalnızca açık uçlu ve karma sınavlarda kullanılır.");
    }
}
