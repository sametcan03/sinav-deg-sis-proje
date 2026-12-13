using System.Globalization;
using System.Security;
using System.Text;
using Sds.Application.Reports;

namespace Sds.Infrastructure.Reports;

/// <summary>Rapor grafikleri (SVG). Renkler: kırmızı &lt;50, turuncu 50-70, yeşil ≥70.</summary>
internal static class SvgGrafikleri
{
    private const string Yazitipi = "font-family=\"Lato, DejaVu Sans, Arial, sans-serif\"";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Renk(decimal? oran) => oran switch
    {
        null => "#9e9e9e",
        < 50 => "#d32f2f",
        < 70 => "#f57c00",
        _ => "#388e3c"
    };

    /// <summary>Kazanım başarı yüzdeleri (yatay çubuk).</summary>
    public static string CiktiCubuklari(IReadOnlyList<CiktiIstatistikDto> ciktilar)
    {
        const int genislik = 520, etiket = 50, cubukEnFazla = 400, satir = 22;
        var yukseklik = ciktilar.Count * satir + 30;
        var svg = Baslat(genislik, yukseklik);
        Esik(svg, etiket + cubukEnFazla * 0.5, 4, yukseklik - 22, "50");
        Esik(svg, etiket + cubukEnFazla * 0.7, 4, yukseklik - 22, "70");
        for (var i = 0; i < ciktilar.Count; i++)
        {
            var o = ciktilar[i];
            var y = 6 + i * satir;
            svg.Append($"<text x=\"0\" y=\"{y + 13}\" font-size=\"11\" {Yazitipi}>{Esc(o.Kod)}</text>");
            var w = (double)(o.BasariOrani ?? 0) / 100 * cubukEnFazla;
            svg.Append($"<rect x=\"{etiket}\" y=\"{y}\" width=\"{F(w)}\" height=\"16\" fill=\"{Renk(o.BasariOrani)}\"/>");
            svg.Append($"<text x=\"{F(etiket + w + 4)}\" y=\"{y + 12}\" font-size=\"10\" {Yazitipi}>{(o.BasariOrani is { } r ? $"%{r.ToString("0.#", Inv)}" : o.Duzey)}</text>");
        }
        return Bitis(svg);
    }

    /// <summary>Soru bazında doğru cevap oranı (dikey çubuk).</summary>
    public static string SoruCubuklari(IReadOnlyList<SoruIstatistikDto> sorular)
    {
        const int genislik = 520, yukseklik = 180, sol = 28, alt = 22, ust = 8;
        var grafik = yukseklik - alt - ust;
        var adim = (genislik - sol) / (double)Math.Max(1, sorular.Count);
        var etiketHer = Math.Max(1, (int)Math.Ceiling(sorular.Count / 25.0));
        var svg = Baslat(genislik, yukseklik);
        foreach (var onay in new[] { 0, 50, 100 })
        {
            var y = ust + grafik - grafik * onay / 100.0;
            svg.Append($"<line x1=\"{sol}\" y1=\"{F(y)}\" x2=\"{genislik}\" y2=\"{F(y)}\" stroke=\"#e0e0e0\"/>");
            svg.Append($"<text x=\"0\" y=\"{F(y + 4)}\" font-size=\"9\" {Yazitipi}>{onay}</text>");
        }
        for (var i = 0; i < sorular.Count; i++)
        {
            var q = sorular[i];
            var x = sol + i * adim;
            var h = (double)q.DogruOran / 100 * grafik;
            var doldurma = q.Iptal ? "#bdbdbd" : Renk(q.DogruOran);
            svg.Append($"<rect x=\"{F(x + adim * 0.15)}\" y=\"{F(ust + grafik - h)}\" width=\"{F(adim * 0.7)}\" height=\"{F(h)}\" fill=\"{doldurma}\"/>");
            if (i % etiketHer == 0)
                svg.Append($"<text x=\"{F(x + adim / 2)}\" y=\"{yukseklik - 6}\" font-size=\"9\" text-anchor=\"middle\" {Yazitipi}>{q.Numara}</text>");
        }
        return Bitis(svg);
    }

    /// <summary>Puan dağılımı (histogram).</summary>
    public static string Histogram(IReadOnlyList<HistogramKutuDto> kutular)
    {
        const int genislik = 520, yukseklik = 170, alt = 22, ust = 14, sol = 4;
        var grafik = yukseklik - alt - ust;
        var enFazla = Math.Max(1, kutular.Max(b => b.Sayi));
        var adim = (genislik - sol) / (double)kutular.Count;
        var svg = Baslat(genislik, yukseklik);
        for (var i = 0; i < kutular.Count; i++)
        {
            var b = kutular[i];
            var x = sol + i * adim;
            var h = b.Sayi / (double)enFazla * grafik;
            svg.Append($"<rect x=\"{F(x + 2)}\" y=\"{F(ust + grafik - h)}\" width=\"{F(adim - 4)}\" height=\"{F(h)}\" fill=\"#1976d2\"/>");
            if (b.Sayi > 0)
                svg.Append($"<text x=\"{F(x + adim / 2)}\" y=\"{F(ust + grafik - h - 3)}\" font-size=\"9\" text-anchor=\"middle\" {Yazitipi}>{b.Sayi}</text>");
            svg.Append($"<text x=\"{F(x + adim / 2)}\" y=\"{yukseklik - 6}\" font-size=\"8\" text-anchor=\"middle\" {Yazitipi}>{b.Kimden.ToString("0.#", Inv)}-{b.Kime.ToString("0.#", Inv)}</text>");
        }
        return Bitis(svg);
    }

    private static StringBuilder Baslat(int genislik, int yukseklik) =>
        new($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{genislik}\" height=\"{yukseklik}\" viewBox=\"0 0 {genislik} {yukseklik}\">");

    private static string Bitis(StringBuilder svg) => svg.Append("</svg>").ToString();

    private static void Esik(StringBuilder svg, double x, int y1, int y2, string etiket)
    {
        svg.Append($"<line x1=\"{F(x)}\" y1=\"{y1}\" x2=\"{F(x)}\" y2=\"{y2}\" stroke=\"#757575\" stroke-dasharray=\"3,3\"/>");
        svg.Append($"<text x=\"{F(x)}\" y=\"{y2 + 12}\" font-size=\"9\" text-anchor=\"middle\" {Yazitipi}>%{etiket}</text>");
    }

    private static string F(double value) => value.ToString("0.##", Inv);

    private static string Esc(string value) => SecurityElement.Escape(value);
}
