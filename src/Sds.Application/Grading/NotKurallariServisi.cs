using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>
/// Sürümlü not kuralları (gereksinim 1.5, kabul kriteri 7). Her fakültenin kuralları numaralı sürümlerdir; her dönem
/// bir sürüme bağlıdır. Dekanlık Yönetimi yeni sürümü bir yürürlük dönemiyle yayımlar: o dönem ve sonraki
/// <b>açık</b> dönemler yeni sürüme geçer; kapalı ve arşivdeki dönemler eski sürümde kalır. Raporlar ve harf notları
/// dersin döneminin sürümüyle hesaplanır.
/// </summary>
public class NotKurallariServisi(IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, KurumKapsami kurum, NotlandirmaPolitikasi varsayilanlar)
{
    // ---------- Kullanım: hesaplamalar ----------

    /// <summary>Dersin döneminde geçerli kurallar.</summary>
    public async Task<NotlandirmaPolitikasi> DersIcinAsync(Guid dersId, CancellationToken ct)
    {
        var kurallar = await db.Dersler.AsNoTracking().IgnoreQueryFilters()
            .Where(c => c.Id == dersId)
            .Select(c => c.AkademikDonem.NotlandirmaKuralSeti)
            .FirstOrDefaultAsync(ct);
        return kurallar is null ? varsayilanlar : NotlandirmaPolitikasi.KuralSetindenOlustur(kurallar);
    }

    /// <summary>Fakültenin en son sürümü; hiç sürüm yoksa ayar dosyasının varsayılanlarıyla 1. sürümü oluşturur (kaydetmez).</summary>
    public async Task<NotlandirmaKuralSeti> FakulteninEnSonuAsync(Guid fakulteId, CancellationToken ct)
    {
        var enSon = await db.NotlandirmaKuralKumeleri.Where(r => r.FakulteId == fakulteId)
            .OrderByDescending(r => r.Surum).FirstOrDefaultAsync(ct);
        if (enSon is not null)
            return enSon;

        var ilk = new NotlandirmaKuralSeti { FakulteId = fakulteId, Surum = 1, Not = "İlk sürüm (varsayılan kurallar)" };
        varsayilanlar.Yaz(ilk);
        db.NotlandirmaKuralKumeleri.Add(ilk);
        return ilk;
    }

    // ---------- Dekanlık Yönetimi ----------

    /// <summary>İsteği yapanın fakültesinin sürümleri, yeniden eskiye.</summary>
    public async Task<List<NotlandirmaKuralSetDto>> ListeleAsync(CancellationToken ct)
    {
        var fakulteId = (await kurum.BenAsync(ct)).FakulteId;
        var kumeler = await db.NotlandirmaKuralKumeleri.AsNoTracking()
            .Where(r => r.FakulteId == fakulteId)
            .OrderByDescending(r => r.Surum)
            .ToListAsync(ct);
        var donemler = await db.AkademikDonemler.AsNoTracking()
            .Where(t => t.FakulteId == fakulteId)
            .Select(t => new { t.Id, t.Yil, t.Sezon, t.Durum, t.NotlandirmaKuralSetId })
            .ToListAsync(ct);
        var kullaniciIdler = kumeler.Where(s => s.OlusturanKullaniciId != null).Select(s => s.OlusturanKullaniciId!.Value).ToList();
        var kullanicilar = await db.Kullanicilar.AsNoTracking().Where(u => kullaniciIdler.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.TamAd, ct);

        string Baslik(Guid? id) => donemler.FirstOrDefault(t => t.Id == id) is { } t
            ? $"{t.Yil} {DersKapsami.SezonAdi(t.Sezon)}" : "—";

        return kumeler.Select(s =>
        {
            var politika = NotlandirmaPolitikasi.KuralSetindenOlustur(s);
            return new NotlandirmaKuralSetDto(s.Id, s.Surum, s.Not, s.OlusturmaZamani,
                s.OlusturanKullaniciId is { } u ? kullanicilar.GetValueOrDefault(u) : null,
                s.GecerliDonemId is { } kimden ? Baslik(kimden) : null,
                politika.Araliklar.ToList(), s.GecenHarf, s.GecenPuan, s.EnAzFinalPuani,
                s.VarsayilanVizeAgirligi, s.CiktiZayifEsik, s.CiktiIyiEsik,
                donemler.Where(t => t.NotlandirmaKuralSetId == s.Id)
                    .OrderByDescending(t => t.Yil).ThenByDescending(t => t.Sezon)
                    .Select(t => $"{t.Yil} {DersKapsami.SezonAdi(t.Sezon)} ({DurumAdi(t.Durum)})")
                    .ToList(),
                politika.GecerliVarsayilanPlan.Select(p => new Reports.PlanOgeDto(p.Tur.ToString(), p.Agirlik, p.Sayi, p.GrupIciAgirlik)).ToList(),
                s.GecerliTarih);
        }).ToList();
    }

    /// <summary>Yeni sürüm yayımlar ve yürürlük dönemi ile sonraki açık dönemlere uygular.</summary>
    public async Task<NotlandirmaKuralSetDto> YayinlaAsync(NotKurallariIstegi istek, CancellationToken ct)
    {
        var fakulteId = await kurum.DekanFakultesiGerektirAsync(ct);
        Dogrula(istek);

        var kimden = await db.AkademikDonemler.AsNoTracking().FirstOrDefaultAsync(t => t.Id == istek.KaynakDonemId, ct);
        if (kimden is null || kimden.FakulteId != fakulteId)
            throw new HataliIstekHatasi("Yürürlük dönemi fakültenin dönemlerinden biri olmalı.", nameof(istek.KaynakDonemId));
        if (kimden.Durum != DonemDurumu.Acik)
            throw new HataliIstekHatasi("Yürürlük dönemi açık olmalı; kapalı ve arşivdeki dönemlerin kuralları değişmez.",
                nameof(istek.KaynakDonemId));

        var enSon = await FakulteninEnSonuAsync(fakulteId, ct);
        var surum = new NotlandirmaKuralSeti
        {
            FakulteId = fakulteId,
            Surum = enSon.Surum + 1,
            GecerliDonemId = kimden.Id,
            GecerliTarih = istek.GecerliTarih ?? DateOnly.FromDateTime(DateTime.UtcNow),
            Not = istek.Not.Trim(),
            OlusturanKullaniciId = guncelKullanici.KullaniciId
        };
        new NotlandirmaPolitikasi
        {
            HarfNotlari = istek.HarfNotlari.Select(b => b with { Harf = b.Harf.Trim().ToUpperInvariant() }).ToList(),
            GecenHarf = istek.GecenHarf.Trim().ToUpperInvariant(),
            GecenPuan = istek.GecenPuan,
            EnAzFinalPuani = istek.EnAzFinalPuani,
            VarsayilanVizeAgirligi = istek.VarsayilanVizeAgirligi,
            VarsayilanPlan = istek.VarsayilanPlan is { Count: > 0 } dp ? DegerlendirmePlani.Dogrula(dp.Select(BilesenYap).Select(b => b with { GrupIciAgirlik = null })) : null,
            CiktiZayifEsik = istek.CiktiZayifEsik,
            CiktiIyiEsik = istek.CiktiIyiEsik
        }.Yaz(surum);
        db.NotlandirmaKuralKumeleri.Add(surum);

        var acikDonemler = await db.AkademikDonemler
            .Where(t => t.FakulteId == fakulteId && t.Durum == DonemDurumu.Acik)
            .ToListAsync(ct);
        foreach (var donem in acikDonemler.Where(t => AyniVeyaSonraMi(t, kimden)))
            donem.NotlandirmaKuralSetId = surum.Id;

        await db.SaveChangesAsync(ct);
        return (await ListeleAsync(ct)).First(s => s.Id == surum.Id);
    }

    // ---------- Yardımcılar ----------

    /// <summary>Plan satırı → bileşen; bilinmeyen tür 400.</summary>
    public static DegerlendirmeBileseni BilesenYap(Reports.PlanOgeDto c) =>
        Enum.TryParse<SinavTuru>(c.Tur, true, out var t) && Enum.IsDefined(t)
            ? new DegerlendirmeBileseni(t, c.Agirlik, c.Sayi, c.GrupIciAgirlik)
            : throw new HataliIstekHatasi($"Bilinmeyen bileşen: {c.Tur}.", "plan");

    /// <summary>Dönem sırası: önce akademik yıl, sonra Güz → Bahar → Yaz.</summary>
    public static bool AyniVeyaSonraMi(AkademikDonem donem, AkademikDonem kimden) =>
        string.CompareOrdinal(donem.Yil, kimden.Yil) is var c && (c > 0 || (c == 0 && donem.Sezon >= kimden.Sezon));

    private static void Dogrula(NotKurallariIstegi r)
    {
        var araliklar = r.HarfNotlari;
        if (araliklar.Count is < 2 or > 20)
            throw new HataliIstekHatasi("En az 2, en fazla 20 harf aralığı olmalı.", nameof(r.HarfNotlari));
        var harfler = araliklar.Select(b => b.Harf.Trim().ToUpperInvariant()).ToList();
        if (harfler.Any(l => l.Length is 0 or > 4))
            throw new HataliIstekHatasi("Harf notu 1-4 karakter olmalı.", nameof(r.HarfNotlari));
        if (harfler.Distinct().Count() != harfler.Count)
            throw new HataliIstekHatasi("Aynı harf notu birden fazla kez kullanılamaz.", nameof(r.HarfNotlari));
        if (araliklar.Any(b => b.EnAz is < 0 or > 100) || araliklar.Select(b => b.EnAz).Distinct().Count() != araliklar.Count)
            throw new HataliIstekHatasi("Alt sınırlar 0-100 arasında ve farklı olmalı.", nameof(r.HarfNotlari));
        if (araliklar.All(b => b.EnAz != 0))
            throw new HataliIstekHatasi("En düşük harfin alt sınırı 0 olmalı.", nameof(r.HarfNotlari));
        if (araliklar.Any(b => b.Katsayi is < 0 or > 10))
            throw new HataliIstekHatasi("Katsayılar 0-10 arasında olmalı.", nameof(r.HarfNotlari));
        if (!harfler.Contains(r.GecenHarf.Trim().ToUpperInvariant()))
            throw new HataliIstekHatasi("Geçer harf, harf aralıklarından biri olmalı.", nameof(r.GecenHarf));
        if (r.CiktiZayifEsik >= r.CiktiIyiEsik)
            throw new HataliIstekHatasi("\"Yetersiz\" eşiği \"Yeterli\" eşiğinden küçük olmalı.", nameof(r.CiktiZayifEsik));
    }

    private static string DurumAdi(DonemDurumu s) => s switch
    {
        DonemDurumu.Acik => "Açık",
        DonemDurumu.Kapali => "Kapalı",
        _ => "Arşiv"
    };
}
