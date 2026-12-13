namespace Sds.Core.Enums;

/// <summary>Öğrencinin sınav notundan bağımsız olarak dersten kalma nedeni.</summary>
public enum DersKalmaTuru
{
    /// <summary>Devamsızlıktan kaldı (devamsızlık bilgisi elle ya da devamsızlık sisteminden gelir).</summary>
    Katilim = 1,
    /// <summary>İmza kağıdında imzası eksik (yoklamada yok) olduğu için kaldı.</summary>
    EksikImza = 2
}
