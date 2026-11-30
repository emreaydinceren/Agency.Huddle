using Agency.Huddle.App.SkillSources;

namespace Agency.Huddle.Tests.SkillPacks.Prompts;

/// <summary>Pins <see cref="SkillLink"/> (ADR-0110): which typed text is a link that may be posted to the Chief of Staff.</summary>
public sealed class SkillLinkTests
{
    /// <summary>An absolute http or https address is read, trimmed and otherwise as typed.</summary>
    /// <param name="typed">What the Human typed.</param>
    /// <param name="link">What is read.</param>
    [Theory]
    [InlineData("https://github.com/o/r", "https://github.com/o/r")]
    [InlineData("  https://github.com/o/r \r\n", "https://github.com/o/r")]
    [InlineData("HTTP://example.test/a?b=1#c", "HTTP://example.test/a?b=1#c")]
    [InlineData("https://example.test/@someone/**x**", "https://example.test/@someone/**x**")]
    public void TryRead_WebAddress_IsReadTrimmed(string typed, string link)
    {
        Assert.True(SkillLink.TryRead(typed, out string? read));
        Assert.Equal(link, read);
    }

    /// <summary>Blank text, a relative or non-web address, one with a user name or password, and one holding white space or a
    /// character a reader cannot see are not links.</summary>
    /// <param name="typed">What the Human typed.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("github.com/o/r")]
    [InlineData("/o/r")]
    [InlineData("ftp://example.test/r")]
    [InlineData("file:///C:/r")]
    [InlineData("https:example.test")]
    [InlineData("https://")]
    [InlineData("https://someone@example.test/r")]
    [InlineData("https://someone:secret@example.test/r")]
    [InlineData("https://example.test/a b")]
    [InlineData("https://example.test/a\nb")]
    [InlineData("https://example.test/a\tb")]
    [InlineData("https://example.test/a\u0000b")]
    [InlineData("https://example.test/a\u00A0b")]
    [InlineData("https://example.test/a\u200Bb")]
    [InlineData("https://example.test/a\u202Eb")]
    [InlineData("https://example.test/a\u2028b")]
    [InlineData("https://example.test/a\u034Fb")]
    [InlineData("https://example.test/a\u2800b")]
    [InlineData("https://example.test/a\u3164b")]
    [InlineData("https://example.test/a\uFE0Fb")]
    [InlineData("https://example.test/a\uE000b")]
    [InlineData("https://example.test/a\U000E0041b")]
    public void TryRead_AnythingElse_IsRefused(string? typed)
    {
        Assert.False(SkillLink.TryRead(typed, out string? read));
        Assert.Null(read);
    }

    /// <summary>A repository's place is a web address as it is, or the <c>https</c> address a <c>host/owner/repo</c> id
    /// stands for.</summary>
    /// <param name="place">The address or id.</param>
    /// <param name="link">What is read.</param>
    [Theory]
    [InlineData("https://github.com/o/r.git", "https://github.com/o/r.git")]
    [InlineData("github.com/o/r", "https://github.com/o/r")]
    public void TryReadPlace_AddressOrRepositoryId_IsALink(string place, string link)
    {
        Assert.True(SkillLink.TryReadPlace(place, out string? read));
        Assert.Equal(link, read);
    }

    /// <summary>A local Source, an id with no host, and an address that is not <c>http</c> or <c>https</c> name no web
    /// page.</summary>
    /// <param name="place">The address or id.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("local/test")]
    [InlineData("openai/plugins")]
    [InlineData("git@example.com:o/r.git")]
    [InlineData("ssh://git@example.com/o/r")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///C:/r")]
    [InlineData("https://someone@example.com/o/r")]
    public void TryReadPlace_NoWebPage_IsRefused(string? place)
    {
        Assert.False(SkillLink.TryReadPlace(place, out string? read));
        Assert.Null(read);
    }

    /// <summary>The longest link is <see cref="SkillLink.MaxLength"/> characters; one more is refused, never cut.</summary>
    [Fact]
    public void TryRead_LengthIsCapped()
    {
        const string Start = "https://example.test/";
        string longest = Start + new string('a', SkillLink.MaxLength - Start.Length);

        Assert.True(SkillLink.TryRead(longest, out _));
        Assert.False(SkillLink.TryRead(longest + "a", out _));
    }
}
