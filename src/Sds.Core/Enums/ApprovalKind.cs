namespace Sds.Core.Enums;

public enum ApprovalKind
{
    /// <summary>Öğretim elemanı ders açma talebi; dersin bölümünün Bölüm Başkanlığı onaylar.</summary>
    CourseOpen = 1,
    /// <summary>Optik form (şablon) ekleme/değişiklik talebi; fakültenin Dekanlığı onaylar.</summary>
    OpticalTemplateChange = 2
}

public enum ApprovalStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Canceled = 4
}
