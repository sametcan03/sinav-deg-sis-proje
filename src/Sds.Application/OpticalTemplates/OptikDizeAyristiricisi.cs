using System.Text;
using Sds.Core.Entities;

namespace Sds.Application.OpticalTemplates;

public record AyristirilanOptikDize(
    string OgrenciNo, string TamAd, string? Kitapcik, string? SinavTuru,
    string Cevaplar, int BosSayi, int CokluSayi, int GecersizSayi,
    List<string> Uyarilar);

/// <summary>
/// Optik okuyucunun sabit genişlikli satırını şablona göre alanlara ayırır.
/// Konumlar 1'den başlar ve bitiş dahildir. Cevaplar <see cref="OpticalTemplate.AnswersStart"/>
/// konumundan itibaren soru başına bir karakterdir.
/// Cevap dizisinde: seçenek harfi (A, B, ...), boş = '-', çoklu işaret = '*', tanınmayan = '?'.
/// </summary>
public static class OptikDizeAyristiricisi
{
    public const char BosSimge = '-';
    public const char CokluSimge = '*';
    public const char GecersizSimge = '?';

    public static AyristirilanOptikDize Ayristir(OptikSablon t, string dize, int soruSayisi)
    {
        var uyarilar = new List<string>();
        dize = dize.TrimEnd('\r', '\n');

        var ogrenciNo = Alan(dize, t.OgrenciNoBaslatma, t.OgrenciNoBitis, "Öğrenci no", uyarilar).Trim();
        var tamAd = string.Join(' ',
            Alan(dize, t.TamAdBaslatmasi, t.TamAdBitisi, "Ad soyad", uyarilar)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var kitapcik = NullBos(Alan(dize, t.KitapcikBaslatmasi, t.KitapcikBitisi, "Kitapçık", uyarilar).Trim().ToUpperInvariant());
        var sinavTuru = t.SinavTurBaslatmasi is { } ets && t.SinavTurBitisi is { } ete
            ? NullBos(Alan(dize, ets, ete, "Sınav türü", uyarilar).Trim())
            : null;

        if (ogrenciNo.Length == 0)
            uyarilar.Add("Öğrenci numarası boş.");

        var cevaplar = new StringBuilder(soruSayisi);
        int bos = 0, coklu = 0, gecersiz = 0;
        var sonCevap = t.CevaplarBaslatmasi + soruSayisi - 1;
        if (dize.Length < sonCevap)
            uyarilar.Add($"Satır kısa: {sonCevap}. karaktere kadar olmalı, {dize.Length} karakter. Eksik cevaplar boş sayıldı.");

        for (var i = 0; i < soruSayisi; i++)
        {
            var dizin = t.CevaplarBaslatmasi - 1 + i;
            var simge = dizin < dize.Length ? Siniflandir(t, dize[dizin]) : BosSimge;
            switch (simge)
            {
                case BosSimge: bos++; break;
                case CokluSimge: coklu++; break;
                case GecersizSimge: gecersiz++; break;
            }
            cevaplar.Append(simge);
        }
        if (gecersiz > 0)
            uyarilar.Add($"{gecersiz} soruda tanınmayan işaret var.");

        return new AyristirilanOptikDize(ogrenciNo, tamAd, kitapcik, sinavTuru,
            cevaplar.ToString(), bos, coklu, gecersiz, uyarilar);
    }

    private static char Siniflandir(OptikSablon t, char ham)
    {
        if (ham.ToString() == t.CokluIsaret)
            return CokluSimge;
        if (ham.ToString() == t.BosIsaret || char.IsWhiteSpace(ham))
            return BosSimge;

        var ust = char.ToUpperInvariant(ham);
        return ust >= 'A' && ust < 'A' + t.SecenekSayisi ? ust : GecersizSimge;
    }

    private static string Alan(string dize, int baslatma, int bitis, string ad, List<string> uyarilar)
    {
        if (dize.Length < bitis)
            uyarilar.Add($"{ad} alanı satırda tam yok ({baslatma}-{bitis}).");
        if (dize.Length < baslatma)
            return string.Empty;
        return dize.Substring(baslatma - 1, Math.Min(bitis, dize.Length) - baslatma + 1);
    }

    private static string? NullBos(string value) => value.Length == 0 ? null : value;
}
