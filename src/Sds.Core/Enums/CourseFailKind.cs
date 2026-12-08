namespace Sds.Core.Enums;

/// <summary>Öğrencinin sınav notundan bağımsız olarak dersten kalma nedeni.</summary>
public enum CourseFailKind
{
    /// <summary>Devamsızlıktan kaldı (devamsızlık bilgisi elle ya da devamsızlık sisteminden gelir).</summary>
    Attendance = 1,
    /// <summary>İmza kağıdında imzası eksik (yoklamada yok) olduğu için kaldı.</summary>
    MissingSignature = 2
}
