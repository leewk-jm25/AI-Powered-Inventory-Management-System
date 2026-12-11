using System.Globalization;
using System.Text;

namespace InventoryManager.Services;

// PDF writer
public class PdfDoc
{
    public const double PageWidth = 595, PageHeight = 842;
    private readonly List<StringBuilder> _pages = new();
    private StringBuilder Cur => _pages[^1];

    public PdfDoc() { AddPage(); }

    public void AddPage() => _pages.Add(new StringBuilder());

    private static string F(double d) => d.ToString("0.##", CultureInfo.InvariantCulture);

    public static string Clean(string? text)
    {
        var sb = new StringBuilder();
        foreach (var ch in text ?? "")
            sb.Append(ch >= 32 && ch <= 126 ? ch : (ch == '\u20AC' ? 'E' : '?'));
        return sb.ToString();
    }

    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

    public static double Width(string text, double size, bool bold) => text.Length * size * (bold ? 0.56 : 0.52);

    public static string Fit(string text, double maxWidth, double size, bool bold = false)
    {
        text = Clean(text);
        if (Width(text, size, bold) <= maxWidth) return text;
        var max = Math.Max(1, (int)(maxWidth / (size * (bold ? 0.56 : 0.52))) - 2);
        return text.Substring(0, Math.Min(max, text.Length)) + "..";
    }

    public static List<string> Wrap(string text, double maxWidth, double size, bool bold = false)
    {
        var lines = new List<string>();
        var cur = "";
        foreach (var word in Clean(text).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var trial = cur.Length == 0 ? word : cur + " " + word;
            if (cur.Length > 0 && Width(trial, size, bold) > maxWidth) { lines.Add(cur); cur = word; }
            else cur = trial;
        }
        if (cur.Length > 0) lines.Add(cur);
        return lines;
    }

    public void Text(double x, double y, double size, string text, bool bold = false, bool right = false)
    {
        text = Clean(text);
        if (right) x -= Width(text, size, bold);
        Cur.Append($"BT /{(bold ? "F2" : "F1")} {F(size)} Tf {F(x)} {F(y)} Td ({Escape(text)}) Tj ET\n");
    }

    public void Line(double x1, double y1, double x2, double y2) =>
        Cur.Append($"0.8 G 0.7 w {F(x1)} {F(y1)} m {F(x2)} {F(y2)} l S 0 G\n");

    public void Shade(double x, double y, double w, double h) =>
        Cur.Append($"0.94 g {F(x)} {F(y)} {F(w)} {F(h)} re f 0 g\n");

    public byte[] Build()
    {
        var objs = new List<string>();
        var n = _pages.Count;
        var kids = string.Join(" ", Enumerable.Range(0, n).Select(i => $"{5 + i * 2} 0 R"));
        objs.Add("<< /Type /Catalog /Pages 2 0 R >>");
        objs.Add($"<< /Type /Pages /Kids [{kids}] /Count {n} >>");
        objs.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        objs.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        for (var i = 0; i < n; i++)
        {
            objs.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {6 + i * 2} 0 R >>");
            var content = _pages[i].ToString();
            objs.Add($"<< /Length {content.Length} >>\nstream\n{content}endstream");
        }

        var sb = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var k = 0; k < objs.Count; k++)
        {
            offsets.Add(sb.Length);
            sb.Append($"{k + 1} 0 obj\n{objs[k]}\nendobj\n");
        }
        var xref = sb.Length;
        sb.Append($"xref\n0 {objs.Count + 1}\n0000000000 65535 f \n");
        foreach (var off in offsets) sb.Append(off.ToString("D10")).Append(" 00000 n \n");
        sb.Append($"trailer\n<< /Size {objs.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        return Encoding.Latin1.GetBytes(sb.ToString());
    }
}
