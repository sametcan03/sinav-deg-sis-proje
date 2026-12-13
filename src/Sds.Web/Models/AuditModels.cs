using Sds.Application.Audit;
using Sds.Application.Common;

namespace Sds.Web.Models;

public class DenetimGunlukFiltresi
{
    public string? KullaniciEpostasi { get; set; }
    public string? Islem { get; set; }
    public string? VarlikTuru { get; set; }
    public string? VarlikId { get; set; }
    public DateOnly? Kimden { get; set; }
    public DateOnly? Kime { get; set; }
    public int Sayfa { get; set; } = 1;

    public static readonly string[] Islemler = ["Create", "Update", "Delete", "HardDelete", "Login", "LoginFailed", "Lock", "Unlock", "Archive", "Export", "AiCall", "Error"];
    public static readonly string[] VarlikTurleri =
        ["Kullanici", "Fakulte", "Bolum", "Ders", "DersOgretimElemani", "Sinav", "SinavSorusu", "CevapAnahtari", "OptikSablon",
         "SinavDosyasi", "SinavSonucu", "Ogrenci", "OgrenmeCiktisi", "SoruCiktisi", "SinavAnalizi"];
}

public record DenetimGunlukListelemeGorunumModeli(DenetimGunlukFiltresi Filtre, SayfaliSonuc<DenetimGunlukDto> Sonuc)
{
    public int SayfaSayisi => (int)Math.Ceiling(Sonuc.ToplamSayisi / (double)Sonuc.SayfaBoyutu);
}
