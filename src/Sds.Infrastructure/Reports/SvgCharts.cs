using System.Globalization;
using System.Security;
using System.Text;
using Sds.Application.Reports;

namespace Sds.Infrastructure.Reports;

/// <summary>Rapor grafikleri (SVG). Renkler: kırmızı &lt;50, turuncu 50-70, yeşil ≥70.</summary>
internal static class SvgCharts
{
    private const string Font = "font-family=\"Lato, DejaVu Sans, Arial, sans-serif\"";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Color(decimal? rate) => rate switch
    {
        null => "#9e9e9e",
        < 50 => "#d32f2f",
        < 70 => "#f57c00",
        _ => "#388e3c"
    };

    /// <summary>Kazanım başarı yüzdeleri (yatay çubuk).</summary>
    public static string OutcomeBars(IReadOnlyList<OutcomeStatDto> outcomes)
    {
        const int width = 520, label = 50, barMax = 400, row = 22;
        var height = outcomes.Count * row + 30;
        var svg = Start(width, height);
        Threshold(svg, label + barMax * 0.5, 4, height - 22, "50");
        Threshold(svg, label + barMax * 0.7, 4, height - 22, "70");
        for (var i = 0; i < outcomes.Count; i++)
        {
            var o = outcomes[i];
            var y = 6 + i * row;
            svg.Append($"<text x=\"0\" y=\"{y + 13}\" font-size=\"11\" {Font}>{Esc(o.Code)}</text>");
            var w = (double)(o.SuccessRate ?? 0) / 100 * barMax;
            svg.Append($"<rect x=\"{label}\" y=\"{y}\" width=\"{F(w)}\" height=\"16\" fill=\"{Color(o.SuccessRate)}\"/>");
            svg.Append($"<text x=\"{F(label + w + 4)}\" y=\"{y + 12}\" font-size=\"10\" {Font}>{(o.SuccessRate is { } r ? $"%{r.ToString("0.#", Inv)}" : o.Level)}</text>");
        }
        return End(svg);
    }

    /// <summary>Soru bazında doğru cevap oranı (dikey çubuk).</summary>
    public static string QuestionBars(IReadOnlyList<QuestionStatDto> questions)
    {
        const int width = 520, height = 180, left = 28, bottom = 22, top = 8;
        var plot = height - bottom - top;
        var step = (width - left) / (double)Math.Max(1, questions.Count);
        var labelEvery = Math.Max(1, (int)Math.Ceiling(questions.Count / 25.0));
        var svg = Start(width, height);
        foreach (var tick in new[] { 0, 50, 100 })
        {
            var y = top + plot - plot * tick / 100.0;
            svg.Append($"<line x1=\"{left}\" y1=\"{F(y)}\" x2=\"{width}\" y2=\"{F(y)}\" stroke=\"#e0e0e0\"/>");
            svg.Append($"<text x=\"0\" y=\"{F(y + 4)}\" font-size=\"9\" {Font}>{tick}</text>");
        }
        for (var i = 0; i < questions.Count; i++)
        {
            var q = questions[i];
            var x = left + i * step;
            var h = (double)q.CorrectRate / 100 * plot;
            var fill = q.Canceled ? "#bdbdbd" : Color(q.CorrectRate);
            svg.Append($"<rect x=\"{F(x + step * 0.15)}\" y=\"{F(top + plot - h)}\" width=\"{F(step * 0.7)}\" height=\"{F(h)}\" fill=\"{fill}\"/>");
            if (i % labelEvery == 0)
                svg.Append($"<text x=\"{F(x + step / 2)}\" y=\"{height - 6}\" font-size=\"9\" text-anchor=\"middle\" {Font}>{q.Number}</text>");
        }
        return End(svg);
    }

    /// <summary>Puan dağılımı (histogram).</summary>
    public static string Histogram(IReadOnlyList<HistogramBinDto> bins)
    {
        const int width = 520, height = 170, bottom = 22, top = 14, left = 4;
        var plot = height - bottom - top;
        var max = Math.Max(1, bins.Max(b => b.Count));
        var step = (width - left) / (double)bins.Count;
        var svg = Start(width, height);
        for (var i = 0; i < bins.Count; i++)
        {
            var b = bins[i];
            var x = left + i * step;
            var h = b.Count / (double)max * plot;
            svg.Append($"<rect x=\"{F(x + 2)}\" y=\"{F(top + plot - h)}\" width=\"{F(step - 4)}\" height=\"{F(h)}\" fill=\"#1976d2\"/>");
            if (b.Count > 0)
                svg.Append($"<text x=\"{F(x + step / 2)}\" y=\"{F(top + plot - h - 3)}\" font-size=\"9\" text-anchor=\"middle\" {Font}>{b.Count}</text>");
            svg.Append($"<text x=\"{F(x + step / 2)}\" y=\"{height - 6}\" font-size=\"8\" text-anchor=\"middle\" {Font}>{b.From.ToString("0.#", Inv)}-{b.To.ToString("0.#", Inv)}</text>");
        }
        return End(svg);
    }

    private static StringBuilder Start(int width, int height) =>
        new($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\">");

    private static string End(StringBuilder svg) => svg.Append("</svg>").ToString();

    private static void Threshold(StringBuilder svg, double x, int y1, int y2, string label)
    {
        svg.Append($"<line x1=\"{F(x)}\" y1=\"{y1}\" x2=\"{F(x)}\" y2=\"{y2}\" stroke=\"#757575\" stroke-dasharray=\"3,3\"/>");
        svg.Append($"<text x=\"{F(x)}\" y=\"{y2 + 12}\" font-size=\"9\" text-anchor=\"middle\" {Font}>%{label}</text>");
    }

    private static string F(double value) => value.ToString("0.##", Inv);

    private static string Esc(string value) => SecurityElement.Escape(value);
}
