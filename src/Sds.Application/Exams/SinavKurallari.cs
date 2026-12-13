using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Exams;

public static class SinavKurallari
{
    /// <summary>Optik ve cevap anahtarıyla puanlanan soru sayısı: çoktan seçmelide hepsi, karmada ilk k soru.</summary>
    public static int CoktanSecmeliSayisi(Sinav sinav) => sinav.Bicim switch
    {
        SinavBicimi.CokluSecim => sinav.SoruSayisi,
        SinavBicimi.Karma => sinav.CokluSecimSayisi ?? 0,
        _ => 0
    };

    /// <summary>Optik okunan sorusu var mı (çoktan seçmeli ya da karma).</summary>
    public static bool OptikVarMi(Sinav sinav) => sinav.Bicim is SinavBicimi.CokluSecim or SinavBicimi.Karma;

    /// <summary>Ekrandan/Excel'den puanı girilen soru var mı (açık uçlu ya da karma).</summary>
    public static bool AcikBitenVarMi(Sinav sinav) => sinav.Bicim is SinavBicimi.AcikBiten or SinavBicimi.Karma;

    /// <summary>Açık uçlu soru mu (karmada k'dan sonrakiler).</summary>
    public static bool AcikSoruMi(Sinav sinav, int numara) => sinav.Bicim switch
    {
        SinavBicimi.AcikBiten => true,
        SinavBicimi.Karma => numara > (sinav.CokluSecimSayisi ?? 0),
        _ => false
    };

    /// <summary>Taslak ve tamamlanmış sınavda veri (optik, sınıf listesi, not, ek puan) değiştirilebilir.</summary>
    public static void NotlanabilirDogrula(Sinav sinav)
    {
        if (sinav.Durum is not (SinavDurumu.Taslak or SinavDurumu.Tamamlanan))
            throw new CakismaHatasi("Kilitli ya da arşivlenmiş sınavda değişiklik yapılamaz.");
    }
}
