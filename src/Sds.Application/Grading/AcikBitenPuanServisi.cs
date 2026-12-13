using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>
/// Açık uçlu (klasik) sınav notları. Excel'de OGRENCINO ve SINAVNOTU sütunları beklenir; isteğe bağlı
/// S1..Sn sütunlarıyla soru bazında puan verilirse kazanım analizi de yapılabilir (toplam bu sütunlardan
/// hesaplanır). Not hücresi boş ya da "G" olan öğrenci sınava girmemiş sayılır. Yeni dosya öncekinin yerini alır.
/// </summary>
public class AcikBitenPuanServisi(
    IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, SinavErisimi erisim, ITabloOkuyucusu okuyucu, NotlandirmaServisi notlandirma)
{
    public static readonly string[] PuanSutunlari = ["SINAVNOTU", "SINAV NOTU", "NOT", "PUAN", "TOPLAM", "TOPLAMPUAN"];
    private static readonly HashSet<string> DevamsizIsaretler = ["G", "GIRMEDI", "GR", "DZ", "DEVAMSIZ", "-"];

    public Task<AcikBitenIceAktarmaSonucDto> IceAktarAsync(
        Guid sinavId, string dosyaAdi, string icerikTuru, byte[] veri, CancellationToken ct) =>
        IceAktarAsync(sinavId, dosyaAdi, icerikTuru, veri, null, ct);

    /// <summary>
    /// Not dosyası. Açık uçlu sınavda bütün sorular (ya da toplam), karma sınavda yalnız açık uçlu soruların S sütunları.
    /// Dosya girilmiş notları değiştiriyorsa (ya da dosyada olmayan öğrencinin notunu siliyorsa) gerekçe zorunlu;
    /// her değişiklik eski/yeni değerle kayda geçer.
    /// </summary>
    public async Task<AcikBitenIceAktarmaSonucDto> IceAktarAsync(
        Guid sinavId, string dosyaAdi, string icerikTuru, byte[] veri, string? gerekce, CancellationToken ct)
    {
        var sinav = await SinavYukleAsync(sinavId, ct, izinVermeKarma: true);
        var karma = sinav.Bicim == SinavBicimi.Karma;
        var sorular = (await db.SinavSorulari.Where(q => q.SinavId == sinavId).OrderBy(q => q.Numara).ToListAsync(ct))
            .Where(q => SinavKurallari.AcikSoruMi(sinav, q.Numara)).ToList();

        var tablo = SayfaTablosu.Oku(okuyucu, dosyaAdi, veri, SinifListesiServisi.OgrenciNoSutunlar);
        var yokSutun = tablo.Sutun(SinifListesiServisi.OgrenciNoSutunlar);
        var adSutunu = tablo.Sutun(SinifListesiServisi.TamAdSutunlari);
        var toplamSutunu = karma ? null : tablo.Sutun(PuanSutunlari);
        var soruSutunlari = sorular.ToDictionary(q => q.Numara, q => tablo.Sutun($"S{q.Numara}", $"SORU{q.Numara}", $"SORU {q.Numara}"));
        var soruBasina = soruSutunlari.Values.Any(c => c is not null);
        if (karma && !soruBasina)
            throw new HataliIstekHatasi(
                $"Karma sınavda açık uçlu soruların puanları S sütunlarıyla verilir ({string.Join(", ", sorular.Select(q => $"S{q.Numara}"))}).");
        if (toplamSutunu is null && !soruBasina)
            throw new HataliIstekHatasi("Dosyada not sütunu (SINAVNOTU) ya da soru sütunları (S1, S2, ...) olmalı.");

        var uyarilar = new List<string>();
        if (soruBasina && soruSutunlari.Values.Any(c => c is null))
            uyarilar.Add($"Soru sütunlarından bazıları yok ({string.Join(", ", soruSutunlari.Where(c => c.Value is null).Select(c => $"S{c.Key}"))}); bu sorular 0 sayıldı.");

        var satirlar = new Dictionary<string, (string Ad, decimal? Toplam, Dictionary<int, decimal>? Puanlar)>();
        foreach (var (satir, hucreler) in tablo.VeriSatirlari())
        {
            var no = SayfaTablosu.Hucre(hucreler, yokSutun);
            if (!OptikIceAktarmaServisi.GecerliOgrenciNoMu(no))
            {
                uyarilar.Add($"Satır {satir}: öğrenci numarası geçersiz ({no}), atlandı.");
                continue;
            }
            var ad = SayfaTablosu.Hucre(hucreler, adSutunu);
            if (!DeneOkuSatir(sinav, sorular, hucreler, toplamSutunu, soruBasina ? soruSutunlari : null, out var toplam, out var puanlar, out var hata))
            {
                uyarilar.Add($"Satır {satir} ({no}): {hata}");
                continue;
            }
            if (!satirlar.TryAdd(no, (ad, toplam, puanlar)))
                uyarilar.Add($"Satır {satir}: {no} numarası tekrar ediyor; ilk satır kullanıldı.");
        }
        if (satirlar.Count == 0)
            throw new HataliIstekHatasi("Dosyada geçerli öğrenci satırı bulunamadı.");

        // Önceki not dosyası kaldırılır.
        db.SinavDosyalari.RemoveRange(await db.SinavDosyalari.Where(f => f.SinavId == sinavId && f.Cesit == DosyaCesiti.AcikBitenPuanlar).ToListAsync(ct));
        db.SinavDosyalari.Add(new SinavDosyasi
        {
            SinavId = sinavId,
            Cesit = DosyaCesiti.AcikBitenPuanlar,
            AsilDosyaAdi = Path.GetFileName(dosyaAdi).Kisalt(255),
            IcerikTuru = string.IsNullOrWhiteSpace(icerikTuru) ? "application/octet-stream" : icerikTuru.Kisalt(100),
            BoyutBaytlari = veri.Length,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(veri)),
            YukleyenKullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi(),
            Icerik = new SinavDosyaIcerigi { Veri = veri }
        });

        var numaralar = satirlar.Keys.ToList();
        var ogrenciler = await db.Ogrenciler.Where(s => numaralar.Contains(s.OgrenciNo)).ToDictionaryAsync(s => s.OgrenciNo, ct);
        var liste = (await db.SinavOgrencileri.Where(s => s.SinavId == sinavId).Select(s => s.OgrenciId).ToListAsync(ct)).ToHashSet();
        var sonuclar = await db.SinavSonuclari.Include(r => r.Cevaplar).Where(r => r.SinavId == sinavId).ToDictionaryAsync(r => r.OgrenciId, ct);

        // 3.4: dosya girilmiş notları değiştiriyor mu? (veriye dokunmadan önce, gerekçe denetimi için)
        var kullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi();
        var acikIdler = sorular.Select(q => q.Id).ToHashSet();
        var degisiklikler = new List<PuanDegisikligi>();
        void Karsilastir(SinavSonucu r, decimal? toplam, Dictionary<int, decimal>? puanlar)
        {
            var eski = r.Cevaplar.Where(a => acikIdler.Contains(a.SinavSoruId)).ToDictionary(a => a.SinavSoruId, a => a.Puan);
            if (eski.Count > 0)
            {
                foreach (var q in sorular)
                {
                    decimal? once = eski.TryGetValue(q.Id, out var o) ? o : null;
                    decimal? sonra = toplam is null && puanlar is null ? null : puanlar?.GetValueOrDefault(q.Numara);
                    if (puanlar is null && toplam is not null)
                        sonra = once; // yalnız toplam verildi: soru puanı ayrıca kıyaslanmaz, toplam kıyaslanır
                    if (once != sonra)
                        degisiklikler.Add(PuanTabloServisi.Degisiklik(sinavId, r.OgrenciId, q.Numara, once, sonra, gerekce, kullaniciId));
                }
            }
            if (!karma && r.Katilim == KatilimDurumu.Katildi && r.HamPuan is { } was
                && (eski.Count == 0 || (puanlar is null && toplam is not null)) && was != toplam)
                degisiklikler.Add(PuanTabloServisi.Degisiklik(sinavId, r.OgrenciId, null, was, toplam, gerekce, kullaniciId));
        }
        foreach (var (no, (_, toplam, puanlar)) in satirlar)
            if (ogrenciler.TryGetValue(no, out var st) && sonuclar.TryGetValue(st.Id, out var mevcut))
                Karsilastir(mevcut, toplam, puanlar);
        var dosyaIdler = satirlar.Keys.Where(ogrenciler.ContainsKey).Select(no => ogrenciler[no].Id).ToHashSet();
        foreach (var eski in sonuclar.Values.Where(r => !dosyaIdler.Contains(r.OgrenciId)))
            Karsilastir(eski, null, null);
        PuanTabloServisi.GerekceDogrula(degisiklikler.Count, gerekce);

        int olusturulan = 0, notlanan = 0, devamsiz = 0;
        var dosyada = new HashSet<Guid>();
        foreach (var (no, (ad, toplam, puanlar)) in satirlar)
        {
            if (!ogrenciler.TryGetValue(no, out var ogrenci))
            {
                ogrenci = new Ogrenci { OgrenciNo = no, TamAd = ad.Length > 0 ? ad.Kisalt(200) : "(ad yok)" };
                db.Ogrenciler.Add(ogrenci);
                ogrenciler[no] = ogrenci;
                olusturulan++;
            }
            if (liste.Count > 0 && liste.Add(ogrenci.Id))
            {
                db.SinavOgrencileri.Add(new SinavOgrencisi { SinavId = sinavId, OgrenciId = ogrenci.Id });
                uyarilar.Add($"{no} {ogrenci.TamAd} sınıf listesinde yoktu; listeye eklendi.");
            }
            dosyada.Add(ogrenci.Id);

            if (!sonuclar.TryGetValue(ogrenci.Id, out var sonuc))
            {
                sonuc = new SinavSonucu { SinavId = sinavId, OgrenciId = ogrenci.Id };
                db.SinavSonuclari.Add(sonuc);
                sonuclar[ogrenci.Id] = sonuc;
            }
            if (karma)
                AcikParcaUygula(sonuc, sorular, toplam is null ? null : puanlar);
            else
                Uygula(sonuc, sorular, toplam, puanlar);
            if (toplam is null) devamsiz++; else notlanan++;
        }

        // Dosyada olmayanların notu silinir (sınıf listesindeyse devamsız sonuç kalır). Karma sınavda yalnız açık uçlu kısım.
        foreach (var eski in sonuclar.Values.Where(r => !dosyada.Contains(r.OgrenciId)))
        {
            if (karma)
                AcikParcaUygula(eski, sorular, null);
            else if (liste.Contains(eski.OgrenciId))
                Uygula(eski, sorular, null, null);
            else
                db.SinavSonuclari.Remove(eski);
        }

        db.PuanDegisiklikleri.AddRange(degisiklikler);
        await db.SaveChangesAsync(ct);
        await notlandirma.NotAsync(sinav, ct);
        if (!soruBasina)
            uyarilar.Add("Soru bazında puan (S1, S2, ...) olmadığı için kazanım analizi yapılamaz; yalnızca toplam notlar kullanılır.");
        return new AcikBitenIceAktarmaSonucDto(Path.GetFileName(dosyaAdi), satirlar.Count, notlanan, devamsiz, olusturulan, soruBasina, uyarilar);
    }

    /// <summary>Bir öğrencinin notunu elle girer ya da değiştirir (RawScore null: sınava girmedi).</summary>
    public async Task PuanAyarlaAsync(Guid sinavId, Guid ogrenciId, AcikBitenPuanIstegi istek, CancellationToken ct)
    {
        var sinav = await SinavYukleAsync(sinavId, ct);
        var sorular = await db.SinavSorulari.Where(q => q.SinavId == sinavId).OrderBy(q => q.Numara).ToListAsync(ct);
        var sonuc = await db.SinavSonuclari.Include(r => r.Cevaplar)
            .FirstOrDefaultAsync(r => r.SinavId == sinavId && r.OgrenciId == ogrenciId, ct);
        if (sonuc is null)
        {
            if (!await db.SinavOgrencileri.AnyAsync(s => s.SinavId == sinavId && s.OgrenciId == ogrenciId, ct))
                throw new BulunamadiHatasi("Öğrenci bu sınavın listesinde değil.");
            sonuc = new SinavSonucu { SinavId = sinavId, OgrenciId = ogrenciId };
            db.SinavSonuclari.Add(sonuc);
        }

        Dictionary<int, decimal>? puanlar = null;
        var toplam = istek.HamPuan;
        if (istek.SoruPuanlari is { Count: > 0 } qs)
        {
            if (qs.Count != sorular.Count)
                throw new HataliIstekHatasi($"{sorular.Count} sorunun puanı girilmeli.");
            puanlar = new Dictionary<int, decimal>();
            for (var i = 0; i < sorular.Count; i++)
            {
                var value = qs[i] ?? 0;
                if (value < 0 || value > sorular[i].EnFazlaSkorlar)
                    throw new HataliIstekHatasi($"{sorular[i].Numara}. soru en fazla {sorular[i].EnFazlaSkorlar:0.##} puan olabilir.");
                puanlar[sorular[i].Numara] = value;
            }
            toplam = puanlar.Values.Sum();
        }
        if (toplam is { } t && (t < 0 || t > sinav.EnFazlaPuan || decimal.Round(t, 2) != t))
            throw new HataliIstekHatasi($"Not 0 ile {sinav.EnFazlaPuan:0.##} arasında, en fazla 2 ondalık olmalı.");

        // 3.4: girilmiş notun değişikliği gerekçesiyle kayıt altına alınır.
        var eski = sonuc.Katilim == KatilimDurumu.Katildi ? sonuc.HamPuan : null;
        var gerekce = string.IsNullOrWhiteSpace(istek.Gerekce) ? null : istek.Gerekce.Trim();
        if (eski is not null && eski != toplam)
        {
            PuanTabloServisi.GerekceDogrula(1, gerekce);
            db.PuanDegisiklikleri.Add(new PuanDegisikligi
            {
                SinavId = sinavId, OgrenciId = ogrenciId, EskiPuan = eski, YeniPuan = toplam, Gerekce = gerekce,
                DegistirenKullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi()
            });
        }

        Uygula(sonuc, sorular, toplam, puanlar);
        await db.SaveChangesAsync(ct);
        await notlandirma.NotAsync(sinav, ct);
    }

    private async Task<Sinav> SinavYukleAsync(Guid sinavId, CancellationToken ct, bool izinVermeKarma = false)
    {
        var sinav = await erisim.YonetilebilirGetirAsync(sinavId, ct);
        if (!(sinav.Bicim == SinavBicimi.AcikBiten || (izinVermeKarma && sinav.Bicim == SinavBicimi.Karma)))
            throw new HataliIstekHatasi(izinVermeKarma
                ? "Not dosyası açık uçlu ve karma sınavlara yüklenir; çoktan seçmelide optik dosya kullanılır."
                : "Toplam not yalnızca açık uçlu sınavda girilir; karma sınavda puan tablosunu kullanın.");
        SinavKurallari.NotlanabilirDogrula(sinav);
        return sinav;
    }

    /// <summary>Karma sınavın açık uçlu kısmı: yalnız bu soruların puanları değişir; toplamı puanlama hesaplar.</summary>
    private void AcikParcaUygula(SinavSonucu sonuc, List<SinavSorusu> acikSorular, Dictionary<int, decimal>? puanlar)
    {
        var idler = acikSorular.Select(q => q.Id).ToHashSet();
        foreach (var a in sonuc.Cevaplar.Where(a => idler.Contains(a.SinavSoruId)).ToList())
        {
            db.SinavCevaplari.Remove(a);
            sonuc.Cevaplar.Remove(a);
        }
        if (puanlar is null)
            return;
        foreach (var q in acikSorular)
            sonuc.Cevaplar.Add(new SinavCevabi { SinavSonucId = sonuc.Id, SinavSoruId = q.Id, Puan = puanlar.GetValueOrDefault(q.Numara) });
    }

    private void Uygula(SinavSonucu sonuc, List<SinavSorusu> sorular, decimal? toplam, Dictionary<int, decimal>? puanlar)
    {
        db.SinavCevaplari.RemoveRange(sonuc.Cevaplar.ToList());
        sonuc.Cevaplar.Clear();
        sonuc.Kitapcik = null;
        sonuc.OptikKayitId = null;
        if (toplam is null)
        {
            sonuc.Katilim = KatilimDurumu.Devamsiz;
            sonuc.HamPuan = null;
            sonuc.FinalPuani = null;
            return;
        }

        sonuc.Katilim = KatilimDurumu.Katildi;
        sonuc.HamPuan = decimal.Round(toplam.Value, 2);
        if (puanlar is null)
            return;
        foreach (var q in sorular)
            sonuc.Cevaplar.Add(new SinavCevabi { SinavSonucId = sonuc.Id, SinavSoruId = q.Id, Puan = puanlar.GetValueOrDefault(q.Numara) });
    }

    private static bool DeneOkuSatir(
        Sinav sinav, List<SinavSorusu> sorular, IReadOnlyList<string> hucreler, int? toplamSutunu,
        Dictionary<int, int?>? soruSutunlari, out decimal? toplam, out Dictionary<int, decimal>? puanlar, out string hata)
    {
        toplam = null;
        puanlar = null;
        hata = "";

        var toplamMetni = SayfaTablosu.Hucre(hucreler, toplamSutunu);
        if (DevamsizIsaretler.Contains(SayfaTablosu.Normallestir(toplamMetni)) && toplamMetni.Length > 0)
            return true;

        if (soruSutunlari is not null)
        {
            var degerler = new Dictionary<int, decimal>();
            var herhangi = false;
            foreach (var q in sorular)
            {
                if (!SayfaTablosu.DeneAyristirPuan(SayfaTablosu.Hucre(hucreler, soruSutunlari[q.Numara]), out var v))
                {
                    hata = $"S{q.Numara} sayı değil.";
                    return false;
                }
                if (v is { } value)
                {
                    herhangi = true;
                    if (value < 0 || value > q.EnFazlaSkorlar)
                    {
                        hata = $"S{q.Numara} en fazla {q.EnFazlaSkorlar:0.##} puan olabilir ({value}).";
                        return false;
                    }
                }
                degerler[q.Numara] = v ?? 0;
            }
            if (herhangi)
            {
                puanlar = degerler;
                toplam = degerler.Values.Sum();
                return true;
            }
        }

        if (!SayfaTablosu.DeneAyristirPuan(toplamMetni, out var ayristirilan))
        {
            hata = $"not sayı değil ({toplamMetni}).";
            return false;
        }
        if (ayristirilan is { } p && (p < 0 || p > sinav.EnFazlaPuan))
        {
            hata = $"not 0 ile {sinav.EnFazlaPuan:0.##} arasında olmalı ({p}).";
            return false;
        }
        toplam = ayristirilan is { } r ? decimal.Round(r, 2) : null;
        return true;
    }
}
