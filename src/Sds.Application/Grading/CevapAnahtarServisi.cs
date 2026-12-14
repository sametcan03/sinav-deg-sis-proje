using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>
/// Kitapçık bazında cevap anahtarı. Taslak ve tamamlanmış sınavda düzenlenir; tamamlanmış sınavda
/// optik veri varsa anahtar değişince sonuçlar otomatik yeniden puanlanır.
/// </summary>
public class CevapAnahtarServisi(IUygulamaDbBaglami db, SinavErisimi erisim, NotlandirmaServisi notlandirma, IGuncelKullanici guncelKullanici)
{
    private const int VarsayilanSecenekSayisi = 5;

    public async Task<List<CevapAnahtarDto>> ListeleAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await erisim.GorunurGetirAsync(sinavId, ct);
        var anahtarlar = await notlandirma.AnahtarlarYukleAsync(sinav, ct);
        var secenekler = await SecenekSiralariAsync(sinavId, ct);
        return anahtarlar.Values.OrderBy(k => k.Kitapcik)
            .Select(k => new CevapAnahtarDto(k.Kitapcik, k.KonumaGoreDogru.ToList(), k.KonumdakiSoru.ToList(),
                SecenekListesi(secenekler, k.Kitapcik, k.KonumaGoreDogru.Count())))
            .ToList();
    }

    public async Task<CevapAnahtarDto> AyarlaAsync(Guid sinavId, string kitapcik, CevapAnahtarIstegi istek, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        DuzenlenebilirDogrula(sinav);
        kitapcik = KitapcikNormallestir(sinav, kitapcik);

        var secenekSayisi = sinav.OptikSablonId is { } sablonId
            ? await db.OptikSablonlar.Where(t => t.Id == sablonId).Select(t => t.SecenekSayisi).FirstAsync(ct)
            : VarsayilanSecenekSayisi;
        var cevaplar = CevaplarNormallestir(sinav, istek.Cevaplar, secenekSayisi);
        // Boş bırakılan soru iptal sayılır ve herkese puanı verilir; hiç şık işaretlenmemiş anahtar
        // herkese tam puan verdiği için kabul edilmez.
        if (cevaplar.Count > 0 && cevaplar.All(a => a.Length == 0))
            throw new HataliIstekHatasi("Cevap anahtarında hiç şık işaretlenmemiş. Her sorunun doğru şıkkını seçin ya da optikten cevap anahtarı satırını seçin; boş bırakılan soru iptal sayılır.");
        var sira = SiraNormallestir(sinav, kitapcik, istek.SoruSirasi);
        // §9 SecenekSiralari null: kayıtlı şık sıraları korunur (anahtar ya da soru sırası kaydı onları silmez); [] siler.
        var secenekIstegi = istek.SecenekSiralari;
        if (secenekIstegi is null && (await SecenekSiralariAsync(sinavId, ct)).TryGetValue(kitapcik, out var kayitli)
            && kayitli.Keys.All(k => k <= cevaplar.Count))
            secenekIstegi = Enumerable.Range(1, cevaplar.Count).Select(n => kayitli.GetValueOrDefault(n, "")).ToList();
        var secenek = SecenekNormallestir(kitapcik, secenekIstegi, cevaplar.Count, secenekSayisi);

        var anahtar = await db.CevapAnahtarlari.Include(k => k.Ogeler)
            .FirstOrDefaultAsync(k => k.SinavId == sinavId && k.Kitapcik == kitapcik, ct);
        if (anahtar is null)
        {
            anahtar = new CevapAnahtari { SinavId = sinavId, Kitapcik = kitapcik };
            db.CevapAnahtarlari.Add(anahtar);
        }

        var ogeler = anahtar.Ogeler.ToDictionary(i => i.Konum);
        for (var konum = 1; konum <= cevaplar.Count; konum++)
        {
            if (!ogeler.TryGetValue(konum, out var oge))
            {
                oge = new CevapAnahtarOgesi { CevapAnahtarId = anahtar.Id, Konum = konum };
                anahtar.Ogeler.Add(oge);
            }
            oge.DogruSecenekler = cevaplar[konum - 1];
        }
        foreach (var ek in anahtar.Ogeler.Where(i => i.Konum > cevaplar.Count).ToList())
            anahtar.Ogeler.Remove(ek);

        // Soru sırası: yalnızca A'dan farklı sıralar saklanır.
        // Aynı anahtarlı satır silinip eklenemeyeceği için satırlar yerinde güncellenir.
        var haritalar = await db.KitapcikSoruHaritalari
            .Where(m => m.SinavId == sinavId && m.Kitapcik == kitapcik)
            .ToDictionaryAsync(m => m.Konum, ct);
        // §9 Şık sırası verildiyse soru sırası aynı olsa da satırlar tutulur.
        var istenen = sira ?? (secenek is not null ? Enumerable.Range(1, cevaplar.Count).ToList() : []);
        for (var konum = 1; konum <= istenen.Count; konum++)
        {
            if (!haritalar.TryGetValue(konum, out var harita))
            {
                harita = new KitapcikSoruHaritasi { SinavId = sinavId, Kitapcik = kitapcik, Konum = konum };
                db.KitapcikSoruHaritalari.Add(harita);
            }
            harita.SoruNumarasi = istenen[konum - 1];
            harita.SecenekSirasi = secenek?[konum - 1] is { Length: > 0 } s ? s : null;
        }
        db.KitapcikSoruHaritalari.RemoveRange(haritalar.Values.Where(m => m.Konum > istenen.Count));

        // 3.5: her kayıt bir sürüm (aynı içerik tekrar kaydedilirse yeni sürüm açılmaz). Şık sırası yoksa içerik
        // eski biçimde kalır ki önceki sürümlerle aynı sayılsın.
        object surumIcerigi = secenek is null ? new { cevaplar, sira } : new { cevaplar, sira, secenek };
        await Surumleme.EkleAsync(db, Surumleme.CevapAnahtari, sinavId, kitapcik, surumIcerigi,
            guncelKullanici.KullaniciId ?? throw new YetkisizHatasi(), ct);
        await db.SaveChangesAsync(ct);
        await GerekenYenidenNotlaAsync(sinav, ct);

        var kaydedilen = (await notlandirma.AnahtarlarYukleAsync(sinav, ct))[kitapcik];
        return new CevapAnahtarDto(kaydedilen.Kitapcik, kaydedilen.KonumaGoreDogru.ToList(), kaydedilen.KonumdakiSoru.ToList(),
            SecenekListesi(await SecenekSiralariAsync(sinavId, ct), kitapcik, kaydedilen.KonumaGoreDogru.Count()));
    }

    public async Task SilAsync(Guid sinavId, string kitapcik, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        DuzenlenebilirDogrula(sinav);
        kitapcik = KitapcikNormallestir(sinav, kitapcik);

        var anahtar = await db.CevapAnahtarlari.FirstOrDefaultAsync(k => k.SinavId == sinavId && k.Kitapcik == kitapcik, ct)
            ?? throw new BulunamadiHatasi("Bu kitapçığın cevap anahtarı yok.");
        db.CevapAnahtarlari.Remove(anahtar);
        db.KitapcikSoruHaritalari.RemoveRange(
            await db.KitapcikSoruHaritalari.Where(m => m.SinavId == sinavId && m.Kitapcik == kitapcik).ToListAsync(ct));
        await Surumleme.EkleAsync(db, Surumleme.CevapAnahtari, sinavId, kitapcik, new { silinen = true },
            guncelKullanici.KullaniciId ?? throw new YetkisizHatasi(), ct);

        await db.SaveChangesAsync(ct);
        await GerekenYenidenNotlaAsync(sinav, ct);
    }

    /// <summary>
    /// 3.5 Eski bir sürüme dönüş: o sürümün cevapları ve soru sırası yeniden kaydedilir (yeni sürüm olarak; eski sürümler
    /// değişmez). Tamamlanmış sınavda sonuçlar yeniden puanlanır. Kilitli/arşivdeki sınavda yapılamaz.
    /// </summary>
    public async Task<CevapAnahtarDto> SurumGeriYukleAsync(Guid sinavId, string kitapcik, int surum, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        DuzenlenebilirDogrula(sinav);
        kitapcik = KitapcikNormallestir(sinav, kitapcik);
        var icerik = System.Text.Json.JsonDocument.Parse(await Surumleme.IcerikAsync(db, Surumleme.CevapAnahtari, sinavId, kitapcik, surum, ct)).RootElement;
        if (icerik.TryGetProperty("silinen", out _))
            throw new HataliIstekHatasi("Bu sürüm anahtarın silinmesidir; geri dönülecek cevap yok.");
        var cevaplar = icerik.GetProperty("cevaplar").EnumerateArray().Select(a => a.GetString() ?? "").ToList();
        var sira = icerik.TryGetProperty("sira", out var o) && o.ValueKind == System.Text.Json.JsonValueKind.Array
            ? o.EnumerateArray().Select(x => x.GetInt32()).ToList() : null;
        var secenek = icerik.TryGetProperty("secenek", out var s) && s.ValueKind == System.Text.Json.JsonValueKind.Array
            ? s.EnumerateArray().Select(x => x.GetString() ?? "").ToList() : null;
        return await AyarlaAsync(sinavId, kitapcik, new CevapAnahtarIstegi { Cevaplar = cevaplar, SoruSirasi = sira, SecenekSiralari = secenek }, ct);
    }

    /// <summary>§9 Kitapçık → konum → şık sırası (yalnız asıl sıradan farklı olanlar).</summary>
    public async Task<Dictionary<string, Dictionary<int, string>>> SecenekSiralariAsync(Guid sinavId, CancellationToken ct) =>
        (await db.KitapcikSoruHaritalari.AsNoTracking()
            .Where(m => m.SinavId == sinavId && m.SecenekSirasi != null)
            .Select(m => new { m.Kitapcik, m.Konum, m.SecenekSirasi })
            .ToListAsync(ct))
        .GroupBy(m => m.Kitapcik)
        .ToDictionary(g => g.Key, g => g.ToDictionary(m => m.Konum, m => m.SecenekSirasi!));

    private static List<string>? SecenekListesi(Dictionary<string, Dictionary<int, string>> hepsi, string kitapcik, int sayi) =>
        hepsi.TryGetValue(kitapcik, out var k)
            ? Enumerable.Range(1, sayi).Select(n => k.GetValueOrDefault(n, "")).ToList()
            : null;

    /// <summary>
    /// §9 Şık sıralarını denetler: her biri boş ya da ilk N harfin (N = şık sayısı) bir permütasyonu olmalı.
    /// Asıl sırayla aynı olanlar boş sayılır; hepsi boşsa null.
    /// </summary>
    private static List<string>? SecenekNormallestir(string kitapcik, List<string>? siralar, int soruSayisi, int secenekSayisi)
    {
        if (siralar is null || siralar.All(string.IsNullOrWhiteSpace))
            return null;
        if (kitapcik == "A")
            throw new HataliIstekHatasi("A kitapçığı asıl sıradır; şık sırası verilmez.");
        if (siralar.Count != soruSayisi)
            throw new HataliIstekHatasi($"Şık sırası her soru için girilmeli ({soruSayisi} soru).");
        var asil = new string(Enumerable.Range(0, secenekSayisi).Select(i => (char)('A' + i)).ToArray());
        var sonuc = new List<string>();
        for (var i = 0; i < siralar.Count; i++)
        {
            var s = (siralar[i] ?? "").Trim().ToUpperInvariant().Replace(" ", "").Replace(",", "");
            if (s.Length == 0 || s == asil)
            {
                sonuc.Add("");
                continue;
            }
            if (s.Length != secenekSayisi || !s.Order().SequenceEqual(asil))
                throw new HataliIstekHatasi($"{i + 1}. sorunun şık sırası {asil} harflerinin her birini bir kez içermeli (ör. {asil[2..3]}{asil[..2]}{asil[3..]}).");
            sonuc.Add(s);
        }
        return sonuc.All(x => x.Length == 0) ? null : sonuc;
    }

    /// <summary>Cevap anahtarının bütün sürümleri (kitapçık, yeniden eskiye).</summary>
    public async Task<List<SurumDto>> SurumlerAsync(Guid sinavId, CancellationToken ct)
    {
        await erisim.GorunurGetirAsync(sinavId, ct);
        return await Surumleme.ListeleAsync(db, Surumleme.CevapAnahtari, sinavId, ct);
    }

    private async Task GerekenYenidenNotlaAsync(Sinav sinav, CancellationToken ct)
    {
        if (sinav.Durum == SinavDurumu.Tamamlanan && await db.OptikKayitlar.AnyAsync(r => r.SinavId == sinav.Id, ct))
            await notlandirma.NotAsync(sinav, ct);
    }

    private static void DuzenlenebilirDogrula(Sinav sinav)
    {
        if (!SinavKurallari.OptikVarMi(sinav))
            throw new HataliIstekHatasi("Cevap anahtarı yalnızca çoktan seçmeli ve karma sınavlarda kullanılır.");
        if (sinav.Durum is not (SinavDurumu.Taslak or SinavDurumu.Tamamlanan))
            throw new CakismaHatasi("Kilitli ya da arşivlenmiş sınavın cevap anahtarı değiştirilemez.");
    }

    private static string KitapcikNormallestir(Sinav sinav, string kitapcik)
    {
        var value = kitapcik.Trim().ToUpperInvariant();
        if (!NotlandirmaServisi.Kitapciklar(sinav).Contains(value))
            throw new HataliIstekHatasi(
                $"Geçersiz kitapçık. Bu sınavın kitapçıkları: {string.Join(", ", NotlandirmaServisi.Kitapciklar(sinav))}.");
        return value;
    }

    private static List<string> CevaplarNormallestir(Sinav sinav, List<string> cevaplar, int secenekSayisi)
    {
        var sayi = SinavKurallari.CoktanSecmeliSayisi(sinav);
        if (cevaplar.Count != sayi)
            throw new HataliIstekHatasi($"Cevap anahtarında {sayi} soru olmalı (gelen: {cevaplar.Count}).");

        var sonSecenek = (char)('A' + secenekSayisi - 1);
        return cevaplar.Select((ham, i) =>
        {
            var harfler = (ham ?? string.Empty).Trim().ToUpperInvariant().Distinct().Order().ToArray();
            if (harfler.Any(c => c < 'A' || c > sonSecenek))
                throw new HataliIstekHatasi($"{i + 1}. sıra: seçenekler A-{sonSecenek} arasında olmalı.");
            if (harfler.Length > 1 && !sinav.CokluDogruIzinVermeSecenekleri)
                throw new HataliIstekHatasi($"{i + 1}. sıra: bu sınavda her sorunun tek doğru cevabı olmalı.");
            return new string(harfler);
        }).ToList();
    }

    /// <summary>A'dan farklı sıra varsa döner; aynı sıra ya da A kitapçığı için null.</summary>
    private static List<int>? SiraNormallestir(Sinav sinav, string kitapcik, List<int>? sira)
    {
        if (sira is null || sira.Count == 0)
            return null;
        if (kitapcik == "A")
            throw new HataliIstekHatasi("A kitapçığı asıl sıradır; soru sırası verilmez.");

        var sayi = SinavKurallari.CoktanSecmeliSayisi(sinav);
        var beklenen = Enumerable.Range(1, sayi);
        if (sira.Count != sayi || !sira.Order().SequenceEqual(beklenen))
            throw new HataliIstekHatasi($"Soru sırası 1'den {sayi}'e kadar her numarayı bir kez içermeli.");

        return sira.SequenceEqual(beklenen) ? null : sira;
    }
}
