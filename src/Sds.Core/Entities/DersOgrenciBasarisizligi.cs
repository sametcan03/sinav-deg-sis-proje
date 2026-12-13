using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

/// <summary>
/// Dersten notundan bağımsız kalma işareti (devamsızlık ya da imza kağıdında eksik). İşaretli öğrencinin dönem harfi
/// en düşük harf olur. Şimdilik elle işaretlenir; devamsızlık sistemi API'den aynı kaydı oluşturabilir (Source).
/// </summary>
public class DersOgrenciBasarisizligi : TemelVarlik
{
    public Guid DersId { get; set; }
    public Ders Ders { get; set; } = null!;

    public Guid OgrenciId { get; set; }
    public Ogrenci Ogrenci { get; set; } = null!;

    public DersKalmaTuru Cesit { get; set; }
    public string? Not { get; set; }

    /// <summary>"Elle" ya da dış sistemin adı (ör. "Devamsızlık API").</summary>
    public string Kaynak { get; set; } = "Elle";

    public Guid? IsaretleyenKullaniciId { get; set; }
}
