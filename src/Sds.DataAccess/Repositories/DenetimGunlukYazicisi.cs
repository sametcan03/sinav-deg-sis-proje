using Sds.Application.Abstractions;
using Sds.Core.Entities;

namespace Sds.DataAccess.Repositories;

internal sealed class DenetimGunlukYazicisi(UygulamaDbBaglami db) : IDenetimGunlukYazicisi
{
    public async Task YazAsync(DenetimGirdisi e, CancellationToken ct)
    {
        db.DenetimKayitlari.Add(new DenetimGunlugu
        {
            GerceklesmeZamani = DateTime.UtcNow,
            KullaniciId = e.KullaniciId,
            KullaniciEpostasi = e.KullaniciEpostasi.Length > 200 ? e.KullaniciEpostasi[..200] : e.KullaniciEpostasi,
            Islem = e.Islem,
            VarlikTuru = e.VarlikTuru,
            VarlikId = e.VarlikId?.ToString(),
            Ozet = e.Ozet,
            IpAdresi = e.IpAdresi
        });
        await db.SaveChangesAsync(ct);
    }
}
