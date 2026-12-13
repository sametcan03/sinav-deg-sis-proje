using Sds.Application.OpticalTemplates;

namespace Sds.Web.Models;

public record OptikSablonFormGorunumModeli(OptikSablonDto? Sablon, OptikSablonIstegi? Gonderilen = null,
    List<Sds.Application.Common.SurumDto>? Surumler = null)
{
    public string Ad => Gonderilen?.Ad ?? Sablon?.Ad ?? "";
    public int OgrenciNoBaslatma => Gonderilen?.OgrenciNoBaslatma ?? Sablon?.OgrenciNoBaslatma ?? 1;
    public int OgrenciNoBitis => Gonderilen?.OgrenciNoBitis ?? Sablon?.OgrenciNoBitis ?? 10;
    public int TamAdBaslatmasi => Gonderilen?.TamAdBaslatmasi ?? Sablon?.TamAdBaslatmasi ?? 11;
    public int TamAdBitisi => Gonderilen?.TamAdBitisi ?? Sablon?.TamAdBitisi ?? 40;
    public int KitapcikBaslatmasi => Gonderilen?.KitapcikBaslatmasi ?? Sablon?.KitapcikBaslatmasi ?? 41;
    public int KitapcikBitisi => Gonderilen?.KitapcikBitisi ?? Sablon?.KitapcikBitisi ?? 41;
    public int? SinavTurBaslatmasi => Gonderilen is not null ? Gonderilen.SinavTurBaslatmasi : Sablon?.SinavTurBaslatmasi;
    public int? SinavTurBitisi => Gonderilen is not null ? Gonderilen.SinavTurBitisi : Sablon?.SinavTurBitisi;
    public int CevaplarBaslatmasi => Gonderilen?.CevaplarBaslatmasi ?? Sablon?.CevaplarBaslatmasi ?? 42;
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
