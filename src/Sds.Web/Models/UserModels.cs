using Sds.Application.Organization;
using Sds.Application.Users;
using Sds.Core.Enums;

namespace Sds.Web.Models;

/// <param name="Kullanici">Düzenlenen kullanıcı; yeni kullanıcıda null.</param>
/// <param name="Olusturma">Doğrulama hatasında formu yeniden doldurmak için gönderilen değerler.</param>
/// <param name="Bolumler">Hesabın bağlanabileceği bölümler (isteği yapanın kapsamı).</param>
/// <param name="AtanabilirRoller">Verebileceği roller: Dekanlık hepsini, Bölüm Başkanlığı yalnızca öğretim elemanını.</param>
public record KullaniciFormGorunumModeli(
    KullaniciDto? Kullanici, List<BolumDto> Bolumler, KullaniciRolleri[] AtanabilirRoller,
    KullaniciOlusturmaIstegi? Olusturma = null, KullaniciGuncellemeIstegi? Guncelleme = null)
{
    public string Eposta => Guncelleme?.Eposta ?? Olusturma?.Eposta ?? Kullanici?.Eposta ?? "";
    public string TamAd => Guncelleme?.TamAd ?? Olusturma?.TamAd ?? Kullanici?.TamAd ?? "";
    public string? KadroNumarasi => Guncelleme?.KadroNumarasi ?? Olusturma?.KadroNumarasi ?? Kullanici?.KadroNumarasi;
    public string[] Roller => Guncelleme?.Roller ?? Olusturma?.Roller ?? Kullanici?.Roller ?? [nameof(KullaniciRolleri.OgretimElemani)];
    public Guid? BolumId => Guncelleme?.BolumId ?? Olusturma?.BolumId ?? Kullanici?.BolumId;
    public bool AktifMi => Guncelleme?.AktifMi ?? Kullanici?.AktifMi ?? true;
}

/// <param name="IstektenOlustur">Şifre sıfırlama talebinin onayından gelindiyse true (dönüş bağlantısı taleplere gider).</param>
public record GeciciSifreGorunumModeli(KullaniciDto Kullanici, string GeciciSifre, bool YeniMi, bool IstektenOlustur = false);
