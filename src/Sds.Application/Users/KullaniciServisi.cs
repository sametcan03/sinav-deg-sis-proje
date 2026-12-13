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

    public async Task<List<KullaniciDto>> ListeleAsync(string? arama, CancellationToken ct)
    {
        var sorgu = await YonetilebilirKullanicilarAsync(ct);
        if (!string.IsNullOrWhiteSpace(arama))
        {
            var s = arama.Trim().ToLower();
            sorgu = sorgu.Where(u => u.Eposta.ToLower().Contains(s) || u.TamAd.ToLower().Contains(s));
        }

        var satirlar = await sorgu.OrderBy(u => u.TamAd)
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

        var geciciSifre = GeciciSifre.Uret();
        var kullanici = new Kullanici
        {
            Eposta = eposta,
            TamAd = istek.TamAd.Trim(),
            KadroNumarasi = istek.KadroNumarasi?.Trim() ?? string.Empty,
            Roller = roller,
            BolumId = bolum.Id,
            SifreKarmasi = ozetleyici.Karma(geciciSifre),
            AktifMi = true,
            SifreDegistirmesiGerekir = true
        };
        db.Kullanicilar.Add(kullanici);
        await db.SaveChangesAsync(ct);

        return new KullaniciOlusturmaSonucu(Harita(kullanici, bolum.Ad), geciciSifre);
    }

    public async Task<KullaniciDto> GuncelleAsync(Guid id, KullaniciGuncellemeIstegi istek, CancellationToken ct)
    {
        var kullanici = await YonetilebilirYukleAsync(id, ct);

        var roller = RolAyristiricisi.Ayristir(istek.Roller);
        var bolum = await BolumCozAsync(istek.BolumId, ct);
        await AtamaYetkisiDogrulaAsync(bolum, roller, ct);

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
            kullanici.Eposta = eposta;
        }

        kullanici.TamAd = istek.TamAd.Trim();
        kullanici.KadroNumarasi = istek.KadroNumarasi?.Trim() ?? string.Empty;
        kullanici.Roller = roller;
        kullanici.BolumId = bolum.Id;
        kullanici.AktifMi = istek.AktifMi;
        await db.SaveChangesAsync(ct);

        return Harita(kullanici, bolum.Ad);
    }

    public async Task<SifreSifirlamaSonucu> SifreSifirlaAsync(Guid id, CancellationToken ct)
    {
        var kullanici = await YonetilebilirYukleAsync(id, ct);

        var geciciSifre = GeciciSifre.Uret();
        kullanici.SifreKarmasi = ozetleyici.Karma(geciciSifre);
        kullanici.SifreDegistirmesiGerekir = true;
        kullanici.BasarisizGirisSayisi = 0;
        kullanici.KilitliKadar = null;

        // Kullanıcının bekleyen şifre sıfırlama talebi varsa bu işlemle karşılanmış olur.
        var bekleyen = await db.SifreSifirlamaIstekleri
            .Where(r => r.KullaniciId == id && r.Durum == SifirlamaIstekDurumu.Bekleyen)
            .ToListAsync(ct);
        foreach (var istek in bekleyen)
        {
            istek.Durum = SifirlamaIstekDurumu.Onayli;
            istek.CozenKullaniciId = guncelKullanici.KullaniciId;
            istek.CozumZamani = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);

        return new SifreSifirlamaSonucu(geciciSifre);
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
    /// İsteği yapanın yönetebildiği hesaplar: Dekanlık fakültesindeki herkesi, Bölüm Başkanlığı bölümündeki
    /// yalnızca öğretim elemanı hesaplarını (başka yetkisi olmayanları). İkisi birden varsa birleşim.
    /// </summary>
    public async Task<IQueryable<Kullanici>> YonetilebilirKullanicilarAsync(CancellationToken ct)
    {
        var me = await kurum.BenAsync(ct);
        var dekanFakultesi = kurum.DekanMi ? me.FakulteId : null;
        var baskanBolumu = kurum.BolumBaskaniMi ? me.BolumId : null;
        if (dekanFakultesi is null && baskanBolumu is null)
            throw new YasakHatasi("Hesapları Dekanlık Yönetimi ve Bölüm Başkanlığı yönetir.");

        return db.Kullanicilar.AsNoTracking().Where(u =>
            (dekanFakultesi != null && u.Bolum != null && u.Bolum.FakulteId == dekanFakultesi && (u.Roller & YoneticiRolleri) != 0)
            || (baskanBolumu != null && u.BolumId == baskanBolumu && (u.Roller & ~BaskanVerilebilir) == 0));
    }

    /// <summary>Kapsam dışındaki hesap 404 (varlığı sızdırılmaz). Dönen kullanıcı izlenir.</summary>
    private async Task<Kullanici> YonetilebilirYukleAsync(Guid id, CancellationToken ct)
    {
        var yonetilebilir = await YonetilebilirKullanicilarAsync(ct);
        if (!await yonetilebilir.AnyAsync(u => u.Id == id, ct))
            throw new BulunamadiHatasi("Kullanıcı bulunamadı.");
        return await db.Kullanicilar.FirstAsync(u => u.Id == id, ct);
    }

    /// <summary>Hesabın bölümü ve rolleri isteği yapanın yetkisinde mi.</summary>
    private async Task AtamaYetkisiDogrulaAsync(Bolum bolum, KullaniciRolleri roller, CancellationToken ct)
    {
        var baskan = await kurum.BaskaniMiAsync(bolum.Id, ct);
        if (await kurum.DekaniMiAsync(bolum.FakulteId, ct) && (!baskan || (roller & YoneticiRolleri) != 0))
        {
            if ((roller & YoneticiRolleri) == 0)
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
