using Sds.Core.Common;

namespace Sds.Core.Entities;

public class OptikSablon : TemelVarlik
{
    public string Ad { get; set; } = string.Empty;

    public int OgrenciNoBaslatma { get; set; }
    public int OgrenciNoBitis { get; set; }
    public int TamAdBaslatmasi { get; set; }
    public int TamAdBitisi { get; set; }
    public int KitapcikBaslatmasi { get; set; }
    public int KitapcikBitisi { get; set; }
    public int? SinavTurBaslatmasi { get; set; }
    public int? SinavTurBitisi { get; set; }
    public int CevaplarBaslatmasi { get; set; }

    public int SecenekSayisi { get; set; } = 5;
    public string BosIsaret { get; set; } = " ";
    public string CokluIsaret { get; set; } = "*";
    public string? Kodlama { get; set; }
    public bool AktifMi { get; set; } = true;
}
