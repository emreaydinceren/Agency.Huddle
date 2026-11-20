using Agency.Huddle.App.Library;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.Tests.Library;
using Agency.Huddle.Tests.Ui;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace Agency.Huddle.Tests.References;

/// <summary>Pins the renderer's two reference link shapes, the Room and Team addresses (spec §7, D-10), and that nothing broader passes <c>IsSafe</c>.</summary>
public sealed class MarkdownRendererReferenceTests
{
    /// <summary>A Room address is kept as written and marked with the room-ref class (AT-T5).</summary>
    [Fact]
    public void RoomLink_IsKeptWithRoomRefClass()
    {
        string html = MarkdownRenderer.ToHtml("[Design](/rooms/design-1)");

        Assert.Equal("<p><a href=\"/rooms/design-1\" class=\"room-ref\">Design</a></p>\n", html);
    }

    /// <summary>A Team address is kept as written and marked with the team-ref class (AT-T5).</summary>
    [Fact]
    public void TeamLink_IsKeptWithTeamRefClass()
    {
        string html = MarkdownRenderer.ToHtml("[Alpha Team](/teams/Alpha%20Team)");

        Assert.Equal("<p><a href=\"/teams/Alpha%20Team\" class=\"team-ref\">Alpha Team</a></p>\n", html);
    }

    /// <summary>Every shape outside the two admitted ones renders as a hash and carries no reference class (AT-T5).</summary>
    /// <param name="url">The link address written by the sender.</param>
    [Theory]
    [InlineData("/rooms/../x")]
    [InlineData("/rooms/a/b")]
    [InlineData("/rooms/a?x=1")]
    [InlineData("/rooms/a#f")]
    [InlineData("/teams/a%2Fb")]
    [InlineData("/teams/new")]
    [InlineData("/teams/_x")]
    [InlineData("/rooms/")]
    [InlineData("/teamsx/a")]
    [InlineData("//rooms/a")]
    [InlineData("/rooms/a%2e%2e")]
    [InlineData("/teams/%zz")]
    public void RefusedShapes_BecomeHash(string url)
    {
        string html = MarkdownRenderer.ToHtml($"[x]({url})");

        Assert.Equal("<p><a href=\"#\">x</a></p>\n", html);
    }

    /// <summary>The shapes the renderer admitted before this change are unchanged and get no reference class (AT-T5).</summary>
    /// <param name="url">The link address.</param>
    /// <param name="expectedHref">The href that is rendered.</param>
    [Theory]
    [InlineData("http://a.b/c", "http://a.b/c")]
    [InlineData("mailto:a@b.c", "mailto:a@b.c")]
    [InlineData("/tasks/item/GROW-0001", "/tasks/item/GROW-0001")]
    [InlineData("?library=%2Fa.md", "#")]
    public void ExistingSafeLinks_Unchanged(string url, string expectedHref)
    {
        string html = MarkdownRenderer.ToHtml($"[x]({url})");
        IElement anchor = new HtmlParser().ParseDocument(html).QuerySelectorAll("a")[0];

        Assert.Equal(expectedHref, anchor.GetAttribute("href"));
        Assert.DoesNotContain("room-ref", anchor.ClassList, StringComparer.Ordinal);
        Assert.DoesNotContain("team-ref", anchor.ClassList, StringComparer.Ordinal);
    }

    /// <summary>A link whose address is a script or data scheme is refused and rendered as <c>#</c>, whatever the letter case (spec §7, D-10).</summary>
    /// <param name="url">The unsafe address written in the link.</param>
    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("JavaScript:alert(1)")]
    [InlineData("data:text/html,x")]
    public void UnsafeScheme_RefusedToHash(string url)
    {
        string html = MarkdownRenderer.ToHtml($"[x]({url})");
        IElement anchor = new HtmlParser().ParseDocument(html).QuerySelectorAll("a")[0];

        Assert.Equal("#", anchor.GetAttribute("href"));
    }

    /// <summary>A label with markup renders as escaped text, never as HTML (AT-T5).</summary>
    [Fact]
    public void RoomLinkLabel_IsTextNotHtml()
    {
        string html = MarkdownRenderer.ToHtml("[<b>x</b>](/rooms/a)");
        IElement anchor = new HtmlParser().ParseDocument(html).QuerySelectorAll("a")[0];

        Assert.Equal("<b>x</b>", anchor.TextContent);
        Assert.Empty(anchor.Children);
    }

    /// <summary>An image whose address is a Room address gets no reference class, since only links are references (AT-T5).</summary>
    [Fact]
    public void RoomAddressAsImage_GetsNoReferenceClass()
    {
        string html = MarkdownRenderer.ToHtml("![x](/rooms/a)");

        Assert.DoesNotContain("room-ref", html, StringComparison.Ordinal);
    }

    /// <summary>Renders <paramref name="markdown"/> as chat does, with a resolver that answers <paramref name="resolve"/> and records every path asked.</summary>
    internal static string RenderChat(string markdown, Func<string, LibraryReference?> resolve, List<string>? asked = null) =>
        MarkdownRenderer.ToHtml(markdown, null, new FakeLibraryNoteResolver(path =>
        {
            asked?.Add(path);
            return resolve(path);
        }));

    /// <summary>The <c>src</c> of the first image in <paramref name="html"/>.</summary>
    private static string? FirstImageSrc(string html) =>
        new HtmlParser().ParseDocument(html).QuerySelectorAll("img")[0].GetAttribute("src");

    /// <summary>An image whose absolute path the resolver accepts and finds renders its encoded /library-files/ URL (chat images, task 1).</summary>
    [Fact]
    public void ChatImage_ResolvedExistingPath_BecomesLibraryFilesUrl()
    {
        string html = MarkdownRendererReferenceTests.RenderChat(
            "![shot](/lib/shots/my-shot.png)",
            static _ => new LibraryReference("docs", "shots/my shot.png", Exists: true));

        Assert.Single(new HtmlParser().ParseDocument(html).QuerySelectorAll("img"));
        Assert.DoesNotContain("src=\"#\"", html, StringComparison.Ordinal);
        Assert.Equal("/library-files/docs/shots/my%20shot.png", MarkdownRendererReferenceTests.FirstImageSrc(html));
    }

    /// <summary>The image part of <paramref name="html"/> is a lone missing-image span: no <c>img</c>, no button, no <c>#</c> address.</summary>
    /// <param name="html">The rendered chat HTML.</param>
    /// <param name="alt">The text the span must hold.</param>
    private static void AssertMissingSpanOnly(string html, string alt)
    {
        IElement body = new HtmlParser().ParseDocument(html).Body
            ?? throw new InvalidOperationException("The parsed document has no body.");

        Assert.Empty(body.QuerySelectorAll("img"));
        Assert.Empty(body.QuerySelectorAll("button"));
        Assert.DoesNotContain("src=\"#\"", html, StringComparison.Ordinal);
        Assert.Equal(alt, Assert.Single(body.QuerySelectorAll("span.chat-image-missing")).TextContent);
    }

    /// <summary>An image whose path resolves to a file that no longer exists renders the missing span, not an <c>img</c> (chat images, task 1; D2).</summary>
    [Fact]
    public void ChatImage_ResolvedMissingFile_RendersMissingSpan()
    {
        string html = MarkdownRendererReferenceTests.RenderChat(
            "![shot](/lib/a.png)",
            static _ => new LibraryReference("docs", "a.png", Exists: false));

        MarkdownRendererReferenceTests.AssertMissingSpanOnly(html, "shot");
    }

    /// <summary>An image whose path is outside every Library root renders the missing span (chat images, task 1; D2).</summary>
    [Fact]
    public void ChatImage_PathOutsideEveryRoot_RendersMissingSpan()
    {
        string html = MarkdownRendererReferenceTests.RenderChat("![shot](/elsewhere/a.png)", static _ => null);

        MarkdownRendererReferenceTests.AssertMissingSpanOnly(html, "shot");
    }

    /// <summary>An https image URL, which the real resolver declines as no absolute path, is kept as written (chat images, task 1).</summary>
    [Fact]
    public void ChatImage_HttpsUrl_Unchanged()
    {
        string html = MarkdownRendererReferenceTests.RenderChat(
            "![x](https://example.com/a.png)",
            static path => path.StartsWith("https:", StringComparison.Ordinal) ? null : new LibraryReference("docs", "a.png", Exists: true));

        Assert.Equal("https://example.com/a.png", MarkdownRendererReferenceTests.FirstImageSrc(html));
    }

    /// <summary>A hand-written /library-files/ image address carries no trust marker, so it renders the missing span (chat images, task 1; D2).</summary>
    [Fact]
    public void ChatImage_HandWrittenLibraryFilesUrl_RendersMissingSpan()
    {
        string html = MarkdownRendererReferenceTests.RenderChat("![x](/library-files/root/a.png)", static _ => null);

        MarkdownRendererReferenceTests.AssertMissingSpanOnly(html, "x");
    }

    /// <summary>A non-image link is never offered to the path resolver by the image step and keeps today's rendering (chat images, task 1).</summary>
    [Fact]
    public void ChatImage_NonImageLink_IsUnaffected()
    {
        List<string> asked = [];

        string html = MarkdownRendererReferenceTests.RenderChat(
            "[x](/lib/a.png)",
            static _ => new LibraryReference("docs", "a.png", Exists: true),
            asked);
        IElement anchor = new HtmlParser().ParseDocument(html).QuerySelectorAll("a")[0];

        Assert.Equal("#", anchor.GetAttribute("href"));
        Assert.DoesNotContain("<img", html, StringComparison.Ordinal);
        Assert.Empty(asked);
    }

    /// <summary>A Windows path with backslashes, bare or in angle brackets, reaches the resolver verbatim and resolves (chat images, task 1).</summary>
    /// <param name="markdown">The image as written.</param>
    /// <param name="expectedPath">The destination text the resolver must be handed.</param>
    [Theory]
    [InlineData("![x](C:\\a\\b.png)", "C:\\a\\b.png")]
    [InlineData("![x](<C:\\a b\\c.png>)", "C:\\a b\\c.png")]
    public void ChatImage_WindowsPath_ReachesResolverVerbatim(string markdown, string expectedPath)
    {
        List<string> asked = [];

        string html = MarkdownRendererReferenceTests.RenderChat(
            markdown,
            static _ => new LibraryReference("docs", "x.png", Exists: true),
            asked);

        Assert.Equal(expectedPath, Assert.Single(asked));
        Assert.Equal("/library-files/docs/x.png", MarkdownRendererReferenceTests.FirstImageSrc(html));
    }

    /// <summary>
    /// A path segment that starts with punctuation (<c>.shots</c>, <c>_x</c>, <c>(x</c>) reaches the resolver exactly as written:
    /// CommonMark's backslash escape would otherwise eat the separator (F2), with or without angle brackets, and a space inside them survives.
    /// </summary>
    /// <param name="markdown">The image as written.</param>
    /// <param name="expectedPath">The destination text the resolver must be handed.</param>
    [Theory]
    [InlineData("![x](C:\\Huddle\\App_Data\\Agents\\Bob\\work\\.shots\\a.png)", "C:\\Huddle\\App_Data\\Agents\\Bob\\work\\.shots\\a.png")]
    [InlineData("![x](<C:\\Huddle\\App_Data\\Agents\\Bob\\work\\.shots\\a.png>)", "C:\\Huddle\\App_Data\\Agents\\Bob\\work\\.shots\\a.png")]
    [InlineData("![x](C:\\work\\_x\\a.png)", "C:\\work\\_x\\a.png")]
    [InlineData("![x](<C:\\work\\_x\\a.png>)", "C:\\work\\_x\\a.png")]
    [InlineData("![x](C:\\work\\(x\\a.png)", "C:\\work\\(x\\a.png")]
    [InlineData("![x](<C:\\work\\(x\\a.png>)", "C:\\work\\(x\\a.png")]
    [InlineData("![x](<C:\\Agents\\Chief of Staff\\work\\.shots\\a b.png>)", "C:\\Agents\\Chief of Staff\\work\\.shots\\a b.png")]
    [InlineData("![x](<C:\\Agents\\Chief of Staff\\work\\a.png> \"title\")", "C:\\Agents\\Chief of Staff\\work\\a.png")]
    public void ChatImage_PunctuationLedSegments_ReachResolverVerbatim(string markdown, string expectedPath)
    {
        List<string> asked = [];

        string html = MarkdownRendererReferenceTests.RenderChat(
            markdown,
            static _ => new LibraryReference("docs", "x.png", Exists: true),
            asked);

        Assert.Equal(expectedPath, Assert.Single(asked));
        Assert.Equal("/library-files/docs/x.png", MarkdownRendererReferenceTests.FirstImageSrc(html));
    }

    /// <summary>The raw destination is found by its source offsets even after CRLF lines and non-ASCII text before it (F2).</summary>
    [Fact]
    public void ChatImage_RawDestination_SurvivesCrlfAndUnicodePrefix()
    {
        List<string> asked = [];

        _ = MarkdownRendererReferenceTests.RenderChat(
            "Caf\u00e9 \u2014 shots:\r\n\r\ntext\r\n![x](C:\\w\\.s\\a.png)\r\n![y](<C:\\w\\_t\\b.png>)",
            static _ => null,
            asked);

        Assert.Equal(["C:\\w\\.s\\a.png", "C:\\w\\_t\\b.png"], asked);
    }

    /// <summary>A Task's text (Description, comment, Evidence) gets no chat image handling: the path is never resolved and the image stays as it was before chat images (F4).</summary>
    [Fact]
    public void ToTaskHtml_AbsolutePathImage_IsNotAChatImage()
    {
        List<string> asked = [];
        FakeLibraryNoteResolver library = new(path =>
        {
            asked.Add(path);
            return new LibraryReference("docs", "a.png", Exists: true, Size: new ImageSize(10, 10));
        });

        string html = MarkdownRenderer.ToTaskHtml("![shot](C:\\w\\a.png)", null, library);

        Assert.Equal("<p><img src=\"#\" alt=\"shot\" /></p>\n", html);
        Assert.DoesNotContain("/library-files/", html, StringComparison.Ordinal);
        Assert.DoesNotContain("button", html, StringComparison.Ordinal);
        Assert.DoesNotContain("chat-image", html, StringComparison.Ordinal);
        Assert.Empty(asked);
    }

    /// <summary>The same image rendered for chat is the chat image, so the flag is what tells the two apart (F4).</summary>
    [Fact]
    public void ChatRender_AbsolutePathImage_IsAChatImage()
    {
        string html = MarkdownRendererReferenceTests.RenderChat(
            "![shot](C:\\w\\a.png)",
            static _ => new LibraryReference("docs", "a.png", Exists: true));

        Assert.Equal(
            "<p><button type=\"button\" class=\"chat-image-button\" aria-label=\"Open image: shot\"><img src=\"/library-files/docs/a.png\" alt=\"shot\" class=\"chat-image\" loading=\"lazy\" decoding=\"async\" /></button></p>\n",
            html);
    }

    /// <summary>A Task id still links through the shared pattern (AT-T5).</summary>
    [Fact]
    public void TaskIds_StillLinkThroughTheSharedPattern()
    {
        Assert.True(TaskId.TryParse("GROW-0001", out TaskId id));
        FakeTaskReferenceResolver resolver = new();
        resolver.Add(new TaskReference(id, "Grow", Closed: false));

        string html = MarkdownRenderer.ToHtml("See GROW-0001 and grow-0001.", resolver);
        IElement anchor = new HtmlParser().ParseDocument(html).QuerySelectorAll("a")[0];

        Assert.Equal("/tasks/item/GROW-0001", anchor.GetAttribute("href"));
        Assert.Contains("task-ref", anchor.ClassList, StringComparer.Ordinal);
        Assert.Single(new HtmlParser().ParseDocument(html).QuerySelectorAll("a"));
    }
}
