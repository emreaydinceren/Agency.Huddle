using System.Text;

namespace Agency.Huddle.App.Acp;

/// <summary>
/// Keeps the text an Agent says before and after its tool calls a paragraph apart. An Adapter streams one
/// reply as text chunks with tool calls, thoughts and plans between them; the chunks of one stretch of text
/// (a segment) must concatenate exactly, but a new segment joined with no separator reads "next.I took".
/// </summary>
internal static class SegmentSeparator
{
    /// <summary>
    /// What must precede the next text so it is a paragraph apart from the text before it.
    /// </summary>
    /// <param name="text">The reply accumulated so far.</param>
    /// <param name="breakPending">Whether a non-text update arrived since the last text; cleared by this call.</param>
    /// <returns>
    /// Nothing within a segment or before the reply's first text; otherwise as many newlines as it takes to
    /// leave exactly one blank line after what is already there.
    /// </returns>
    internal static string Take(StringBuilder text, ref bool breakPending)
    {
        bool pending = breakPending;
        breakPending = false;
        if (!pending || text.Length == 0)
        {
            return string.Empty;
        }

        int trailing = 0;
        for (int index = text.Length - 1; index >= 0 && trailing < 2 && text[index] == '\n'; index--)
        {
            trailing++;
        }

        return new string('\n', 2 - trailing);
    }
}
