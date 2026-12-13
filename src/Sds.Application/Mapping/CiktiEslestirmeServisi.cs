using System.Text.Json.Serialization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.Outcomes;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Mapping;

/// <summary>
/// Soru – öğrenme çıktısı eşleştirmesi. Yapay zeka sınav kağıdını okuyup her soru için konu ve ilgili
/// kazanımları önerir (durum: Suggested). Öğretim üyesi önerileri onaylar ya da düzeltir; reddedilen
/// eşleştirme bir sonraki öneride tekrar eklenmez. Raporlar reddedilmemiş eşleştirmeleri kullanır.
/// </summary>
public class CiktiEslestirmeServisi(
    IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, SinavErisimi erisim, SinavKagitServisi kagitlar, IAiIstemcisi ai)
{
    private const int SoruBasinaEnFazlaCikti = 3;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<SinavEslestirmeDto> GetirAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await erisim.GorunurGetirAsync(sinavId, ct);
        return await YukleAsync(sinav, ct);
    }

    /// <summary>Sınav kağıdını yapay zekaya okutur ve önerileri kaydeder.</summary>
    public async Task<SinavEslestirmeDto> OnerAsync(Guid sinavId, EslestirmeOnermeIstegi istek, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        DuzenlenebilirDogrula(sinav);
        if (!ai.YapilandirildiMi)
            throw new ServisUlasilamazHatasi("Yapay zeka yapılandırılmamış; eşleştirmeyi elle yapabilirsiniz.");

        var kagit = await kagitlar.YukleAsync(sinavId, ct)
            ?? throw new HataliIstekHatasi("Önce sınav kağıdını yükleyin.");
        var ciktilar = await db.OgrenmeCiktilari.AsNoTracking()
            .Where(o => o.DersId == sinav.DersId && o.DegistirenId == null)
            .OrderBy(o => o.Numara)
            .ToListAsync(ct);
        if (ciktilar.Count == 0)
            throw new HataliIstekHatasi("Dersin öğrenme çıktıları girilmemiş.");
        var sorular = await db.SinavSorulari.Where(q => q.SinavId == sinavId).ToDictionaryAsync(q => q.Numara, ct);
        if (sorular.Count == 0)
            throw new HataliIstekHatasi("Sınavın soruları tanımlanmamış.");
        var ders = await db.Dersler.AsNoTracking().Where(c => c.Id == sinav.DersId)
            .Select(c => new { c.Kod, c.Ad }).FirstAsync(ct);

        // 4.3 Kimliksizleştirme, PDF denetimi ve denetim kaydı geçitte.
        var yanit = await new AiGecidi(db, ai, guncelKullanici).TamamlaAsync(AiOzellikleri.CiktiEslestirmesi, sinavId, SistemIstemi,
            metin => IstemKur(ders.Kod, ders.Ad, sinav, sorular.Count, ciktilar, metin),
            SemaKur(ciktilar), kagit, istek.TaranmisOnaylamaBelgesi, ct);

        OneriSonucu sonuc;
        try
        {
            sonuc = JsonSerializer.Deserialize<OneriSonucu>(yanit.Metin, Json)
                ?? throw new JsonException("Boş yanıt");
        }
        catch (JsonException)
        {
            throw new ServisUlasilamazHatasi("Yapay zeka yanıtı beklenen biçimde değil; tekrar deneyin.");
        }

        var koda = ciktilar.ToDictionary(o => CiktiServisi.Kod(o.Numara), StringComparer.OrdinalIgnoreCase);
        var soruIdler = sorular.Values.Select(q => q.Id).ToList();
        var baglantilar = await db.SoruCiktilari
            .Where(l => soruIdler.Contains(l.SinavSoruId))
            .ToDictionaryAsync(l => (l.SinavSoruId, l.OgrenmeCiktiId), ct);
        var koruma = new HashSet<(Guid, Guid)>();
        var aiBirincil = new Dictionary<Guid, Guid>(); // soru → yapay zekânın birincil önerdiği çıktı

        foreach (var oge in sonuc.Sorular)
        {
            if (!sorular.TryGetValue(oge.Numara, out var soru))
                continue;

            if (istek.UzerineYazmaKonulari || soru.Konu is null)
                soru.Konu = Temizle(oge.Konu, 200);
            if (istek.UzerineYazmaKonulari || soru.Metin is null)
                soru.Metin = Temizle(oge.Metin, 4000);

            var secilen = oge.Ciktilar
                .Where(o => koda.ContainsKey(o.Kod))
                .OrderByDescending(o => o.Guven)
                .DistinctBy(o => o.Kod.ToUpperInvariant())
                .Take(SoruBasinaEnFazlaCikti)
                .ToList();
            // 4.2 Birincil/ikincil ilişkiyi yapay zekâ önerir; birden çok "primary" gelirse en güvenlisi, hiç gelmezse en güvenli öneri.
            var birincil = secilen.Where(o => string.Equals(o.Rol, "primary", StringComparison.OrdinalIgnoreCase))
                              .OrderByDescending(o => o.Guven).FirstOrDefault()
                          ?? secilen.FirstOrDefault();
            if (birincil is not null)
                aiBirincil[soru.Id] = koda[birincil.Kod].Id;

            foreach (var oneri in secilen)
            {
                var cikti = koda[oneri.Kod];
                var anahtar = (soru.Id, cikti.Id);
                if (baglantilar.TryGetValue(anahtar, out var baglanti))
                {
                    // Onaylanmış, reddedilmiş ya da elle girilmiş eşleştirmeye dokunulmaz; yalnızca öneri tazelenir.
                    if (baglanti.Durum != BaglantiDurumu.Onerilen)
                        continue;
                }
                else
                {
                    baglanti = new SoruCiktisi
                    {
                        SinavSoruId = soru.Id, OgrenmeCiktiId = cikti.Id,
                        Durum = BaglantiDurumu.Onerilen, Kaynak = BaglantiKaynagi.Ai
                    };
                    db.SoruCiktilari.Add(baglanti);
                    baglantilar[anahtar] = baglanti;
                }
                baglanti.Guven = decimal.Round((decimal)Math.Clamp(oneri.Guven, 0, 1), 3);
                baglanti.Dayanak = Temizle(oneri.Dayanak, 1000);
                baglanti.AiModeli = $"{ai.SaglayiciAdi}:{yanit.Model}".Kisalt(100);
                koruma.Add(anahtar);
            }
        }

        // Birincil ilişki: öğretim elemanının onayladığı/elle seçtiği birincile dokunulmaz; yoksa yapay zekânın önerisi.
        foreach (var grup in baglantilar.Values.Where(l => l.Durum != BaglantiDurumu.Reddedilen
                                                      && !(l.Durum == BaglantiDurumu.Onerilen && l.Kaynak == BaglantiKaynagi.Ai
                                                           && !koruma.Contains((l.SinavSoruId, l.OgrenmeCiktiId))))
                     .GroupBy(l => l.SinavSoruId))
        {
            if (grup.Any(l => l.BirincilMi && l.Durum == BaglantiDurumu.Onayli))
            {
                foreach (var l in grup.Where(l => l.Durum == BaglantiDurumu.Onerilen))
                    l.BirincilMi = false;
                continue;
            }
            var secilen = aiBirincil.TryGetValue(grup.Key, out var p) ? grup.FirstOrDefault(l => l.OgrenmeCiktiId == p) : null;
            secilen ??= grup.OrderByDescending(l => l.BirincilMi).ThenByDescending(l => l.Guven ?? 0).First();
            foreach (var l in grup)
                l.BirincilMi = l == secilen;
        }

        // Yeni öneride yer almayan eski (onaylanmamış) yapay zeka önerileri kaldırılır.
        db.SoruCiktilari.RemoveRange(baglantilar.Values.Where(l =>
            l.Durum == BaglantiDurumu.Onerilen && l.Kaynak == BaglantiKaynagi.Ai
            && !koruma.Contains((l.SinavSoruId, l.OgrenmeCiktiId))));

        await db.SaveChangesAsync(ct);
        return await YukleAsync(sinav, ct);
    }

    /// <summary>Bir sorunun kazanımlarını elle belirler (onaylı). Listede olmayan yapay zeka önerileri reddedilir.</summary>
    public async Task<SinavEslestirmeDto> SoruCiktilariAyarlaAsync(
        Guid sinavId, int numara, SoruCiktilariIstegi istek, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        DuzenlenebilirDogrula(sinav);
        var soru = await db.SinavSorulari.FirstOrDefaultAsync(q => q.SinavId == sinavId && q.Numara == numara, ct)
            ?? throw new BulunamadiHatasi("Soru bulunamadı.");

        var istenen = istek.CiktiIdler.Distinct().ToList();
        var gecerli = await db.OgrenmeCiktilari
            .Where(o => o.DersId == sinav.DersId && o.DegistirenId == null && istenen.Contains(o.Id))
            .Select(o => o.Id)
            .ToListAsync(ct);
        if (gecerli.Count != istenen.Count)
            throw new HataliIstekHatasi("Kazanımlardan biri bu derse ait değil.");
        if (istek.BirincilCiktiId is { } p && !istenen.Contains(p))
            throw new HataliIstekHatasi("Birincil çıktı, sorunun bağlı olduğu çıktılardan biri olmalı.");
        if (istek.Agirliklar is { Count: > 0 } w)
        {
            if (w.Keys.Any(k => !istenen.Contains(k)) || istenen.Any(o => !w.ContainsKey(o)))
                throw new HataliIstekHatasi("Puan payı sorunun her çıktısı için verilmeli.");
            if (w.Values.Any(v => v <= 0 || v > 100) || w.Values.Sum() != 100)
                throw new HataliIstekHatasi($"Puan payları 0'dan büyük olmalı ve toplamı 100 olmalı (şu an {w.Values.Sum():0.##}).");
        }
        var baglantilar = await db.SoruCiktilari.Where(l => l.SinavSoruId == soru.Id).ToListAsync(ct);
        // Birincil seçilmediyse mevcut (öğretim elemanının ya da yapay zekânın önerdiği) birincil korunur.
        var birincil = istek.BirincilCiktiId
                      ?? baglantilar.Where(l => l.BirincilMi && istenen.Contains(l.OgrenmeCiktiId)).Select(l => (Guid?)l.OgrenmeCiktiId).FirstOrDefault()
                      ?? (istenen.Count > 0 ? istenen[0] : null);
        var simdi = DateTime.UtcNow;
        foreach (var ciktiId in istenen)
        {
            var baglanti = baglantilar.FirstOrDefault(l => l.OgrenmeCiktiId == ciktiId);
            if (baglanti is null)
            {
                baglanti = new SoruCiktisi { SinavSoruId = soru.Id, OgrenmeCiktiId = ciktiId, Kaynak = BaglantiKaynagi.Elle };
                db.SoruCiktilari.Add(baglanti);
            }
            Inceleme(baglanti, BaglantiDurumu.Onayli, simdi);
            baglanti.BirincilMi = ciktiId == birincil;
            baglanti.Agirlik = istek.Agirliklar?.GetValueOrDefault(ciktiId) is > 0 and var agirlik ? agirlik : null;
        }
        foreach (var baglanti in baglantilar.Where(l => !istenen.Contains(l.OgrenmeCiktiId)))
        {
            baglanti.BirincilMi = false;
            baglanti.Agirlik = null;
            if (baglanti.Kaynak == BaglantiKaynagi.Ai)
                Inceleme(baglanti, BaglantiDurumu.Reddedilen, simdi); // tekrar önerilmesin diye kayıt tutulur
            else
                db.SoruCiktilari.Remove(baglanti);
        }

        if (istek.Konu is not null)
            soru.Konu = Temizle(istek.Konu, 200);

        await db.SaveChangesAsync(ct);
        return await YukleAsync(sinav, ct);
    }

    /// <summary>
    /// Kazanım × soru tablosunu bütün olarak kaydeder: işaretli bağlar onaylanır, işaretsizler kaldırılır
    /// (yapay zeka önerisiyse reddedilir). Tabloda olmayan sorulara dokunulmaz.
    /// </summary>
    public async Task<SinavEslestirmeDto> MatrisAyarlaAsync(Guid sinavId, Dictionary<int, List<Guid>> matris, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        DuzenlenebilirDogrula(sinav);
        var sorular = await db.SinavSorulari.Where(q => q.SinavId == sinavId).ToDictionaryAsync(q => q.Numara, ct);
        var ciktiIdler = (await db.OgrenmeCiktilari.Where(o => o.DersId == sinav.DersId && o.DegistirenId == null).Select(o => o.Id).ToListAsync(ct)).ToHashSet();
        if (matris.Values.SelectMany(v => v).Any(id => !ciktiIdler.Contains(id)))
            throw new HataliIstekHatasi("Öğrenme çıktılarından biri bu derse ait değil.");

        var soruIdler = matris.Keys.Where(sorular.ContainsKey).Select(n => sorular[n].Id).ToList();
        var baglantilar = (await db.SoruCiktilari.Where(l => soruIdler.Contains(l.SinavSoruId)).ToListAsync(ct))
            .ToLookup(l => l.SinavSoruId);
        var simdi = DateTime.UtcNow;
        foreach (var (numara, istenenListeleme) in matris)
        {
            if (!sorular.TryGetValue(numara, out var soru))
                continue;
            var istenen = istenenListeleme.ToHashSet();
            var mevcut = baglantilar[soru.Id].ToList();
            // Çıktı kümesi değişen soruda eski puan payları geçersizdir (eşit bölünür); birincil kalırsa korunur.
            var once = mevcut.Where(l => l.Durum != BaglantiDurumu.Reddedilen).Select(l => l.OgrenmeCiktiId).ToHashSet();
            if (!once.SetEquals(istenen))
                foreach (var l in mevcut)
                    l.Agirlik = null;
            foreach (var ciktiId in istenen)
            {
                var baglanti = mevcut.FirstOrDefault(l => l.OgrenmeCiktiId == ciktiId);
                if (baglanti is null)
                {
                    baglanti = new SoruCiktisi { SinavSoruId = soru.Id, OgrenmeCiktiId = ciktiId, Kaynak = BaglantiKaynagi.Elle };
                    db.SoruCiktilari.Add(baglanti);
                }
                if (baglanti.Durum != BaglantiDurumu.Onayli)
                    Inceleme(baglanti, BaglantiDurumu.Onayli, simdi);
            }
            foreach (var baglanti in mevcut.Where(l => !istenen.Contains(l.OgrenmeCiktiId)))
            {
                baglanti.BirincilMi = false;
                if (baglanti.Kaynak == BaglantiKaynagi.Ai)
                {
                    if (baglanti.Durum != BaglantiDurumu.Reddedilen)
                        Inceleme(baglanti, BaglantiDurumu.Reddedilen, simdi);
                }
                else
                    db.SoruCiktilari.Remove(baglanti);
            }
            var korunan = mevcut.Where(l => istenen.Contains(l.OgrenmeCiktiId)).ToList();
            if (korunan.Count > 0 && !korunan.Any(l => l.BirincilMi))
                korunan.OrderByDescending(l => l.Guven ?? 0).First().BirincilMi = true;
        }
        await db.SaveChangesAsync(ct);
        return await YukleAsync(sinav, ct);
    }

    /// <summary>
    /// 4.2 Tek bir öneriyi kabul eder (onaylı olur; birincil/ikincil rolü ve gerekçesi korunur) ya da siler (reddedilir,
    /// yeniden önerilmez). Silinen birincilin yerine kalan en güvenli çıktı birincil olur; sorunun puan payları eşitlenir.
    /// </summary>
    public async Task<SinavEslestirmeDto> OneriKararVerAsync(Guid sinavId, int numara, Guid ciktiId, bool kabulEtme, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        DuzenlenebilirDogrula(sinav);
        var soru = await db.SinavSorulari.FirstOrDefaultAsync(q => q.SinavId == sinavId && q.Numara == numara, ct)
            ?? throw new BulunamadiHatasi("Soru bulunamadı.");
        var baglantilar = await db.SoruCiktilari.Where(l => l.SinavSoruId == soru.Id).ToListAsync(ct);
        var baglanti = baglantilar.FirstOrDefault(l => l.OgrenmeCiktiId == ciktiId) ?? throw new BulunamadiHatasi("Öneri bulunamadı.");
        var simdi = DateTime.UtcNow;
        if (kabulEtme)
            Inceleme(baglanti, BaglantiDurumu.Onayli, simdi);
        else
        {
            Inceleme(baglanti, BaglantiDurumu.Reddedilen, simdi);
            var birincilMi = baglanti.BirincilMi;
            baglanti.BirincilMi = false;
            foreach (var l in baglantilar)
                l.Agirlik = null;
            if (birincilMi && baglantilar.Where(l => l.Durum != BaglantiDurumu.Reddedilen).OrderByDescending(l => l.Durum == BaglantiDurumu.Onayli)
                    .ThenByDescending(l => l.Guven ?? 0).FirstOrDefault() is { } sonraki)
                sonraki.BirincilMi = true;
        }
        await db.SaveChangesAsync(ct);
        return await YukleAsync(sinav, ct);
    }

    /// <summary>Sınavın tüm soru–kazanım eşleştirmelerini kaldırır.</summary>
    public async Task TemizleAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        DuzenlenebilirDogrula(sinav);
        db.SoruCiktilari.RemoveRange(await db.SoruCiktilari.Where(l => l.SinavSorusu.SinavId == sinavId).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Bekleyen tüm yapay zeka önerilerini onaylar.</summary>
    public async Task<SinavEslestirmeDto> TumOnaylaAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        DuzenlenebilirDogrula(sinav);
        var bekleyen = await db.SoruCiktilari
            .Where(l => l.SinavSorusu.SinavId == sinavId && l.Durum == BaglantiDurumu.Onerilen)
            .ToListAsync(ct);
        var simdi = DateTime.UtcNow;
        foreach (var baglanti in bekleyen)
            Inceleme(baglanti, BaglantiDurumu.Onayli, simdi);
        await db.SaveChangesAsync(ct);
        return await YukleAsync(sinav, ct);
    }

    // ---------- Yardımcılar ----------

    private void Inceleme(SoruCiktisi baglanti, BaglantiDurumu durum, DateTime simdi)
    {
        baglanti.Durum = durum;
        baglanti.InceleyenKullaniciId = guncelKullanici.KullaniciId;
        baglanti.IncelenmeZamani = simdi;
    }

    private async Task<SinavEslestirmeDto> YukleAsync(Sinav sinav, CancellationToken ct)
    {
        var sorular = await db.SinavSorulari.AsNoTracking()
            .Where(q => q.SinavId == sinav.Id)
            .OrderBy(q => q.Numara)
            .Select(q => new { q.Id, q.Numara, q.Metin, q.Konu, q.EnFazlaSkorlar })
            .ToListAsync(ct);
        var baglantilar = (await db.SoruCiktilari.AsNoTracking()
                .Where(l => l.SinavSorusu.SinavId == sinav.Id)
                .Select(l => new
                {
                    l.SinavSoruId, l.OgrenmeCiktiId, l.OgrenmeCiktisi.Numara, l.OgrenmeCiktisi.Aciklama,
                    l.Durum, l.Kaynak, l.Guven, l.Dayanak, l.AiModeli, l.BirincilMi, l.Agirlik
                })
                .ToListAsync(ct))
            .ToLookup(l => l.SinavSoruId);
        var kagit = await db.SinavDosyalari.AsNoTracking()
            .Where(f => f.SinavId == sinav.Id && f.Cesit == DosyaCesiti.SinavKagidi)
            .Select(f => f.AsilDosyaAdi)
            .FirstOrDefaultAsync(ct);

        var dtolar = sorular.Select(q =>
        {
            var aktif = baglantilar[q.Id].Where(l => l.Durum != BaglantiDurumu.Reddedilen).ToList();
            var paylar = CiktiPaylari.Icin(aktif.Select(l => (l.OgrenmeCiktiId, l.Agirlik)).ToList());
            return new SoruEslestirmeDto(q.Numara, q.Metin, q.Konu, q.EnFazlaSkorlar,
                baglantilar[q.Id].OrderByDescending(l => l.BirincilMi).ThenBy(l => l.Numara).Select(l => new CiktiBaglantiDto(
                    l.OgrenmeCiktiId, l.Numara, CiktiServisi.Kod(l.Numara), l.Aciklama,
                    l.Durum.ToString(), l.Kaynak.ToString(), l.Guven, l.Dayanak, l.AiModeli,
                    l.BirincilMi, decimal.Round(paylar.GetValueOrDefault(l.OgrenmeCiktiId) * 100, 1))).ToList());
        }).ToList();

        var tum = dtolar.SelectMany(d => d.Ciktilar).ToList();
        return new SinavEslestirmeDto(sinav.Id, kagit is not null, kagit, ai.YapilandirildiMi,
            tum.Count(l => l.Durum == nameof(BaglantiDurumu.Onerilen)),
            tum.Count(l => l.Durum == nameof(BaglantiDurumu.Onayli)),
            dtolar.Count(d => d.Ciktilar.All(l => l.Durum == nameof(BaglantiDurumu.Reddedilen))),
            dtolar);
    }

    private static void DuzenlenebilirDogrula(Sinav sinav)
    {
        if (sinav.Durum == SinavDurumu.Arsivlenen)
            throw new CakismaHatasi("Arşivlenmiş sınavda değişiklik yapılamaz.");
    }

    private static string? Temizle(string? value, int enFazla)
    {
        var metin = value?.Trim();
        if (string.IsNullOrEmpty(metin))
            return null;
        return metin.Length > enFazla ? metin[..enFazla] : metin;
    }

    // ---------- Yapay zeka isteği ----------

    private const string SistemIstemi =
        """
        Sen bir üniversitede ölçme ve değerlendirme uzmanısın. Bir sınav kağıdındaki soruları dersin
        öğrenme çıktılarıyla (kazanımlarıyla) eşleştiriyorsun. Bu eşleştirme, öğrencilerin hangi
        kazanımlarda eksik kaldığını raporlamak için kullanılacak; bu yüzden her soru için sorunun
        gerçekten ölçtüğü kazanımı seç, yalnızca konu benzerliğine bakma. Bir soru birden fazla
        kazanımı ölçebilir; en ilgili olanları (en fazla üç) ver. Hiçbir kazanıma uymuyorsa liste boş kalsın.
        Tüm metinleri Türkçe yaz.
        """;

    private static string IstemKur(
        string dersKodu, string dersAdi, Sinav sinav, int soruSayisi, List<OgrenmeCiktisi> ciktilar, string? kagitMetni)
    {
        var istem = new StringBuilder();
        istem.AppendLine($"Ders: {dersKodu} - {dersAdi}");
        istem.AppendLine($"Sınav: {sinav.Ad} ({sinav.Bicim switch { SinavBicimi.CokluSecim => "çoktan seçmeli", SinavBicimi.Karma => "karma", _ => "klasik" }}), soru sayısı: {soruSayisi}");
        istem.AppendLine();
        istem.AppendLine("Dersin öğrenme çıktıları:");
        foreach (var o in ciktilar)
            istem.AppendLine($"- {CiktiServisi.Kod(o.Numara)}: {o.Aciklama}");
        istem.AppendLine();
        if (kagitMetni is not null)
        {
            istem.AppendLine("<sinav_kagidi>");
            istem.AppendLine(kagitMetni);
            istem.AppendLine("</sinav_kagidi>");
            istem.AppendLine();
        }
        istem.AppendLine(
            $"""
            Sınav kağıdındaki 1'den {soruSayisi}'e kadar her soru için (kitapçık varsa A kitapçığının numarası):
            - number: soru numarası
            - text: sorunun kısa metni (en fazla 300 karakter; formüller düz metin)
            - topic: sorunun konusu, kısa bir başlık (en fazla 80 karakter, ör. "Koşullu olasılık")
            - outcomes: ölçtüğü kazanımlar; code yukarıdaki kodlardan biri, confidence 0-1 arası güven,
              rationale tek cümlelik gerekçe, role "primary" (sorunun asıl ölçtüğü çıktı; soru başına tam bir tane)
              ya da "secondary" (ikincil olarak ölçtüğü çıktı). Örnek: S3 → ÖÇ2 primary, ÖÇ3 secondary.
            Kağıtta bulunamayan soru numarası için text ve topic boş, outcomes boş liste olsun.
            """);
        return istem.ToString();
    }

    private static string SemaKur(List<OgrenmeCiktisi> ciktilar)
    {
        var kodlar = ciktilar.Select(o => CiktiServisi.Kod(o.Numara)).ToArray();
        var sema = new
        {
            type = "object",
            additionalProperties = false,
            required = new[] { "questions" },
            properties = new
            {
                questions = new
                {
                    type = "array",
                    items = new
                    {
                        type = "object",
                        additionalProperties = false,
                        required = new[] { "number", "text", "topic", "outcomes" },
                        properties = new
                        {
                            number = new { type = "integer" },
                            text = new { type = "string" },
                            topic = new { type = "string" },
                            outcomes = new
                            {
                                type = "array",
                                items = new
                                {
                                    type = "object",
                                    additionalProperties = false,
                                    required = new[] { "code", "confidence", "rationale", "role" },
                                    properties = new
                                    {
                                        code = new { type = "string", @enum = kodlar },
                                        confidence = new { type = "number" },
                                        rationale = new { type = "string" },
                                        role = new { type = "string", @enum = new[] { "primary", "secondary" } }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        };
        return JsonSerializer.Serialize(sema);
    }

    private record OneriSonucu([property: JsonPropertyName("questions")] List<SoruOnerisi> Sorular);

    private record SoruOnerisi([property: JsonPropertyName("number")] int Numara, [property: JsonPropertyName("text")] string? Metin, [property: JsonPropertyName("topic")] string? Konu, [property: JsonPropertyName("outcomes")] List<CiktiOnerisi> Ciktilar);

    private record CiktiOnerisi([property: JsonPropertyName("code")] string Kod, [property: JsonPropertyName("confidence")] double Guven, [property: JsonPropertyName("rationale")] string? Dayanak, [property: JsonPropertyName("role")] string? Rol = null);
}
