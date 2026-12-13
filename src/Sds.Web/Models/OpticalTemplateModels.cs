using Sds.Application.OpticalTemplates;

namespace Sds.Web.Models;

public record OptikSablonFormGorunumModeli(OptikSablonDto? Sablon, OptikSablonIstegi? Gonderilen = null,
    List<Sds.Application.Common.SurumDto>? Surumler = null)
{
    public string Ad => Gonderilen?.Ad ?? Sablon?.Ad ?? "";
    public int OgrenciNoBaslangic => Gonderilen?.OgrenciNoBaslangic ?? Sablon?.OgrenciNoBaslangic ?? 1;
    public int OgrenciNoBitis => Gonderilen?.OgrenciNoBitis ?? Sablon?.OgrenciNoBitis ?? 10;
    public int TamAdBaslangic => Gonderilen?.TamAdBaslangic ?? Sablon?.TamAdBaslangic ?? 11;
    public int TamAdBitis => Gonderilen?.TamAdBitis ?? Sablon?.TamAdBitis ?? 40;
    public int KitapcikBaslangic => Gonderilen?.KitapcikBaslangic ?? Sablon?.KitapcikBaslangic ?? 41;
    public int KitapcikBitis => Gonderilen?.KitapcikBitis ?? Sablon?.KitapcikBitis ?? 41;
    public int? SinavTurBaslangic => Gonderilen is not null ? Gonderilen.SinavTurBaslangic : Sablon?.SinavTurBaslangic;
    public int? SinavTurBitis => Gonderilen is not null ? Gonderilen.SinavTurBitis : Sablon?.SinavTurBitis;
    public int CevaplarBaslangic => Gonderilen?.CevaplarBaslangic ?? Sablon?.CevaplarBaslangic ?? 42;
    public int SecenekSayisi => Gonderilen?.SecenekSayisi ?? Sablon?.SecenekSayisi ?? 5;
    public string BosIsaret => Gonderilen?.BosIsaret ?? Sablon?.BosIsaret ?? " ";
    public string CokluIsaret => Gonderilen?.CokluIsaret ?? Sablon?.CokluIsaret ?? "*";
    public string Kodlama => Gonderilen?.Kodlama ?? Sablon?.Kodlama ?? "UTF-8";
    public bool AktifMi => Gonderilen?.AktifMi ?? Sablon?.AktifMi ?? true;

    public static readonly (string Deger, string Metin)[] BosIsaretler = [(" ", "Boşluk"), ("-", "Tire (-)"), ("_", "Alt çizgi (_)"), (".", "Nokta (.)"), ("0", "Sıfır (0)")];
    public static readonly (string Deger, string Metin)[] CokluIsaretler = [("*", "Yıldız (*)"), ("#", "Diyez (#)"), ("+", "Artı (+)"), ("?", "Soru işareti (?)")];
    public static readonly string[] Kodlamalar = ["UTF-8", "windows-1254", "ISO-8859-9"];
}

public record OptikOnizlemeGorunumModeli(OptikSablonDto Sablon, int SoruSayisi, string Dizeler, List<OptikOnizlemeSatirDto>? Satirlar);
