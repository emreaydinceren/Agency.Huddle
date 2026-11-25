using Agency.Huddle.App.Components.Library;

namespace Agency.Huddle.App.Library;

/// <summary>Tests for <see cref="LibraryLinkQuery"/>.</summary>
public sealed class LibraryLinkQueryTests
{
    /// <summary>An address for a mode other than Read names it; Read is the plain address.</summary>
    /// <param name="mode">The mode to open the file in.</param>
    /// <param name="expected">The address.</param>
    [Theory]
    [InlineData(LibraryMode.Read, "/library?root=notes&path=a%2Fb.md")]
    [InlineData(LibraryMode.Edit, "/library?root=notes&path=a%2Fb.md&mode=edit")]
    [InlineData(LibraryMode.Split, "/library?root=notes&path=a%2Fb.md&mode=split")]
    public void BuildPageUri_NamesTheMode(LibraryMode mode, string expected)
    {
        Assert.Equal(expected, LibraryLinkQuery.BuildPageUri("notes", "a/b.md", mode));
    }

    /// <summary>A <c>mode</c> value is read ignoring case; a missing, unknown or numeric one is Read.</summary>
    /// <param name="value">The value in the address.</param>
    /// <param name="expected">The mode it means.</param>
    [Theory]
    [InlineData("split", LibraryMode.Split)]
    [InlineData("SPLIT", LibraryMode.Split)]
    [InlineData("edit", LibraryMode.Edit)]
    [InlineData("read", LibraryMode.Read)]
    [InlineData("sideways", LibraryMode.Read)]
    [InlineData("2", LibraryMode.Read)]
    [InlineData("", LibraryMode.Read)]
    [InlineData(null, LibraryMode.Read)]
    public void ParseMode_ReadsOnlyTheNames(string? value, LibraryMode expected)
    {
        Assert.Equal(expected, LibraryLinkQuery.ParseMode(value));
    }

    /// <summary>The raw value is returned still percent-encoded, whatever else is in the query.</summary>
    [Theory]
    [InlineData("http://h/rooms/x?library=notes%2Fa.md", "notes%2Fa.md")]
    [InlineData("http://h/rooms/x?a=1&library=notes%2Fa.md&b=2", "notes%2Fa.md")]
    [InlineData("http://h/rooms/x?library=notes%2Fa.md#top", "notes%2Fa.md")]
    [InlineData("http://h/rooms/x?other=1", null)]
    [InlineData("http://h/rooms/x", null)]
    public void ExtractRawValue_FindsTheLibraryParameter(string location, string? expected)
    {
        Assert.Equal(expected, LibraryLinkQuery.ExtractRawValue(location));
    }

    /// <summary>Stripping removes only the library parameter and keeps the other parameters and the fragment.</summary>
    [Theory]
    [InlineData("http://h/rooms/x?library=a", "http://h/rooms/x")]
    [InlineData("http://h/rooms/x?a=1&library=a&b=2", "http://h/rooms/x?a=1&b=2")]
    [InlineData("http://h/rooms/x?library=a#top", "http://h/rooms/x#top")]
    [InlineData("http://h/rooms/x", "http://h/rooms/x")]
    public void Strip_RemovesOnlyTheLibraryParameter(string uri, string expected)
    {
        Assert.Equal(expected, LibraryLinkQuery.Strip(uri));
    }
}
