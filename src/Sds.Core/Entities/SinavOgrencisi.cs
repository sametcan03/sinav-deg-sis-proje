using Sds.Core.Common;

namespace Sds.Core.Entities;

/// <summary>Sınavın sınıf listesindeki öğrenci. Listede olup sınava girmeyen öğrenci devamsız sayılır.</summary>
public class SinavOgrencisi : TemelVarlik
{
    public Guid SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;

    public Guid OgrenciId { get; set; }
    public Ogrenci Ogrenci { get; set; } = null!;
}
