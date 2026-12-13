using System.Text.Json.Serialization;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.Outcomes;
using Sds.Application.Reports;
using Sds.Core.Entities;

namespace Sds.Application.Improvements;

/// <summary>Yapay zekânın yapılandırılmış önerisi: eylem, gerekçe, dayandığı çıktı, sorular ve oran.</summary>
/// <param name="RateKind">Belirtilen oranın türü (<see cref="RateKinds"/>); boşsa çıktı başarısı, çıktı yoksa ilk sorunun doğru oranı.</param>
/// <param name="Option">wrongOption türünde oranı verilen şık.</param>
/// <param name="Topic">topicSuccess türünde başarısı verilen konu.</param>
public record AiOnerisi([property: JsonPropertyName("action")] string Islem, [property: JsonPropertyName("rationale")] string Dayanak, [property: JsonPropertyName("outcomeCode")] string? CiktiKodu, [property: JsonPropertyName("questionNumbers")] List<int> SoruNumaralari, [property: JsonPropertyName("citedRate")] decimal? BelirtilenOran, [property: JsonPropertyName("rateKind")] string? OranCesiti = null, [property: JsonPropertyName("option")] string? Secenek = null, [property: JsonPropertyName("topic")] string? Konu = null);

/// <summary>
/// 6.1 Önerinin dayandığı oranın türleri. Yönergedeki örnekler: "aynı yanlış seçeneği işaretleyen öğrenci oranı yüksek soru"
/// (wrongOption), "başarısı düşük konu" (topicSuccess), "başarısı düşük çıktı" (outcomeSuccess).
/// </summary>
public static class OranTurleri
{
    public const string CiktiBasarisi = "outcomeSuccess";
    public const string AltindaEsik = "belowThreshold";
    public const string SoruDogru = "questionCorrect";
    public const string SoruYanlis = "questionWrong";
    public const string SoruBos = "questionBlank";
    public const string YanlisSecenek = "wrongOption";
    public const string KonuBasarisi = "topicSuccess";

    public static readonly string[] Tum = [CiktiBasarisi, AltindaEsik, SoruDogru, SoruYanlis, SoruBos, YanlisSecenek, KonuBasarisi];

    /// <summary>Ekranda gösterilen dayanak: "ÖÇ2 başarısı", "3. soruda B şıkkını seçenler" gibi.</summary>
    public static string? Acikla(string? cesit, string? ayrinti, string? ciktiKodu, IReadOnlyList<int> sorular)
    {
        var q = sorular.Count > 0 ? $"{sorular[0]}. soru" : "soru";
        return cesit switch
        {
            CiktiBasarisi => $"{ciktiKodu} başarısı",
            AltindaEsik => $"{ciktiKodu} eşiğinin altında kalan öğrenci",
            SoruDogru => $"{q} doğru oranı",
            SoruYanlis => $"{q} yanlış oranı",
            SoruBos => $"{q} boş bırakma oranı",
            YanlisSecenek => $"{q}da {ayrinti} şıkkını seçen öğrenci",
            KonuBasarisi => $"{ayrinti} konusu başarısı",
            _ => null
        };
    }
}

public record IyilestirmeDto(Guid Id, string Kaynak, string Durum, string Metin, string? AsilMetin, string? Dayanak,
    string? CiktiKodu, List<int> SoruNumaralari, decimal? BelirtilenOran, decimal? TabanOrani, bool Tutarli,
    string? DogrulamaNotu, string? KararNotu, string? KararVeren, DateTime? KararZamani, string? AiModeli, DateTime OlusturmaZamani,
    string? OranCesiti = null, string? OranAyrintisi = null, string? OranDayanagi = null);

public class IyilestirmeKararIstegi
{
    /// <summary>Accept, Edit ya da Reject.</summary>
    [Required]
    public string Karar { get; init; } = "";

    /// <summary>Düzenlemede yeni metin.</summary>
    [StringLength(2000)]
    public string? Metin { get; init; }

    [StringLength(2000)]
    public string? Not { get; init; }
}

public class KendiDegerlendirmeIstegi
{
    [Required, StringLength(2000, MinimumLength = 5)]
    public string Metin { get; init; } = "";

    [StringLength(2000)]
    public string? Dayanak { get; init; }

    /// <summary>İlgili çıktı (ÖÇ numarası); isteğe bağlı.</summary>
    public int? CiktiNumarasi { get; init; }

    public List<int>? SoruNumaralari { get; init; }
}

/// <summary>
/// 6.1 İyileştirme önerisi akışı (kabul 8). Yapay zekâ önerileri sınav istatistikleriyle doğrulanır (<see cref="Verify"/>):
/// çıktı ve sorular raporda olmalı, belirtilen oran (türüne göre çıktı/konu başarısı, soru doğru/yanlış/boş oranı ya da
/// bir yanlış şıkkı seçenlerin oranı) ölçülen orana ±1 puan yakın olmalı, soru o çıktıya bağlı olmalı; her öneri soru, oran
/// ve çıktıyla gerekçelendirilmeli. Tutarsız ya da gerekçesi eksik öneri işaretlenir ve olduğu gibi kabul edilemez. Öğretim elemanı kabul eder, düzenler, reddeder ya da kendi
/// değerlendirmesini yazar; her karar kişi ve zamanla saklanır.
/// </summary>
public class IyilestirmeServisi(IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, SinavErisimi erisim, RaporServisi raporlar)
{
    public const decimal Tolerans = 1.0m;

    /// <summary>
    /// Öneriyi rapordaki sayılarla karşılaştırır: (tutarlı mı, ölçülen oran, not). Çıktı ve sorular raporda olmalı, soru o
    /// çıktıya bağlı olmalı, belirtilen oran türüne göre ölçülen orana ±1 puan yakın olmalı. Yapay zekâ önerisinde
    /// (<paramref name="requireJustification"/>) yönergenin istediği gibi soru, oran ve (soru bir çıktıya bağlıysa) çıktı
    /// belirtilmiş olmalı; eksikse öneri "gerekçe eksik" sayılır.
    /// </summary>
    public static (bool Tutarli, decimal? Gercek, string? Not) Denetle(SinavRaporDto rapor, AiOnerisi s, bool gerektirmeGerekcesi = true)
    {
        var notlar = new List<string>();
        CiktiIstatistikDto? cikti = null;
        var kod = string.IsNullOrWhiteSpace(s.CiktiKodu) ? null : s.CiktiKodu.Trim();
        if (kod is not null)
        {
            cikti = rapor.Ciktilar.FirstOrDefault(o => string.Equals(o.Kod, kod, StringComparison.OrdinalIgnoreCase));
            if (cikti is null)
                notlar.Add($"{kod} raporda yok.");
        }
        SoruIstatistikDto? ilk = null;
        foreach (var n in s.SoruNumaralari)
        {
            var q = rapor.Sorular.FirstOrDefault(x => x.Numara == n);
            if (q is null)
                notlar.Add($"{n}. soru sınavda yok.");
            else if (q.Iptal)
                notlar.Add($"{n}. soru iptal edildi.");
            else if (cikti is not null && !cikti.SoruNumaralari.Contains(n))
                notlar.Add($"{n}. soru {cikti.Kod} çıktısına bağlı değil.");
            if (n == s.SoruNumaralari[0] && q is { Iptal: false })
                ilk = q;
        }
        if (kod is null && s.SoruNumaralari.Count == 0)
            notlar.Add("Öneri hiçbir çıktı ya da soruya dayanmıyor.");

        var cesit = string.IsNullOrWhiteSpace(s.OranCesiti) ? (cikti is not null ? OranTurleri.CiktiBasarisi : OranTurleri.SoruDogru) : s.OranCesiti.Trim();
        decimal? gercek = null;
        switch (cesit)
        {
            case OranTurleri.CiktiBasarisi:
            case OranTurleri.AltindaEsik:
                if (kod is null)
                    notlar.Add("Çıktı oranı verilmiş ama çıktı belirtilmemiş.");
                else if (cikti is not null)
                    gercek = cesit == OranTurleri.CiktiBasarisi ? cikti.BasariOrani : cikti.EsikOraniAltindaOgrenciler;
                break;
            case OranTurleri.SoruDogru:
                gercek = ilk?.DogruOran;
                break;
            case OranTurleri.SoruYanlis:
                gercek = ilk?.YanlisOran;
                break;
            case OranTurleri.SoruBos:
                gercek = ilk?.BosOran;
                break;
            case OranTurleri.YanlisSecenek:
                var secenek = s.Secenek?.Trim().ToUpperInvariant();
                if (string.IsNullOrEmpty(secenek))
                    notlar.Add("Yanlış şık oranı verilmiş ama şık belirtilmemiş.");
                else if (ilk is not null)
                {
                    if (ilk.SecenekOranlari is { } oranlar && oranlar.TryGetValue(secenek, out var oran))
                        gercek = oran;
                    else if (string.Equals(ilk.EnCokOrtakYanlisSecenek, secenek, StringComparison.OrdinalIgnoreCase))
                        gercek = ilk.EnCokOrtakYanlisOran;
                    else
                        notlar.Add($"{ilk.Numara}. soruda {secenek} şıkkı için ölçüm yok.");
                }
                break;
            case OranTurleri.KonuBasarisi:
                var konu = rapor.Konular.FirstOrDefault(t => string.Equals(t.Konu, s.Konu?.Trim(), StringComparison.OrdinalIgnoreCase));
                if (konu is null)
                    notlar.Add(string.IsNullOrWhiteSpace(s.Konu) ? "Konu oranı verilmiş ama konu belirtilmemiş." : $"{s.Konu} konusu raporda yok.");
                else
                {
                    gercek = konu.BasariOrani;
                    foreach (var n in s.SoruNumaralari.Where(n => !konu.SoruNumaralari.Contains(n)))
                        notlar.Add($"{n}. soru {konu.Konu} konusunda değil.");
                }
                break;
            default:
                notlar.Add($"Oran türü tanınmadı: {cesit}.");
                break;
        }

        if (gerektirmeGerekcesi)
        {
            var eksik = new List<string>();
            if (s.SoruNumaralari.Count == 0)
                eksik.Add("ilgili soru");
            if (s.BelirtilenOran is null)
                eksik.Add("oran");
            if (kod is null && ilk is { CiktiKodlari.Count: > 0 })
                eksik.Add("çıktı (" + string.Join(", ", ilk.CiktiKodlari) + ")");
            if (eksik.Count > 0)
                notlar.Add($"Gerekçe eksik: {string.Join(", ", eksik)} belirtilmemiş.");
        }
        if (s.BelirtilenOran is { } belirtilen)
        {
            if (gercek is null)
                notlar.Add($"Belirtilen %{belirtilen:0.#} oranı karşılaştırılacak ölçüm yok.");
            else if (Math.Abs(belirtilen - gercek.Value) > Tolerans)
                notlar.Add($"Belirtilen oran %{belirtilen:0.#}, ölçülen %{gercek:0.#}.");
        }
        return (notlar.Count == 0, gercek, notlar.Count == 0 ? null : string.Join(" ", notlar));
    }

    /// <summary>Yeni yapay zekâ önerilerini doğrulayıp kaydeder; karara bağlanmamış eski öneriler kaldırılır.</summary>
    internal static async Task AiOnerileriDegistirAsync(IUygulamaDbBaglami db, Sinav sinav, SinavRaporDto rapor, List<AiOnerisi> oneriler,
        string model, Guid kullaniciId, CancellationToken ct)
    {
        db.IyilestirmeIslemleri.RemoveRange(await db.IyilestirmeIslemleri
            .Where(a => a.SinavId == sinav.Id && a.Kaynak == "Ai" && a.Durum == "Proposed").ToListAsync(ct));
        foreach (var s in oneriler)
        {
            var (ok, gercek, not) = Denetle(rapor, s);
            db.IyilestirmeIslemleri.Add(new IyilestirmeIslemi
            {
                SinavId = sinav.Id, DersId = sinav.DersId, Kaynak = "Ai", Durum = "Proposed",
                Metin = Kirp(s.Islem, 2000)!, Dayanak = Kirp(s.Dayanak, 2000), CiktiNumarasi = KodAyristir(s.CiktiKodu),
                SoruNumaralari = string.Join(",", s.SoruNumaralari.Distinct()), BelirtilenOran = s.BelirtilenOran, TabanOrani = gercek,
                OranCesiti = Kirp(string.IsNullOrWhiteSpace(s.OranCesiti) ? null : s.OranCesiti.Trim(), 30),
                OranAyrintisi = Kirp(s.OranCesiti == OranTurleri.YanlisSecenek ? s.Secenek?.Trim().ToUpperInvariant()
                    : s.OranCesiti == OranTurleri.KonuBasarisi ? s.Konu?.Trim() : null, 200),
                Tutarli = ok, DogrulamaNotu = Kirp(not, 1000), AiModeli = model, OlusturanKullaniciId = kullaniciId
            });
        }
    }

    public async Task<List<IyilestirmeDto>> ListeleAsync(Guid sinavId, CancellationToken ct)
    {
        await erisim.GorunurGetirAsync(sinavId, ct);
        return await SorguAsync(db.IyilestirmeIslemleri.Where(a => a.SinavId == sinavId), ct);
    }

    public async Task<IyilestirmeDto> KararVerAsync(Guid sinavId, Guid id, IyilestirmeKararIstegi istek, CancellationToken ct)
    {
        await DuzenlenebilirDogrulaAsync(sinavId, ct);
        var islem = await db.IyilestirmeIslemleri.FirstOrDefaultAsync(a => a.Id == id && a.SinavId == sinavId, ct)
            ?? throw new BulunamadiHatasi("Öneri bulunamadı.");
        if (islem.Kaynak != "Ai")
            throw new HataliIstekHatasi("Kendi değerlendirmeniz için karar verilmez.");
        var not = string.IsNullOrWhiteSpace(istek.Not) ? null : istek.Not.Trim();
        switch (istek.Karar)
        {
            case "Accept":
                if (!islem.Tutarli)
                    throw new HataliIstekHatasi("Sayısal analizle tutarsız öneri olduğu gibi kabul edilemez; düzenleyin ya da reddedin.");
                islem.Durum = "Accepted";
                break;
            case "Edit":
                if (string.IsNullOrWhiteSpace(istek.Metin) || istek.Metin.Trim().Length < 5)
                    throw new HataliIstekHatasi("Düzenlenen öneri metni yazılmalı.", "Text");
                islem.AsilMetin ??= islem.Metin;
                islem.Metin = istek.Metin.Trim();
                islem.Durum = "Edited";
                break;
            case "Reject":
                islem.Durum = "Reddedilen";
                break;
            default:
                throw new HataliIstekHatasi("Karar Accept, Edit ya da Reject olmalı.");
        }
        islem.KararNotu = not;
        islem.KararVerenKullaniciId = guncelKullanici.KullaniciId;
        islem.KararZamani = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return (await SorguAsync(db.IyilestirmeIslemleri.Where(a => a.Id == id), ct)).Single();
    }

    /// <summary>Öğretim elemanının kendi değerlendirmesi; ilgili çıktının o anki başarısı kaydedilir.</summary>
    public async Task<IyilestirmeDto> KendiEkleAsync(Guid sinavId, KendiDegerlendirmeIstegi istek, CancellationToken ct)
    {
        var sinav = await DuzenlenebilirDogrulaAsync(sinavId, ct);
        var rapor = await raporlar.KurAsync(sinavId, ct);
        var oneri = new AiOnerisi(istek.Metin, istek.Dayanak ?? "",
            istek.CiktiNumarasi is { } n ? CiktiServisi.Kod(n) : null, istek.SoruNumaralari ?? [], null);
        var (_, gercek, not) = Denetle(rapor, oneri, gerektirmeGerekcesi: false);
        if (not is not null && (not.Contains("raporda yok") || not.Contains("sınavda yok")))
            throw new HataliIstekHatasi(not);
        var kullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi();
        var islem = new IyilestirmeIslemi
        {
            SinavId = sinavId, DersId = sinav.DersId, Kaynak = "OgretimElemani", Durum = "Own", Metin = istek.Metin.Trim(),
            Dayanak = Kirp(istek.Dayanak, 2000), CiktiNumarasi = istek.CiktiNumarasi,
            SoruNumaralari = string.Join(",", (istek.SoruNumaralari ?? []).Distinct()), TabanOrani = gercek,
            Tutarli = true, OlusturanKullaniciId = kullaniciId, KararVerenKullaniciId = kullaniciId, KararZamani = DateTime.UtcNow
        };
        db.IyilestirmeIslemleri.Add(islem);
        await db.SaveChangesAsync(ct);
        return (await SorguAsync(db.IyilestirmeIslemleri.Where(a => a.Id == islem.Id), ct)).Single();
    }

    private async Task<Sinav> DuzenlenebilirDogrulaAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        if (sinav.Durum == Core.Enums.SinavDurumu.Arsivlenen)
            throw new CakismaHatasi("Arşivlenmiş sınavda değişiklik yapılamaz.");
        return sinav;
    }

    internal async Task<List<IyilestirmeDto>> SorguAsync(IQueryable<IyilestirmeIslemi> sorgu, CancellationToken ct)
    {
        var satirlar = await sorgu.AsNoTracking().OrderBy(a => a.Kaynak).ThenBy(a => a.OlusturmaZamani)
            .GroupJoin(db.Kullanicilar, a => a.KararVerenKullaniciId, u => u.Id, (a, us) => new { a, us })
            .SelectMany(x => x.us.DefaultIfEmpty(), (x, u) => new { x.a, KararVeren = u == null ? null : u.TamAd })
            .ToListAsync(ct);
        return satirlar.Select(r => DtoyaDonustur(r.a, r.KararVeren)).ToList();
    }

    internal static IyilestirmeDto DtoyaDonustur(IyilestirmeIslemi a, string? kararVeren)
    {
        var kod = a.CiktiNumarasi is { } n ? CiktiServisi.Kod(n) : null;
        var sorular = a.SoruNumaralari.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
        var cesit = a.OranCesiti ?? (a.BelirtilenOran is null ? null : kod is not null ? OranTurleri.CiktiBasarisi : OranTurleri.SoruDogru);
        return new(a.Id, a.Kaynak, a.Durum, a.Metin, a.AsilMetin, a.Dayanak, kod, sorular, a.BelirtilenOran, a.TabanOrani,
            a.Tutarli, a.DogrulamaNotu, a.KararNotu, kararVeren, a.KararZamani, a.AiModeli, a.OlusturmaZamani,
            cesit, a.OranAyrintisi, OranTurleri.Acikla(cesit, a.OranAyrintisi, kod, sorular));
    }

    internal static int? KodAyristir(string? kod)
    {
        var rakamlar = new string((kod ?? "").Where(char.IsDigit).ToArray());
        return int.TryParse(rakamlar, out var n) ? n : null;
    }

    private static string? Kirp(string? s, int enFazla) => s is null ? null : s.Length > enFazla ? s[..enFazla] : s;
}
