namespace Sds.Core.Enums;

/// <summary>Öğretim elemanının derse atamadaki görevi (yönerge §2).</summary>
public enum CourseRole
{
    /// <summary>Sorumlu öğretim elemanı: dersin sınav ve ayarlarını yönetir, yardımcı atar ve kaldırır.</summary>
    Responsible = 1,

    /// <summary>Yardımcı öğretim elemanı: sınav, puanlama, eşleştirme ve rapor işlerini yapar; atama ve ders ayarı yapamaz.</summary>
    Assistant = 2
}
