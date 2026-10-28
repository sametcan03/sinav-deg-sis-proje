using System.Text;
using Sds.Core.Entities;

namespace Sds.Application.OpticalTemplates;

public record ParsedOpticalLine(
    string StudentNo, string FullName, string? Booklet, string? ExamType,
    string Answers, int BlankCount, int MultipleCount, int InvalidCount,
    List<string> Warnings);

/// <summary>
/// Optik okuyucunun sabit genişlikli satırını şablona göre alanlara ayırır.
/// Konumlar 1'den başlar ve bitiş dahildir. Cevaplar <see cref="OpticalTemplate.AnswersStart"/>
/// konumundan itibaren soru başına bir karakterdir.
/// Cevap dizisinde: seçenek harfi (A, B, ...), boş = '-', çoklu işaret = '*', tanınmayan = '?'.
/// </summary>
public static class OpticalLineParser
{
    public const char BlankSymbol = '-';
    public const char MultipleSymbol = '*';
    public const char InvalidSymbol = '?';

    public static ParsedOpticalLine Parse(OpticalTemplate t, string line, int questionCount)
    {
        var warnings = new List<string>();
        line = line.TrimEnd('\r', '\n');

        var studentNo = Field(line, t.StudentNoStart, t.StudentNoEnd, "Öğrenci no", warnings).Trim();
        var fullName = string.Join(' ',
            Field(line, t.FullNameStart, t.FullNameEnd, "Ad soyad", warnings)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var booklet = NullIfEmpty(Field(line, t.BookletStart, t.BookletEnd, "Kitapçık", warnings).Trim().ToUpperInvariant());
        var examType = t.ExamTypeStart is { } ets && t.ExamTypeEnd is { } ete
            ? NullIfEmpty(Field(line, ets, ete, "Sınav türü", warnings).Trim())
            : null;

        if (studentNo.Length == 0)
            warnings.Add("Öğrenci numarası boş.");

        var answers = new StringBuilder(questionCount);
        int blank = 0, multiple = 0, invalid = 0;
        var lastAnswer = t.AnswersStart + questionCount - 1;
        if (line.Length < lastAnswer)
            warnings.Add($"Satır kısa: {lastAnswer}. karaktere kadar olmalı, {line.Length} karakter. Eksik cevaplar boş sayıldı.");

        for (var i = 0; i < questionCount; i++)
        {
            var index = t.AnswersStart - 1 + i;
            var symbol = index < line.Length ? Classify(t, line[index]) : BlankSymbol;
            switch (symbol)
            {
                case BlankSymbol: blank++; break;
                case MultipleSymbol: multiple++; break;
                case InvalidSymbol: invalid++; break;
            }
            answers.Append(symbol);
        }
        if (invalid > 0)
            warnings.Add($"{invalid} soruda tanınmayan işaret var.");

        return new ParsedOpticalLine(studentNo, fullName, booklet, examType,
            answers.ToString(), blank, multiple, invalid, warnings);
    }

    private static char Classify(OpticalTemplate t, char raw)
    {
        if (raw.ToString() == t.MultipleMarker)
            return MultipleSymbol;
        if (raw.ToString() == t.BlankMarker || char.IsWhiteSpace(raw))
            return BlankSymbol;

        var upper = char.ToUpperInvariant(raw);
        return upper >= 'A' && upper < 'A' + t.OptionCount ? upper : InvalidSymbol;
    }

    private static string Field(string line, int start, int end, string name, List<string> warnings)
    {
        if (line.Length < end)
            warnings.Add($"{name} alanı satırda tam yok ({start}-{end}).");
        if (line.Length < start)
            return string.Empty;
        return line.Substring(start - 1, Math.Min(end, line.Length) - start + 1);
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;
}
