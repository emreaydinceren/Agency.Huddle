using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Agency.Huddle.SkillPacks.Resolving;

namespace Agency.Huddle.App.SkillSources;

/// <summary>The link typed into the link box under Catalog on Settings › Skills (ADR-0110). It is posted to the Chief
/// of Staff as the Human, so only a plain web address a reader can see in full is taken.</summary>
internal static class SkillLink
{
    /// <summary>The longest link taken. A longer one is refused, never cut.</summary>
    public const int MaxLength = 2000;

    /// <summary>Reads typed text as a link: trimmed, one line, an absolute <c>http</c> or <c>https</c> address with a host,
    /// no user name or password, and no white space, control, format or other invisible character.</summary>
    /// <param name="typed">The text, or null.</param>
    /// <param name="link">The link, trimmed and otherwise as typed.</param>
    /// <returns>Whether it is a link.</returns>
    public static bool TryRead(string? typed, [NotNullWhen(true)] out string? link)
    {
        link = null;
        string text = typed?.Trim() ?? string.Empty;
        if (text.Length > MaxLength || !IsAllVisible(text) || !IsWebAddress(text))
        {
            return false;
        }

        link = text;
        return true;
    }

    /// <summary>Reads where a repository is: a link as <see cref="TryRead"/> takes one, or a <c>host/owner/repo</c> Source
    /// id, which stands for <c>https://host/owner/repo</c>. Anything else is refused, as Huddle does not guess a
    /// host.</summary>
    /// <param name="place">The address or id, or null.</param>
    /// <param name="link">The link.</param>
    /// <returns>Whether it names a web page.</returns>
    public static bool TryReadPlace(string? place, [NotNullWhen(true)] out string? link)
    {
        if (TryRead(place, out link))
        {
            return true;
        }

        bool isRepository = place is not null && SourceId.IsValid(place) && !place.StartsWith(SourceId.LocalPrefix, StringComparison.Ordinal);
        return isRepository && TryRead($"https://{place}", out link);
    }

    /// <summary>Whether the text is <c>http://</c> or <c>https://</c>, a host and no user name or password.</summary>
    private static bool IsWebAddress(string text) =>
        (text.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        && Uri.TryCreate(text, UriKind.Absolute, out Uri? uri)
        && uri.Host.Length > 0
        && uri.UserInfo.Length == 0;

    /// <summary>Whether every character is one a reader sees.</summary>
    private static bool IsAllVisible(string text)
    {
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (IsInvisible(rune))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether the character is white space, a control or format character, has no agreed picture, or is one of
    /// those Unicode draws as nothing although it counts as a letter, mark or symbol.</summary>
    private static bool IsInvisible(Rune rune)
    {
        UnicodeCategory category = Rune.GetUnicodeCategory(rune);
        bool byCategory = category is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.Surrogate
            or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned or UnicodeCategory.SpaceSeparator
            or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;

        // U+FFFD is what a half of a surrogate pair is read as.
        return byCategory || rune.Value is 0x034F or 0x115F or 0x1160 or 0x17B4 or 0x17B5 or (>= 0x180B and <= 0x180F)
            or 0x2800 or 0x3164 or (>= 0xFE00 and <= 0xFE0F) or 0xFFA0 or 0xFFFD or (>= 0xE0000 and <= 0xE0FFF);
    }
}
