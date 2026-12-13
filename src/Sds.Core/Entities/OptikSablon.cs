using Sds.Core.Common;

namespace Sds.Core.Entities;

public class OptikSablon : TemelVarlik
{
    public string Ad { get; set; } = string.Empty;

    public int OgrenciNoBaslangic { get; set; }
    public int OgrenciNoBitis { get; set; }
    public int TamAdBaslangic { get; set; }
    public int TamAdBitis { get; set; }
    public int KitapcikBaslangic { get; set; }
    public int KitapcikBitis { get; set; }
    public int? SinavTurBaslangic { get; set; }
    public int? SinavTurBitis { get; set; }
    public int CevaplarBaslangic { get; set; }

    public int SecenekSayisi { get; set; } = 5;
    public string BosIsaret { get; set; } = " ";
    public string CokluIsaret { get; set; } = "*";
    public string? Kodlama { get; set; }
    public bool AktifMi { get; set; } = true;
}
