using Sds.Application.OpticalTemplates;
using Sds.Core.Entities;

namespace Sds.Application.Tests;

public class OpticalLineParserTests
{
    // no: 1-9, ad: 10-19, kitapçık: 20, cevaplar: 21'den itibaren
    private static readonly OpticalTemplate Template = new()
    {
        StudentNoStart = 1, StudentNoEnd = 9,
        FullNameStart = 10, FullNameEnd = 19,
        BookletStart = 20, BookletEnd = 20,
        AnswersStart = 21,
        OptionCount = 5, BlankMarker = " ", MultipleMarker = "*"
    };

    private static string Line(string no, string name, string booklet, string answers) =>
        no.PadRight(9) + name.PadRight(10) + booklet + answers;

    [Fact]
    public void Reads_fields_by_template_positions()
    {
        var p = OpticalLineParser.Parse(Template, Line("203301012", "ALI  VELI", "b", "ABCDE"), 5);

        Assert.Equal("203301012", p.StudentNo);
        Assert.Equal("ALI VELI", p.FullName); // fazla boşluk tek boşluğa iner
        Assert.Equal("B", p.Booklet);
        Assert.Equal("ABCDE", p.Answers);
        Assert.Empty(p.Warnings);
    }

    [Fact]
    public void Classifies_blank_multiple_and_invalid_marks()
    {
        var p = OpticalLineParser.Parse(Template, Line("1", "X", "A", "A C*Fe"), 6);

        Assert.Equal("A-C*?E", p.Answers); // F 5 şıkta yok; küçük harf büyütülür
        Assert.Equal(1, p.BlankCount);
        Assert.Equal(1, p.MultipleCount);
        Assert.Equal(1, p.InvalidCount);
        Assert.Contains(p.Warnings, w => w.Contains("tanınmayan"));
    }

    [Fact]
    public void Short_line_counts_missing_answers_as_blank()
    {
        var p = OpticalLineParser.Parse(Template, Line("1", "X", "A", "AB"), 4);

        Assert.Equal("AB--", p.Answers);
        Assert.Equal(2, p.BlankCount);
        Assert.Contains(p.Warnings, w => w.StartsWith("Satır kısa"));
    }

    [Fact]
    public void Empty_booklet_and_student_number_are_reported()
    {
        var p = OpticalLineParser.Parse(Template, Line("", "X", " ", "A"), 1);

        Assert.Null(p.Booklet);
        Assert.Contains(p.Warnings, w => w.Contains("numarası boş"));
    }

    [Fact]
    public void Trailing_line_breaks_are_ignored()
    {
        var p = OpticalLineParser.Parse(Template, Line("1", "X", "A", "AB") + "\r\n", 2);

        Assert.Equal("AB", p.Answers);
        Assert.Empty(p.Warnings);
    }
}
