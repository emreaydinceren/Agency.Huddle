using System.Globalization;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Agency.Huddle.App.Library;

namespace Agency.Huddle.App.Services;

/// <summary>Images in a chat Message: lazy, sized and clickable, and a run of several drawn as one grid (chat images spec §6.1, §6.3, §6.4).</summary>
public static partial class MarkdownRenderer
{
    /// <summary>Marks an image link with the <see cref="ImageSize"/> the resolver read from the file, for <see cref="MarkChatImages"/>.</summary>
    private static readonly object ImageSizeKey = new();

    /// <summary>
    /// Turns every image of <paramref name="document"/> into a <see cref="ChatImageInline"/> - a button wrapping an
    /// <c>img</c> that loads lazily - and then merges each run of image-only paragraphs into one
    /// <see cref="ChatImageGroupBlock"/> when the run holds two or more images. Runs only for a chat render, after
    /// the image paths were resolved.
    /// </summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    /// <param name="trustToken">This render call's marker, stripped from the address when naming the image after its file.</param>
    private static void MarkChatImages(MarkdownDocument document, string trustToken)
    {
        MarkdownRenderer.WrapImages(document, trustToken);
        foreach (ParagraphBlock paragraph in document.Descendants<ParagraphBlock>().ToList())
        {
            MarkdownRenderer.SplitImageLines(paragraph);
        }

        List<ContainerBlock> containers = [document, .. document.Descendants<ContainerBlock>()];
        foreach (ContainerBlock container in containers)
        {
            MarkdownRenderer.GroupImageRuns(container);
        }
    }

    /// <summary>
    /// Replaces each image with a <see cref="ChatImageInline"/>. An image inside a link keeps its own rendering with
    /// the lazy-loading attributes added and gets no button, since a button may not sit inside an anchor.
    /// </summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    /// <param name="trustToken">This render call's marker.</param>
    private static void WrapImages(MarkdownDocument document, string trustToken)
    {
        foreach (LinkInline link in document.Descendants<LinkInline>().Where(static link => link.IsImage).ToList())
        {
            ImageSize? size = link.GetData(MarkdownRenderer.ImageSizeKey) as ImageSize;
            // ContainsParentOfType counts the inline itself, so the question is asked of its parent.
            if (link.Parent is { } parent && parent.ContainsParentOfType<LinkInline>())
            {
                HtmlAttributes attributes = link.GetAttributes();
                attributes.AddClass("chat-image");
                attributes.AddProperty("loading", "lazy");
                attributes.AddProperty("decoding", "async");
                if (size is not null)
                {
                    attributes.AddProperty("width", size.Width.ToString(CultureInfo.InvariantCulture));
                    attributes.AddProperty("height", size.Height.ToString(CultureInfo.InvariantCulture));
                }

                continue;
            }

            string alt = MarkdownRenderer.AltTextOf(link);
            ChatImageInline image = new(link.Url ?? string.Empty, alt, link.Title, MarkdownRenderer.ButtonNameOf(alt, link.Url, trustToken), size);
            link.ReplaceBy(image, copyChildren: false);
        }
    }

    /// <summary>
    /// Splits a paragraph that mixes text lines with two or more consecutive image-only lines (an intro sentence, then the
    /// pictures, written without a blank line) into text paragraphs and image-only paragraphs, in order, so
    /// <see cref="GroupImageRuns"/> can make a grid of the pictures. A paragraph that is all image lines, a lone image
    /// line among text, and images on a line with text all stay as they are.
    /// </summary>
    /// <param name="paragraph">The paragraph to split; replaced in its container when it is split.</param>
    private static void SplitImageLines(ParagraphBlock paragraph)
    {
        if (paragraph.Inline is not { } root || paragraph.Parent is not { } container || MarkdownRenderer.ImagesOf(paragraph) is not null)
        {
            return;
        }

        List<(List<Inline> Inlines, bool Images)> segments = [];
        LineBreakInline? previousBreak = null;
        foreach ((List<Inline> line, LineBreakInline? lineBreak) in MarkdownRenderer.LinesOf(root))
        {
            bool imageLine = MarkdownRenderer.IsImageLine(line);
            if (segments.Count > 0 && segments[^1].Images == imageLine)
            {
                segments[^1].Inlines.Add(previousBreak ?? new LineBreakInline());
                segments[^1].Inlines.AddRange(line);
            }
            else
            {
                segments.Add((line, imageLine));
            }

            previousBreak = lineBreak;
        }

        // A segment of image lines is worth splitting out only when it holds two or more pictures; one picture stays in its text.
        bool split = segments.Exists(static s => s.Images && s.Inlines.Count(static i => i is ChatImageInline) >= 2);
        if (!split)
        {
            return;
        }

        int index = container.IndexOf(paragraph);
        foreach ((List<Inline> inlines, _) in segments)
        {
            ContainerInline body = new();
            foreach (Inline inline in inlines)
            {
                inline.Remove();
                body.AppendChild(inline);
            }

            container.Insert(index++, new ParagraphBlock { Inline = body });
        }

        container.Remove(paragraph);
    }

    /// <summary>The inlines of <paramref name="root"/> grouped by line, each with the line break that ends it (<see langword="null"/> for the last line).</summary>
    /// <param name="root">The paragraph's inline container.</param>
    private static List<(List<Inline> Inlines, LineBreakInline? Break)> LinesOf(ContainerInline root)
    {
        List<(List<Inline> Inlines, LineBreakInline? Break)> lines = [];
        List<Inline> current = [];
        for (Inline? child = root.FirstChild; child is not null; child = child.NextSibling)
        {
            if (child is LineBreakInline lineBreak)
            {
                lines.Add((current, lineBreak));
                current = [];
            }
            else
            {
                current.Add(child);
            }
        }

        lines.Add((current, null));
        return lines;
    }

    /// <summary>Whether <paramref name="line"/> holds at least one chat image and nothing else but whitespace.</summary>
    /// <param name="line">The inlines of one line.</param>
    private static bool IsImageLine(List<Inline> line) =>
        line.Exists(static i => i is ChatImageInline)
        && line.TrueForAll(static i => i is ChatImageInline || (i is LiteralInline literal && string.IsNullOrWhiteSpace(literal.Content.ToString())));

    /// <summary>The accessible name of an image's button: its alt text, or the file name in its address when it has no alt text.</summary>
    /// <param name="alt">The image's alt text.</param>
    /// <param name="url">The image's address as the renderer holds it, possibly carrying <paramref name="trustToken"/>.</param>
    /// <param name="trustToken">This render call's marker.</param>
    private static string ButtonNameOf(string alt, string? url, string trustToken)
    {
        if (alt.Length > 0)
        {
            return alt;
        }

        string address = url is not null && url.StartsWith(trustToken, StringComparison.Ordinal) ? url[trustToken.Length..] : url ?? string.Empty;
        string name = Uri.UnescapeDataString(MarkdownRenderer.FileNameOf(address));
        return name.Length > 0 && !address.EndsWith('/') ? name : "image";
    }

    /// <summary>
    /// Merges, within <paramref name="container"/>, each run of directly adjacent image-only paragraphs that holds two
    /// or more images into one <see cref="ChatImageGroupBlock"/>. A run of one image is left as the paragraph it is.
    /// </summary>
    /// <param name="container">The document, or a block holding blocks.</param>
    private static void GroupImageRuns(ContainerBlock container)
    {
        List<ParagraphBlock> run = [];
        foreach (Block block in container.ToList())
        {
            if (block is ParagraphBlock paragraph && MarkdownRenderer.ImagesOf(paragraph) is not null)
            {
                run.Add(paragraph);
                continue;
            }

            MarkdownRenderer.MergeRun(container, run);
            run = [];
        }

        MarkdownRenderer.MergeRun(container, run);
    }

    /// <summary>Replaces the paragraphs of <paramref name="run"/> with one grid when they hold two or more images.</summary>
    /// <param name="container">The block holding the paragraphs.</param>
    /// <param name="run">Directly adjacent image-only paragraphs, in order; may be empty.</param>
    private static void MergeRun(ContainerBlock container, List<ParagraphBlock> run)
    {
        List<ChatImageInline> images = [.. run.SelectMany(static paragraph => MarkdownRenderer.ImagesOf(paragraph) ?? [])];
        if (images.Count < 2)
        {
            return;
        }

        foreach (ChatImageInline image in images)
        {
            image.IsTile = true;
        }

        container.Insert(container.IndexOf(run[0]), new ChatImageGroupBlock(images));
        foreach (ParagraphBlock paragraph in run)
        {
            container.Remove(paragraph);
        }
    }

    /// <summary>
    /// The images of <paramref name="paragraph"/> when it is a run - every inline an image, a line break or
    /// whitespace, and at least one image - and <see langword="null"/> otherwise: text, or a link that is not an image, breaks it.
    /// </summary>
    /// <param name="paragraph">The paragraph to test.</param>
    private static List<ChatImageInline>? ImagesOf(ParagraphBlock paragraph)
    {
        if (paragraph.Inline is null)
        {
            return null;
        }

        List<ChatImageInline> images = [];
        for (Inline? child = paragraph.Inline.FirstChild; child is not null; child = child.NextSibling)
        {
            if (child is ChatImageInline image)
            {
                images.Add(image);
            }
            else if (child is not LineBreakInline && !(child is LiteralInline literal && string.IsNullOrWhiteSpace(literal.Content.ToString())))
            {
                return null;
            }
        }

        return images.Count > 0 ? images : null;
    }

    /// <summary>A chat image: the address, alt text and size of one image, drawn as a button around an <c>img</c>.</summary>
    /// <param name="url">The address as the renderer holds it, still to pass through the link rewriter.</param>
    /// <param name="alt">The alt text.</param>
    /// <param name="title">The title written after the address, or <see langword="null"/>.</param>
    /// <param name="buttonName">The accessible name of the button, without its prefix.</param>
    /// <param name="size">The size read from the file header, or <see langword="null"/> when unknown.</param>
    private sealed class ChatImageInline(string url, string alt, string? title, string buttonName, ImageSize? size) : LeafInline
    {
        /// <summary>The address as the renderer holds it.</summary>
        internal string Url { get; } = url;

        /// <summary>The alt text.</summary>
        internal string Alt { get; } = alt;

        /// <summary>The title, or <see langword="null"/>.</summary>
        internal string? Title { get; } = title;

        /// <summary>The accessible name of the button, without its prefix.</summary>
        internal string ButtonName { get; } = buttonName;

        /// <summary>The size read from the file header, or <see langword="null"/> when unknown.</summary>
        internal ImageSize? Size { get; } = size;

        /// <summary>Whether the image is a tile of a grid, which takes its size from CSS and so writes no width or height.</summary>
        internal bool IsTile { get; set; }
    }

    /// <summary>A run of two or more chat images, drawn as one grid.</summary>
    /// <param name="images">The images in order.</param>
    private sealed class ChatImageGroupBlock(List<ChatImageInline> images) : LeafBlock(null)
    {
        /// <summary>The images in order.</summary>
        internal List<ChatImageInline> Images { get; } = images;
    }

    /// <summary>
    /// Writes a <see cref="ChatImageInline"/> as <c>&lt;button type="button" class="chat-image-button"&gt;</c> around an
    /// <c>img</c>. The address goes through the renderer's link rewriter, exactly as any image address does, and the
    /// alt text, title and name are escaped, so nothing from the Message reaches the page as markup.
    /// </summary>
    private sealed class ChatImageInlineRenderer : HtmlObjectRenderer<ChatImageInline>
    {
        /// <summary>Writes <paramref name="obj"/>, or just its alt text when HTML output is off.</summary>
        /// <param name="renderer">The HTML renderer being written to.</param>
        /// <param name="obj">The image to write.</param>
        protected override void Write(Markdig.Renderers.HtmlRenderer renderer, ChatImageInline obj)
        {
            if (!renderer.EnableHtmlForInline)
            {
                renderer.WriteEscape(obj.Alt);
                return;
            }

            // An address the rewriter refuses ("#": an unresolved or missing local path) would make the browser request the
            // app's own root page as an image, so it is drawn as the placeholder with nothing to request or click.
            string address = renderer.LinkRewriter is { } rewrite ? rewrite(obj.Url) : obj.Url;
            if (string.Equals(address, "#", StringComparison.Ordinal))
            {
                renderer.Write("<span class=\"chat-image-missing\">").WriteEscape(obj.Alt.Length > 0 ? obj.Alt : "Image unavailable").Write("</span>");
                return;
            }

            renderer.Write("<button type=\"button\" class=\"chat-image-button\" aria-label=\"Open image: ").WriteEscape(obj.ButtonName);
            renderer.Write("\"><img src=\"").WriteEscapeUrl(obj.Url);
            renderer.Write("\" alt=\"").WriteEscape(obj.Alt).Write('"');
            if (!string.IsNullOrEmpty(obj.Title))
            {
                renderer.Write(" title=\"").WriteEscape(obj.Title).Write('"');
            }

            renderer.Write(" class=\"chat-image\" loading=\"lazy\" decoding=\"async\"");
            if (obj is { IsTile: false, Size: { } size })
            {
                renderer.Write(string.Create(CultureInfo.InvariantCulture, $" width=\"{size.Width}\" height=\"{size.Height}\""));
            }

            renderer.Write(" /></button>");
        }
    }

    /// <summary>Writes a <see cref="ChatImageGroupBlock"/> as <c>&lt;div class="chat-images" data-count="N"&gt;</c> holding its images.</summary>
    private sealed class ChatImageGroupBlockRenderer : HtmlObjectRenderer<ChatImageGroupBlock>
    {
        /// <summary>Writes <paramref name="obj"/>'s grid.</summary>
        /// <param name="renderer">The HTML renderer being written to.</param>
        /// <param name="obj">The grid to write.</param>
        protected override void Write(Markdig.Renderers.HtmlRenderer renderer, ChatImageGroupBlock obj)
        {
            renderer.EnsureLine();
            if (renderer.EnableHtmlForBlock)
            {
                renderer.Write(string.Create(CultureInfo.InvariantCulture, $"<div class=\"chat-images\" data-count=\"{obj.Images.Count}\">"));
            }

            foreach (ChatImageInline image in obj.Images)
            {
                renderer.Write(image);
            }

            if (renderer.EnableHtmlForBlock)
            {
                renderer.WriteLine("</div>");
            }
        }
    }
}
