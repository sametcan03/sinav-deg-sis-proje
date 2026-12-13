using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.DataAccess.Seeding;

/// <summary>
/// Sunum/deneme için dolu demo verisi (Seed:DemoData=true; Seed:DemoPassword ile demo hesapları açılmış olmalı).
/// Demo öğretim elemanının bölümünde: açık dönemde iki ders (biri vize+final tamam, biri yalnız vize), geçen yılın
/// kapalı döneminde aynı ders, öğrenme çıktıları ve soru eşleştirmeleri, 40 öğrencinin optik sonuçları, bir önlem,
/// bir devamsızlık işareti ve onay bekleyen iki talep. Bir kez yüklenir (DEMO101 varsa atlanır); veriler "DEMO" ile başlar.
/// </summary>
public static class DemoVeriTohumlayicisi
{
    private const string Kod1 = "DEMO101", Kod2 = "DEMO205";

    private static readonly string[] IlkAdlar =
        ["Ahmet", "Ayşe", "Mehmet", "Zeynep", "Mustafa", "Elif", "Emre", "Fatma", "Burak", "Merve", "Can", "Selin", "Yusuf", "Büşra", "Kerem", "Esra", "Onur", "Derya", "Hakan", "Gizem"];
    private static readonly string[] SonAdlar =
        ["Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Aydın", "Öztürk", "Arslan", "Doğan", "Kılıç", "Aslan", "Çetin", "Koç", "Kurt", "Özdemir"];

    public static async Task TohumAsync(IServiceProvider servisler, bool etkin, CancellationToken ct = default)
    {
        if (!etkin)
            return;
        using var kapsam = servisler.CreateScope();
        var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDbBaglami>();
        var gunluk = kapsam.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DemoData");

        var ogretimElemani = await db.Kullanicilar.Include(u => u.Bolum).FirstOrDefaultAsync(u => u.Eposta == "demo.ogretim@sds.local", ct);
        var yardimci = await db.Kullanicilar.FirstOrDefaultAsync(u => u.Eposta == "demo.yardimci@sds.local", ct);
        if (ogretimElemani?.Bolum is null)
        {
            gunluk.LogWarning("Demo verisi yüklenmedi: önce Seed:DemoPassword ile demo hesapları açılmalı.");
            return;
        }
        var bolum = ogretimElemani.Bolum;
        if (await db.Dersler.IgnoreQueryFilters().AnyAsync(c => c.Kod == Kod1 && c.BolumId == bolum.Id, ct))
            return;

        var kurallar = await kapsam.ServiceProvider.GetRequiredService<NotKurallariServisi>().FakulteninEnSonuAsync(bolum.FakulteId, ct);
        await db.SaveChangesAsync(ct);

        var acik = await db.AkademikDonemler.Where(t => t.FakulteId == bolum.FakulteId && t.Durum == DonemDurumu.Acik)
            .OrderByDescending(t => t.Yil).ThenByDescending(t => t.Sezon).FirstOrDefaultAsync(ct);
        if (acik is null)
        {
            acik = new AkademikDonem { FakulteId = bolum.FakulteId, Yil = "2026-2027", Sezon = Donem.Guz, NotlandirmaKuralSetId = kurallar.Id };
            db.AkademikDonemler.Add(acik);
        }
        var gecmisYil = OncekiYil(acik.Yil);
        var gecmis = await db.AkademikDonemler.FirstOrDefaultAsync(t => t.FakulteId == bolum.FakulteId && t.Yil == gecmisYil && t.Sezon == acik.Sezon, ct);
        if (gecmis is null)
        {
            gecmis = new AkademikDonem
            {
                FakulteId = bolum.FakulteId, Yil = gecmisYil, Sezon = acik.Sezon, NotlandirmaKuralSetId = kurallar.Id,
                Durum = DonemDurumu.Kapali, KapanisZamani = DateTime.UtcNow.AddMonths(-6)
            };
            db.AkademikDonemler.Add(gecmis);
        }

        var rastgele = new Random(2026);
        var guncel = Ogrenciler("DEMO24", 40, rastgele);
        var onceki = Ogrenciler("DEMO23", 36, rastgele);
        db.Ogrenciler.AddRange(guncel.Concat(onceki).Where(s => !db.Ogrenciler.Any(x => x.OgrenciNo == s.OgrenciNo)));
        await db.SaveChangesAsync(ct);
        guncel = await db.Ogrenciler.Where(s => s.OgrenciNo.StartsWith("DEMO24")).OrderBy(s => s.OgrenciNo).ToListAsync(ct);
        onceki = await db.Ogrenciler.Where(s => s.OgrenciNo.StartsWith("DEMO23")).OrderBy(s => s.OgrenciNo).ToListAsync(ct);

        var sinavlar = new List<Sinav>();
        // Geçen yıl: aynı ders, vize + final (çıktı 4 zayıf).
        var gecmisDers = YeniDers(db, Kod1, "Algoritma ve Programlama (Demo)", gecmis, bolum, ogretimElemani, null);
        var gecmisCiktilar = Ciktilar(db, gecmisDers);
        sinavlar.Add(YeniSinav(db, gecmisDers, ogretimElemani, "Vize", SinavTuru.Vize, new DateOnly(2025, 11, 12), onceki, gecmisCiktilar, rastgele, zayif: 3, yetenek: 0.55));
        sinavlar.Add(YeniSinav(db, gecmisDers, ogretimElemani, "Final", SinavTuru.Final, new DateOnly(2026, 1, 14), onceki, gecmisCiktilar, rastgele, zayif: 3, yetenek: 0.58));

        // Bu dönem: aynı ders (vize + final, önlem sonrası çıktı 4 iyileşmiş) ve yalnız vizesi yapılmış ikinci ders.
        var ders1 = YeniDers(db, Kod1, "Algoritma ve Programlama (Demo)", acik, bolum, ogretimElemani, yardimci);
        var ciktilar1 = Ciktilar(db, ders1);
        var vize1 = YeniSinav(db, ders1, ogretimElemani, "Vize", SinavTuru.Vize, new DateOnly(2026, 11, 10), guncel, ciktilar1, rastgele, zayif: -1, yetenek: 0.62);
        var final1 = YeniSinav(db, ders1, ogretimElemani, "Final", SinavTuru.Final, new DateOnly(2027, 1, 12), guncel, ciktilar1, rastgele, zayif: -1, yetenek: 0.64);
        sinavlar.AddRange([vize1, final1]);
        var ders2 = YeniDers(db, Kod2, "Veri Yapıları (Demo)", acik, bolum, ogretimElemani, null);
        sinavlar.Add(YeniSinav(db, ders2, ogretimElemani, "Vize", SinavTuru.Vize, new DateOnly(2026, 11, 14), guncel.Take(32).ToList(), Ciktilar(db, ders2), rastgele, zayif: 1, yetenek: 0.5));
        await db.SaveChangesAsync(ct);

        var notlandirma = kapsam.ServiceProvider.GetRequiredService<NotlandirmaServisi>();
        foreach (var sinav in sinavlar)
            await notlandirma.NotAsync(sinav, ct);

        foreach (var (ders, sinav, oran) in new[] { (gecmisDers, sinavlar[1], 42m), (ders1, final1, 68m) })
            db.IyilestirmeIslemleri.Add(new IyilestirmeIslemi
            {
                SinavId = sinav.Id, DersId = ders.Id, Kaynak = "Elle", Durum = "Own", CiktiNumarasi = 4, SoruNumaralari = "4, 8, 12",
                Metin = "ÖÇ4 (özyineleme) için haftalık uygulama saati eklenecek ve ara değerlendirme yapılacak.",
                TabanOrani = oran, OlusturanKullaniciId = ogretimElemani.Id
            });
        db.DersOgrenciBasarisizliklari.Add(new DersOgrenciBasarisizligi
        {
            DersId = ders1.Id, OgrenciId = guncel[^1].Id, Cesit = DersKalmaTuru.Katilim,
            Not = "Devamsızlık sınırı aşıldı (demo).", IsaretleyenKullaniciId = ogretimElemani.Id
        });
        db.OnayIstekleri.Add(new OnayIstegi
        {
            Cesit = OnayCesiti.DersAcik, IsteyenKullaniciId = ogretimElemani.Id, BolumId = bolum.Id, FakulteId = bolum.FakulteId,
            Baslik = "DEMO310 Yapay Zekaya Giriş (Demo)", IstekNotu = "Seçmeli ders olarak açılması isteniyor.",
            Yuk = JsonSerializer.Serialize(new { kod = "DEMO310", ad = "Yapay Zekaya Giriş (Demo)", yariyil = 5, kredi = 3, akts = 5,
                akademikDonemId = acik.Id, bolumId = bolum.Id })
        });
        db.OnayIstekleri.Add(new OnayIstegi
        {
            Cesit = OnayCesiti.OptikSablonDegisikligi, IsteyenKullaniciId = ogretimElemani.Id, BolumId = bolum.Id, FakulteId = bolum.FakulteId,
            Baslik = "Yeni optik form: Demo 100 soruluk form", IstekNotu = "Yeni optik okuyucu formu için.",
            Yuk = JsonSerializer.Serialize(new { ad = "Demo 100 soruluk form", ogrenciNoBaslatma = 1, ogrenciNoBitis = 10, tamAdBaslatmasi = 11,
                tamAdBitisi = 40, kitapcikBaslatmasi = 41, kitapcikBitisi = 41, cevaplarBaslatmasi = 43, secenekSayisi = 5, bosIsaret = " ", cokluIsaret = "*", aktifMi = true })
        });
        db.DenetimKayitlari.Add(new DenetimGunlugu
        {
            GerceklesmeZamani = DateTime.UtcNow, KullaniciEpostasi = "system", Islem = DenetimIslemleri.Olusturma, VarlikTuru = "Course",
            VarlikId = ders1.Id.ToString(), Ozet = "Demo verisi yüklendi (seed)."
        });
        await db.SaveChangesAsync(ct);
        gunluk.LogInformation("Demo verisi yüklendi: {Department} bölümünde {Count} sınav.", bolum.Ad, sinavlar.Count);
    }

    /// <summary>
    /// Açık dönemde örnek ders kataloğu (Seed:DemoData=true): eksik dersleri açar ve öğretim elemanlarına atar.
    /// Demo hesaplarının birkaç dersi olur; kalan dersler bölümdeki diğer öğretim elemanlarına (kurum verisinden gelenler)
    /// sırayla dağıtılır. Kod dönemde zaten varsa (silinmiş olsa bile) dokunulmaz; her açılışta yalnız eksikler eklenir.
    /// </summary>
    public static async Task TohumDersKataloguAsync(IServiceProvider servisler, bool etkin, CancellationToken ct = default)
    {
        if (!etkin)
            return;
        using var kapsam = servisler.CreateScope();
        var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDbBaglami>();
        var gunluk = kapsam.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DemoData");
        var demo = await db.Kullanicilar.Include(u => u.Bolum).Where(u => u.Eposta.StartsWith("demo.") && u.Eposta.EndsWith("@sds.local"))
            .ToDictionaryAsync(u => u.Eposta, ct);
        if (!demo.TryGetValue("demo.ogretim@sds.local", out var ogretmen) || ogretmen.Bolum is null)
            return;
        var bolum = ogretmen.Bolum;
        var acik = await db.AkademikDonemler.Where(t => t.FakulteId == bolum.FakulteId && t.Durum == DonemDurumu.Acik)
            .OrderByDescending(t => t.Yil).ThenByDescending(t => t.Sezon).FirstOrDefaultAsync(ct);
        if (acik is null)
            return;

        Kullanici? Demo(string ad) => demo.GetValueOrDefault($"demo.{ad}@sds.local");
        var baskan = Demo("bolumbaskani");
        var yardimci = Demo("yardimci");
        // Bölümdeki diğer öğretim elemanları (Dekanlık rolü olanlar hariç), ada göre sırayla.
        var kadro = (await db.Kullanicilar.Where(u => u.BolumId == bolum.Id && u.AktifMi && !u.Eposta.StartsWith("demo."))
                .OrderBy(u => u.TamAd).ToListAsync(ct))
            .Where(u => u.Roller.HasFlag(KullaniciRolleri.OgretimElemani) && !u.Roller.HasFlag(KullaniciRolleri.Dekan)).ToList();
        var yardimcilar = kadro.Where(u => u.TamAd.StartsWith("Arş. Gör.")).ToList();
        var ogretmenler = kadro.Except(yardimcilar).ToList();

        (string Kod, string Ad, int Yariyil, int Kredi, int Akts, Kullanici? Sorumlu, Kullanici? Yardimci)[] demoDersleri =
        [
            ("BM102", "Nesne Yönelimli Programlama", 2, 4, 6, ogretmen, yardimci),
            ("BM203", "Veri Tabanı Yönetim Sistemleri", 3, 3, 5, ogretmen, null),
            ("BM301", "İşletim Sistemleri", 5, 3, 5, baskan, yardimci),
            ("BM305", "Bilgisayar Ağları", 5, 3, 5, baskan, null),
            ("BM207", "Yazılım Mühendisliği", 3, 3, 5, yardimci, ogretmen)
        ];
        (string Kod, string Ad, int Yariyil, int Kredi, int Akts)[] katalog =
        [
            ("BM101", "Bilgisayar Mühendisliğine Giriş", 1, 2, 3), ("BM104", "Ayrık Matematik", 2, 3, 5),
            ("BM201", "Mantık Devreleri", 3, 3, 5), ("BM204", "Mikroişlemciler", 4, 3, 5),
            ("BM206", "Algoritma Analizi", 4, 3, 5), ("BM302", "Biçimsel Diller ve Otomatlar", 5, 3, 5),
            ("BM303", "Yapay Zeka", 5, 3, 5), ("BM304", "Bilgisayar Grafikleri", 6, 3, 5),
            ("BM306", "Web Programlama", 6, 3, 5), ("BM401", "Görüntü İşleme", 7, 3, 5),
            ("BM402", "Makine Öğrenmesi", 7, 3, 5), ("BM403", "Bilgi Güvenliği", 7, 3, 5),
            ("BM404", "Mobil Programlama", 8, 3, 5), ("BM405", "Bulut Bilişim", 8, 3, 5),
            ("BM406", "Derin Öğrenme", 8, 3, 5), ("BM407", "Gömülü Sistemler", 7, 3, 5)
        ];
        var planlanan = demoDersleri.ToList();
        for (var i = 0; i < katalog.Length && ogretmenler.Count > 0; i++)
        {
            var c = katalog[i];
            planlanan.Add((c.Kod, c.Ad, c.Yariyil, c.Kredi, c.Akts, ogretmenler[i % ogretmenler.Count],
                yardimcilar.Count > 0 ? yardimcilar[i % yardimcilar.Count] : null));
        }

        var mevcut = (await db.Dersler.IgnoreQueryFilters().Where(c => c.AkademikDonemId == acik.Id).Select(c => c.Kod).ToListAsync(ct)).ToHashSet();
        var eklenen = 0;
        foreach (var c in planlanan.Where(c => c.Sorumlu is not null && !mevcut.Contains(c.Kod)))
        {
            var ders = new Ders
            {
                Kod = c.Kod, Ad = c.Ad, AkademikDonemId = acik.Id, BolumId = bolum.Id,
                Yariyil = c.Yariyil, Kredi = c.Kredi, Akts = c.Akts, VizeAgirligi = 40
            };
            db.Dersler.Add(ders);
            db.DersOgretimElemanlari.Add(new DersOgretimElemani { DersId = ders.Id, KullaniciId = c.Sorumlu!.Id, Rol = DersRolu.Sorumlu });
            if (c.Yardimci is not null && c.Yardimci.Id != c.Sorumlu.Id)
                db.DersOgretimElemanlari.Add(new DersOgretimElemani { DersId = ders.Id, KullaniciId = c.Yardimci.Id, Rol = DersRolu.Yardimci });
            eklenen++;
        }
        if (eklenen == 0)
            return;
        db.DenetimKayitlari.Add(new DenetimGunlugu
        {
            GerceklesmeZamani = DateTime.UtcNow, KullaniciEpostasi = "system", Islem = DenetimIslemleri.Olusturma, VarlikTuru = "Course",
            VarlikId = acik.Id.ToString(), Ozet = $"Örnek ders kataloğu yüklendi (seed): {eklenen} ders."
        });
        await db.SaveChangesAsync(ct);
        gunluk.LogInformation("Örnek ders kataloğu: {Count} ders açıldı ve öğretim elemanlarına atandı.", eklenen);
    }

    private static string OncekiYil(string yil) =>
        yil.Split('-') is [var a, var b] && int.TryParse(a, out var x) && int.TryParse(b, out var y) ? $"{x - 1}-{y - 1}" : "2025-2026";

    private static List<Ogrenci> Ogrenciler(string onek, int sayi, Random rastgele) =>
        Enumerable.Range(1, sayi).Select(i => new Ogrenci
        {
            OgrenciNo = $"{onek}{i:D4}",
            TamAd = $"{IlkAdlar[rastgele.Next(IlkAdlar.Length)]} {SonAdlar[rastgele.Next(SonAdlar.Length)]}"
        }).ToList();

    private static Ders YeniDers(UygulamaDbBaglami db, string kod, string ad, AkademikDonem donem, Bolum bolum, Kullanici ogretimElemani, Kullanici? yardimci)
    {
        var ders = new Ders
        {
            Kod = kod, Ad = ad, AkademikDonem = donem, AkademikDonemId = donem.Id, BolumId = bolum.Id,
            Yariyil = 3, Kredi = 3, Akts = 5, VizeAgirligi = 40
        };
        db.Dersler.Add(ders);
        db.DersOgretimElemanlari.Add(new DersOgretimElemani { DersId = ders.Id, KullaniciId = ogretimElemani.Id, Rol = DersRolu.Sorumlu });
        if (yardimci is not null)
            db.DersOgretimElemanlari.Add(new DersOgretimElemani { DersId = ders.Id, KullaniciId = yardimci.Id, Rol = DersRolu.Yardimci });
        return ders;
    }

    private static List<OgrenmeCiktisi> Ciktilar(UygulamaDbBaglami db, Ders ders)
    {
        string[] metinler =
        [
            "Problemleri çözmek için algoritma tasarlar.",
            "Temel veri türlerini ve kontrol yapılarını kullanır.",
            "Fonksiyonlarla modüler program yazar.",
            "Özyinelemeli çözümler geliştirir ve analiz eder."
        ];
        var listeleme = metinler.Select((t, i) => new OgrenmeCiktisi { DersId = ders.Id, Numara = i + 1, Aciklama = t }).ToList();
        db.OgrenmeCiktilari.AddRange(listeleme);
        return listeleme;
    }

    /// <param name="weak">Başarısı düşük tutulacak çıktının sırası (0 tabanlı); -1 = yok.</param>
    private static Sinav YeniSinav(UygulamaDbBaglami db, Ders ders, Kullanici ogretimElemani, string ad, SinavTuru tur, DateOnly tarih,
        List<Ogrenci> ogrenciler, List<OgrenmeCiktisi> ciktilar, Random rastgele, int zayif, double yetenek)
    {
        const int soruSayisi = 20;
        var sinav = new Sinav
        {
            DersId = ders.Id, Ad = ad, Tur = tur, Bicim = SinavBicimi.CokluSecim, Durum = SinavDurumu.Tamamlanan,
            SinavTarihi = tarih, SoruSayisi = soruSayisi, EnFazlaPuan = 100, KitapcikSayisi = 1, OlusturanKullaniciId = ogretimElemani.Id
        };
        db.Sinavlar.Add(sinav);

        var anahtar = new string(Enumerable.Range(0, soruSayisi).Select(_ => (char)('A' + rastgele.Next(5))).ToArray());
        var cevapAnahtari = new CevapAnahtari { SinavId = sinav.Id, Kitapcik = "A" };
        for (var i = 1; i <= soruSayisi; i++)
        {
            var soru = new SinavSorusu { SinavId = sinav.Id, Numara = i, EnFazlaSkorlar = 5, Konu = $"Konu {(i - 1) % 4 + 1}" };
            db.SinavSorulari.Add(soru);
            db.SoruCiktilari.Add(new SoruCiktisi
            {
                SinavSoruId = soru.Id, OgrenmeCiktiId = ciktilar[(i - 1) % ciktilar.Count].Id,
                Durum = BaglantiDurumu.Onayli, Kaynak = BaglantiKaynagi.Elle, BirincilMi = true
            });
            cevapAnahtari.Ogeler.Add(new CevapAnahtarOgesi { Konum = i, DogruSecenekler = anahtar[i - 1].ToString() });
        }
        db.CevapAnahtarlari.Add(cevapAnahtari);

        var dizeler = new StringBuilder();
        var dosya = new SinavDosyasi
        {
            SinavId = sinav.Id, Cesit = DosyaCesiti.OptikVeri, AsilDosyaAdi = $"{ders.Kod}-{ad.ToLowerInvariant()}-optik.txt",
            IcerikTuru = "text/plain", Kodlama = "UTF-8", YukleyenKullaniciId = ogretimElemani.Id
        };
        var satir = 0;
        foreach (var ogrenci in ogrenciler)
        {
            db.SinavOgrencileri.Add(new SinavOgrencisi { SinavId = sinav.Id, OgrenciId = ogrenci.Id });
            if (rastgele.NextDouble() < 0.05)
                continue; // sınava girmedi
            var duzey = Math.Clamp(yetenek + (rastgele.NextDouble() - 0.5) * 0.6, 0.1, 0.98);
            var cevaplar = new char[soruSayisi];
            for (var i = 0; i < soruSayisi; i++)
            {
                var p = (i % ciktilar.Count) == zayif ? duzey * 0.55 : duzey;
                var liste = rastgele.NextDouble();
                cevaplar[i] = liste < p ? anahtar[i] : liste < p + 0.08 ? '-' : (char)('A' + (anahtar[i] - 'A' + 1 + rastgele.Next(4)) % 5);
            }
            var metin = new string(cevaplar);
            dizeler.AppendLine($"{ogrenci.OgrenciNo,-10}{ogrenci.TamAd,-30}A {metin}");
            db.OptikKayitlar.Add(new OptikKayit
            {
                SinavId = sinav.Id, SinavDosyaId = dosya.Id, SatirNumarasi = ++satir, HamOgrenciNo = ogrenci.OgrenciNo, HamTamAd = ogrenci.TamAd,
                Kitapcik = "A", HamCevaplar = metin, EslestirmeDurumu = EslestirmeDurumu.OtomatikEslesen, OnerilenOgrenciId = ogrenci.Id
            });
        }
        var veri = Encoding.UTF8.GetBytes(dizeler.ToString());
        dosya.BoyutBaytlari = veri.Length;
        dosya.Sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(veri));
        dosya.Icerik = new SinavDosyaIcerigi { SinavDosyaId = dosya.Id, Veri = veri };
        db.SinavDosyalari.Add(dosya);
        return sinav;
    }
}
