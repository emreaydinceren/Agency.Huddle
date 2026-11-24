using System.Text;
using System.Text.RegularExpressions;

namespace Agency.Huddle.App.Services;

/// <summary>
/// The pages Huddle ships (the User guide root) are written for GitHub as well, so they use four bits of HTML that the
/// pipeline escapes everywhere else: <c>&lt;details&gt;</c> with <c>&lt;summary&gt;</c>, <c>&lt;br&gt;</c> and <c>&lt;img&gt;</c>.
/// </summary>
/// <remarks>
/// HTML stays disabled. A shipped page is rewritten before it is parsed: an <c>&lt;img&gt;</c> becomes a Markdown image
/// (so it takes the ordinary, checked image route), and the other tags become fixed words carrying this render's
/// unguessable token. After rendering, exactly those words are swapped for exactly four fixed tags. No attribute or text of
/// the page ever reaches the output as markup, so there is nothing to sanitise and nothing a page can inject.
/// </remarks>
public static partial class MarkdownRenderer
{
    /// <summary>Rewrites the shipped page's HTML bits into Markdown and marker words; see the type remarks.</summary>
    /// <param name="markdown">The page's text.</param>
    /// <param name="token">This render's unguessable token.</param>
    private static string PrepareShippedPage(string markdown, string token)
    {
        StringBuilder result = new(markdown.Length);
        bool inFence = false;
        foreach (string rawLine in markdown.Split('\n'))
        {
            string line = rawLine.TrimEnd('\r');
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal) || line.TrimStart().StartsWith("~~~", StringComparison.Ordinal))
            {
                inFence = !inFence;
            }

            result.Append(inFence ? line : MarkdownRenderer.PrepareShippedLine(line, token)).Append('\n');
        }

        return result.ToString();
    }

    /// <summary>Rewrites one line outside a code fence.</summary>
    /// <param name="line">The line, without its line ending.</param>
    /// <param name="token">This render's unguessable token.</param>
    private static string PrepareShippedLine(string line, string token)
    {
        string trimmed = line.Trim();
        if (string.Equals(trimmed, "<details>", StringComparison.Ordinal))
        {
            return $"\n{token}DO\n";
        }

        if (string.Equals(trimmed, "</details>", StringComparison.Ordinal))
        {
            return $"\n{token}DC\n";
        }

        Match summary = SummaryLine().Match(trimmed);
        if (summary.Success)
        {
            return $"\n{token}SO {summary.Groups[1].Value} {token}SC\n";
        }

        string text = ImageTag().Replace(line, static match => MarkdownRenderer.ImageFromTag(match));
        return LineBreakTag().Replace(text, token + "BR");
    }

    /// <summary>The Markdown image for an <c>&lt;img&gt;</c> tag, or the tag unchanged when it has no usable <c>src</c>.</summary>
    /// <param name="tag">The match of <see cref="ImageTag"/>.</param>
    private static string ImageFromTag(Match tag)
    {
        string alt = string.Empty;
        string? src = null;
        foreach (Match attribute in TagAttribute().Matches(tag.Groups[1].Value))
        {
            if (string.Equals(attribute.Groups[1].Value, "alt", StringComparison.OrdinalIgnoreCase))
            {
                alt = attribute.Groups[2].Value;
            }
            else if (string.Equals(attribute.Groups[1].Value, "src", StringComparison.OrdinalIgnoreCase))
            {
                src = attribute.Groups[2].Value;
            }
        }

        if (string.IsNullOrWhiteSpace(src) || src.Contains(' ') || src.Contains(')') || src.Contains('('))
        {
            return tag.Value;
        }

        return $"![{alt.Replace("[", "\\[", StringComparison.Ordinal).Replace("]", "\\]", StringComparison.Ordinal)}]({src})";
    }

    /// <summary>Swaps the marker words <see cref="PrepareShippedPage"/> wrote for their four fixed tags.</summary>
    /// <param name="html">The rendered page.</param>
    /// <param name="token">This render's unguessable token.</param>
    private static string RestoreShippedPage(string html, string token) => html
        .Replace($"<p>{token}DO</p>", "<details>", StringComparison.Ordinal)
        .Replace($"<p>{token}DC</p>", "</details>", StringComparison.Ordinal)
        .Replace($"<p>{token}SO ", "<summary>", StringComparison.Ordinal)
        .Replace($" {token}SC</p>", "</summary>", StringComparison.Ordinal)
        .Replace(token + "BR", "<br />", StringComparison.Ordinal);

    [GeneratedRegex(@"^<summary>(.*)</summary>$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SummaryLine();

    [GeneratedRegex(@"<img\s+([^>]*?)\s*/?>", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ImageTag();

    [GeneratedRegex(@"([A-Za-z]+)=""([^""]*)""", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TagAttribute();

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LineBreakTag();
}
