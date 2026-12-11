using System.Globalization;
using System.Net;
using System.Text;

namespace InventoryManager.Services;

public record ChartPoint(string Label, double Value);

public static class Charts
{
    private static string F(double d) => d.ToString("0.##", CultureInfo.InvariantCulture);
    private static string E(string s) => WebUtility.HtmlEncode(s);
    private static string Trunc(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "…";
    private static string Empty(string msg) => $"<p class=\"chart-empty\">{E(msg)}</p>";

    public static string HBars(IList<ChartPoint> pts, string color, Func<double, string> fmt)
    {
        if (pts.Count == 0 || pts.All(p => p.Value <= 0)) return Empty("No data yet.");
        const int labelW = 170, barMax = 300, rowH = 36;
        var max = pts.Max(p => p.Value);
        var h = pts.Count * rowH + 8;
        var sb = new StringBuilder($"<svg viewBox=\"0 0 640 {h}\" class=\"chart\" role=\"img\">");
        for (var i = 0; i < pts.Count; i++)
        {
            var y = i * rowH + 4;
            var w = max <= 0 ? 0 : pts[i].Value / max * barMax;
            sb.Append($"<text x=\"0\" y=\"{F(y + 22)}\" class=\"c-label\">{E(Trunc(pts[i].Label, 24))}</text>");
            sb.Append($"<rect x=\"{labelW}\" y=\"{F(y + 6)}\" width=\"{F(Math.Max(w, 2))}\" height=\"22\" rx=\"5\" fill=\"{color}\"/>");
            sb.Append($"<text x=\"{F(labelW + Math.Max(w, 2) + 10)}\" y=\"{F(y + 22)}\" class=\"c-value\">{E(fmt(pts[i].Value))}</text>");
        }
        return sb.Append("</svg>").ToString();
    }

    public static string Donut(IList<(string Label, double Value, string Color)> segs)
    {
        var total = segs.Sum(s => s.Value);
        if (total <= 0) return Empty("No data yet.");
        const double r = 60;
        var c = 2 * Math.PI * r;
        double offset = 0;
        var sb = new StringBuilder("<svg viewBox=\"0 0 360 190\" class=\"chart\" role=\"img\"><g transform=\"translate(95,95) rotate(-90)\">");
        foreach (var s in segs.Where(s => s.Value > 0))
        {
            var len = s.Value / total * c;
            sb.Append($"<circle r=\"{F(r)}\" cx=\"0\" cy=\"0\" fill=\"none\" stroke=\"{s.Color}\" stroke-width=\"26\" stroke-dasharray=\"{F(len)} {F(c - len)}\" stroke-dashoffset=\"{F(-offset)}\"/>");
            offset += len;
        }
        sb.Append("</g>");
        sb.Append($"<text x=\"95\" y=\"103\" text-anchor=\"middle\" class=\"c-big\">{F(total)}</text>");
        for (var i = 0; i < segs.Count; i++)
        {
            var y = 60 + i * 32;
            sb.Append($"<rect x=\"205\" y=\"{y - 12}\" width=\"14\" height=\"14\" rx=\"4\" fill=\"{segs[i].Color}\"/>");
            sb.Append($"<text x=\"228\" y=\"{y}\" class=\"c-label\">{E(segs[i].Label)}: {F(segs[i].Value)}</text>");
        }
        return sb.Append("</svg>").ToString();
    }

    public static string Columns(IList<string> labels, IList<double> a, IList<double> b,
        string colorA, string colorB, string nameA, string nameB)
    {
        var n = labels.Count;
        var max = Math.Max(a.DefaultIfEmpty(0).Max(), b.DefaultIfEmpty(0).Max());
        if (n == 0 || max <= 0) return Empty("No stock movements in the last 14 days.");
        const double baseY = 195, plotH = 150, left = 20, span = 600;
        var slot = span / n;
        var barW = Math.Min(16, slot / 2 - 2);
        var sb = new StringBuilder("<svg viewBox=\"0 0 640 230\" class=\"chart\" role=\"img\">");
        sb.Append($"<rect x=\"20\" y=\"6\" width=\"12\" height=\"12\" rx=\"3\" fill=\"{colorA}\"/><text x=\"38\" y=\"17\" class=\"c-label\">{E(nameA)}</text>");
        sb.Append($"<rect x=\"110\" y=\"6\" width=\"12\" height=\"12\" rx=\"3\" fill=\"{colorB}\"/><text x=\"128\" y=\"17\" class=\"c-label\">{E(nameB)}</text>");
        sb.Append($"<line x1=\"{left}\" y1=\"{baseY}\" x2=\"{left + span}\" y2=\"{baseY}\" class=\"c-axis\"/>");
        for (var i = 0; i < n; i++)
        {
            var cx = left + slot * i + slot / 2;
            var ha = a[i] / max * plotH;
            var hb = b[i] / max * plotH;
            if (a[i] > 0) sb.Append($"<rect x=\"{F(cx - barW - 1)}\" y=\"{F(baseY - ha)}\" width=\"{F(barW)}\" height=\"{F(ha)}\" rx=\"3\" fill=\"{colorA}\"><title>{E(labels[i])}: {F(a[i])} {E(nameA)}</title></rect>");
            if (b[i] > 0) sb.Append($"<rect x=\"{F(cx + 1)}\" y=\"{F(baseY - hb)}\" width=\"{F(barW)}\" height=\"{F(hb)}\" rx=\"3\" fill=\"{colorB}\"><title>{E(labels[i])}: {F(b[i])} {E(nameB)}</title></rect>");
            if (i % 2 == 0 || n <= 8)
                sb.Append($"<text x=\"{F(cx)}\" y=\"215\" text-anchor=\"middle\" class=\"c-tick\">{E(labels[i])}</text>");
        }
        return sb.Append("</svg>").ToString();
    }
}
