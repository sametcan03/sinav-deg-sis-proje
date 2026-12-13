using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Outcomes;

/// <summary>
/// Derse ait öğrenme çıktıları (kazanımlar). Okuma: dersi görebilen herkes.
/// Değişiklik: dersin sorumlu öğretim elemanı (ders ayarıdır; yardımcı değiştiremez). Soruya bağlanmış kazanım silinemez.
/// </summary>
public partial class CiktiServisi(IUygulamaDbBaglami db, DersKapsami kapsam, IBelgeMetinCikaricisi cikarici)
{
    private const int EnFazlaCiktilar = 100;
    private const int EnFazlaAciklama = 1000;

    public static string Kod(int numara) => $"ÖÇ{numara}";

    /// <summary>
    /// Çıktının yeni sürümünü açar: eski kayıt sorulara bağlı kalır ve "yerini aldı" olarak işaretlenir, yeni kayıt aynı
    /// numarayla güncel olur. Kaydetmek çağıranın işidir.
    /// </summary>
    public static OgrenmeCiktisi GozdenGecir(IUygulamaDbBaglami db, OgrenmeCiktisi eski, string aciklama, CiktiKaynagi kaynak)
    {
        var sonraki = new OgrenmeCiktisi
        {
            DersId = eski.DersId, Numara = eski.Numara, Aciklama = aciklama, Kaynak = kaynak, Surum = eski.Surum + 1
        };
        eski.DegistirenId = sonraki.Id;
        eski.DegistirilmeZamani = DateTime.UtcNow;
        db.OgrenmeCiktilari.Add(sonraki);
        return sonraki;
    }

    public async Task<List<OgrenmeCiktiDto>> ListeleAsync(Guid dersId, CancellationToken ct)
    {
        await GorunurDogrulaAsync(dersId, ct);
        return await db.OgrenmeCiktilari.AsNoTracking()
            .Where(o => o.DersId == dersId && o.DegistirenId == null)
            .OrderBy(o => o.Numara)
            .Select(o => new OgrenmeCiktiDto(o.Id, o.Numara, "ÖÇ" + o.Numara, o.Aciklama, o.Kaynak.ToString(),
                db.SoruCiktilari.Count(q => q.OgrenmeCiktiId == o.Id && q.Durum != BaglantiDurumu.Reddedilen)))
            .ToListAsync(ct);
    }

    public async Task<OgrenmeCiktiDto> OlusturAsync(Guid dersId, OgrenmeCiktiIstegi istek, CancellationToken ct)
    {
        await YonetilebilirDogrulaAsync(dersId, ct);
        if (await db.OgrenmeCiktilari.CountAsync(o => o.DersId == dersId && o.DegistirenId == null, ct) >= EnFazlaCiktilar)
            throw new HataliIstekHatasi($"Bir dersin en fazla {EnFazlaCiktilar} kazanımı olabilir.");

        var numara = istek.Numara ?? await SonrakiNumaraAsync(dersId, ct);
        await NumaraSerbestDogrulaAsync(dersId, numara, null, ct);

        var cikti = new OgrenmeCiktisi
        {
            DersId = dersId, Numara = numara, Aciklama = istek.Aciklama.Trim(), Kaynak = istek.Kaynak
        };
        db.OgrenmeCiktilari.Add(cikti);
        await db.SaveChangesAsync(ct);
        return (await ListeleAsync(dersId, ct)).First(o => o.Id == cikti.Id);
    }

    public async Task<OgrenmeCiktiDto> GuncelleAsync(Guid dersId, Guid id, OgrenmeCiktiIstegi istek, CancellationToken ct)
    {
        await YonetilebilirDogrulaAsync(dersId, ct);
        var cikti = await db.OgrenmeCiktilari.FirstOrDefaultAsync(o => o.Id == id && o.DersId == dersId && o.DegistirenId == null, ct)
            ?? throw new BulunamadiHatasi("Kazanım bulunamadı.");

        var numara = istek.Numara ?? cikti.Numara;
        var aciklama = istek.Aciklama.Trim();
        var bagli = await db.SoruCiktilari.AnyAsync(q => q.OgrenmeCiktiId == id, ct);
        if (bagli && numara != cikti.Numara)
            throw new HataliIstekHatasi("Soruya bağlı öğrenme çıktısının numarası değiştirilemez.", nameof(istek.Numara));
        await NumaraSerbestDogrulaAsync(dersId, numara, id, ct);

        if (bagli && aciklama != cikti.Aciklama)
        {
            // Eski sınavlar eski metne bağlı kalır; değişiklik yeni sürümdür (yönerge §6, kabul kriteri 3).
            var sonraki = GozdenGecir(db, cikti, aciklama, istek.Kaynak);
            await db.SaveChangesAsync(ct);
            return (await ListeleAsync(dersId, ct)).First(o => o.Id == sonraki.Id);
        }
        cikti.Numara = numara;
        cikti.Aciklama = aciklama;
        cikti.Kaynak = istek.Kaynak;
        await db.SaveChangesAsync(ct);
        return (await ListeleAsync(dersId, ct)).First(o => o.Id == id);
    }

    public async Task SilAsync(Guid dersId, Guid id, CancellationToken ct)
    {
        await YonetilebilirDogrulaAsync(dersId, ct);
        var cikti = await db.OgrenmeCiktilari.FirstOrDefaultAsync(o => o.Id == id && o.DersId == dersId && o.DegistirenId == null, ct)
            ?? throw new BulunamadiHatasi("Kazanım bulunamadı.");
        if (await db.SoruCiktilari.AnyAsync(q => q.OgrenmeCiktiId == id, ct))
            throw new CakismaHatasi("Kazanım sınav sorularına bağlı; önce eşleştirmeleri kaldırın.");

        db.OgrenmeCiktilari.Remove(cikti);
        await db.SaveChangesAsync(ct);
    }

    public async Task<CiktiIceAktarmaSonucDto> DosyaIceAktarAsync(
        Guid dersId, string dosyaAdi, byte[] veri, bool degistirme, CiktiKaynagi kaynak, CancellationToken ct)
    {
        await YonetilebilirDogrulaAsync(dersId, ct);
        string metin;
        try
        {
            metin = cikarici.Cikar(dosyaAdi, veri).Metin;
        }
        catch (NotSupportedException ex)
        {
            throw new HataliIstekHatasi(ex.Message);
        }
        return await IceAktarAsync(dersId, new CiktiIceAktarmaIstegi { Metin = metin, Degistirme = degistirme, Kaynak = kaynak }, ct);
    }

    public async Task<CiktiIceAktarmaSonucDto> IceAktarAsync(Guid dersId, CiktiIceAktarmaIstegi istek, CancellationToken ct)
    {
        await YonetilebilirDogrulaAsync(dersId, ct);
        var ayristirilan = Ayristir(istek.Metin);
        if (ayristirilan.Count == 0)
            throw new HataliIstekHatasi("Metinde kazanım bulunamadı.");
        if (ayristirilan.Count > EnFazlaCiktilar)
            throw new HataliIstekHatasi($"En fazla {EnFazlaCiktilar} kazanım içe aktarılabilir.");
        if (ayristirilan.GroupBy(p => p.Numara).FirstOrDefault(g => g.Count() > 1) is { } kopya)
            throw new HataliIstekHatasi($"{Kod(kopya.Key)} metinde birden fazla kez geçiyor.");

        var mevcut = await db.OgrenmeCiktilari.Where(o => o.DersId == dersId && o.DegistirenId == null).ToListAsync(ct);
        var silinen = 0;
        if (istek.Degistirme)
        {
            var idler = mevcut.Select(o => o.Id).ToList();
            if (await db.SoruCiktilari.AnyAsync(q => idler.Contains(q.OgrenmeCiktiId), ct))
                throw new CakismaHatasi("Mevcut kazanımlar sınav sorularına bağlı; tümü değiştirilemez. Değiştirmeden (güncelleyerek) içe aktarın.");
            db.OgrenmeCiktilari.RemoveRange(mevcut);
            silinen = mevcut.Count;
            await db.SaveChangesAsync(ct);
            mevcut = [];
        }
        else if (mevcut.Select(o => o.Numara).Union(ayristirilan.Select(p => p.Numara)).Count() > EnFazlaCiktilar)
            throw new HataliIstekHatasi($"Bir dersin en fazla {EnFazlaCiktilar} kazanımı olabilir.");

        var numaraya = mevcut.ToDictionary(o => o.Numara);
        int olusturulan = 0, guncellenen = 0;
        foreach (var (numara, aciklama) in ayristirilan)
        {
            if (numaraya.TryGetValue(numara, out var cikti))
            {
                if (cikti.Aciklama != aciklama || cikti.Kaynak != istek.Kaynak)
                    guncellenen++;
                cikti.Aciklama = aciklama;
                cikti.Kaynak = istek.Kaynak;
            }
            else
            {
                db.OgrenmeCiktilari.Add(new OgrenmeCiktisi
                {
                    DersId = dersId, Numara = numara, Aciklama = aciklama, Kaynak = istek.Kaynak
                });
                olusturulan++;
            }
        }
        await db.SaveChangesAsync(ct);
        return new CiktiIceAktarmaSonucDto(olusturulan, guncellenen, silinen, await ListeleAsync(dersId, ct));
    }

    /// <summary>Metni (numara, açıklama) listesine çevirir.</summary>
    public static List<(int Numara, string Aciklama)> Ayristir(string metin)
    {
        var dizeler = metin.Replace("\r", "").Split('\n')
            .Select(l => Madde().Replace(l.Trim(), ""))
            .Where(l => l.Length > 0)
            .ToList();

        var numarali = dizeler.Select(l => Numarali().Match(l)).ToList();
        var sonuc = new List<(int Numara, string Aciklama)>();
        if (numarali.Any(m => m.Success))
        {
            foreach (var (dize, eslestirme) in dizeler.Zip(numarali))
            {
                if (eslestirme.Success)
                    sonuc.Add((int.Parse(eslestirme.Groups["n"].Value), eslestirme.Groups["d"].Value.Trim()));
                else if (sonuc.Count > 0)
                    // Numarasız satır: önceki kazanımın devamı (PDF'te bölünen satırlar).
                    sonuc[^1] = (sonuc[^1].Numara, $"{sonuc[^1].Aciklama} {dize}");
            }
        }
        else
        {
            sonuc.AddRange(dizeler.Select((l, i) => (i + 1, l)));
        }

        return sonuc
            .Select(r => (r.Numara, Aciklama: Bosluk().Replace(r.Aciklama, " ").Trim()))
            .Where(r => r.Aciklama.Length >= 3)
            .Select(r => (r.Numara, r.Aciklama.Length > EnFazlaAciklama ? r.Aciklama[..EnFazlaAciklama] : r.Aciklama))
            .ToList();
    }

    [GeneratedRegex(@"^(?:[-•*▪●]\s*)")]
    private static partial Regex Madde();

    [GeneratedRegex(@"^(?:(?:ÖÇ|ÖK|DÖÇ|LO|K|Kazanım|Öğrenme\s+Çıktısı)\s*-?\s*)?(?<n>\d{1,3})\s*[\.\):\-–]\s*(?<d>\S.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Numarali();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Bosluk();

    private async Task<int> SonrakiNumaraAsync(Guid dersId, CancellationToken ct) =>
        (await db.OgrenmeCiktilari.Where(o => o.DersId == dersId).MaxAsync(o => (int?)o.Numara, ct) ?? 0) + 1;

    private async Task NumaraSerbestDogrulaAsync(Guid dersId, int numara, Guid? harictutmaId, CancellationToken ct)
    {
        if (await db.OgrenmeCiktilari.AnyAsync(o => o.DersId == dersId && o.Numara == numara && o.Id != harictutmaId && o.DegistirenId == null, ct))
            throw new CakismaHatasi($"{Kod(numara)} zaten var.");
    }

    private async Task GorunurDogrulaAsync(Guid dersId, CancellationToken ct)
    {
        var gorunur = await kapsam.GorunurDerslerAsync(ct);
        if (!await gorunur.AnyAsync(c => c.Id == dersId, ct))
            throw new BulunamadiHatasi("Ders bulunamadı.");
    }

    private async Task YonetilebilirDogrulaAsync(Guid dersId, CancellationToken ct)
    {
        await kapsam.SorumluDogrulaAsync(dersId, ct, "Öğrenme çıktılarını yalnızca dersin sorumlu öğretim elemanı değiştirebilir.");
    }
}
