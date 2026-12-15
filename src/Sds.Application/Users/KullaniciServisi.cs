using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Users;

/// <summary>
/// Kullanıcı hesapları (kurumsal kimlik servisi yokken sistemin kendi arayüzünden; yönerge §2).
/// Dekanlık Yönetimi kendi fakültesinde yalnız yönetici hesaplarını (bölüm başkanı, dekanlık) tanımlar; öğretim elemanı
/// rolü bunlara ek olarak verilebilir. Bölüm Başkanlığı kendi bölümünde yalnızca öğretim elemanı hesaplarını açar,
/// düzenler ve şifrelerini sıfırlar.
/// Her kullanıcı bir bölüme bağlıdır.
/// </summary>
public class KullaniciServisi(IUygulamaDbBaglami db, ISifreOzetleyicisi ozetleyici, IGuncelKullanici guncelKullanici, KurumKapsami kurum)
{
    /// <summary>Bölüm Başkanlığının verebileceği ve yönetebileceği roller.</summary>
    private const KullaniciRolleri BaskanVerilebilir = KullaniciRolleri.OgretimElemani;

    /// <summary>Dekanlığın tanımladığı hesapta bulunması gereken rollerden biri.</summary>
    private const KullaniciRolleri YoneticiRolleri = KullaniciRolleri.BolumBaskani | KullaniciRolleri.Dekan;

    public async Task<List<KullaniciDto>> ListeleAsync(string? arama, CancellationToken ct) =>
        await SatirlarAsync(Ara(await YonetilebilirKullanicilarAsync(ct), arama), ct);

    /// <summary>
    /// Web listesi: Dekanlık fakültedeki herkesi (öğretim elemanı, araştırma görevlisi, yöneticiler) görür. Kalabalık
    /// fakültede sayfa hızlı açılsın diye bölüm süzgeci ve sayfalama vardır; liste bölüme, sonra ada göre sıralıdır.
    /// </summary>
    public async Task<KullaniciSayfasiDto> SayfaAsync(string? arama, Guid? bolumId, int sayfa, CancellationToken ct)
    {
        var tum = await YonetilebilirKullanicilarAsync(ct);
        var bolumler = await tum.Where(u => u.Bolum != null).Select(u => new { u.Bolum!.Id, u.Bolum.Ad }).Distinct()
            .OrderBy(b => b.Ad).ToListAsync(ct);
        var sorgu = Ara(tum, arama);
        if (bolumId is { } b)
            sorgu = sorgu.Where(u => u.BolumId == b);
        var toplam = await sorgu.CountAsync(ct);
        var sayfaSayisi = Math.Max(1, (toplam + SayfaBoyutu - 1) / SayfaBoyutu);
        sayfa = Math.Clamp(sayfa, 1, sayfaSayisi);
        var satirlar = await SatirlarAsync(sorgu, ct, (sayfa - 1) * SayfaBoyutu, SayfaBoyutu);
        return new KullaniciSayfasiDto(satirlar, toplam, sayfa, sayfaSayisi,
            bolumler.Select(x => new Reports.KurumSecenekDto(x.Id, x.Ad)).ToList());
    }

    public const int SayfaBoyutu = 100;

    private static IQueryable<Kullanici> Ara(IQueryable<Kullanici> sorgu, string? arama)
    {
        if (string.IsNullOrWhiteSpace(arama))
            return sorgu;
        var s = arama.Trim().ToLower();
        return sorgu.Where(u => u.Eposta.ToLower().Contains(s) || u.TamAd.ToLower().Contains(s));
    }

    private static async Task<List<KullaniciDto>> SatirlarAsync(IQueryable<Kullanici> sorgu, CancellationToken ct, int atla = 0, int? al = null)
    {
        var sirali = sorgu.OrderBy(u => u.Bolum != null ? u.Bolum.Ad : "").ThenBy(u => u.TamAd).ThenBy(u => u.Id).Skip(atla);
        if (al is { } n)
            sirali = sirali.Take(n);
        var satirlar = await sirali
            .Select(u => new
            {
                u.Id, u.Eposta, u.TamAd, u.KadroNumarasi, u.Roller, u.AktifMi, u.SifreDegistirmesiGerekir,
                u.BolumId,
                BolumAdi = u.Bolum != null ? u.Bolum.Ad : null,
                u.SonGirisZamani, u.KilitliKadar
            })
            .ToListAsync(ct);

        return satirlar.Select(r => new KullaniciDto(r.Id, r.Eposta, r.TamAd, r.KadroNumarasi, r.Roller.AdlaraDonustur(),
            r.AktifMi, r.SifreDegistirmesiGerekir, r.BolumId, r.BolumAdi, r.SonGirisZamani, r.KilitliKadar)).ToList();
    }

    public async Task<KullaniciDto> GetirAsync(Guid id, CancellationToken ct)
    {
        var sorgu = await YonetilebilirKullanicilarAsync(ct);
        var kullanici = await sorgu.Include(u => u.Bolum).FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new BulunamadiHatasi("Kullanıcı bulunamadı.");
        return Harita(kullanici, kullanici.Bolum?.Ad);
    }

    public async Task<KullaniciOlusturmaSonucu> OlusturAsync(KullaniciOlusturmaIstegi istek, CancellationToken ct)
    {
        var roller = RolAyristiricisi.Ayristir(istek.Roller);
        var bolum = await BolumCozAsync(istek.BolumId, ct);
        await AtamaYetkisiDogrulaAsync(bolum, roller, ct);

        var eposta = istek.Eposta.Trim().ToLowerInvariant();
        if (await db.Kullanicilar.AnyAsync(u => u.Eposta == eposta, ct))
            throw new CakismaHatasi("Bu e-posta ile kayıtlı bir kullanıcı var.");

        // Şifresiz açılır: kişi ilk girişte kurum e-postasına gelen kodla kendi şifresini belirler.
        var kullanici = new Kullanici
        {
            Eposta = eposta,
            TamAd = istek.TamAd.Trim(),
            KadroNumarasi = istek.KadroNumarasi?.Trim() ?? string.Empty,
            Roller = roller,
            BolumId = bolum.Id,
            SifreKarmasi = string.Empty,
            AktifMi = true,
            SifreDegistirmesiGerekir = false
        };
        db.Kullanicilar.Add(kullanici);
        await db.SaveChangesAsync(ct);

        return new KullaniciOlusturmaSonucu(Harita(kullanici, bolum.Ad));
    }

    public async Task<KullaniciDto> GuncelleAsync(Guid id, KullaniciGuncellemeIstegi istek, CancellationToken ct)
    {
        var kullanici = await YonetilebilirYukleAsync(id, ct);

        var roller = RolAyristiricisi.Ayristir(istek.Roller);
        var bolum = await BolumCozAsync(istek.BolumId, ct);
        await AtamaYetkisiDogrulaAsync(bolum, roller, ct, kullanici.Roller);

        var kaybedermeDekani = kullanici.Roller.HasFlag(KullaniciRolleri.Dekan) && (!roller.HasFlag(KullaniciRolleri.Dekan) || !istek.AktifMi);
        if (kaybedermeDekani)
        {
            if (kullanici.Id == guncelKullanici.KullaniciId)
                throw new HataliIstekHatasi("Kendi Dekanlık yetkinizi kaldıramaz ya da hesabınızı pasife alamazsınız.");

            var fakulteId = await kurum.BolumunFakultesiAsync(kullanici.BolumId!.Value, ct);
            var digerDekan = await db.Kullanicilar.AnyAsync(u => u.Id != kullanici.Id && u.AktifMi
                && (u.Roller & KullaniciRolleri.Dekan) != 0 && u.Bolum!.FakulteId == fakulteId, ct);
            if (!digerDekan)
                throw new HataliIstekHatasi("Fakültede en az bir aktif Dekanlık Yönetimi hesabı kalmalı.");
        }

        if (!string.IsNullOrWhiteSpace(istek.Eposta))
        {
            var eposta = istek.Eposta.Trim().ToLowerInvariant();
            if (eposta != kullanici.Eposta && await db.Kullanicilar.AnyAsync(u => u.Eposta == eposta && u.Id != kullanici.Id, ct))
                throw new CakismaHatasi("Bu e-posta ile kayıtlı bir kullanıcı var.");
            if (eposta != kullanici.Eposta)
            {
                // Adres düzeltildiyse eski (yanlış) adresle belirlenmiş şifre ve oturumlar geçersiz olur;
                // kişi yeni adresine gelen kodla şifresini belirler.
                SifreyiKaldir(kullanici);
                await KodlariIptalEtAsync(kullanici.Id, ct);
            }
            kullanici.Eposta = eposta;
        }

        kullanici.TamAd = istek.TamAd.Trim();
        kullanici.KadroNumarasi = istek.KadroNumarasi?.Trim() ?? string.Empty;
        kullanici.Roller = roller;
        kullanici.BolumId = bolum.Id;
        if (kullanici.AktifMi && !istek.AktifMi)
            kullanici.GuvenlikDamgasi = Guid.NewGuid().ToString("N"); // pasife alınan hesabın açık oturumları kapanır
        kullanici.AktifMi = istek.AktifMi;
        await db.SaveChangesAsync(ct);

        return Harita(kullanici, bolum.Ad);
    }

    /// <summary>
    /// Hesabın şifresini iptal eder (ör. hesap ele geçirildiyse): şifre silinir, açık oturumlar ve bekleyen kodlar geçersiz olur.
    /// Kişi e-posta koduyla yeni şifresini kendisi belirler; yöneticiye şifre gösterilmez.
    /// </summary>
    public async Task SifreIptalEtAsync(Guid id, CancellationToken ct)
    {
        var kullanici = await YonetilebilirYukleAsync(id, ct);
        SifreyiKaldir(kullanici);
        await KodlariIptalEtAsync(kullanici.Id, ct);
        await db.SaveChangesAsync(ct);
    }

    private static void SifreyiKaldir(Kullanici kullanici)
    {
        kullanici.SifreKarmasi = string.Empty;
        kullanici.SifreDegistirmesiGerekir = false;
        kullanici.BasarisizGirisSayisi = 0;
        kullanici.KilitliKadar = null;
        kullanici.GuvenlikDamgasi = Guid.NewGuid().ToString("N");
    }

    private async Task KodlariIptalEtAsync(Guid kullaniciId, CancellationToken ct)
    {
        foreach (var kod in await db.DogrulamaKodlari.Where(c => c.KullaniciId == kullaniciId && c.KullanimZamani == null).ToListAsync(ct))
            kod.KullanimZamani = DateTime.UtcNow;
    }

    /// <summary>Hesap formunda seçilebilecek bölümler: Dekanlık fakültesindekileri, Bölüm Başkanlığı kendi bölümünü.</summary>
    public async Task<List<Organization.BolumDto>> AtanabilirBolumlerAsync(CancellationToken ct)
    {
        var me = await kurum.BenAsync(ct);
        var dekanFakultesi = kurum.DekanMi ? me.FakulteId : null;
        var baskanBolumu = kurum.BolumBaskaniMi ? me.BolumId : null;
        return await db.Bolumler.AsNoTracking()
            .Where(d => (dekanFakultesi != null && d.FakulteId == dekanFakultesi) || (baskanBolumu != null && d.Id == baskanBolumu))
            .OrderBy(d => d.Ad)
            .Select(d => new Organization.BolumDto(d.Id, d.FakulteId, d.Fakulte.Ad, d.Ad))
            .ToListAsync(ct);
    }

    /// <summary>Verilebilecek roller: Dekanlık hepsini (hesapta bölüm başkanı ya da dekanlık bulunmak şartıyla), Bölüm Başkanlığı yalnızca öğretim elemanını.</summary>
    public KullaniciRolleri[] AtanabilirRoller() => kurum.DekanMi
        ? [KullaniciRolleri.OgretimElemani, KullaniciRolleri.BolumBaskani, KullaniciRolleri.Dekan]
        : kurum.BolumBaskaniMi ? [KullaniciRolleri.OgretimElemani] : [];

    /// <summary>
    /// İsteği yapanın yönetebildiği hesaplar: Dekanlık fakültesindeki herkesi (öğretim elemanına bölüm başkanlığı ya da
    /// Dekanlık vermek için; listede yalnız yöneticiler görünür, öğretim elemanları aranınca çıkar), Bölüm Başkanlığı
    /// bölümündeki yalnızca öğretim elemanı hesaplarını (başka yetkisi olmayanları). İkisi birden varsa birleşim.
    /// </summary>
    public async Task<IQueryable<Kullanici>> YonetilebilirKullanicilarAsync(CancellationToken ct)
    {
        var dekanFakultesi = await DekanFakultesiAsync(ct);
        var baskanBolumu = await BaskanBolumuAsync(ct);
        if (dekanFakultesi is null && baskanBolumu is null)
            throw new YasakHatasi("Hesapları Dekanlık Yönetimi ve Bölüm Başkanlığı yönetir.");

        return db.Kullanicilar.AsNoTracking().Where(u =>
            (dekanFakultesi != null && u.Bolum != null && u.Bolum.FakulteId == dekanFakultesi)
            || (baskanBolumu != null && u.BolumId == baskanBolumu && (u.Roller & ~BaskanVerilebilir) == 0));
    }

    private async Task<Guid?> DekanFakultesiAsync(CancellationToken ct) => kurum.DekanMi ? (await kurum.BenAsync(ct)).FakulteId : null;
    private async Task<Guid?> BaskanBolumuAsync(CancellationToken ct) => kurum.BolumBaskaniMi ? (await kurum.BenAsync(ct)).BolumId : null;

    /// <summary>Kapsam dışındaki hesap 404 (varlığı sızdırılmaz). Dönen kullanıcı izlenir.</summary>
    private async Task<Kullanici> YonetilebilirYukleAsync(Guid id, CancellationToken ct)
    {
        var yonetilebilir = await YonetilebilirKullanicilarAsync(ct);
        if (!await yonetilebilir.AnyAsync(u => u.Id == id, ct))
            throw new BulunamadiHatasi("Kullanıcı bulunamadı.");
        return await db.Kullanicilar.FirstAsync(u => u.Id == id, ct);
    }

    /// <summary>Hesabın bölümü ve rolleri isteği yapanın yetkisinde mi.</summary>
    private async Task AtamaYetkisiDogrulaAsync(Bolum bolum, KullaniciRolleri roller, CancellationToken ct,
        KullaniciRolleri? onceki = null)
    {
        var baskan = await kurum.BaskaniMiAsync(bolum.Id, ct);
        // Dekanlık yönetici rolünü verir ya da (önceden yöneticiyse) geri alır; düz öğretim elemanı hesabı Bölüm Başkanlığındadır.
        var yoneticiIslemi = (roller & YoneticiRolleri) != 0 || (onceki is { } o && (o & YoneticiRolleri) != 0);
        if (await kurum.DekaniMiAsync(bolum.FakulteId, ct) && (!baskan || yoneticiIslemi))
        {
            if (!yoneticiIslemi)
                throw new YasakHatasi("Dekanlık yalnız bölüm başkanı tanımlar; öğretim elemanı hesabını bölümün Bölüm Başkanlığı açar.");
            return;
        }
        if (baskan)
        {
            if ((roller & ~BaskanVerilebilir) != 0)
                throw new YasakHatasi("Bölüm Başkanlığı yalnızca öğretim elemanı hesabı açabilir; bölüm başkanını Dekanlık atar.");
            return;
        }
        throw new YasakHatasi("Bu bölümde hesap yönetme yetkiniz yok.");
    }

    private async Task<Bolum> BolumCozAsync(Guid? bolumId, CancellationToken ct)
    {
        if (bolumId is null)
            throw new HataliIstekHatasi("Bölüm seçilmeli.", nameof(KullaniciOlusturmaIstegi.BolumId));
        return await db.Bolumler.FirstOrDefaultAsync(d => d.Id == bolumId, ct)
            ?? throw new HataliIstekHatasi("Bölüm bulunamadı.", nameof(KullaniciOlusturmaIstegi.BolumId));
    }

    private static KullaniciDto Harita(Kullanici u, string? bolumAdi) =>
        new(u.Id, u.Eposta, u.TamAd, u.KadroNumarasi, u.Roller.AdlaraDonustur(), u.AktifMi,
            u.SifreDegistirmesiGerekir, u.BolumId, bolumAdi, u.SonGirisZamani, u.KilitliKadar);
}
