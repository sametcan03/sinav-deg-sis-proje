using Sds.Core.Common;

namespace Sds.Core.Entities;

/// <summary>
/// Cevap anahtarı ve optik şablonun her kaydı bir sürüm olarak saklanır (içerik jsonb). Eski sürümler değişmez.
/// </summary>
public class SurumAnligi : TemelVarlik
{
    /// <summary>AnswerKey ya da OpticalTemplate.</summary>
    public string Cesit { get; set; } = string.Empty;

    /// <summary>Cevap anahtarında sınav, optik şablonda şablon kimliği.</summary>
    public Guid SahipId { get; set; }

    /// <summary>Cevap anahtarında kitapçık (A, B...); şablonda boş.</summary>
    public string Etiket { get; set; } = string.Empty;

    public int Surum { get; set; }
    public string Icerik { get; set; } = "{}";
    /// <summary>Kaydeden; null: sistem (kurulum ya da geçiş migration'ı).</summary>
    public Guid? OlusturanKullaniciId { get; set; }
}
