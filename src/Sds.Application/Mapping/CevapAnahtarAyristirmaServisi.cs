using System.Text.Json.Serialization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Mapping;

/// <param name="Answer">Doğru şık (A, B, ...); okunamadıysa null.</param>
/// <param name="Points">Soru puanı; kağıtta yoksa null (dinamik dağıtımda gerekmez).</param>
/// <param name="Issues">Bu sorudaki okunamayan kısımlar (öğretim elemanı düzeltmeli).</param>
/// <param name="Media">Soruda korunan özel içerik: Görsel, Tablo, Denklem, Kod (metinde [Görsel: ...], LaTeX, kod bloğu, Markdown tablo).</param>
public record TaslakSoruDto(int Numara, string? Metin, List<string> Secenekler, string? Cevap, decimal? Skorlar, List<string> Sorunlar,
    List<string>? Medya = null);

/// <param name="Status">Draft (onay bekliyor) ya da Approved (anahtar olarak kaydedildi).</param>
/// <param name="Source">Ai (yapay zekâ ayrıştırdı) ya da Edited (öğretim elemanı düzeltti).</param>
/// <param name="Model">Ayrıştıran yapay zekâ modeli ve sürümü (yönerge: kullanılan model kaydedilir).</param>
/// <param name="KeyVersion">Onaylanınca yazılan cevap anahtarı sürümü (A kitapçığı).</param>
public record CevapAnahtarTaslakDto(Guid SinavId, int Surum, string Durum, string Kaynak, List<TaslakSoruDto> Sorular,
    List<string> Uyarilar, string Olusturan, DateTime OlusturmaZamani, string? Model = null, int? AnahtarSurumu = null);

public class TaslakSoruDuzenlemesi
{
    public int Numara { get; init; }
    public string? Cevap { get; init; }
    public decimal? Skorlar { get; init; }
    public string? Metin { get; init; }

    /// <summary>Şıkların düzeltilmiş metinleri (A'dan sırayla); verilmezse değişmez.</summary>
    public List<string>? Secenekler { get; init; }
}

public class CevapAnahtarTaslakIstegi
{
    public List<TaslakSoruDuzenlemesi> Sorular { get; init; } = [];
}

/// <summary>
/// 4.1 Soru dosyasından cevap anahtarı ayrıştırma (kabul kriteri 5). Yapay zekâ sınav kağıdından soru numarası, metin,
/// şıklar, doğru cevap ve puanı çıkarır; okunamayan kısım boş bırakılıp soruda bildirilir. Sonuç bir taslaktır ve puanlamayı
/// etkilemez. Öğretim elemanı yanlış ayrıştırılanı düzeltir (her düzeltme yeni taslak sürümü), eksik kalmayınca onaylar;
/// anahtar ancak onayla kesinleşir (A kitapçığı). Taslak geçmişi <c>surum_kayitlari</c>'nda saklanır.
/// </summary>
public class CevapAnahtarAyristirmaServisi(
    IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, SinavErisimi erisim, SinavKagitServisi kagitlar, IAiIstemcisi ai, CevapAnahtarServisi anahtarlar)
{
    public const string TaslakCesiti = "AnswerKeyDraft";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public const string MedyaResimi = "Görsel", MedyaTablosu = "Tablo", MedyaDenklemi = "Denklem", MedyaKodu = "Kod";
    private static readonly string[] MedyaTurleri = [MedyaResimi, MedyaTablosu, MedyaDenklemi, MedyaKodu];

    /// <param name="Notes">Ayrıştırmanın genel notları (ör. kağıtta beklenmeyen soru numarası; uydurulmuş olabilir, alınmadı).</param>
    private record Taslak(string Durum, string Kaynak, List<TaslakSoruDto> Sorular, string? Model = null,
        List<string>? Notlar = null, int? AnahtarSurumu = null);

    public async Task<CevapAnahtarTaslakDto?> GetirAsync(Guid sinavId, CancellationToken ct)
    {
        await erisim.GorunurGetirAsync(sinavId, ct);
        return await EnSonAsync(sinavId, ct);
    }

    public Task<CevapAnahtarTaslakDto> AyristirAsync(Guid sinavId, CancellationToken ct) => AyristirAsync(sinavId, false, ct);

    /// <param name="confirmScannedDocument">4.3 Taranmış PDF'in kişisel veri içermediği onayı.</param>
    public async Task<CevapAnahtarTaslakDto> AyristirAsync(Guid sinavId, bool taranmisOnaylamaBelgesi, CancellationToken ct)
    {
        var sinav = await YukleAsync(sinavId, ct);
        if (!ai.YapilandirildiMi)
            throw new ServisUlasilamazHatasi("Yapay zeka yapılandırılmamış; cevap anahtarını elle girebilirsiniz.");
        var kagit = await kagitlar.YukleAsync(sinavId, ct) ?? throw new HataliIstekHatasi("Önce soru dosyasını (sınav kağıdı) yükleyin.");
        var sayi = SinavKurallari.CoktanSecmeliSayisi(sinav);
        var secenekSayisi = await SecenekSayisiAsync(sinav, ct);
        // 4.3 Kimliksizleştirme, PDF denetimi ve denetim kaydı geçitte.
        var yanit = await new AiGecidi(db, ai, guncelKullanici).TamamlaAsync(AiOzellikleri.CevapAnahtarAyristirmasi, sinavId, SistemIstemi,
            metin => IstemKur(sinav, sayi, secenekSayisi, metin), Sema, kagit, taranmisOnaylamaBelgesi, ct);

        AyristirilanSonuc ayristirilan;
        try
        {
            ayristirilan = JsonSerializer.Deserialize<AyristirilanSonuc>(yanit.Metin, Json) ?? throw new JsonException("Boş yanıt");
        }
        catch (JsonException)
        {
            throw new ServisUlasilamazHatasi("Yapay zeka yanıtı beklenen biçimde değil; tekrar deneyin.");
        }

        // Uydurma önlemi: 1..k dışındaki numaralar ve tekrarlar alınmaz, bildirilir.
        var notlar = new List<string>();
        var dis = ayristirilan.Sorular.Select(q => q.Numara).Where(n => n < 1 || n > sayi).Distinct().Order().ToList();
        if (dis.Count > 0)
            notlar.Add($"Yapay zekâ sınavda olmayan soru numaraları döndürdü ({string.Join(", ", dis)}); alınmadı.");
        var tekrarlanan = ayristirilan.Sorular.GroupBy(q => q.Numara).Where(g => g.Count() > 1).Select(g => g.Key).Order().ToList();
        if (tekrarlanan.Count > 0)
            notlar.Add($"Aynı numara birden çok kez döndü ({string.Join(", ", tekrarlanan)}); ilki alındı.");

        var numaraya = ayristirilan.Sorular.GroupBy(q => q.Numara).ToDictionary(g => g.Key, g => g.First());
        var sorular = Enumerable.Range(1, sayi).Select(n => numaraya.TryGetValue(n, out var q)
            ? KontrolEt(sinav, secenekSayisi, n, Temizle(q.Metin, 4000), q.Secenekler.Select(o => o.Trim()).Where(o => o.Length > 0).ToList(),
                q.Cevap, q.Skorlar, q.Medya)
            : KontrolEt(sinav, secenekSayisi, n, null, [], null, null)).ToList();
        return await KaydetAsync(sinav, new Taslak("Taslak", "Ai", sorular, $"{ai.SaglayiciAdi}:{yanit.Model}".Kisalt(100), notlar), ct);
    }

    /// <summary>Öğretim elemanının düzeltmesi: verilen soruların cevabı, puanı ve metni değişir; yeni taslak sürümü.</summary>
    public async Task<CevapAnahtarTaslakDto> GuncelleAsync(Guid sinavId, CevapAnahtarTaslakIstegi istek, CancellationToken ct)
    {
        var sinav = await YukleAsync(sinavId, ct);
        var guncel = await EnSonTaslakAsync(sinavId, ct) ?? throw new BulunamadiHatasi("Önce soru dosyasını ayrıştırın.");
        var secenekSayisi = await SecenekSayisiAsync(sinav, ct);
        var duzenlemeler = istek.Sorular.ToDictionary(q => q.Numara);
        if (duzenlemeler.Keys.Any(n => guncel.Sorular.All(q => q.Numara != n)))
            throw new HataliIstekHatasi("Taslakta olmayan soru numarası.");
        var sorular = guncel.Sorular.Select(q => duzenlemeler.TryGetValue(q.Numara, out var e)
            ? KontrolEt(sinav, secenekSayisi, q.Numara, e.Metin is null ? q.Metin : Temizle(e.Metin, 4000),
                e.Secenekler is null ? q.Secenekler : e.Secenekler.Select(o => o.Trim()).Where(o => o.Length > 0).ToList(),
                e.Cevap, e.Skorlar ?? q.Skorlar, q.Medya)
            : q).ToList();
        return await KaydetAsync(sinav, guncel with { Durum = "Taslak", Kaynak = "Edited", Sorular = sorular }, ct);
    }

    /// <summary>Taslağı onaylar: eksik cevap kalmadıysa A kitapçığının cevap anahtarı olarak kaydedilir.</summary>
    public async Task<CevapAnahtarTaslakDto> OnaylaAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await YukleAsync(sinavId, ct);
        var taslak = await EnSonTaslakAsync(sinavId, ct) ?? throw new BulunamadiHatasi("Onaylanacak taslak yok.");
        if (taslak.Durum == "Onayli")
            throw new CakismaHatasi("Bu taslak zaten onaylandı.");
        var eksik = taslak.Sorular.Where(q => q.Cevap is null).Select(q => q.Numara).ToList();
        if (eksik.Count > 0)
            throw new HataliIstekHatasi($"Cevabı okunamayan sorular doldurulmadan onaylanamaz: {string.Join(", ", eksik)}.");
        if (taslak.Sorular.Count != SinavKurallari.CoktanSecmeliSayisi(sinav))
            throw new CakismaHatasi(
                $"Taslak {taslak.Sorular.Count} soru için; sınavın çoktan seçmeli soru sayısı {SinavKurallari.CoktanSecmeliSayisi(sinav)}. Soru dosyasını yeniden ayrıştırın.");
        if (!sinav.SkorlarDagitmaDinamik && taslak.Sorular.Any(q => q.Skorlar is null))
            throw new HataliIstekHatasi("Sabit puanlı sınavda her sorunun puanı girilmeli.");
        if (!sinav.SkorlarDagitmaDinamik)
        {
            // Taslaktaki puanlar + (karmada) açık uçlu soruların puanları sınavın toplam puanını tutmalı.
            var digerleri = await db.SinavSorulari.Where(q => q.SinavId == sinavId && q.Numara > taslak.Sorular.Count).SumAsync(q => q.EnFazlaSkorlar, ct);
            var toplam = taslak.Sorular.Sum(q => q.Skorlar!.Value) + digerleri;
            if (toplam != sinav.EnFazlaPuan)
                throw new HataliIstekHatasi($"Soru puanlarının toplamı {toplam:0.##}; sınavın toplam puanı {sinav.EnFazlaPuan:0.##} olmalı.");
        }

        // Soru metinleri ve (sabit puanlıda) puanlar sınava aktarılır.
        var sorular = await db.SinavSorulari.Where(q => q.SinavId == sinavId).ToDictionaryAsync(q => q.Numara, ct);
        foreach (var q in taslak.Sorular)
        {
            if (!sorular.TryGetValue(q.Numara, out var soru))
                continue;
            if (soru.Metin is null && q.Metin is not null)
                soru.Metin = q.Metin;
            if (!sinav.SkorlarDagitmaDinamik && q.Skorlar is { } p)
                soru.EnFazlaSkorlar = p;
        }
        await db.SaveChangesAsync(ct);
        await anahtarlar.AyarlaAsync(sinavId, "A", new CevapAnahtarIstegi { Cevaplar = taslak.Sorular.Select(q => q.Cevap!).ToList() }, ct);
        var anahtarSurumu = (await Surumleme.EnSonAsync(db, Surumleme.CevapAnahtari, sinavId, ct)).GetValueOrDefault("A");
        return await KaydetAsync(sinav, taslak with { Durum = "Onayli", AnahtarSurumu = anahtarSurumu == 0 ? null : anahtarSurumu }, ct);
    }

    // ---------- Yardımcılar ----------

    private async Task<Sinav> YukleAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        if (!SinavKurallari.OptikVarMi(sinav))
            throw new HataliIstekHatasi("Cevap anahtarı yalnızca çoktan seçmeli ve karma sınavlarda ayrıştırılır.");
        SinavKurallari.NotlanabilirDogrula(sinav);
        return sinav;
    }

    private async Task<int> SecenekSayisiAsync(Sinav sinav, CancellationToken ct) =>
        sinav.OptikSablonId is { } id ? await db.OptikSablonlar.Where(t => t.Id == id).Select(t => t.SecenekSayisi).FirstAsync(ct) : 5;

    /// <summary>Bir soruyu denetler: geçersiz cevap boşaltılır, okunamayan kısımlar soruya yazılır.</summary>
    public static TaslakSoruDto KontrolEt(Sinav sinav, int secenekSayisi, int numara, string? metin, List<string> secenekler, string? cevap, decimal? skorlar,
        IEnumerable<string>? medya = null)
    {
        var turler = (medya ?? []).Select(m => MedyaTurleri.FirstOrDefault(k => string.Equals(k, m?.Trim(), StringComparison.OrdinalIgnoreCase)))
            .Where(m => m is not null).Select(m => m!).Distinct().ToList();
        var sorunlar = new List<string>();
        var son = (char)('A' + secenekSayisi - 1);
        var a = cevap?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(a) || a.Length != 1 || a[0] < 'A' || a[0] > son)
        {
            sorunlar.Add(string.IsNullOrEmpty(a) ? "Doğru cevap okunamadı." : $"Okunan cevap geçersiz ({cevap}); A–{son} olmalı.");
            a = null;
        }
        if (metin is null)
            sorunlar.Add("Soru metni bulunamadı.");
        if (secenekler.Count > 0 && secenekler.Count < secenekSayisi)
            sorunlar.Add($"Şıklar eksik okundu ({secenekler.Count}/{secenekSayisi}).");
        if (skorlar is <= 0)
            skorlar = null;
        if (skorlar is null && !sinav.SkorlarDagitmaDinamik)
            sorunlar.Add("Puan okunamadı.");
        if (secenekler.Count > secenekSayisi)
            sorunlar.Add($"{secenekler.Count} şık okundu; optik formda {secenekSayisi} şık var.");
        if (turler.Contains(MedyaResimi))
            sorunlar.Add("Soruda görsel var; metinde yalnız açıklaması bulunur, kâğıtla karşılaştırın.");
        return new TaslakSoruDto(numara, metin, secenekler, a, skorlar, sorunlar, turler.Count == 0 ? null : turler);
    }

    private async Task<CevapAnahtarTaslakDto> KaydetAsync(Sinav sinav, Taslak taslak, CancellationToken ct)
    {
        var kullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi();
        var son = await db.SurumAnliklari.Where(v => v.Cesit == TaslakCesiti && v.SahipId == sinav.Id)
            .MaxAsync(v => (int?)v.Surum, ct) ?? 0;
        db.SurumAnliklari.Add(new SurumAnligi
        {
            Cesit = TaslakCesiti, SahipId = sinav.Id, Etiket = "A", Surum = son + 1, Icerik = JsonSerializer.Serialize(taslak, Json),
            OlusturanKullaniciId = kullaniciId
        });
        await db.SaveChangesAsync(ct);
        return (await EnSonAsync(sinav.Id, ct))!;
    }

    private async Task<Taslak?> EnSonTaslakAsync(Guid sinavId, CancellationToken ct)
    {
        var icerik = await db.SurumAnliklari.AsNoTracking().Where(v => v.Cesit == TaslakCesiti && v.SahipId == sinavId)
            .OrderByDescending(v => v.Surum).Select(v => v.Icerik).FirstOrDefaultAsync(ct);
        return icerik is null ? null : JsonSerializer.Deserialize<Taslak>(icerik, Json);
    }

    private async Task<CevapAnahtarTaslakDto?> EnSonAsync(Guid sinavId, CancellationToken ct)
    {
        var v = await db.SurumAnliklari.AsNoTracking().Where(v => v.Cesit == TaslakCesiti && v.SahipId == sinavId)
            .OrderByDescending(v => v.Surum)
            .Join(db.Kullanicilar, v => v.OlusturanKullaniciId, u => u.Id, (v, u) => new { v.Surum, v.Icerik, v.OlusturmaZamani, u.TamAd })
            .FirstOrDefaultAsync(ct);
        if (v is null)
            return null;
        var d = JsonSerializer.Deserialize<Taslak>(v.Icerik, Json)!;
        var okunamayan = d.Sorular.Count(q => q.Sorunlar.Count > 0);
        var uyarilar = okunamayan == 0 ? new List<string>()
            : [$"{okunamayan} soruda okunamayan kısım var ({string.Join(", ", d.Sorular.Where(q => q.Sorunlar.Count > 0).Select(q => q.Numara))}); onaylamadan önce kontrol edin."];
        uyarilar.AddRange(d.Notlar ?? []);
        return new CevapAnahtarTaslakDto(sinavId, v.Surum, d.Durum, d.Kaynak, d.Sorular, uyarilar, v.TamAd, v.OlusturmaZamani, d.Model, d.AnahtarSurumu);
    }

    private static string? Temizle(string? value, int enFazla)
    {
        var metin = value?.Trim();
        return string.IsNullOrEmpty(metin) ? null : metin.Length > enFazla ? metin[..enFazla] : metin;
    }

    // ---------- Yapay zekâ isteği ----------

    private const string SistemIstemi =
        """
        Sen bir sınav kağıdından cevap anahtarı çıkaran dikkatli bir asistansın. Yalnızca kağıtta açıkça yazanı aktar;
        tahmin etme. Doğru cevap kağıtta işaretli ya da yazılı değilse answer boş bırak; puan yazmıyorsa points 0 olsun.
        Kağıtta bulamadığın soru numarasını listeye koyma. Metinleri Türkçe ve kağıttaki gibi yaz.
        Özel içeriği mümkün olduğunca koru: denklemleri LaTeX ile ($...$), kodu ``` blokları içinde, tabloları Markdown
        tablo olarak yaz; görseli yazamazsın, yerine [Görsel: kısa açıklama] koy. Sorudaki bu içerik türlerini media
        alanında belirt (Görsel, Tablo, Denklem, Kod).
        """;

    private static string IstemKur(Sinav sinav, int sayi, int secenekSayisi, string? kagitMetni)
    {
        var istem = new StringBuilder();
        istem.AppendLine($"Sınav: {sinav.Ad}, çoktan seçmeli soru sayısı: {sayi}, şık sayısı: {secenekSayisi}");
        if (kagitMetni is not null)
        {
            istem.AppendLine("<soru_dosyasi>");
            istem.AppendLine(kagitMetni);
            istem.AppendLine("</soru_dosyasi>");
        }
        istem.AppendLine(
            $"""
            1'den {sayi}'e kadar her çoktan seçmeli soru için:
            - number: soru numarası
            - text: soru kökü (şıklar hariç)
            - options: şıkların metinleri, A'dan başlayarak sırayla
            - answer: doğru şıkkın harfi (A–{(char)('A' + secenekSayisi - 1)}); kağıtta yoksa boş metin
            - points: kağıtta yazan puan; yoksa 0
            - media: soruda bulunan özel içerik türleri (Görsel, Tablo, Denklem, Kod); yoksa boş liste
            """);
        return istem.ToString();
    }

    private static readonly string Sema = JsonSerializer.Serialize(new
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
                    required = new[] { "number", "text", "options", "answer", "points", "media" },
                    properties = new
                    {
                        number = new { type = "integer" },
                        text = new { type = "string" },
                        options = new { type = "array", items = new { type = "string" } },
                        answer = new { type = "string" },
                        points = new { type = "number" },
                        media = new { type = "array", items = new { type = "string", @enum = MedyaTurleri } }
                    }
                }
            }
        }
    });

    private record AyristirilanSonuc([property: JsonPropertyName("questions")] List<AyristirilanSoru> Sorular);

    private record AyristirilanSoru([property: JsonPropertyName("number")] int Numara, [property: JsonPropertyName("text")] string? Metin, [property: JsonPropertyName("options")] List<string> Secenekler, [property: JsonPropertyName("answer")] string? Cevap, [property: JsonPropertyName("points")] decimal? Skorlar, [property: JsonPropertyName("media")] List<string>? Medya = null);
}
