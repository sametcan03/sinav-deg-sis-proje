using Sds.Application.OpticalTemplates;

namespace Sds.Web.Models;

public record OpticalTemplateFormViewModel(OpticalTemplateDto? Template, OpticalTemplateRequest? Posted = null,
    List<Sds.Application.Common.VersionDto>? Versions = null)
{
    public string Name => Posted?.Name ?? Template?.Name ?? "";
    public int StudentNoStart => Posted?.StudentNoStart ?? Template?.StudentNoStart ?? 1;
    public int StudentNoEnd => Posted?.StudentNoEnd ?? Template?.StudentNoEnd ?? 10;
    public int FullNameStart => Posted?.FullNameStart ?? Template?.FullNameStart ?? 11;
    public int FullNameEnd => Posted?.FullNameEnd ?? Template?.FullNameEnd ?? 40;
    public int BookletStart => Posted?.BookletStart ?? Template?.BookletStart ?? 41;
    public int BookletEnd => Posted?.BookletEnd ?? Template?.BookletEnd ?? 41;
    public int? ExamTypeStart => Posted is not null ? Posted.ExamTypeStart : Template?.ExamTypeStart;
    public int? ExamTypeEnd => Posted is not null ? Posted.ExamTypeEnd : Template?.ExamTypeEnd;
    public int AnswersStart => Posted?.AnswersStart ?? Template?.AnswersStart ?? 42;
    public int OptionCount => Posted?.OptionCount ?? Template?.OptionCount ?? 5;
    public string BlankMarker => Posted?.BlankMarker ?? Template?.BlankMarker ?? " ";
    public string MultipleMarker => Posted?.MultipleMarker ?? Template?.MultipleMarker ?? "*";
    public string Encoding => Posted?.Encoding ?? Template?.Encoding ?? "UTF-8";
    public bool IsActive => Posted?.IsActive ?? Template?.IsActive ?? true;

    public static readonly (string Value, string Text)[] BlankMarkers = [(" ", "Boşluk"), ("-", "Tire (-)"), ("_", "Alt çizgi (_)"), (".", "Nokta (.)"), ("0", "Sıfır (0)")];
    public static readonly (string Value, string Text)[] MultipleMarkers = [("*", "Yıldız (*)"), ("#", "Diyez (#)"), ("+", "Artı (+)"), ("?", "Soru işareti (?)")];
    public static readonly string[] Encodings = ["UTF-8", "windows-1254", "ISO-8859-9"];
}

public record OpticalPreviewViewModel(OpticalTemplateDto Template, int QuestionCount, string Lines, List<OpticalPreviewRowDto>? Rows);
