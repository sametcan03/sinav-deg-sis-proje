namespace Sds.Core.Enums;

/// <summary>
/// Yönergedeki roller (bkz. docs/gereksinim-yonergesi.docx §2). Bir kullanıcı birden fazla role sahip olabilir.
/// Yardımcı öğretim elemanı genel bir rol değil, derse atamadaki görevdir.
/// Değerler veritabanında saklanır; eski Admin (2) ve Rektör (16) bitleri kullanılmaz.
/// </summary>
[Flags]
public enum KullaniciRolleri
{
    Yok = 0,

    /// <summary>Öğretim Elemanı: kendi dersleri için sınav, puanlama, eşleştirme ve rapor.</summary>
    OgretimElemani = 1,

    /// <summary>Bölüm Başkanlığı: kendi bölümünde ders tanımlar, öğretim elemanı atar, hesap ve şifre işlerini yönetir.</summary>
    BolumBaskani = 4,

    /// <summary>Dekanlık Yönetimi: kendi fakültesinde dönem, bölüm, bölüm başkanı, optik şablon ve kayıtlar.</summary>
    Dekan = 8
}
