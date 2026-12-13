namespace Sds.Core.Enums;

public enum OnayCesiti
{
    /// <summary>Öğretim elemanı ders açma talebi; dersin bölümünün Bölüm Başkanlığı onaylar.</summary>
    DersAcik = 1,
    /// <summary>Optik form (şablon) ekleme/değişiklik talebi; fakültenin Dekanlığı onaylar.</summary>
    OptikSablonDegisikligi = 2
}

public enum OnayDurumu
{
    Bekleyen = 1,
    Onayli = 2,
    Reddedilen = 3,
    Iptal = 4
}
