using System.Text.Json.Serialization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Outcomes;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <summary>
/// Sınav analiz raporu: genel istatistikler, soru, kazanım ve konu bazında başarı; isteğe bağlı yapay zeka yorumu.
/// </summary>
public class RaporServisi(
    IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, SinavErisimi erisim, NotlandirmaServisi notlandirma, IAiIstemcisi ai, NotKurallariServisi kurallar)
{
    private const decimal GrupOrani = 0.27m;

    /// <summary>5.1 Madde güçlük ve ayırt edicilik için gereken en az öğrenci (üst/alt %27 grupları en az 3 kişi).</summary>
    public const int EnAzOgeAnalizOgrencileri = 10;
    public const string YetersizVeri = "Yetersiz veri";

    /// <summary>5.3 Kimliği gizlenmiş öğrenci etiketi (sıra: puana göre).</summary>
    public static string AnonimNo(int dizin) => $"Ö-{dizin + 1:000}";
    public static string AnonimAd(int dizin) => $"Öğrenci {dizin + 1}";

    public static string GuclukDuzeyi(decimal? p) => p switch
    {
        null => YetersizVeri, < 0.20m => "Çok zor", < 0.40m => "Zor", < 0.60m => "Orta", < 0.80m => "Kolay", _ => "Çok kolay"
    };

    public static string AyirtEdicilikDuzeyi(decimal? d) => d switch
    {
        null => YetersizVeri, < 0 => "Negatif", < 0.20m => "Zayıf", < 0.30m => "Düzeltilmeli", < 0.40m => "İyi", _ => "Çok iyi"
    };
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<SinavRaporDto> KurAsync(Guid sinavId, CancellationToken ct) =>
        await HedefIcinKurAsync(await erisim.GorunurGetirAsync(sinavId, ct), ct);

    /// <summary>Yetki denetimi çağırana aittir (ör. dönem karşılaştırması yalnız özet değer kullanır).</summary>
    internal async Task<SinavRaporDto> HedefIcinKurAsync(Sinav sinav, CancellationToken ct)
    {
        var sinavId = sinav.Id;
        var politika = await kurallar.DersIcinAsync(sinav.DersId, ct); // dersin döneminin not kuralları sürümü
        var ders = await db.Dersler.AsNoTracking().Where(c => c.Id == sinav.DersId)
            .Select(c => new { c.Kod, c.Ad, AkademikYil = c.AkademikDonem.Yil, Bolum = c.Bolum.Ad, Fakulte = c.Bolum.Fakulte.Ad })
            .FirstAsync(ct);
        var acikMi = sinav.Bicim == SinavBicimi.AcikBiten;

        var sorular = await db.SinavSorulari.AsNoTracking()
            .Where(q => q.SinavId == sinavId).OrderBy(q => q.Numara).ToListAsync(ct);
        var secenekSayisi = sinav.OptikSablonId is { } sablonId
            ? await db.OptikSablonlar.Where(t => t.Id == sablonId).Select(t => t.SecenekSayisi).FirstOrDefaultAsync(ct)
            : 5;
        if (secenekSayisi == 0)
            secenekSayisi = 5;
        var anahtarlar = await notlandirma.AnahtarlarYukleAsync(sinav, ct);
        var iptal = NotlandirmaServisi.IptalSorular(anahtarlar.Values);
        var puan = NotlandirmaServisi.SoruPuanlari(sinav, sorular, iptal);

        var ceviri = await SecenekCevirisi.YukleAsync(db, sinavId, ct); // §9 kitapçık şıkları → asıl şıklar
        var devamsizSayi = await db.SinavSonuclari.CountAsync(r => r.SinavId == sinavId && r.Katilim != KatilimDurumu.Katildi, ct);
        var sonuclar = (await db.SinavSonuclari.AsNoTracking()
                .Where(r => r.SinavId == sinavId && r.Katilim == KatilimDurumu.Katildi && r.HamPuan != null)
                .Select(r => new
                {
                    r.OgrenciId, r.Ogrenci.OgrenciNo, r.Ogrenci.TamAd, r.Kitapcik,
                    Puan = r.FinalPuani ?? r.HamPuan ?? 0m,
                    Cevaplar = r.Cevaplar.Select(a => new { a.SinavSoruId, a.SinavSorusu.Numara, a.VerilenSecenek, a.Puan }).ToList()
                })
                .ToListAsync(ct))
            .Select(r => new OgrenciSatiri(r.Puan, r.Cevaplar.ToDictionary(a => a.SinavSoruId,
                    a => (ceviri.Cevir(r.Kitapcik, a.Numara, a.VerilenSecenek), a.Puan)),
                r.OgrenciId, r.OgrenciNo, r.TamAd))
            .ToList();

        // Güncel çıktılar ve bu sınavın sorularının bağlı olduğu (sonradan yeni sürümü açılmış) eski sürümler.
        var ciktilar = await db.OgrenmeCiktilari.AsNoTracking()
            .Where(o => o.DersId == sinav.DersId && (o.DegistirenId == null
                || db.SoruCiktilari.Any(l => l.OgrenmeCiktiId == o.Id && l.SinavSorusu.SinavId == sinavId)))
            .OrderBy(o => o.Numara).ThenBy(o => o.Surum).ToListAsync(ct);
        var baglantilar = await db.SoruCiktilari.AsNoTracking()
            .Where(l => l.SinavSorusu.SinavId == sinavId && l.Durum != BaglantiDurumu.Reddedilen)
            .Select(l => new { l.SinavSoruId, l.OgrenmeCiktiId, l.Durum, l.Agirlik })
            .ToListAsync(ct);
        // 4.2: sorunun puanından her çıktıya düşen pay (toplam 1).
        var paylar = baglantilar.GroupBy(l => l.SinavSoruId).ToDictionary(g => g.Key,
            g => Mapping.CiktiPaylari.Icin(g.Select(l => (l.OgrenmeCiktiId, l.Agirlik)).ToList()));
        decimal Pay(Guid soruId, Guid ciktiId) =>
            paylar.TryGetValue(soruId, out var s) ? s.GetValueOrDefault(ciktiId) : 0;

        // Aynı numaranın bu sınava bağlı bir sürümü varsa yalnızca o gösterilir (eski sınav eski metinle raporlanır).
        var bagliIdler = baglantilar.Select(l => l.OgrenmeCiktiId).ToHashSet();
        ciktilar = ciktilar.GroupBy(o => o.Numara)
            .SelectMany(g => g.Any(o => bagliIdler.Contains(o.Id)) ? g.Where(o => bagliIdler.Contains(o.Id)) : g.Where(o => o.DegistirenId == null))
            .ToList();

        var soruKodlari = baglantilar.ToLookup(l => l.SinavSoruId, l => l.OgrenmeCiktiId);
        var ciktiKodu = ciktilar.ToDictionary(o => o.Id, o => CiktiServisi.Kod(o.Numara));

        // ---------- Soru istatistikleri ----------
        var sirali = sonuclar.OrderByDescending(r => r.Puan).ToList();
        var yeterli = sonuclar.Count >= EnAzOgeAnalizOgrencileri;
        var grupBoyutu = yeterli ? Math.Max(1, (int)Math.Round(sonuclar.Count * GrupOrani)) : 0;
        var soruIstatistikleri = sorular.Select(q =>
        {
            var kodlar = soruKodlari[q.Id].Where(ciktiKodu.ContainsKey).Select(id => ciktiKodu[id])
                .OrderBy(c => c.Length).ThenBy(c => c).ToList();
            if (iptal.Contains(q.Numara) || sonuclar.Count == 0)
                return new SoruIstatistikDto(q.Numara, q.Konu, q.Metin, puan[q.Numara], iptal.Contains(q.Numara),
                    0, 0, 0, null, 0, null, kodlar);

            if (SinavKurallari.AcikSoruMi(sinav, q.Numara))
                return AcikSoruIstatistigi(q, puan[q.Numara], sonuclar, sirali, grupBoyutu, kodlar, yeterli);

            var cevaplar = sonuclar.Select(r => r.Cevaplar.GetValueOrDefault(q.Id)).ToList();
            var dogru = cevaplar.Count(a => a.Puan > 0);
            var bos = cevaplar.Count(a => a.VerilenSecenek is null);
            var yanlis = cevaplar.Count - dogru - bos;
            var ortakYanlis = cevaplar
                .Where(a => a.Puan <= 0 && a.VerilenSecenek is { Length: 1 } g && char.IsLetter(g[0]))
                .GroupBy(a => a.VerilenSecenek!)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
                .FirstOrDefault();

            decimal? ayirtEdicilik = grupBoyutu == 0 ? null : decimal.Round(
                (decimal)sirali.Take(grupBoyutu).Count(r => r.Cevaplar.GetValueOrDefault(q.Id).Puan > 0) / grupBoyutu
                - (decimal)sirali.TakeLast(grupBoyutu).Count(r => r.Cevaplar.GetValueOrDefault(q.Id).Puan > 0) / grupBoyutu, 2);

            // 5.1 Şık tercihlerinin tam dağılımı (boş ve çoklu/geçersiz işaret dahil).
            var secenekler = Enumerable.Range(0, secenekSayisi).Select(i => ((char)('A' + i)).ToString())
                .ToDictionary(o => o, o => Yuzde(cevaplar.Count(a => a.VerilenSecenek == o), cevaplar.Count));
            secenekler["Boş"] = Yuzde(bos, cevaplar.Count);
            var gecersiz = cevaplar.Count(a => a.VerilenSecenek is { } g && !secenekler.ContainsKey(g));
            if (gecersiz > 0)
                secenekler["Çoklu/geçersiz"] = Yuzde(gecersiz, cevaplar.Count);

            decimal? gucluk = yeterli ? decimal.Round((decimal)dogru / cevaplar.Count, 2) : null;
            return new SoruIstatistikDto(q.Numara, q.Konu, q.Metin, decimal.Round(puan[q.Numara], 2), false,
                Yuzde(dogru, cevaplar.Count), Yuzde(yanlis, cevaplar.Count), Yuzde(bos, cevaplar.Count),
                ortakYanlis?.Key, ortakYanlis is null ? 0 : Yuzde(ortakYanlis.Count(), cevaplar.Count),
                ayirtEdicilik, kodlar, secenekler, null, gucluk, GuclukDuzeyi(gucluk), AyirtEdicilikDuzeyi(ayirtEdicilik));
        }).ToList();
        var numarayaGoreIstatistik = soruIstatistikleri.ToDictionary(s => s.Numara);

        // ---------- Kazanım istatistikleri ----------
        // Açık uçluda yalnızca soru bazında puanı girilmiş öğrenciler kazanım analizine katılır.
        var analizlenebilir = acikMi ? sonuclar.Where(r => r.Cevaplar.Count > 0).ToList() : sonuclar;
        var ciktiIstatistikleri = ciktilar.Select(o =>
        {
            var bagli = sorular
                .Where(q => !iptal.Contains(q.Numara) && baglantilar.Any(l => l.SinavSoruId == q.Id && l.OgrenmeCiktiId == o.Id))
                .ToList();
            // Çok çıktılı soruda yalnızca bu çıktıya düşen pay sayılır.
            var olasi = bagli.Sum(q => puan[q.Numara] * Pay(q.Id, o.Id));
            if (bagli.Count == 0 || olasi == 0 || analizlenebilir.Count == 0)
                return new CiktiIstatistikDto(o.Id, o.Numara, CiktiServisi.Kod(o.Numara), o.Aciklama,
                    bagli.Select(q => q.Numara).ToList(), null, null,
                    bagli.Count == 0 ? "Ölçülmedi" : YetersizVeri, [], decimal.Round(olasi, 2),
                    Esik: politika.CiktiZayifEsik);

            var ogrenciBasina = analizlenebilir.Select(r => bagli.Sum(q => r.Cevaplar.GetValueOrDefault(q.Id).Puan * Pay(q.Id, o.Id)) / olasi).ToList();
            var basari = decimal.Round(ogrenciBasina.Average() * 100, 1);
            return new CiktiIstatistikDto(o.Id, o.Numara, CiktiServisi.Kod(o.Numara), o.Aciklama,
                bagli.Select(q => q.Numara).ToList(),
                basari,
                Yuzde(ogrenciBasina.Count(s => s * 100 < politika.CiktiZayifEsik), ogrenciBasina.Count),
                politika.CiktiDuzeyi(basari),
                bagli.Select(q => numarayaGoreIstatistik[q.Numara])
                    .OrderByDescending(s => s.YanlisOran + s.BosOran).ThenBy(s => s.Numara)
                    .Take(3)
                    .Select(s => new ZayifSoruDto(s.Numara, s.Konu, s.YanlisOran + s.BosOran))
                    .ToList(), decimal.Round(olasi, 2),
                // 5.2 Hesabın gösterimi: her sorunun çıktıya katkısı.
                bagli.Select(q =>
                {
                    var pay = Pay(q.Id, o.Id);
                    var kazanilan = analizlenebilir.Average(r => r.Cevaplar.GetValueOrDefault(q.Id).Puan) * pay;
                    var atfedilen = puan[q.Numara] * pay;
                    return new CiktiKatkiDto(q.Numara, decimal.Round(puan[q.Numara], 2), decimal.Round(pay * 100, 1),
                        decimal.Round(atfedilen, 2), decimal.Round(kazanilan, 2), atfedilen == 0 ? 0 : decimal.Round(kazanilan / atfedilen * 100, 1));
                }).ToList(), politika.CiktiZayifEsik, ogrenciBasina.Count);
        }).ToList();

        // Çıktı geneli: her eşleştirilmiş soru bir kez sayılır.
        var bildirilenIdler = ciktilar.Select(o => o.Id).ToHashSet();
        var eslenen = sorular.Where(q => !iptal.Contains(q.Numara)
            && baglantilar.Any(l => l.SinavSoruId == q.Id && bildirilenIdler.Contains(l.OgrenmeCiktiId))).ToList();
        var eslenenPuan = eslenen.Sum(q => puan[q.Numara]);
        var atfedilen = ciktiIstatistikleri.Sum(o => o.Puan);
        decimal? genel = eslenenPuan == 0 || analizlenebilir.Count == 0 ? null : decimal.Round(
            analizlenebilir.Average(r => eslenen.Sum(q => r.Cevaplar.GetValueOrDefault(q.Id).Puan) / eslenenPuan) * 100, 1);
        var toplamlar = new CiktiToplamlariDto(decimal.Round(eslenenPuan, 2), decimal.Round(atfedilen, 2), genel);

        // ---------- Konu istatistikleri ----------
        List<KonuIstatistikDto> konuIstatistikleri = analizlenebilir.Count == 0 ? [] : sorular
            .Where(q => !iptal.Contains(q.Numara) && !string.IsNullOrWhiteSpace(q.Konu) && puan[q.Numara] > 0)
            .GroupBy(q => q.Konu!.Trim(), StringComparer.CurrentCultureIgnoreCase)
            .Select(g =>
            {
                var olasi = g.Sum(q => puan[q.Numara]) * analizlenebilir.Count;
                var kazanilan = analizlenebilir.Sum(r => g.Sum(q => r.Cevaplar.GetValueOrDefault(q.Id).Puan));
                return new KonuIstatistikDto(g.Key, g.Select(q => q.Numara).ToList(), decimal.Round(kazanilan / olasi * 100, 1));
            })
            .OrderBy(t => t.BasariOrani)
            .ToList();

        // ---------- Özet ----------
        var puanlar = sonuclar.Select(r => r.Puan).Order().ToList();
        var esik = sinav.EnFazlaPuan * politika.GecenPuan / 100;
        var ozet = puanlar.Count == 0
            ? new PuanOzetDto(0, 0, 0, 0, 0, 0, esik)
            : new PuanOzetDto(
                decimal.Round(puanlar.Average(), 2),
                decimal.Round(puanlar.Count % 2 == 1 ? puanlar[puanlar.Count / 2] : (puanlar[puanlar.Count / 2 - 1] + puanlar[puanlar.Count / 2]) / 2, 2),
                decimal.Round((decimal)Math.Sqrt(puanlar.Average(s => Math.Pow((double)(s - puanlar.Average()), 2))), 2),
                puanlar[0], puanlar[^1],
                Yuzde(puanlar.Count(s => s >= esik), puanlar.Count),
                esik);

        var kutuGenisligi = sinav.EnFazlaPuan / 10;
        var histogram = Enumerable.Range(0, 10).Select(i =>
        {
            var kimden = kutuGenisligi * i;
            var kime = i == 9 ? sinav.EnFazlaPuan : kutuGenisligi * (i + 1);
            return new HistogramKutuDto(decimal.Round(kimden, 2), decimal.Round(kime, 2),
                puanlar.Count(s => s >= kimden && (i == 9 ? s <= kime : s < kime)));
        }).ToList();

        var harfler = politika.Araliklar
            .Select(b => new HarfSayiDto(b.Harf, puanlar.Count(s => politika.Harf(s, sinav.EnFazlaPuan) == b.Harf)))
            .ToList();

        // ---------- Uyarılar ----------
        var uyarilar = new List<string>();
        if (sonuclar.Count == 0)
            uyarilar.Add("Henüz puanlanmış sonuç yok.");
        if (acikMi && sonuclar.Count > 0 && sonuclar.All(r => r.Cevaplar.Count == 0))
            uyarilar.Add("Soru bazında puan girilmediği için soru ve kazanım analizi yapılamadı; not dosyasına S1, S2, ... sütunları ekleyin.");
        if (iptal.Count > 0)
            uyarilar.Add($"İptal edilen sorular oranlara katılmadı: {string.Join(", ", iptal.Order())}.");
        var bekleyen = baglantilar.Count(l => l.Durum == BaglantiDurumu.Onerilen);
        if (bekleyen > 0)
            uyarilar.Add($"{bekleyen} soru–kazanım eşleştirmesi henüz onaylanmadı; rapor bu önerileri de kullanıyor.");
        var eslesmemis = soruIstatistikleri.Where(s => !s.Iptal && s.CiktiKodlari.Count == 0).Select(s => s.Numara).ToList();
        if (eslesmemis.Count > 0)
            uyarilar.Add($"Kazanımla eşleştirilmemiş sorular: {string.Join(", ", eslesmemis)}.");
        if (sonuclar.Count is > 0 and < EnAzOgeAnalizOgrencileri)
            uyarilar.Add($"Madde güçlük ve ayırt edicilik için en az {EnAzOgeAnalizOgrencileri} öğrenci gerekir ({sonuclar.Count} öğrenci var); " +
                         "bu değerler \"Yetersiz veri\" olarak gösterildi.");
        foreach (var s in soruIstatistikleri.Where(s => s.AyirtEdicilik < 0))
            uyarilar.Add($"{s.Numara}. sorunun ayırt ediciliği negatif ({s.AyirtEdicilik}); cevap anahtarı ya da soru gözden geçirilmeli.");

        var bilgi = new SinavBilgiDto(sinav.Id, ders.Kod, ders.Ad, sinav.Ad, sinav.SinavTarihi, sinav.Tur.ToString(),
            sinav.Durum.ToString(), sinav.SoruSayisi, sinav.EnFazlaPuan, sonuclar.Count,
            sinav.Bicim.ToString(), devamsizSayi, ders.AkademikYil, ders.Bolum, ders.Fakulte);
        return new SinavRaporDto(bilgi, ozet, histogram, soruIstatistikleri, ciktiIstatistikleri, konuIstatistikleri, uyarilar,
            await EnSonAnalizAsync(sinavId, ct), harfler, toplamlar,
            Guvenirlik(sinav, sorular.Where(q => !iptal.Contains(q.Numara)).ToList(), puan, sonuclar),
            string.IsNullOrWhiteSpace(sinav.GenelDegerlendirme) ? null : new GenelDegerlendirmeDto(sinav.GenelDegerlendirme, sinav.GenelDegerlendirmeZamani));
    }

    /// <summary>
    /// §10 Sınavın genel değerlendirmesini kaydeder (boş metin kaldırır). Öğretim elemanı kendi metnini yazar ya da
    /// yapay zekâ yorumunu aktarıp düzenler. Kilitli ve arşivlenmiş sınavda değiştirilemez.
    /// </summary>
    public async Task<SinavRaporDto> GenelDegerlendirmeKaydetAsync(Guid sinavId, string? metin, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        if (sinav.Durum is SinavDurumu.Kilitli or SinavDurumu.Arsivlenen)
            throw new CakismaHatasi("Kilitli ya da arşivlenmiş sınavın değerlendirmesi değiştirilemez.");
        metin = metin?.Replace("\r\n", "\n").Trim();
        if (metin is { Length: > 8000 })
            throw new HataliIstekHatasi("Genel değerlendirme en fazla 8000 karakter olabilir.", "Metin");
        sinav.GenelDegerlendirme = string.IsNullOrEmpty(metin) ? null : metin;
        sinav.GenelDegerlendirmeZamani = sinav.GenelDegerlendirme is null ? null : DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return await KurAsync(sinavId, ct);
    }

    /// <summary>
    /// 5.2 Öğrenci bazında çıktı başarısı (paylı puanlarla) ve 5.3 yüksek/orta/düşük başarıdan birer örnek kâğıt.
    /// </summary>
    public async Task<OgrenciAnalizDto> OgrenciAnaliziKurAsync(Guid sinavId, bool anonimlestirme, CancellationToken ct)
    {
        var sinav = await erisim.GorunurGetirAsync(sinavId, ct);
        var politika = await kurallar.DersIcinAsync(sinav.DersId, ct);
        var sorular = await db.SinavSorulari.AsNoTracking().Where(q => q.SinavId == sinavId).OrderBy(q => q.Numara).ToListAsync(ct);
        var anahtarlar = await notlandirma.AnahtarlarYukleAsync(sinav, ct);
        var iptal = NotlandirmaServisi.IptalSorular(anahtarlar.Values);
        var puan = NotlandirmaServisi.SoruPuanlari(sinav, sorular, iptal);
        var dogru = anahtarlar.GetValueOrDefault("A")?.SoruyaGoreDogru() ?? [];
        var satirlar = await db.SinavSonuclari.AsNoTracking()
            .Where(r => r.SinavId == sinavId && r.Katilim == KatilimDurumu.Katildi && r.HamPuan != null)
            .Select(r => new
            {
                r.Ogrenci.OgrenciNo, r.Ogrenci.TamAd, r.Kitapcik, Puan = r.FinalPuani ?? r.HamPuan ?? 0m,
                Cevaplar = r.Cevaplar.Select(a => new { a.SinavSoruId, a.SinavSorusu.Numara, a.VerilenSecenek, a.Puan }).ToList()
            })
            .ToListAsync(ct);
        var ceviri = await SecenekCevirisi.YukleAsync(db, sinavId, ct); // §9 örnek kâğıtta asıl şık gösterilir
        var baglantilar = await db.SoruCiktilari.AsNoTracking()
            .Where(l => l.SinavSorusu.SinavId == sinavId && l.Durum != BaglantiDurumu.Reddedilen)
            .Select(l => new { l.SinavSoruId, l.OgrenmeCiktiId, l.Agirlik, l.OgrenmeCiktisi.Numara })
            .ToListAsync(ct);
        var paylar = baglantilar.GroupBy(l => l.SinavSoruId).ToDictionary(g => g.Key,
            g => Mapping.CiktiPaylari.Icin(g.Select(l => (l.OgrenmeCiktiId, l.Agirlik)).ToList()));
        var ciktilar = baglantilar.GroupBy(l => l.Numara).OrderBy(g => g.Key)
            .Select(g => (Kod: CiktiServisi.Kod(g.Key), Baglantilar: g.Where(l => !iptal.Contains(sorular.First(q => q.Id == l.SinavSoruId).Numara)).ToList()))
            .ToList();

        var sirali = satirlar.OrderByDescending(r => r.Puan).ThenBy(r => r.OgrenciNo).ToList();
        var ogrenciler = sirali.Select((r, i) =>
        {
            var cevaplar = r.Cevaplar.ToDictionary(a => a.SinavSoruId, a => a.Puan);
            var oranlar = ciktilar.ToDictionary(o => o.Kod, o =>
            {
                var olasi = o.Baglantilar.Sum(l => puan[sorular.First(q => q.Id == l.SinavSoruId).Numara] * paylar[l.SinavSoruId][l.OgrenmeCiktiId]);
                if (olasi == 0 || cevaplar.Count == 0)
                    return (decimal?)null;
                var kazanilan = o.Baglantilar.Sum(l => cevaplar.GetValueOrDefault(l.SinavSoruId) * paylar[l.SinavSoruId][l.OgrenmeCiktiId]);
                return decimal.Round(kazanilan / olasi * 100, 1);
            });
            return new OgrenciCiktiSatirDto(anonimlestirme ? AnonimNo(i) : r.OgrenciNo, anonimlestirme ? AnonimAd(i) : r.TamAd,
                r.Puan, oranlar, oranlar.Values.Count(v => v < politika.CiktiZayifEsik));
        }).ToList();

        // 5.3 Örnek kâğıtlar: en yüksek, ortanca ve en düşük puanlı öğrenci (kimliksiz).
        var ornekler = new List<OrnekKagitDto>();
        if (sirali.Count > 0)
        {
            var secerme = new[] { ("Yüksek", 0), ("Orta", sirali.Count / 2), ("Düşük", sirali.Count - 1) }
                .DistinctBy(p => p.Item2).ToList();
            foreach (var (aralik, dizin) in secerme)
            {
                var r = sirali[dizin];
                var cevaplar = r.Cevaplar.ToDictionary(a => a.SinavSoruId);
                ornekler.Add(new OrnekKagitDto(aralik, $"{aralik} başarı örneği", r.Puan, sorular.Select(q =>
                {
                    var a = cevaplar.GetValueOrDefault(q.Id);
                    return new OrnekCevapDto(q.Numara, ceviri.Cevir(r.Kitapcik, q.Numara, a?.VerilenSecenek), dogru.GetValueOrDefault(q.Numara), a?.Puan ?? 0, decimal.Round(puan[q.Numara], 2));
                }).ToList()));
            }
        }
        return new OgrenciAnalizDto(sinavId, anonimlestirme, ciktilar.Select(o => o.Kod).ToList(), ogrenciler, ornekler, politika.CiktiZayifEsik);
    }

    /// <summary>
    /// 5.3 Öğrenci bazlı: bir öğrencinin çıktı başarısı (paylı puanlarla, sınav raporuyla aynı hesap). Sınava girmemişse boş.
    /// </summary>
    public async Task<List<OgrenciCiktiDto>> OgrenciCiktilariAsync(Guid sinavId, Guid sonucId, CancellationToken ct)
    {
        var sinav = await erisim.GorunurGetirAsync(sinavId, ct);
        var ogrenciNo = await db.SinavSonuclari.AsNoTracking().Where(r => r.Id == sonucId && r.SinavId == sinavId)
            .Select(r => r.Ogrenci.OgrenciNo).FirstOrDefaultAsync(ct) ?? throw new BulunamadiHatasi("Sonuç bulunamadı.");
        var politika = await kurallar.DersIcinAsync(sinav.DersId, ct);
        var analiz = await OgrenciAnaliziKurAsync(sinavId, false, ct);
        var satir = analiz.Ogrenciler.FirstOrDefault(s => s.OgrenciNo == ogrenciNo);
        if (satir is null)
            return [];
        var aciklamalar = (await KurAsync(sinavId, ct)).Ciktilar.GroupBy(o => o.Kod).ToDictionary(g => g.Key, g => g.First().Aciklama);
        return analiz.CiktiKodlari.Select(kod =>
        {
            var oran = satir.Oranlar.GetValueOrDefault(kod);
            return new OgrenciCiktiDto(kod, aciklamalar.GetValueOrDefault(kod) ?? "", oran,
                oran is { } v ? politika.CiktiDuzeyi(v) : YetersizVeri);
        }).ToList();
    }

    public Task<SinavPuanSayfaDto> PuanSayfasiKurAsync(Guid sinavId, CancellationToken ct) => PuanSayfasiKurAsync(sinavId, true, ct);

    /// <param name="anonimlestirme">5.3 Toplu raporda öğrenci kimliği gizlenir ("Ö-001", "Öğrenci 1"); kimlikli liste açıkça istenir.</param>
    public async Task<SinavPuanSayfaDto> PuanSayfasiKurAsync(Guid sinavId, bool anonimlestirme, CancellationToken ct)
    {
        var sinav = await erisim.GorunurGetirAsync(sinavId, ct);
        var politika = await kurallar.DersIcinAsync(sinav.DersId, ct);
        var sorular = await db.SinavSorulari.AsNoTracking()
            .Where(q => q.SinavId == sinavId).OrderBy(q => q.Numara).ToListAsync(ct);
        var iptal = NotlandirmaServisi.IptalSorular((await notlandirma.AnahtarlarYukleAsync(sinav, ct)).Values);
        var puan = NotlandirmaServisi.SoruPuanlari(sinav, sorular, iptal);

        var satirlar = await db.SinavSonuclari.AsNoTracking()
            .Where(r => r.SinavId == sinavId && r.Katilim == KatilimDurumu.Katildi && r.HamPuan != null)
            .Select(r => new
            {
                r.Ogrenci.OgrenciNo, r.Ogrenci.TamAd, Puan = r.FinalPuani ?? r.HamPuan ?? 0,
                Cevaplar = r.Cevaplar.Select(a => new { a.SinavSoruId, a.Puan }).ToList()
            })
            .ToListAsync(ct);

        return new SinavPuanSayfaDto(
            sorular.Select(q => q.Numara).ToList(),
            sorular.Select(q => decimal.Round(puan[q.Numara], 2)).ToList(),
            satirlar.OrderByDescending(r => r.Puan).ThenBy(r => r.OgrenciNo)
                .Select((r, i) =>
                {
                    var soruya = r.Cevaplar.ToDictionary(a => a.SinavSoruId, a => a.Puan);
                    return new OgrenciPuanSatirDto(anonimlestirme ? AnonimNo(i) : r.OgrenciNo, anonimlestirme ? AnonimAd(i) : r.TamAd,
                        r.Puan, politika.Harf(r.Puan, sinav.EnFazlaPuan),
                        sorular.Select(q => soruya.TryGetValue(q.Id, out var v) ? (decimal?)decimal.Round(v, 2) : null).ToList());
                })
                .ToList());
    }

    /// <summary>Rapor istatistiklerinden yapay zeka yorumu üretir ve saklar.</summary>
    public async Task<SinavRaporDto> AnalizUretAsync(Guid sinavId, CancellationToken ct)
    {
        var yonetilen = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        if (!ai.YapilandirildiMi)
            throw new ServisUlasilamazHatasi("Yapay zeka yapılandırılmamış.");
        var rapor = await KurAsync(sinavId, ct);
        if (rapor.Sinav.OgrenciSayisi == 0)
            throw new HataliIstekHatasi("Yorum için önce sınav sonuçları olmalı.");

        var istatistikler = JsonSerializer.Serialize(rapor with { AiAnalizi = null }, AiIstatistikAdlandirma.Secenekler);
        // 4.3 Kimliksizleştirme ve denetim kaydı geçitte.
        var yanit = await new AiGecidi(db, ai, guncelKullanici).TamamlaAsync(AiOzellikleri.RaporAnalizi, sinavId,
            AnalizSistemIstemi, _ => AnalizIstemiKur(istatistikler), AnalizSemasi, null, false, ct);

        AnalizIcerigi icerik;
        try
        {
            icerik = JsonSerializer.Deserialize<AnalizIcerigi>(yanit.Metin, Json) ?? throw new JsonException();
        }
        catch (JsonException)
        {
            throw new ServisUlasilamazHatasi("Yapay zeka yanıtı beklenen biçimde değil; tekrar deneyin.");
        }

        var model = $"{ai.SaglayiciAdi}:{yanit.Model}".Kisalt(100);
        var kullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi();
        db.SinavAnalizleri.Add(new SinavAnalizi
        {
            SinavId = sinavId,
            Icerik = JsonSerializer.Serialize(icerik, Json),
            AiModeli = model,
            OlusturanKullaniciId = kullaniciId
        });
        // 6.1: yapılandırılmış öneriler sayısal analizle doğrulanıp karar bekleyen öneri olarak kaydedilir.
        await Improvements.IyilestirmeServisi.AiOnerileriDegistirAsync(db, yonetilen, rapor, icerik.Oneriler ?? [], model, kullaniciId, ct);
        await db.SaveChangesAsync(ct);
        return rapor with { AiAnalizi = await EnSonAnalizAsync(sinavId, ct) };
    }

    private async Task<AiAnalizDto?> EnSonAnalizAsync(Guid sinavId, CancellationToken ct)
    {
        var enSon = await db.SinavAnalizleri.AsNoTracking()
            .Where(a => a.SinavId == sinavId)
            .OrderByDescending(a => a.OlusturmaZamani)
            .FirstOrDefaultAsync(ct);
        if (enSon is null)
            return null;

        var icerik = JsonSerializer.Deserialize<AnalizIcerigi>(enSon.Icerik, Json)!;
        return new AiAnalizDto(icerik.Ozet,
            icerik.Bulgular.Select(f => new AiBulguDto(f.Baslik, f.Ayrinti, f.CiktiKodlari, f.SoruNumaralari)).ToList(),
            icerik.Tavsiyeler, enSon.AiModeli, enSon.OlusturmaZamani);
    }

    private static decimal Yuzde(int parca, int toplam) => toplam == 0 ? 0 : decimal.Round(parca * 100m / toplam, 1);

    /// <summary>Açık uçlu soru: doğru oranı yerine alınan puanın soru puanına oranı kullanılır.</summary>
    private static SoruIstatistikDto AcikSoruIstatistigi(
        SinavSorusu q, decimal puan, List<OgrenciSatiri> sonuclar, List<OgrenciSatiri> sirali, int grupBoyutu, List<string> kodlar, bool yeterli)
    {
        decimal Oran(OgrenciSatiri r) => puan == 0 ? 0 : r.Cevaplar.GetValueOrDefault(q.Id).Puan / puan;
        var cevaplanan = sonuclar.Where(r => r.Cevaplar.ContainsKey(q.Id)).ToList();
        if (cevaplanan.Count == 0)
            return new SoruIstatistikDto(q.Numara, q.Konu, q.Metin, decimal.Round(puan, 2), false, 0, 0, 0, null, 0, null, kodlar);

        var basari = decimal.Round(cevaplanan.Average(Oran) * 100, 1);
        var sifir = Yuzde(cevaplanan.Count(r => r.Cevaplar[q.Id].Puan <= 0), cevaplanan.Count);
        // 5.1 Açık uçlu puan dağılımı.
        var kutular = new (string Etiket, Func<decimal, bool> Icinde)[]
        {
            ("0", x => x <= 0), ("%1–25", x => x > 0 && x <= 0.25m), ("%26–50", x => x > 0.25m && x <= 0.5m),
            ("%51–75", x => x > 0.5m && x <= 0.75m), ("%76–99", x => x > 0.75m && x < 1), ("Tam puan", x => x >= 1)
        }.Select(b => { var c = cevaplanan.Count(r => b.Icinde(Oran(r))); return new PuanKutuDto(b.Etiket, c, Yuzde(c, cevaplanan.Count)); }).ToList();
        decimal? ayirtEdicilik = grupBoyutu == 0 ? null : decimal.Round(
            sirali.Take(grupBoyutu).Average(Oran) - sirali.TakeLast(grupBoyutu).Average(Oran), 2);
        decimal? gucluk = yeterli ? decimal.Round(cevaplanan.Average(Oran), 2) : null;
        return new SoruIstatistikDto(q.Numara, q.Konu, q.Metin, decimal.Round(puan, 2), false,
            basari, 100 - basari, sifir, null, 0, ayirtEdicilik, kodlar, null, kutular,
            gucluk, GuclukDuzeyi(gucluk), AyirtEdicilikDuzeyi(ayirtEdicilik));
    }

    /// <summary>
    /// 5.1 Güvenirlik. Soru puanları (doğru/yanlış 0-1 ya da alınan puan) üzerinden Cronbach alfa:
    /// α = k/(k-1) · (1 - Σ soru varyansı / toplam puan varyansı). Yalnız doğru/yanlış puanlanan (çoktan seçmeli)
    /// sınavda bu KR-20'ye eşittir.
    /// </summary>
    private static GuvenirlikDto Guvenirlik(Sinav sinav, List<SinavSorusu> sorular, Dictionary<int, decimal> puan, List<OgrenciSatiri> sonuclar)
    {
        var yontem = sinav.Bicim == SinavBicimi.CokluSecim ? "KR-20" : "Cronbach alfa";
        var satirlar = sonuclar.Where(r => r.Cevaplar.Count > 0).ToList();
        var ogeler = sorular.Where(q => puan[q.Numara] > 0).ToList();
        if (ogeler.Count < 2 || satirlar.Count < 2)
            return new GuvenirlikDto(yontem, null, ogeler.Count, satirlar.Count, "Hesaplanamadı (en az 2 soru ve 2 öğrenci gerekir).");

        static double Var(IReadOnlyList<double> xs)
        {
            var ortalama = xs.Average();
            return xs.Sum(x => (x - ortalama) * (x - ortalama)) / xs.Count;
        }
        var matris = satirlar.Select(r => ogeler.Select(q => (double)(sinav.Bicim == SinavBicimi.CokluSecim
            ? (r.Cevaplar.GetValueOrDefault(q.Id).Puan > 0 ? 1 : 0)
            : r.Cevaplar.GetValueOrDefault(q.Id).Puan)).ToArray()).ToList();
        var toplamVar = Var(matris.Select(x => x.Sum()).ToList());
        if (toplamVar == 0)
            return new GuvenirlikDto(yontem, null, ogeler.Count, satirlar.Count, "Hesaplanamadı (bütün öğrencilerin puanı aynı).");
        var ogeVar = Enumerable.Range(0, ogeler.Count).Sum(i => Var(matris.Select(x => x[i]).ToList()));
        var k = ogeler.Count;
        var alfa = decimal.Round((decimal)(k / (k - 1.0) * (1 - ogeVar / toplamVar)), 2);
        var metin = alfa >= 0.8m ? "Yüksek" : alfa >= 0.7m ? "Yeterli" : alfa >= 0.6m ? "Sınırda" : "Düşük";
        return new GuvenirlikDto(yontem, alfa, k, satirlar.Count, metin);
    }

    private record OgrenciSatiri(decimal Puan, Dictionary<Guid, (string? VerilenSecenek, decimal Puan)> Cevaplar,
        Guid OgrenciId = default, string OgrenciNo = "", string TamAd = "");

    // ---------- Yapay zeka isteği ----------

    private record AnalizIcerigi([property: JsonPropertyName("summary")] string Ozet, [property: JsonPropertyName("findings")] List<AnalizBulgusu> Bulgular, [property: JsonPropertyName("recommendations")] List<string> Tavsiyeler, [property: JsonPropertyName("suggestions")] List<Improvements.AiOnerisi>? Oneriler = null);

    private record AnalizBulgusu([property: JsonPropertyName("title")] string Baslik, [property: JsonPropertyName("detail")] string Ayrinti, [property: JsonPropertyName("outcomeCodes")] List<string> CiktiKodlari, [property: JsonPropertyName("questionNumbers")] List<int> SoruNumaralari);

    private const string AnalizSistemIstemi =
        """
        Sen deneyimli bir ölçme ve değerlendirme uzmanısın. Bir üniversite sınavının istatistiklerini
        öğretim üyesi için yorumluyorsun. Amaç, öğrencilerin hangi öğrenme çıktısında (kazanımda) ve
        hangi konuda eksik kaldığını, bunun hangi sorulardan anlaşıldığını açıkça göstermek ve
        öğretim üyesine somut öneriler vermek. Yalnızca verilen istatistiklere dayan; verilerde olmayan
        bir sayı ya da oran yazma. Tüm metinleri Türkçe ve sade yaz.
        """;

    private static string AnalizIstemiKur(string istatistikler) =>
        $"""
        <istatistikler>
        {istatistikler}
        </istatistikler>

        Alanların anlamı: oranlar yüzde (0-100); successRate kazanım/konu başarısı; studentsBelowThresholdRate
        o kazanımda %50'nin altında kalan öğrenci oranı; wrongRate/blankRate soru bazında yanlış/boş oranı;
        discrimination ayırt edicilik (0.30 üstü iyi, 0.20 altı zayıf, negatif sorunlu); mostCommonWrongOption
        en çok seçilen yanlış şık.

        Şunları yaz:
        - summary: sınavın genel durumunu anlatan 2-4 cümle (ortalama, başarı oranı, öne çıkan sorun).
        - findings: önem sırasına göre 3-6 bulgu. Her bulguda kazanım kodunu, konuyu, öğrenci oranını ve soru
          numaralarını birlikte ver. Örnek biçim: "ÖÇ2 (Koşullu olasılık hesaplar) kazanımında öğrencilerin
          %62'si 4, 7 ve 9. soruları yanlış yaptı; en sık seçilen yanlış şık B." Zayıf kazanım ve konuların
          yanında, ayırt ediciliği düşük ya da negatif sorular ve boş bırakma oranı yüksek sorular da bulgu
          olabilir. outcomeCodes ve questionNumbers alanlarına bulgunun dayandığı kodları ve soruları yaz.
        - recommendations: öğretim üyesi için 3-5 somut öneri (hangi konu tekrar edilmeli, hangi soru
          gözden geçirilmeli vb.).
        - suggestions: recommendations'daki her öneri için gerekçeli kayıt. Her öneri ilgili soru, oran ve çıktıyla
          gerekçelendirilir; soru ya da oran vermediğin öneri kabul edilmez. Alanlar: action (öneri metni), rationale
          (hangi sayıya dayandığı), outcomeCode (ilgili çıktı kodu; sorular bir çıktıya bağlıysa boş bırakma),
          questionNumbers (ilgili sorular, en az bir), rateKind (dayandığın oranın türü), citedRate (o oranın
          istatistiklerdeki değeri, aynen), option (rateKind wrongOption ise şık harfi, değilse boş), topic (rateKind
          topicSuccess ise konu adı, değilse boş). rateKind değerleri:
            outcomeSuccess  → outcomeCode çıktısının successRate değeri
            belowThreshold  → outcomeCode çıktısının studentsBelowThresholdRate değeri
            questionCorrect / questionWrong / questionBlank → ilk sorunun correctRate / wrongRate / blankRate değeri
            wrongOption     → ilk soruda option şıkkını seçenlerin oranı (optionRates; çoğu zaman mostCommonWrongOption)
            topicSuccess    → topics içindeki topic konusunun successRate değeri
          Örnek: "Öğrencilerin çoğu 7. soruda aynı yanlış seçeneği işaretledi" önerisi için rateKind wrongOption,
          questionNumbers [7], option "B", citedRate o şıkkın oranı.
        """;

    private static readonly string AnalizSemasi = JsonSerializer.Serialize(new
    {
        type = "object",
        additionalProperties = false,
        required = new[] { "summary", "findings", "recommendations", "suggestions" },
        properties = new
        {
            summary = new { type = "string" },
            findings = new
            {
                type = "array",
                items = new
                {
                    type = "object",
                    additionalProperties = false,
                    required = new[] { "title", "detail", "outcomeCodes", "questionNumbers" },
                    properties = new
                    {
                        title = new { type = "string" },
                        detail = new { type = "string" },
                        outcomeCodes = new { type = "array", items = new { type = "string" } },
                        questionNumbers = new { type = "array", items = new { type = "integer" } }
                    }
                }
            },
            recommendations = new { type = "array", items = new { type = "string" } },
            suggestions = new
            {
                type = "array",
                items = new
                {
                    type = "object",
                    additionalProperties = false,
                    required = new[] { "action", "rationale", "outcomeCode", "questionNumbers", "rateKind", "citedRate", "option", "topic" },
                    properties = new
                    {
                        action = new { type = "string" },
                        rationale = new { type = "string" },
                        outcomeCode = new { type = "string" },
                        questionNumbers = new { type = "array", items = new { type = "integer" } },
                        rateKind = new { type = "string", @enum = Improvements.OranTurleri.Tum },
                        citedRate = new { type = "number" },
                        option = new { type = "string" },
                        topic = new { type = "string" }
                    }
                }
            }
        }
    });
}
