using System.Globalization;
using System.Text;

namespace Agency.Huddle.Seeder.Writing;

/// <summary>
/// Makes small, valid, deterministic one-page PDF files in code, so the seed needs no binary assets in the repository: an A4 page
/// of left-aligned Helvetica lines, with a correct cross-reference table so any PDF reader opens it.
/// </summary>
internal static class SeedPdfs
{
    private const int PageWidth = 595;
    private const int PageHeight = 842;
    private const int Margin = 56;
    private const int LineHeight = 18;

    /// <summary>Builds a one-page PDF: <paramref name="title"/> in bold, then each of <paramref name="lines"/> below it.</summary>
    /// <param name="title">The heading at the top of the page.</param>
    /// <param name="lines">The body lines, in order; an empty string leaves a blank line. Use plain ASCII and the pound sign only.</param>
    /// <returns>The PDF file bytes.</returns>
    internal static byte[] OnePage(string title, IReadOnlyList<string> lines)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(lines);

        string content = Content(title, lines);
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            string.Create(CultureInfo.InvariantCulture, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {PageWidth} {PageHeight}] /Resources << /Font << /F1 4 0 R /F2 5 0 R >> >> /Contents 6 0 R >>"),
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>",
            string.Create(CultureInfo.InvariantCulture, $"<< /Length {Latin1(content).Length} >>\nstream\n{content}\nendstream"),
        ];

        StringBuilder text = new("%PDF-1.4\n");
        List<int> offsets = [];
        for (int index = 0; index < objects.Length; index++)
        {
            offsets.Add(Latin1(text.ToString()).Length);
            text.Append(CultureInfo.InvariantCulture, $"{index + 1} 0 obj\n{objects[index]}\nendobj\n");
        }

        int xref = Latin1(text.ToString()).Length;
        text.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (int offset in offsets)
        {
            text.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }

        text.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Latin1(text.ToString());
    }

    /// <summary>The page's content stream: the bold title, then one text line per entry, each moved down one line height.</summary>
    private static string Content(string title, IReadOnlyList<string> lines)
    {
        StringBuilder stream = new();
        int y = PageHeight - Margin;
        stream.Append(CultureInfo.InvariantCulture, $"BT /F2 16 Tf {Margin} {y} Td ({Escape(title)}) Tj ET\n");
        y -= LineHeight * 2;
        foreach (string line in lines)
        {
            if (line.Length > 0)
            {
                stream.Append(CultureInfo.InvariantCulture, $"BT /F1 11 Tf {Margin} {y} Td ({Escape(line)}) Tj ET\n");
            }

            y -= LineHeight;
        }

        return stream.ToString().TrimEnd('\n');
    }

    /// <summary>Escapes the three characters a PDF literal string treats specially.</summary>
    private static string Escape(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("(", "\\(", StringComparison.Ordinal).Replace(")", "\\)", StringComparison.Ordinal);

    /// <summary>The bytes as WinAnsi writes them: Latin-1 holds the pound sign at the same code point.</summary>
    private static byte[] Latin1(string value) => Encoding.Latin1.GetBytes(value);
}
