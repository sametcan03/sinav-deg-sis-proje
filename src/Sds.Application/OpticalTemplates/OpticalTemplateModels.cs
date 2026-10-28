using System.ComponentModel.DataAnnotations;

namespace Sds.Application.OpticalTemplates;

public record OpticalTemplateDto(
    Guid Id, string Name,
    int StudentNoStart, int StudentNoEnd,
    int FullNameStart, int FullNameEnd,
    int BookletStart, int BookletEnd,
    int? ExamTypeStart, int? ExamTypeEnd,
    int AnswersStart, int OptionCount,
    string BlankMarker, string MultipleMarker, string? Encoding,
    bool IsActive, int ExamCount);

/// <summary>Konumlar 1'den başlar, bitiş dahildir. Cevap alanı diğer tüm alanlardan sonra gelmelidir.</summary>
public class OpticalTemplateRequest
{
    [Required, StringLength(100)]
    public string Name { get; init; } = string.Empty;

    [Range(1, 1000)] public int StudentNoStart { get; init; }
    [Range(1, 1000)] public int StudentNoEnd { get; init; }
    [Range(1, 1000)] public int FullNameStart { get; init; }
    [Range(1, 1000)] public int FullNameEnd { get; init; }
    [Range(1, 1000)] public int BookletStart { get; init; }
    [Range(1, 1000)] public int BookletEnd { get; init; }
    [Range(1, 1000)] public int? ExamTypeStart { get; init; }
    [Range(1, 1000)] public int? ExamTypeEnd { get; init; }
    [Range(1, 1000)] public int AnswersStart { get; init; }

    /// <summary>Seçenek sayısı: 5 ise A-E.</summary>
    [Range(2, 10)]
    public int OptionCount { get; init; } = 5;

    /// <summary>Boşluk karakteri olabilir; form gönderiminde null'a çevrilmez.</summary>
    [Required(AllowEmptyStrings = true), StringLength(1, MinimumLength = 1)]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string BlankMarker { get; init; } = " ";

    [Required, StringLength(1, MinimumLength = 1)]
    public string MultipleMarker { get; init; } = "*";

    /// <summary>UTF-8, windows-1254 ya da ISO-8859-9. Boş bırakılırsa UTF-8 varsayılır.</summary>
    [StringLength(50)]
    public string? Encoding { get; init; }

    public bool IsActive { get; init; } = true;
}

public class OpticalPreviewRequest
{
    [Range(1, 200)]
    public int QuestionCount { get; init; }

    /// <summary>Optik dosyadan örnek satırlar (en fazla 20).</summary>
    [Required, MinLength(1), MaxLength(20)]
    public List<string> Lines { get; init; } = [];
}

public record OpticalPreviewRowDto(
    int LineNumber, string StudentNo, string FullName, string? Booklet, string? ExamType,
    string Answers, int BlankCount, int MultipleCount, int InvalidCount, List<string> Warnings);
