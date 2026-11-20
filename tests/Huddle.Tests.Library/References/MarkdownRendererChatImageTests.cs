using Agency.Huddle.App.Library;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace Agency.Huddle.Tests.References;

/// <summary>Pins how a chat Message's images are rendered: the single image's attributes and button, the grouping of image runs, and the known-size attributes (chat images, tasks 2 and 3).</summary>
public sealed class MarkdownRendererChatImageTests
{
    /// <summary>Renders <paramref name="markdown"/> as chat does; every <c>/lib/NAME.png</c> resolves to the existing file <c>NAME.png</c> in root <c>docs</c>, with <paramref name="size"/>.</summary>
    private static string Render(string markdown, ImageSize? size = null) =>
        MarkdownRendererReferenceTests.RenderChat(
            markdown,
            path => path.StartsWith("/lib/", StringComparison.Ordinal)
                ? new LibraryReference("docs", path["/lib/".Length..], Exists: true, Size: size)
                : null);

    /// <summary>Parses <paramref name="html"/> and returns the body.</summary>
    private static IElement Body(string html) => new HtmlParser().ParseDocument(html).Body
        ?? throw new InvalidOperationException("The parsed document has no body.");

    /// <summary>One image is one img inside one button, with the class, lazy loading and async decoding.</summary>
    [Fact]
    public void SingleImage_HasClassLazyAsyncAndButton()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render("![home page](/lib/home.png)"));

        IElement image = Assert.Single(body.QuerySelectorAll("img"));
        IElement button = Assert.Single(body.QuerySelectorAll("button"));
        Assert.Same(button, image.ParentElement);
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Equal("chat-image-button", button.GetAttribute("class"));
        Assert.Equal("Open image: home page", button.GetAttribute("aria-label"));
        Assert.Equal("chat-image", image.GetAttribute("class"));
        Assert.Equal("lazy", image.GetAttribute("loading"));
        Assert.Equal("async", image.GetAttribute("decoding"));
        Assert.Equal("home page", image.GetAttribute("alt"));
        Assert.Equal("/library-files/docs/home.png", image.GetAttribute("src"));
        Assert.Empty(body.QuerySelectorAll(".chat-images"));
    }

    /// <summary>The exact markup of a single image, which the stylesheet and the click handler rely on.</summary>
    [Fact]
    public void SingleImage_ExactMarkup()
    {
        string html = MarkdownRendererChatImageTests.Render("![shot](/lib/a.png)");

        Assert.Equal(
            "<p><button type=\"button\" class=\"chat-image-button\" aria-label=\"Open image: shot\"><img src=\"/library-files/docs/a.png\" alt=\"shot\" class=\"chat-image\" loading=\"lazy\" decoding=\"async\" /></button></p>\n",
            html);
    }

    /// <summary>With no alt text the button is named after the file.</summary>
    [Fact]
    public void SingleImage_NoAlt_ButtonNamedAfterFile()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render("![](</lib/shots/my shot.png>)"));

        Assert.Equal("Open image: my shot.png", Assert.Single(body.QuerySelectorAll("button")).GetAttribute("aria-label"));
    }

    /// <summary>Four images on four lines of one paragraph are one grid of four buttons.</summary>
    [Fact]
    public void FourImagesOnFourLines_OneGrid()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render(
            "![a](/lib/a.png)\n![b](/lib/b.png)\n![c](/lib/c.png)\n![d](/lib/d.png)"));

        IElement grid = Assert.Single(body.QuerySelectorAll(".chat-images"));
        Assert.Equal("4", grid.GetAttribute("data-count"));
        Assert.Equal(4, grid.QuerySelectorAll("button.chat-image-button > img.chat-image").Length);
        Assert.Equal(4, grid.Children.Length);
        Assert.Empty(body.QuerySelectorAll("p"));
        Assert.Equal(["a", "b", "c", "d"], grid.QuerySelectorAll("img").Select(static i => i.GetAttribute("alt")));
    }

    /// <summary>Four images in separate paragraphs, split by blank lines, merge into the same one grid (I3, D-2).</summary>
    [Fact]
    public void FourImagesSeparatedByBlankLines_OneGrid()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render(
            "![a](/lib/a.png)\n\n![b](/lib/b.png)\n\n![c](/lib/c.png)\n\n![d](/lib/d.png)"));

        IElement grid = Assert.Single(body.QuerySelectorAll(".chat-images"));
        Assert.Equal("4", grid.GetAttribute("data-count"));
        Assert.Equal(4, grid.QuerySelectorAll("img").Length);
        Assert.Empty(body.QuerySelectorAll("p"));
    }

    /// <summary>Two images written on one line with a space between them are a grid of two.</summary>
    [Fact]
    public void TwoImagesOnOneLine_OneGridOfTwo()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render("![a](/lib/a.png) ![b](/lib/b.png)"));

        Assert.Equal("2", Assert.Single(body.QuerySelectorAll(".chat-images")).GetAttribute("data-count"));
    }

    /// <summary>A sentence between two images breaks the run: two single images and no grid (I4).</summary>
    [Fact]
    public void TextBetweenImages_TwoSingles()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render(
            "![a](/lib/a.png)\n\nLook at this.\n\n![b](/lib/b.png)"));

        Assert.Empty(body.QuerySelectorAll(".chat-images"));
        Assert.Equal(2, body.QuerySelectorAll("p > button > img.chat-image").Length);
    }

    /// <summary>Two images with text in the same paragraph are not a run either.</summary>
    [Fact]
    public void TextInSameParagraph_NotARun()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render("![a](/lib/a.png) and ![b](/lib/b.png)"));

        Assert.Empty(body.QuerySelectorAll(".chat-images"));
        Assert.Equal(2, body.QuerySelectorAll("img.chat-image").Length);
    }

    /// <summary>A paragraph of an image and a link that is not an image is not a run, so the neighbouring image is not grouped with it.</summary>
    [Fact]
    public void ImageWithNonImageLink_NotARun()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render(
            "![a](/lib/a.png) [site](https://example.com)\n\n![b](/lib/b.png)"));

        Assert.Empty(body.QuerySelectorAll(".chat-images"));
        Assert.Equal(2, body.QuerySelectorAll("img").Length);
        Assert.Single(body.QuerySelectorAll("a"));
    }

    /// <summary>Two runs split by a non-run block are two grids, each counted on its own.</summary>
    [Fact]
    public void RunsSplitByText_TwoGrids()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render(
            "![a](/lib/a.png)\n![b](/lib/b.png)\n\nText.\n\n![c](/lib/c.png)\n![d](/lib/d.png)\n![e](/lib/e.png)"));

        Assert.Equal(["2", "3"], body.QuerySelectorAll(".chat-images").Select(static g => g.GetAttribute("data-count")));
    }

    /// <summary>A single image with an unresolved path is one missing span: no img (so no request for <c>#</c>), no button (D2).</summary>
    [Fact]
    public void MissingSingle_IsSpanWithoutImgOrButton()
    {
        string html = MarkdownRendererChatImageTests.Render("![x](/elsewhere/a.png)");
        IElement body = MarkdownRendererChatImageTests.Body(html);

        Assert.Empty(body.QuerySelectorAll("img"));
        Assert.Empty(body.QuerySelectorAll("button"));
        Assert.Equal("<p><span class=\"chat-image-missing\">x</span></p>\n", html);
    }

    /// <summary>A missing image with no alt text reads "Image unavailable".</summary>
    [Fact]
    public void MissingSingle_NoAlt_SaysImageUnavailable()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render("![](/elsewhere/a.png)"));

        Assert.Equal("Image unavailable", Assert.Single(body.QuerySelectorAll("span.chat-image-missing")).TextContent);
    }

    /// <summary>A missing image in a run still counts for the grid: it is a plain tile among the buttons, with no img of its own.</summary>
    [Fact]
    public void MissingInsideGrid_IsPlainTileChild()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render("![x](/lib/a.png)\n![y](/library-files/docs/b.png)"));

        IElement grid = Assert.Single(body.QuerySelectorAll(".chat-images"));
        Assert.Equal("2", grid.GetAttribute("data-count"));
        Assert.Equal(["/library-files/docs/a.png"], grid.QuerySelectorAll("img").Select(static i => i.GetAttribute("src")));
        Assert.Single(grid.QuerySelectorAll("button"));
        IElement missing = Assert.Single(grid.QuerySelectorAll("span.chat-image-missing"));
        Assert.Same(grid, missing.ParentElement);
        Assert.Equal("y", missing.TextContent);
    }

    /// <summary>A grid of nothing but missing images still groups, and writes no img and no button.</summary>
    [Fact]
    public void AllMissingGrid_StillGroups()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render("![a](a.png)\n![b](b.png)"));

        IElement grid = Assert.Single(body.QuerySelectorAll(".chat-images"));
        Assert.Equal("2", grid.GetAttribute("data-count"));
        Assert.Equal(2, grid.QuerySelectorAll("span.chat-image-missing").Length);
        Assert.Empty(body.QuerySelectorAll("img, button"));
    }

    /// <summary>The alt text of a missing image is escaped, so it cannot reach the page as markup.</summary>
    [Fact]
    public void MissingAlt_IsEscaped()
    {
        string html = MarkdownRendererChatImageTests.Render("![a <b>x</b> & \"q\"](/elsewhere/a.png)");
        IElement body = MarkdownRendererChatImageTests.Body(html);

        Assert.DoesNotContain("<b>", html, StringComparison.Ordinal);
        Assert.Empty(body.QuerySelectorAll("b"));
        Assert.Equal("a <b>x</b> & \"q\"", Assert.Single(body.QuerySelectorAll("span.chat-image-missing")).TextContent);
    }

    /// <summary>An https image and a trusted Library image keep their button and img.</summary>
    [Fact]
    public void HttpsAndTrusted_StillButtonAndImg()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render("![r](https://example.com/a.png)\n\n![t](/lib/a.png)"));

        Assert.Empty(body.QuerySelectorAll(".chat-image-missing"));
        Assert.Equal(
            ["https://example.com/a.png", "/library-files/docs/a.png"],
            body.QuerySelectorAll("button.chat-image-button > img.chat-image").Select(static i => i.GetAttribute("src")));
    }

    /// <summary>Quotes and angle brackets in alt text cannot break out of the alt or aria-label attribute.</summary>
    [Fact]
    public void AltText_IsEscaped()
    {
        string html = MarkdownRendererChatImageTests.Render("![a \"q\" <b>x</b> & y](/lib/a.png)");
        IElement body = MarkdownRendererChatImageTests.Body(html);

        Assert.DoesNotContain("<b>", html, StringComparison.Ordinal);
        Assert.Empty(body.QuerySelectorAll("b"));
        Assert.Equal("a \"q\" <b>x</b> & y", Assert.Single(body.QuerySelectorAll("img")).GetAttribute("alt"));
        Assert.Equal("Open image: a \"q\" <b>x</b> & y", Assert.Single(body.QuerySelectorAll("button")).GetAttribute("aria-label"));
    }

    /// <summary>A single image with a known size carries integer width and height.</summary>
    [Fact]
    public void SingleImage_KnownSize_HasWidthAndHeight()
    {
        IElement image = Assert.Single(MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render("![a](/lib/a.png)", new ImageSize(800, 600))).QuerySelectorAll("img"));

        Assert.Equal("800", image.GetAttribute("width"));
        Assert.Equal("600", image.GetAttribute("height"));
    }

    /// <summary>A single image with no known size carries neither attribute.</summary>
    [Fact]
    public void SingleImage_UnknownSize_NoWidthOrHeight()
    {
        IElement image = Assert.Single(MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render("![a](/lib/a.png)")).QuerySelectorAll("img"));

        Assert.False(image.HasAttribute("width"));
        Assert.False(image.HasAttribute("height"));
    }

    /// <summary>A grid tile never carries width or height, even when the size is known, because its aspect ratio is fixed by CSS.</summary>
    [Fact]
    public void GridTile_NoWidthOrHeight()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render("![a](/lib/a.png)\n![b](/lib/b.png)", new ImageSize(800, 600)));

        foreach (IElement image in body.QuerySelectorAll("img"))
        {
            Assert.False(image.HasAttribute("width"));
            Assert.False(image.HasAttribute("height"));
        }

        Assert.Equal(2, body.QuerySelectorAll("img").Length);
    }

    /// <summary>An image inside a link keeps its attributes but gets no button, so no button is nested in an anchor.</summary>
    [Fact]
    public void ImageInsideLink_NoButton()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render("[![a](/lib/a.png)](https://example.com)"));

        Assert.Empty(body.QuerySelectorAll("button"));
        Assert.Equal("lazy", Assert.Single(body.QuerySelectorAll("a > img.chat-image")).GetAttribute("loading"));
    }

    /// <summary>Without a Library resolver (not chat) an image renders as before, with no class, button or lazy loading.</summary>
    [Fact]
    public void NoLibrary_ImageUnchanged()
    {
        string html = Agency.Huddle.App.Services.MarkdownRenderer.ToHtml("![a](https://example.com/a.png)");

        Assert.Equal("<p><img src=\"https://example.com/a.png\" alt=\"a\" /></p>\n", html);
    }

    /// <summary>An intro line before four image lines in one paragraph is a text paragraph and then one grid of four (F3).</summary>
    [Fact]
    public void IntroLineThenFourImages_ParagraphThenGrid()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render(
            "Here are the screenshots:\n![a](/lib/a.png)\n![b](/lib/b.png)\n![c](/lib/c.png)\n![d](/lib/d.png)"));

        IElement grid = Assert.Single(body.QuerySelectorAll(".chat-images"));
        Assert.Equal("4", grid.GetAttribute("data-count"));
        IElement intro = Assert.Single(body.QuerySelectorAll("p"));
        Assert.Equal("Here are the screenshots:", intro.TextContent.Trim());
        Assert.Empty(intro.QuerySelectorAll("img"));
        Assert.Equal(["P", "DIV"], body.Children.Select(static c => c.TagName));
    }

    /// <summary>Text after a run of image lines becomes its own paragraph after the grid (F3).</summary>
    [Fact]
    public void ImagesThenOutroLine_GridThenParagraph()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render(
            "![a](/lib/a.png)\n![b](/lib/b.png)\nThat is all."));

        Assert.Equal(["DIV", "P"], body.Children.Select(static c => c.TagName));
        Assert.Equal("2", body.Children[0].GetAttribute("data-count"));
        Assert.Equal("That is all.", body.Children[1].TextContent.Trim());
    }

    /// <summary>Text before and after a run of image lines leaves a paragraph, the grid and a paragraph (F3).</summary>
    [Fact]
    public void IntroImagesOutro_ParagraphGridParagraph()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render(
            "Intro.\n![a](/lib/a.png)\n![b](/lib/b.png)\n![c](/lib/c.png)\nOutro."));

        Assert.Equal(["P", "DIV", "P"], body.Children.Select(static c => c.TagName));
        Assert.Equal("3", body.Children[1].GetAttribute("data-count"));
        Assert.Equal(3, body.Children[1].QuerySelectorAll("img").Length);
    }

    /// <summary>A lone image line among text lines stays a single image, and text between two image lines breaks the run (F3).</summary>
    [Fact]
    public void OneImageLineAmongText_StaysSingle()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render(
            "Before.\n![a](/lib/a.png)\nBetween.\n![b](/lib/b.png)\nAfter."));

        Assert.Empty(body.QuerySelectorAll(".chat-images"));
        Assert.Equal(2, body.QuerySelectorAll("p > button > img").Length);
        Assert.Single(body.Children);
    }

    /// <summary>A bullet list of one image each keeps each image single and in its own item (F3, review gap).</summary>
    [Fact]
    public void BulletsOfOneImage_EachStaysSingle()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render(
            "- ![a](/lib/a.png)\n- ![b](/lib/b.png)\n- ![c](/lib/c.png)"));

        Assert.Empty(body.QuerySelectorAll(".chat-images"));
        IElement[] items = [.. body.QuerySelectorAll("li")];
        Assert.Equal(3, items.Length);
        Assert.All(items, static item => Assert.Single(item.QuerySelectorAll("img")));
    }

    /// <summary>An intro line then two image lines inside one bullet gives text and a grid inside that item (F3).</summary>
    [Fact]
    public void BulletWithIntroAndImages_GridInsideItem()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render(
            "- Shots:\n  ![a](/lib/a.png)\n  ![b](/lib/b.png)"));

        IElement item = Assert.Single(body.QuerySelectorAll("li"));
        Assert.Equal("2", Assert.Single(item.QuerySelectorAll(".chat-images")).GetAttribute("data-count"));
        Assert.Equal("Shots:", item.ChildNodes[0].TextContent.Trim());
    }

    /// <summary>Image lines inside a blockquote group into a grid inside the quote (F3, review gap).</summary>
    [Fact]
    public void ImagesInBlockquote_GridInsideQuote()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render(
            "> ![a](/lib/a.png)\n> ![b](/lib/b.png)"));

        IElement quote = Assert.Single(body.QuerySelectorAll("blockquote"));
        Assert.Equal("2", Assert.Single(quote.QuerySelectorAll(".chat-images")).GetAttribute("data-count"));
    }

    /// <summary>An intro line before image lines in a blockquote splits there too (F3).</summary>
    [Fact]
    public void IntroAndImagesInBlockquote_ParagraphThenGrid()
    {
        IElement body = MarkdownRendererChatImageTests.Body(MarkdownRendererChatImageTests.Render(
            "> Look:\n> ![a](/lib/a.png)\n> ![b](/lib/b.png)"));

        IElement quote = Assert.Single(body.QuerySelectorAll("blockquote"));
        Assert.Equal(["P", "DIV"], quote.Children.Select(static c => c.TagName));
    }
}
