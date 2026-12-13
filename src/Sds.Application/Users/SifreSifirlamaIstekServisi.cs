using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Users;

/// <summary>
/// "Şifremi unuttum" talepleri: kullanıcı (giriş yapmadan) talep eder; hesabı yönetebilen Dekanlık Yönetimi ya da
/// Bölüm Başkanlığı (bkz. <see cref="UserService.ManageableUsersAsync"/>) onaylar ya da reddeder.
/// Onayda yeni geçici şifre üretilir; kullanıcı ilk girişte değiştirmek zorundadır.
/// Hesabın varlığı dışarıya sızdırılmaz: talep gönderimi her durumda aynı şekilde sonuçlanır.
/// </summary>
public class SifreSifirlamaIstekServisi(IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, KullaniciServisi kullanicilar)
{
    /// <summary>Giriş yapmadan çağrılır. Kayıtlı ve aktif kullanıcı için, bekleyen talebi yoksa yeni talep açar.</summary>
    public async Task TeslimEtAsync(SifreSifirlamaTeslimIstegi istek, CancellationToken ct)
    {
        var eposta = istek.Eposta.Trim().ToLowerInvariant();
        var kullanici = await db.Kullanicilar.AsNoTracking()
            .Where(u => u.Eposta == eposta && u.AktifMi)
            .Select(u => new { u.Id })
            .FirstOrDefaultAsync(ct);
        if (kullanici is null)
            return;

        var bekleyenVarMi = await db.SifreSifirlamaIstekleri
            .AnyAsync(r => r.KullaniciId == kullanici.Id && r.Durum == SifirlamaIstekDurumu.Bekleyen, ct);
        if (bekleyenVarMi)
            return;

        db.SifreSifirlamaIstekleri.Add(new SifreSifirlamaIstegi { KullaniciId = kullanici.Id });
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<SifreSifirlamaIstekDto>> ListeleAsync(SifirlamaIstekDurumu? durum, CancellationToken ct)
    {
        var yonetilebilir = await kullanicilar.YonetilebilirKullanicilarAsync(ct);
        var sorgu = db.SifreSifirlamaIstekleri.AsNoTracking().Where(r => yonetilebilir.Any(u => u.Id == r.KullaniciId));
        if (durum is { } s)
            sorgu = sorgu.Where(r => r.Durum == s);

        return await sorgu
            .OrderBy(r => r.Durum == SifirlamaIstekDurumu.Bekleyen ? 0 : 1)
            .ThenByDescending(r => r.OlusturmaZamani)
            .Take(200)
            .Select(r => new SifreSifirlamaIstekDto(
                r.Id, r.KullaniciId, r.Kullanici.Eposta, r.Kullanici.TamAd,
                r.Kullanici.Bolum != null ? r.Kullanici.Bolum.Ad : null,
                r.Durum.ToString(), r.OlusturmaZamani, r.CozumZamani,
                r.CozenKullanici != null ? r.CozenKullanici.TamAd : null))
            .ToListAsync(ct);
    }

    public async Task<int> BekleyenSayiAsync(CancellationToken ct)
    {
        var yonetilebilir = await kullanicilar.YonetilebilirKullanicilarAsync(ct);
        return await db.SifreSifirlamaIstekleri.CountAsync(
            r => r.Durum == SifirlamaIstekDurumu.Bekleyen && yonetilebilir.Any(u => u.Id == r.KullaniciId), ct);
    }

    /// <summary>Talebi onaylar: kullanıcıya yeni geçici şifre üretir (talep de kapanır).</summary>
    public async Task<SifreSifirlamaOnaySonucu> OnaylaAsync(Guid id, CancellationToken ct)
    {
        var istek = await BekleyenAsync(id, ct);
        var sonuc = await kullanicilar.SifreSifirlaAsync(istek.KullaniciId, ct); // bekleyen talepleri de onaylı yapar
        var dto = (await ListeleAsync(null, ct)).First(r => r.Id == id);
        return new SifreSifirlamaOnaySonucu(dto, await kullanicilar.GetirAsync(istek.KullaniciId, ct), sonuc.GeciciSifre);
    }

    public async Task<SifreSifirlamaIstekDto> ReddetAsync(Guid id, CancellationToken ct)
    {
        var istek = await BekleyenAsync(id, ct);
        istek.Durum = SifirlamaIstekDurumu.Reddedilen;
        istek.CozenKullaniciId = guncelKullanici.KullaniciId;
        istek.CozumZamani = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return (await ListeleAsync(null, ct)).First(r => r.Id == id);
    }

    private async Task<SifreSifirlamaIstegi> BekleyenAsync(Guid id, CancellationToken ct)
    {
        // Kapsam ayrı sorguyla kontrol edilir: kapsam sorgusu AsNoTracking; aynı sorguya katılırsa talep izlenmez
        // ve yapılan değişiklik kaydedilmez.
        var yonetilebilir = await kullanicilar.YonetilebilirKullanicilarAsync(ct);
        var istek = await db.SifreSifirlamaIstekleri.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (istek is null || !await yonetilebilir.AnyAsync(u => u.Id == istek.KullaniciId, ct))
            throw new BulunamadiHatasi("Talep bulunamadı.");
        if (istek.Durum != SifirlamaIstekDurumu.Bekleyen)
            throw new CakismaHatasi("Bu talep zaten sonuçlandırılmış.");
        return istek;
    }
}
