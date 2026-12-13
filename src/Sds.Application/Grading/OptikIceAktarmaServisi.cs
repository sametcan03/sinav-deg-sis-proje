using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.OpticalTemplates;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>
/// Optik okuyucu dosyasını içe aktarır: satırları şablona göre ayırır, öğrencilerle eşleştirir ve puanlar.
/// Sınıf listesi yüklüyse yalnızca listedeki öğrencilerle eşleşir (listede olmayan numara için benzer öğrenci
/// önerilir); liste yoksa numarası kayıtlı olmayan öğrenci oluşturulur. Yeni dosya öncekinin yerini alır.
/// </summary>
public class OptikIceAktarmaServisi(IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, SinavErisimi erisim, NotlandirmaServisi notlandirma)
{
    public const long EnFazlaDosyaBaytlari = 5 * 1024 * 1024;
    private const int EnFazlaSatirlar = 5000;
    private const int EnFazlaUyarilar = 50;
    private const int EnFazlaSorular = 200;
    private const int OgrenciNoEnFazlaUzunluk = 20;

    static OptikIceAktarmaServisi() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public async Task<OptikIceAktarmaSonucDto> IceAktarAsync(
        Guid sinavId, string dosyaAdi, string icerikTuru, byte[] veri, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        if (!SinavKurallari.OptikVarMi(sinav))
            throw new HataliIstekHatasi("Optik veri yalnızca çoktan seçmeli ve karma sınavlara yüklenir.");
        SinavKurallari.NotlanabilirDogrula(sinav);
        if (sinav.OptikSablonId is not { } sablonId)
            throw new HataliIstekHatasi("Sınava önce bir optik şablon seçilmeli.");

        var sablon = await db.OptikSablonlar.AsNoTracking().FirstAsync(t => t.Id == sablonId, ct);
        var dizeler = DizelerOku(sablon, veri);

        // Önceki optik dosya (kayıtlarıyla birlikte) kaldırılır; sonuçlar yeniden puanlamada güncellenir.
        var onceki = await db.SinavDosyalari.Where(f => f.SinavId == sinavId && f.Cesit == DosyaCesiti.OptikVeri).ToListAsync(ct);
        if (onceki.Count > 0)
        {
            db.SinavDosyalari.RemoveRange(onceki);
            await db.SaveChangesAsync(ct);
        }

        var dosya = new SinavDosyasi
        {
            SinavId = sinavId,
            Cesit = DosyaCesiti.OptikVeri,
            AsilDosyaAdi = Path.GetFileName(dosyaAdi).Kisalt(255),
            IcerikTuru = string.IsNullOrWhiteSpace(icerikTuru) ? "text/plain" : icerikTuru.Kisalt(100),
            BoyutBaytlari = veri.Length,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(veri)),
            Kodlama = sablon.Kodlama ?? "UTF-8",
            YukleyenKullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi(),
            Icerik = new SinavDosyaIcerigi { Veri = veri }
        };
        db.SinavDosyalari.Add(dosya);

        var uyarilar = new List<string>();
        foreach (var (satir, metin) in dizeler)
        {
            var dize = OptikDizeAyristiricisi.Ayristir(sablon, metin, SinavKurallari.CoktanSecmeliSayisi(sinav));
            uyarilar.AddRange(dize.Uyarilar.Select(w => $"Satır {satir}: {w}"));
            db.OptikKayitlar.Add(new OptikKayit
            {
                SinavId = sinavId,
                SinavDosyaId = dosya.Id,
                SatirNumarasi = satir,
                HamOgrenciNo = dize.OgrenciNo.Kisalt(50),
                HamTamAd = dize.TamAd.Kisalt(200),
                Kitapcik = dize.Kitapcik?.Kisalt(5),
                HamCevaplar = dize.Cevaplar
            });
        }
        await DamgaSablonSurumuAsync(sinav, sablonId, ct);
        await db.SaveChangesAsync(ct);

        var eslestirme = await EslestirAsync(sinav, ct);
        uyarilar.AddRange(eslestirme.Uyarilar);
        var ozet = await notlandirma.NotAsync(sinav, ct);
        uyarilar.AddRange(ozet.Uyarilar);

        return new OptikIceAktarmaSonucDto(dosya.Id, dosya.AsilDosyaAdi, dizeler.Count, eslestirme.Eslesen, eslestirme.Olusturulan,
            eslestirme.Yinelenenler, eslestirme.Eslesmeyen, ozet.NotlananSayi,
            uyarilar.Count > EnFazlaUyarilar
                ? [.. uyarilar.Take(EnFazlaUyarilar), $"... ve {uyarilar.Count - EnFazlaUyarilar} uyarı daha."]
                : uyarilar,
            eslestirme.Onerilen);
    }

    /// <summary>Optik dosyayı ve kayıtlarını kaldırır; sonuçlar yeniden hesaplanır (listedekiler devamsız kalır).</summary>
    public async Task KaldirAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        SinavKurallari.NotlanabilirDogrula(sinav);
        db.SinavDosyalari.RemoveRange(await db.SinavDosyalari.Where(f => f.SinavId == sinavId && f.Cesit == DosyaCesiti.OptikVeri).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
        await notlandirma.NotAsync(sinav, ct);
    }

    public record EslestirmeOzeti(int Eslesen, int Olusturulan, int Yinelenenler, int Eslesmeyen, int Onerilen, List<string> Uyarilar);

    /// <summary>
    /// Elle eşleştirilmemiş ve çıkarılmamış kayıtları yeniden eşleştirir (sınıf listesi değiştiğinde de çağrılır).
    /// Puanlamaz; ardından <see cref="GradingService.GradeAsync"/> çağrılmalı.
    /// </summary>
    public async Task<EslestirmeOzeti> EslestirAsync(Sinav sinav, CancellationToken ct)
    {
        var kayitlar = await db.OptikKayitlar.Where(r => r.SinavId == sinav.Id).OrderBy(r => r.SatirNumarasi).ToListAsync(ct);
        var liste = await db.SinavOgrencileri.AsNoTracking()
            .Where(s => s.SinavId == sinav.Id)
            .Select(s => new OgrenciEslestiricisi.Aday(s.OgrenciId, s.Ogrenci.OgrenciNo, s.Ogrenci.TamAd))
            .ToListAsync(ct);
        var kullanmaListesi = liste.Count > 0;
        var numarayaGoreListe = liste.ToDictionary(s => s.OgrenciNo);

        var alinan = kayitlar
            .Where(r => r.EslestirmeDurumu == EslestirmeDurumu.ElleEslesen && r.OnerilenOgrenciId is not null)
            .Select(r => r.OnerilenOgrenciId!.Value)
            .ToHashSet();

        var bekleyen = kayitlar.Where(r => r.EslestirmeDurumu is not (EslestirmeDurumu.ElleEslesen or EslestirmeDurumu.Yoksayilan)).ToList();
        var numaralar = bekleyen.Select(r => r.HamOgrenciNo.Trim()).Where(GecerliOgrenciNoMu).Distinct().ToList();
        var ogrenciler = kullanmaListesi
            ? new Dictionary<string, Ogrenci>()
            : await db.Ogrenciler.Where(s => numaralar.Contains(s.OgrenciNo)).ToDictionaryAsync(s => s.OgrenciNo, ct);

        int eslesen = 0, olusturulan = 0, yinelenenler = 0, eslesmeyen = 0, onerilen = 0;
        var uyarilar = new List<string>();
        var gorulen = new HashSet<string>();
        foreach (var kayit in bekleyen)
        {
            kayit.OnerilenOgrenciId = null;
            kayit.EslestirmePuani = null;
            kayit.Not = null;
            var no = kayit.HamOgrenciNo.Trim();

            if (!GecerliOgrenciNoMu(no))
            {
                kayit.EslestirmeDurumu = EslestirmeDurumu.Eslesmeyen;
                kayit.Not = "Öğrenci numarası okunamadı; elle eşleştirilmeli.";
                eslesmeyen++;
            }
            else if (!gorulen.Add(no))
            {
                kayit.EslestirmeDurumu = EslestirmeDurumu.Yinelenen;
                kayit.Not = "Bu öğrenci numarası dosyada daha önce geçiyor; ilk satır kullanıldı.";
                yinelenenler++;
                uyarilar.Add($"Satır {kayit.SatirNumarasi}: {no} numarası tekrar ediyor.");
            }
            else if (kullanmaListesi)
            {
                if (numarayaGoreListe.TryGetValue(no, out var listelenen) && alinan.Add(listelenen.OgrenciId))
                {
                    kayit.EslestirmeDurumu = EslestirmeDurumu.OtomatikEslesen;
                    kayit.OnerilenOgrenciId = listelenen.OgrenciId;
                    eslesen++;
                }
                else
                {
                    kayit.EslestirmeDurumu = EslestirmeDurumu.Eslesmeyen;
                    kayit.Not = "Numara sınıf listesinde yok.";
                    eslesmeyen++;
                }
            }
            else
            {
                if (!ogrenciler.TryGetValue(no, out var ogrenci))
                {
                    ogrenci = new Ogrenci
                    {
                        OgrenciNo = no,
                        TamAd = kayit.HamTamAd.Length > 0 ? kayit.HamTamAd : "(ad okunamadı)"
                    };
                    db.Ogrenciler.Add(ogrenci);
                    ogrenciler[no] = ogrenci;
                    kayit.Not = "Yeni öğrenci kaydı oluşturuldu.";
                    olusturulan++;
                }
                if (alinan.Add(ogrenci.Id))
                {
                    kayit.EslestirmeDurumu = EslestirmeDurumu.OtomatikEslesen;
                    kayit.OnerilenOgrenciId = ogrenci.Id;
                    eslesen++;
                }
                else
                {
                    kayit.EslestirmeDurumu = EslestirmeDurumu.Yinelenen;
                    kayit.Not = "Bu öğrenci başka bir satırla elle eşleştirilmiş.";
                    yinelenenler++;
                }
            }
        }

        // Sınıf listesinde bulunamayan satırlar için numarası ya da adı benzeyen, henüz eşleşmemiş öğrenci önerilir.
        if (kullanmaListesi)
        {
            var serbest = liste.Where(s => !alinan.Contains(s.OgrenciId)).ToList();
            foreach (var kayit in bekleyen.Where(r => r.EslestirmeDurumu == EslestirmeDurumu.Eslesmeyen))
            {
                if (OgrenciEslestiricisi.Oner(kayit.HamOgrenciNo.Trim(), kayit.HamTamAd, serbest) is not { } isabet)
                    continue;
                kayit.EslestirmeDurumu = EslestirmeDurumu.OnerilenEslestirme;
                kayit.OnerilenOgrenciId = isabet.Ogrenci.OgrenciId;
                kayit.EslestirmePuani = Math.Round(isabet.Puan, 2);
                kayit.Not = $"Öneri: {isabet.Ogrenci.OgrenciNo} {isabet.Ogrenci.TamAd}";
                eslesmeyen--;
                onerilen++;
            }
        }

        await db.SaveChangesAsync(ct);
        return new EslestirmeOzeti(eslesen, olusturulan, yinelenenler, eslesmeyen, onerilen, uyarilar);
    }

    /// <summary>Soru sayısı değiştiğinde saklanan dosyadan cevapları yeniden okur (eşleştirmeler korunur).</summary>
    public async Task YenidenAyristirAsync(Sinav sinav, CancellationToken ct)
    {
        if (sinav.OptikSablonId is not { } sablonId)
            return;
        var dosya = await db.SinavDosyalari.AsNoTracking()
            .Where(f => f.SinavId == sinav.Id && f.Cesit == DosyaCesiti.OptikVeri)
            .Select(f => new { f.Id, f.Icerik!.Veri })
            .FirstOrDefaultAsync(ct);
        if (dosya is null)
            return;

        var sablon = await db.OptikSablonlar.AsNoTracking().FirstAsync(t => t.Id == sablonId, ct);
        var dizeler = DizelerOku(sablon, dosya.Veri).ToDictionary(l => l.Satir, l => l.Metin);
        var kayitlar = await db.OptikKayitlar.Where(r => r.SinavDosyaId == dosya.Id).ToListAsync(ct);
        foreach (var kayit in kayitlar)
            if (dizeler.TryGetValue(kayit.SatirNumarasi, out var metin))
                kayit.HamCevaplar = OptikDizeAyristiricisi.Ayristir(sablon, metin, SinavKurallari.CoktanSecmeliSayisi(sinav)).Cevaplar;
        await DamgaSablonSurumuAsync(sinav, sablonId, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>3.5 Optik verinin hangi şablon sürümüyle okunduğu sınava yazılır.</summary>
    private async Task DamgaSablonSurumuAsync(Sinav sinav, Guid sablonId, CancellationToken ct)
    {
        var surum = (await Surumleme.EnSonAsync(db, Surumleme.OptikSablon, sablonId, ct)).GetValueOrDefault("");
        var izlenen = await db.Sinavlar.IgnoreQueryFilters().FirstAsync(e => e.Id == sinav.Id, ct);
        izlenen.OptikSablonSurumu = surum == 0 ? null : surum;
        sinav.OptikSablonSurumu = izlenen.OptikSablonSurumu;
    }

    /// <summary>
    /// Dosyadaki işaretli en son cevap konumu: sınav oluşturulurken soru sayısı tahmini için.
    /// Hiç işaret yoksa null.
    /// </summary>
    public static int? SoruSayisiCikarsa(OptikSablon sablon, byte[] veri)
    {
        var son = 0;
        foreach (var (_, metin) in DizelerOku(sablon, veri))
        {
            var cevaplar = OptikDizeAyristiricisi.Ayristir(sablon, metin, EnFazlaSorular).Cevaplar;
            var dizin = cevaplar.TrimEnd(OptikDizeAyristiricisi.BosSimge).Length;
            son = Math.Max(son, dizin);
        }
        return son == 0 ? null : son;
    }

    /// <summary>Yüklü optik dosyanın bilgisi; yoksa null.</summary>
    public async Task<SinifListesiDosyaDto?> DosyaGetirAsync(Guid sinavId, CancellationToken ct)
    {
        await erisim.GorunurGetirAsync(sinavId, ct);
        return await db.SinavDosyalari.AsNoTracking()
            .Where(f => f.SinavId == sinavId && f.Cesit == DosyaCesiti.OptikVeri)
            .Select(f => new SinifListesiDosyaDto(f.Id, f.AsilDosyaAdi, f.BoyutBaytlari, f.OlusturmaZamani))
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Dosyaya bakarak sınav ayarlarını tahmin eder: işaretli en son cevap konumu (soru sayısı) ve
    /// satırlarda geçen en büyük kitapçık harfi (kitapçık sayısı).
    /// </summary>
    public async Task<(int? SoruSayisi, int KitapcikSayisi)> InceleAsync(Guid sablonId, byte[] veri, CancellationToken ct)
    {
        var sablon = await db.OptikSablonlar.AsNoTracking().FirstOrDefaultAsync(t => t.Id == sablonId, ct)
            ?? throw new HataliIstekHatasi("Optik şablon bulunamadı.", "OpticalTemplateId");
        var kitapciklar = DizelerOku(sablon, veri)
            .Select(l => OptikDizeAyristiricisi.Ayristir(sablon, l.Metin, 1).Kitapcik)
            .Where(b => b is { Length: 1 } && b[0] is >= 'A' and <= 'F')
            .Select(b => b![0] - 'A' + 1)
            .DefaultIfEmpty(1)
            .Max();
        return (SoruSayisiCikarsa(sablon, veri), kitapciklar);
    }

    public static bool GecerliOgrenciNoMu(string value) =>
        value.Length is > 0 and <= OgrenciNoEnFazlaUzunluk && value.All(char.IsLetterOrDigit);

    private static List<(int Satir, string Metin)> DizelerOku(OptikSablon sablon, byte[] veri)
    {
        if (veri.Length == 0)
            throw new HataliIstekHatasi("Dosya boş.");
        if (veri.Length > EnFazlaDosyaBaytlari)
            throw new HataliIstekHatasi($"Dosya en fazla {EnFazlaDosyaBaytlari / 1024 / 1024} MB olabilir.");

        var dizeler = Coz(veri, sablon.Kodlama)
            .Split('\n')
            .Select((metin, i) => (Satir: i + 1, Metin: metin.TrimEnd('\r')))
            .Where(l => l.Metin.Trim().Length > 0)
            .ToList();
        if (dizeler.Count == 0)
            throw new HataliIstekHatasi("Dosyada okunacak satır yok.");
        if (dizeler.Count > EnFazlaSatirlar)
            throw new HataliIstekHatasi($"Dosya en fazla {EnFazlaSatirlar} satır içerebilir.");
        return dizeler;
    }

    private static string Coz(byte[] veri, string? kodlamaAdi)
    {
        var kodlama = Encoding.GetEncoding(kodlamaAdi ?? "UTF-8");
        using var okuyucu = new StreamReader(new MemoryStream(veri), kodlama, detectEncodingFromByteOrderMarks: true);
        return okuyucu.ReadToEnd();
    }
}
