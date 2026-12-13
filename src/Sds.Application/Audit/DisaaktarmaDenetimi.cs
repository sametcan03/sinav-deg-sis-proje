using Sds.Application.Abstractions;
using Sds.Core.Enums;

namespace Sds.Application.Audit;

/// <summary>
/// 5.3 Toplu raporlar öğrenci kimliği gizli iner; kimlikli liste açıkça istenir ve bu indirme denetim kaydına yazılır.
/// </summary>
public class DisaaktarmaDenetimi(IDenetimGunlukYazicisi yazici, IGuncelKullanici kullanici)
{
    public Task KimlikliAsync(string varlikTuru, Guid varlikId, string what, CancellationToken ct) =>
        yazici.YazAsync(new DenetimGirdisi(kullanici.KullaniciId, kullanici.Eposta ?? "system", DenetimIslemleri.Disaaktarma, varlikTuru, varlikId,
            $"Kimlikli {what} indirildi", kullanici.IpAdresi), ct);
}
