using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Helpers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Agency.Huddle.App.Components.Tasks;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.References;
using Agency.Huddle.App.Tasks;

namespace Agency.Huddle.App.Services;

/// <summary>
/// Renders chat Markdown to safe HTML, and - when a resolver is given - rewrites Task ids into
/// links (Spec §13.13.2). <c>partial</c> only to host its source-generated regexes.
/// </summary>
public static partial class MarkdownRenderer
{
    private static readonly MarkdownPipeline Pipeline = MarkdownRenderer.CreateBuilder().Build();

    /// <summary>Marks the <c>library-ref</c> link built for a bare path with the path as written.</summary>
    private static readonly object AsWrittenKey = new();

    /// <summary>
    /// Builds the pipeline shared by <see cref="MarkdownRenderer"/> and
    /// <see cref="Agency.Huddle.App.Library.WikiLinkParser"/>, so both parse Markdown the same way.
    /// </summary>
    internal static MarkdownPipelineBuilder CreateBuilder() => new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseEmphasisExtras()
        .UseAutoLinks()
        .UseTaskLists()
        .UseAlertBlocks()
        .UsePreciseSourceLocation()
        .DisableHtml();

    /// <summary>Renders <paramref name="markdown"/> to HTML with no Task id linking. Unchanged behaviour.</summary>
    /// <param name="markdown">The Markdown text to render.</param>
    public static string ToHtml(string markdown) => MarkdownRenderer.ToHtml(markdown, null);

    /// <summary>
    /// Renders <paramref name="markdown"/> to HTML. When <paramref name="tasks"/> is not
    /// <see langword="null"/>, every stand-alone token shaped like a Task id that
    /// <paramref name="tasks"/> resolves becomes a <c>task-ref</c> link; anything it does not
    /// resolve - an unknown id, or one written outside chat, code or an existing link - stays plain
    /// text. Pass <see langword="null"/> when Tasks are disabled (Spec §13.13.2, correction D15.1#9).
    /// </summary>
    /// <param name="markdown">The Markdown text to render.</param>
    /// <param name="tasks">The resolver for candidate Task ids, or <see langword="null"/> to link none.</param>
    public static string ToHtml(string markdown, ITaskReferenceResolver? tasks) =>
        MarkdownRenderer.ToHtml(markdown, tasks, library: null);

    /// <summary>
    /// Renders <paramref name="markdown"/> to HTML as the two-argument overload does, additionally linking
    /// absolute file paths and <c>file:</c> URLs written in chat text into <c>library-ref</c> links (Spec §6.6)
    /// when <paramref name="library"/> resolves them. With <paramref name="library"/> <see langword="null"/> -
    /// the default while the Library is disabled - behaviour is identical to
    /// <see cref="ToHtml(string, ITaskReferenceResolver?)"/>.
    /// </summary>
    /// <param name="markdown">The Markdown text to render.</param>
    /// <param name="tasks">The resolver for candidate Task ids, or <see langword="null"/> to link none.</param>
    /// <param name="library">The resolver for chat-text paths, or <see langword="null"/> to link none.</param>
    public static string ToHtml(string markdown, ITaskReferenceResolver? tasks, ILibraryReferenceResolver? library) =>
        MarkdownRenderer.Render(markdown, tasks, library, noteLibrary: null, from: null, mentions: null, chatImages: true);

    /// <summary>
    /// Renders <paramref name="markdown"/> to HTML as the three-argument overload does, additionally wrapping
    /// each Mention written in plain text in a <c>&lt;span class="mention"&gt;</c> - with <c>mention--me</c>
    /// added for one of <see cref="MentionMarks.OwnHandles"/> - so the stylesheet can draw it as a pill. A
    /// Mention is an <c>@</c> followed by a known handle, matched as <see cref="MentionParser"/> matches it
    /// (longest first, <see cref="StringComparison.OrdinalIgnoreCase"/>, ending at a word boundary); the text
    /// keeps the characters as typed. Text inside code, a link or an autolink is never marked, and an unknown
    /// <c>@word</c> or an email address stays plain text. With <paramref name="mentions"/>
    /// <see langword="null"/>, behaviour is identical to
    /// <see cref="ToHtml(string, ITaskReferenceResolver?, ILibraryReferenceResolver?)"/>.
    /// </summary>
    /// <param name="markdown">The Markdown text to render.</param>
    /// <param name="tasks">The resolver for candidate Task ids, or <see langword="null"/> to link none.</param>
    /// <param name="library">The resolver for chat-text paths, or <see langword="null"/> to link none.</param>
    /// <param name="mentions">The Room's mentionable handles and the Human's own, or <see langword="null"/> to mark none.</param>
    public static string ToHtml(string markdown, ITaskReferenceResolver? tasks, ILibraryReferenceResolver? library, MentionMarks? mentions) =>
        MarkdownRenderer.Render(markdown, tasks, library, noteLibrary: null, from: null, mentions, chatImages: true);

    /// <summary>
    /// Renders <paramref name="markdown"/> to HTML as the two-argument overload does, additionally linking
    /// wikilinks and relative Markdown links written in a Library note (Spec §6.6) when both
    /// <paramref name="library"/> and <paramref name="from"/> are given. With either <see langword="null"/> -
    /// the chat surface's case - behaviour is identical to <see cref="ToHtml(string, ITaskReferenceResolver?)"/>.
    /// </summary>
    /// <param name="markdown">The Markdown text to render.</param>
    /// <param name="tasks">The resolver for candidate Task ids, or <see langword="null"/> to link none.</param>
    /// <param name="library">The resolver for wikilinks and relative links, or <see langword="null"/> to link none.</param>
    /// <param name="from">The Library note <paramref name="markdown"/> was read from, or <see langword="null"/> outside a note.</param>
    internal static string ToHtml(string markdown, ITaskReferenceResolver? tasks, ILibraryNoteResolver? library, LibraryPath? from) =>
        MarkdownRenderer.Render(markdown, tasks, library: null, noteLibrary: library, from: from, mentions: null);

    /// <summary>
    /// Renders a Task's Description as the three-argument <see cref="ToHtml(string, ITaskReferenceResolver?, ILibraryReferenceResolver?)"/>
    /// does, except that inside its <c>## Evidence</c> section a bare path linked to the Library shows the path exactly as
    /// written instead of its file name, so a proof reads as the place it points at. Chat and the attachment lines of a
    /// Description keep the file name.
    /// </summary>
    /// <param name="markdown">The Task's Description Markdown.</param>
    /// <param name="tasks">The resolver for candidate Task ids, or <see langword="null"/> to link none.</param>
    /// <param name="library">The resolver for paths, or <see langword="null"/> to link none.</param>
    public static string ToTaskHtml(string markdown, ITaskReferenceResolver? tasks, ILibraryReferenceResolver? library) =>
        MarkdownRenderer.Render(markdown, tasks, library, noteLibrary: null, from: null, mentions: null, fullPathsInEvidence: true);

    /// <summary>
    /// The single render path shared by every public and internal <see cref="ToHtml(string)"/> overload, and the one the
    /// <c>MarkdownView</c> component calls, so it can pass every resolver at once.
    /// </summary>
    /// <param name="markdown">The Markdown text to render.</param>
    /// <param name="tasks">The resolver for candidate Task ids, or <see langword="null"/> to link none.</param>
    /// <param name="library">The resolver for chat-text paths, or <see langword="null"/> to link none.</param>
    /// <param name="noteLibrary">The resolver for wikilinks and relative links, or <see langword="null"/> outside a note.</param>
    /// <param name="from">The Library note <paramref name="markdown"/> was read from, or <see langword="null"/> outside a note.</param>
    /// <param name="mentions">The handles to draw as Mention pills, or <see langword="null"/> to mark none.</param>
    /// <param name="fullPathsInEvidence">Whether a bare path in a <c>## Evidence</c> section shows in full (a Task's Description).</param>
    /// <param name="chatImages">Whether images are chat images - resolved to the Library, lazy, in a button and grouped into grids. Only a chat Message is; a Task's text is not (chat images spec §5).</param>
    internal static string Render(string markdown, ITaskReferenceResolver? tasks, ILibraryReferenceResolver? library, ILibraryNoteResolver? noteLibrary, LibraryPath? from, MentionMarks? mentions, bool fullPathsInEvidence = false, bool chatImages = false)
    {
        // An unguessable per-render marker, not something a note's own authored text could ever contain: only
        // an image href this call itself resolved through RewriteRelativeLinks carries it, so IsSafe can trust
        // the /library-files/ route for exactly that href and refuse the identical text written as a plain
        // "a href" (corrections-B6 item 30).
        string trustToken = Guid.NewGuid().ToString("N");
        bool shippedPage = from?.Root.Kind == LibraryRootKind.UserGuide;
        if (shippedPage)
        {
            markdown = MarkdownRenderer.PrepareShippedPage(markdown, trustToken);
        }

        using var writer = new StringWriter();
        var renderer = new Markdig.Renderers.HtmlRenderer(writer)
        {
            LinkRewriter = url => MarkdownRenderer.RewriteUrl(url, trustToken),
        };
        Pipeline.Setup(renderer);

        var document = Markdown.Parse(markdown, Pipeline);
        renderer.ObjectRenderers.Insert(0, new GuideDiagramInlineRenderer());
        MarkdownRenderer.InlineGuideDiagrams(document);
        MarkdownRenderer.MarkStandaloneBoldParagraphsAsHeadings(document);
        if (tasks is not null)
        {
            MarkdownRenderer.LinkTaskReferences(document, tasks);
        }

        MarkdownRenderer.MarkReferenceLinks(document);

        if (noteLibrary is not null && from is not null)
        {
            MarkdownRenderer.LinkNote(document, noteLibrary, from, markdown, trustToken);
            MarkdownRenderer.LinkPageAnchors(document, from, trustToken);
        }

        if (library is not null)
        {
            MarkdownRenderer.LinkChatText(document, renderer, library, markdown, trustToken, fullPathsInEvidence, chatImages);
        }

        // Last, so a Task, Library or Room link written over the same characters wins and the Mention inside it
        // is left alone, exactly as any text inside a link is.
        if (mentions is not null)
        {
            renderer.ObjectRenderers.Insert(0, new MentionInlineRenderer());
            MarkdownRenderer.MarkMentions(document, mentions, markdown);
        }

        renderer.Render(document);

        return shippedPage ? MarkdownRenderer.RestoreShippedPage(writer.ToString(), trustToken) : writer.ToString();
    }

    /// <summary>Links the paths written in chat or Task text and, for a chat Message, turns its images into chat images.</summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    /// <param name="renderer">The renderer the chat image writers are added to.</param>
    /// <param name="library">The resolver for chat-text paths.</param>
    /// <param name="markdown">The raw text <paramref name="document"/> was parsed from.</param>
    /// <param name="trustToken">This render call's marker.</param>
    /// <param name="fullPathsInEvidence">Whether a bare path in a <c>## Evidence</c> section shows in full.</param>
    /// <param name="chatImages">Whether images are chat images; see <see cref="Render"/>.</param>
    private static void LinkChatText(MarkdownDocument document, Markdig.Renderers.HtmlRenderer renderer, ILibraryReferenceResolver library, string markdown, string trustToken, bool fullPathsInEvidence, bool chatImages)
    {
        if (chatImages)
        {
            MarkdownRenderer.ResolveImagePaths(document, library, trustToken, markdown);
        }

        MarkdownRenderer.LinkLibraryPaths(document, library, markdown);
        if (fullPathsInEvidence)
        {
            MarkdownRenderer.ShowFullPathsInEvidence(document);
        }

        if (chatImages)
        {
            renderer.ObjectRenderers.Insert(0, new ChatImageInlineRenderer());
            renderer.ObjectRenderers.Insert(0, new ChatImageGroupBlockRenderer());
            MarkdownRenderer.MarkChatImages(document, trustToken);
        }
    }

    /// <summary>Gives a Library note's headings their ids and links its relative links and wikilinks.</summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    /// <param name="noteLibrary">The resolver for wikilinks and relative links.</param>
    /// <param name="from">The Library note the text was read from.</param>
    /// <param name="markdown">The raw text <paramref name="document"/> was parsed from.</param>
    /// <param name="trustToken">This render call's marker.</param>
    private static void LinkNote(MarkdownDocument document, ILibraryNoteResolver noteLibrary, LibraryPath from, string markdown, string trustToken)
    {
        foreach ((HeadingBlock block, string id) in MarkdownOutline.IdsFor(document))
        {
            block.GetAttributes().Id = id;
        }

        MarkdownRenderer.RewriteRelativeLinks(document, noteLibrary, from, trustToken);
        MarkdownRenderer.LinkWikiLinks(document, noteLibrary, from, markdown);
    }

    /// <summary>
    /// Marks a top-level paragraph shaped like an ad-hoc section header - a Persona's only way of
    /// writing one, since it writes prose rather than reaching for <c>#</c> Markdown headings - with
    /// the <c>message-heading</c> class, so app.css can style it apart from a bullet's own
    /// "<c>**Label:**</c> description" lead-in. Both a header and a lead-in render an identical
    /// <c>&lt;strong&gt;</c>, and CSS alone cannot tell "the whole paragraph" from "the first few
    /// words of it", so the distinction is made here, at the one point that can see the full
    /// paragraph structure. Scoped to <paramref name="document"/>'s direct children only - a
    /// paragraph nested inside a list item or blockquote is never one of these standalone headers.
    /// </summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    private static void MarkStandaloneBoldParagraphsAsHeadings(MarkdownDocument document)
    {
        foreach (Block block in document)
        {
            if (block is ParagraphBlock { Inline: { } inline } paragraph && MarkdownRenderer.IsHeadingShaped(inline))
            {
                paragraph.GetAttributes().AddClass("message-heading");
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="inline"/> is exactly a <c>**bold**</c> run and nothing else, or that
    /// same bold run - followed by whatever whitespace Markdig kept as the space typed between the
    /// two - and exactly one trailing <c>*italic*</c> aside, as in
    /// <c>**Work for you** *(these cost more)*</c>, and nothing else.
    /// </summary>
    /// <param name="inline">A paragraph's inline content.</param>
    private static bool IsHeadingShaped(ContainerInline inline)
    {
        if (inline.FirstChild is not EmphasisInline { DelimiterCount: 2 } bold)
        {
            return false;
        }

        if (ReferenceEquals(bold, inline.LastChild))
        {
            return true;
        }

        Inline? afterBold = bold.NextSibling;
        if (afterBold is LiteralInline gap && string.IsNullOrWhiteSpace(gap.Content.ToString()))
        {
            afterBold = afterBold.NextSibling;
        }

        return afterBold is EmphasisInline { DelimiterCount: 1 } italic && ReferenceEquals(italic, inline.LastChild);
    }

    /// <summary>
    /// Walks every <see cref="LiteralInline"/> in <paramref name="document"/> - materialised into a
    /// list first, since the walk mutates the tree it is enumerating - and rewrites each resolved
    /// Task id token into a <c>task-ref</c> <see cref="LinkInline"/> (Spec §13.13.2 step 1-5).
    /// </summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    /// <param name="tasks">The resolver for candidate Task ids.</param>
    private static void LinkTaskReferences(MarkdownDocument document, ITaskReferenceResolver tasks)
    {
        List<LiteralInline> literals = document.Descendants<LiteralInline>().ToList();
        foreach (LiteralInline literal in literals)
        {
            if (literal.ContainsParentOfType<LinkInline>())
            {
                continue;
            }

            MarkdownRenderer.RewriteLiteral(literal, tasks);
        }
    }

    /// <summary>
    /// Adds <c>room-ref</c> or <c>team-ref</c> to each non-image link whose address is exactly a Room or Team
    /// address (spec §7, D-10). The same <see cref="ReferenceText"/> parsers that <see cref="IsSafe"/> consults
    /// decide, so a class is never put on a link the renderer will turn into <c>#</c>.
    /// </summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    private static void MarkReferenceLinks(MarkdownDocument document)
    {
        List<LinkInline> links = document.Descendants<LinkInline>().ToList();
        foreach (LinkInline link in links)
        {
            if (link.IsImage || link.Url is null)
            {
                continue;
            }

            if (ReferenceText.TryParseRoomHref(link.Url, out _))
            {
                link.GetAttributes().AddClass("room-ref");
            }
            else if (ReferenceText.TryParseTeamHref(link.Url, out _))
            {
                link.GetAttributes().AddClass("team-ref");
            }
        }
    }

    /// <summary>
    /// Splits <paramref name="literal"/> around every token that resolves through
    /// <paramref name="tasks"/>, inserting a <c>task-ref</c> link for each and leaving the
    /// surrounding text as plain literals. Does nothing when no token in <paramref name="literal"/>
    /// resolves.
    /// </summary>
    /// <param name="literal">The literal being scanned; removed and replaced when at least one token resolves.</param>
    /// <param name="tasks">The resolver for candidate Task ids.</param>
    private static void RewriteLiteral(LiteralInline literal, ITaskReferenceResolver tasks)
    {
        string text = literal.Content.ToString();
        MatchCollection matches = TaskIdPattern.Candidate().Matches(text);
        if (matches.Count == 0)
        {
            return;
        }

        List<Inline> replacements = [];
        int consumed = 0;
        foreach (Match match in matches)
        {
            if (!TaskId.TryParse(match.Value, out TaskId id))
            {
                continue;
            }

            TaskReference? reference = tasks.Resolve(id);
            if (reference is null)
            {
                continue;
            }

            // A "#" written straight before the id ("#PLAT-12") is part of the reference, so the chip takes it in
            // and draws the id alone, rather than leaving a stray "#" in front of the chip.
            int start = match.Index > consumed && text[match.Index - 1] == '#' ? match.Index - 1 : match.Index;
            if (start > consumed)
            {
                replacements.Add(MarkdownRenderer.CreatePositionedLiteral(literal, text, consumed, start));
            }

            replacements.Add(MarkdownRenderer.CreateLink(reference, match.Value));
            consumed = match.Index + match.Length;
        }

        if (replacements.Count == 0)
        {
            return;
        }

        if (consumed < text.Length)
        {
            replacements.Add(MarkdownRenderer.CreatePositionedLiteral(literal, text, consumed, text.Length));
        }

        Inline previous = literal;
        foreach (Inline replacement in replacements)
        {
            previous.InsertAfter(replacement);
            previous = replacement;
        }

        literal.Remove();
    }

    /// <summary>
    /// Builds a replacement <see cref="LiteralInline"/> for <paramref name="original"/>'s <c>[start, end)</c>
    /// content slice, carrying over a proportional <c>Span</c> when <paramref name="original"/>'s own
    /// <c>Span</c> is set and covers exactly its <see cref="LiteralInline.Content"/> (no escape shrank the raw
    /// source relative to the unescaped text) - so a literal-run scan run later (wikilinks, Library paths) still
    /// sees a correct raw-source position for text <see cref="RewriteLiteral"/> split around a Task reference.
    /// When the proportional mapping cannot be trusted, the new literal is left with no <c>Span</c>, same as
    /// before this method existed.
    /// </summary>
    /// <param name="original">The literal being split.</param>
    /// <param name="text">The literal's own <see cref="LiteralInline.Content"/>, as a string.</param>
    /// <param name="start">The slice's start offset into <paramref name="text"/>, inclusive.</param>
    /// <param name="end">The slice's end offset into <paramref name="text"/>, exclusive.</param>
    private static LiteralInline CreatePositionedLiteral(LiteralInline original, string text, int start, int end)
    {
        LiteralInline result = new(text[start..end]);
        if (original.Span.End >= original.Span.Start && original.Span.Length == text.Length)
        {
            result.Span = new SourceSpan(original.Span.Start + start, original.Span.Start + end - 1);
        }

        return result;
    }

    /// <summary>Builds the <c>task-ref</c> link for a resolved Task reference (Spec §13.13.2 step 5).</summary>
    /// <param name="reference">The resolved Task.</param>
    /// <param name="token">The id token exactly as typed, used as the link's text.</param>
    private static LinkInline CreateLink(TaskReference reference, string token)
    {
        LinkInline link = new(string.Concat("/tasks/item/", reference.Id.ToString()), reference.Title);
        link.AppendChild(new LiteralInline(token));
        link.GetAttributes().AddClass("task-ref");
        if (reference.Status is { } status)
        {
#pragma warning disable HAA0102 // Enum.ToString returns the runtime's cached name, so a lookup table would save nothing.
            link.GetAttributes().AddClass(string.Create(CultureInfo.InvariantCulture, $"task-ref-status-{TaskColors.For(status).ToString().ToLowerInvariant()}"));
#pragma warning restore HAA0102
        }

        if (reference.Closed)
        {
            link.GetAttributes().AddClass("task-ref-closed");
        }

        return link;
    }

    /// <summary>
    /// Rewrites a relative Markdown link (<c>[x](../plan.md)</c>) written in a Library note into a
    /// <c>?library=</c> href, in place, when <see cref="ILibraryNoteResolver.ResolveRelative"/> resolves it
    /// (Spec §6.6). An image link (<see cref="LinkInline.IsImage"/>) is instead rewritten into a
    /// <c>/library-files/</c> href (Task 12.8's endpoint; corrections-B6 item 30, superseding B5 item 21's
    /// "stays #"), prefixed with <paramref name="trustToken"/> so <see cref="RewriteUrl"/> can recognise it as
    /// generated for an image by this render call and strip the marker back off - the identical URL text
    /// authored as a plain <c>a href</c> never carries the marker and still renders <c>#</c>. A link the
    /// resolver does not recognise as a relative file link (an absolute URL, <c>mailto:</c>, a bare heading
    /// anchor) is left as today.
    /// </summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    /// <param name="library">The resolver for relative links.</param>
    /// <param name="from">The Library note the links were written in.</param>
    /// <param name="trustToken">This render call's marker; see <see cref="RewriteUrl"/>.</param>
    private static void RewriteRelativeLinks(MarkdownDocument document, ILibraryNoteResolver library, LibraryPath from, string trustToken)
    {
        foreach (LinkInline link in document.Descendants<LinkInline>().ToList())
        {
            // A Task, Room or Team link is already an app address ("/tasks/item/PLAT-12", "/rooms/{id}"), which the
            // resolver would otherwise read as Library-root-relative and point at a note that does not exist.
            if (link.Url is null || MarkdownRenderer.IsAppReference(link))
            {
                continue;
            }

            LibraryReference? reference = library.ResolveRelative(from, link.Url);
            if (reference is null)
            {
                continue;
            }

            if (link.IsImage)
            {
                link.Url = string.Concat(trustToken, MarkdownRenderer.BuildLibraryFilesHref(reference.RootId, reference.RelativePath));
                continue;
            }

            link.Url = MarkdownRenderer.BuildLibraryHref(reference.RootId, reference.RelativePath);
            link.GetAttributes().AddClass("library-ref");
            if (!reference.Exists)
            {
                link.GetAttributes().AddClass("library-ref-missing");
            }
        }
    }

    /// <summary>
    /// Rewrites the destination of each image (<c>![alt](C:\path\shot.png)</c>) written in chat to a
    /// <c>/library-files/</c> href, in place, when <see cref="ILibraryReferenceResolver.ResolvePath"/> maps it into a
    /// Library root and the file exists. The href is prefixed with <paramref name="trustToken"/> exactly as
    /// <see cref="RewriteRelativeLinks"/> does for notes, so <see cref="RewriteUrl"/> admits it. An image the resolver
    /// declines, or whose file is missing, keeps its URL and falls to <see cref="IsSafe"/> as before. Non-image links
    /// are never touched. The links are materialised into a list first, since the walk mutates the tree.
    /// </summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    /// <param name="library">The resolver for chat-text paths.</param>
    /// <param name="trustToken">This render call's marker; see <see cref="RewriteUrl"/>.</param>
    /// <param name="markdown">The raw text <paramref name="document"/> was parsed from; the destination is read from it, see <see cref="RawDestinationOf"/>.</param>
    private static void ResolveImagePaths(MarkdownDocument document, ILibraryReferenceResolver library, string trustToken, string markdown)
    {
        foreach (LinkInline link in document.Descendants<LinkInline>().ToList())
        {
            if (!link.IsImage || link.Url is null)
            {
                continue;
            }

            LibraryReference? reference = library.ResolvePath(MarkdownRenderer.RawDestinationOf(link, markdown));
            if (reference is { Exists: true })
            {
                link.Url = string.Concat(trustToken, MarkdownRenderer.BuildLibraryFilesHref(reference.RootId, reference.RelativePath));
                if (reference.Size is not null)
                {
                    link.SetData(MarkdownRenderer.ImageSizeKey, reference.Size);
                }
            }
        }
    }

    /// <summary>
    /// The destination of <paramref name="link"/> exactly as written in <paramref name="markdown"/>, without one pair of
    /// enclosing angle brackets. CommonMark turns a backslash before punctuation into the punctuation alone, so the parsed
    /// <see cref="LinkInline.Url"/> of <c>C:\work\.shots\a.png</c> is <c>C:\work.shots\a.png</c>; a Windows path is never an escape.
    /// Falls back to the parsed address when the link has no usable source span (a reference-style link, say).
    /// </summary>
    /// <param name="link">The image link.</param>
    /// <param name="markdown">The raw text the document was parsed from.</param>
    private static string RawDestinationOf(LinkInline link, string markdown)
    {
        string parsed = link.Url ?? string.Empty;
        SourceSpan span = link.UrlSpan;
        if (span.Start < 0 || span.End < span.Start || span.End >= markdown.Length)
        {
            return parsed;
        }

        ReadOnlySpan<char> raw = markdown.AsSpan(span.Start, span.Length).Trim();
        if (raw.Length >= 2 && raw[0] == '<' && raw[^1] == '>')
        {
            raw = raw[1..^1];
        }

        return raw.Length > 0 ? raw.ToString() : parsed;
    }

    /// <summary>Whether <paramref name="link"/> was already marked as a Task, Room or Team reference by an earlier pass.</summary>
    /// <param name="link">The link to check.</param>
    private static bool IsAppReference(LinkInline link) =>
        link.GetAttributes().Classes is { } classes
        && classes.Exists(static name => name is "task-ref" or "room-ref" or "team-ref");

    /// <summary>
    /// Finds every run of consecutive sibling <see cref="LiteralInline"/>s in <paramref name="document"/> and
    /// links each wikilink found in its RAW source slice (corrections-B5 item 19: Markdig splits <c>[[x]]</c> at
    /// <c>[</c>, so a single wikilink token can straddle several sibling literals; scanning each literal's own
    /// text separately would miss it, and reconstructing text from the raw slice for the KEPT portions would
    /// undo escapes such as <c>\*</c>). The containers are materialised into a list first, since linking mutates
    /// the tree being walked.
    /// </summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    /// <param name="library">The resolver for wikilinks.</param>
    /// <param name="from">The Library note the wikilinks were written in.</param>
    /// <param name="markdown">The original raw Markdown text <paramref name="document"/> was parsed from - each inline's <c>Span</c> positions are offsets into this exact string.</param>
    private static void LinkWikiLinks(MarkdownDocument document, ILibraryNoteResolver library, LibraryPath from, string markdown) =>
        MarkdownRenderer.ForEachLiteralRun(document, run => MarkdownRenderer.LinkWikiLinksInRun(run, library, from, markdown));

    /// <summary>
    /// Finds every run of consecutive sibling <see cref="LiteralInline"/>s reachable from <paramref name="document"/>
    /// - stopping at any other inline or a run already inside a <see cref="LinkInline"/>, which breaks or excludes
    /// the run - and invokes <paramref name="handler"/> once per run (possibly empty). Shared by
    /// <see cref="LinkWikiLinks"/> and <see cref="LinkLibraryPaths"/>, since both scan the raw source slice of a
    /// literal run rather than each literal's own text (corrections-B5 item 19).
    /// </summary>
    /// <param name="document">The parsed Markdown document.</param>
    /// <param name="handler">Invoked once per run of consecutive sibling literals within one container.</param>
    private static void ForEachLiteralRun(MarkdownDocument document, Action<List<LiteralInline>> handler)
    {
        List<ContainerInline> containers = document.Descendants<LiteralInline>()
            .Select(literal => literal.Parent)
            .OfType<ContainerInline>()
            .Distinct()
            .ToList();

        foreach (ContainerInline container in containers)
        {
            if (container is LinkInline || container.ContainsParentOfType<LinkInline>())
            {
                // Text already inside a link (a Task reference just linked, or an explicit Markdown link) never
                // gets a nested link.
                continue;
            }

            List<LiteralInline> run = [];
            for (Inline? child = container.FirstChild; child is not null; child = child.NextSibling)
            {
                if (child is LiteralInline literal)
                {
                    run.Add(literal);
                    continue;
                }

                handler(run);
                run = [];
            }

            handler(run);
        }
    }

    /// <summary>
    /// Scans one run's raw source slice (the first literal's <c>Span</c> start to the last's end)
    /// for wikilinks via <see cref="WikiLinkParser.ParseSlice"/>, and - only when at least one is found - splices
    /// a <see cref="LinkInline"/> in for each via <see cref="SpliceRunMatches"/>, keeping the original
    /// <see cref="LiteralInline"/> objects (or <see cref="StringSlice"/> sub-ranges of them, when a link boundary
    /// falls inside one) for every kept portion in between.
    /// </summary>
    /// <param name="run">Consecutive sibling literals to scan; left untouched when empty or no wikilink is found.</param>
    /// <param name="library">The resolver for wikilinks.</param>
    /// <param name="from">The Library note the wikilinks were written in.</param>
    /// <param name="markdown">The original raw Markdown text.</param>
    private static void LinkWikiLinksInRun(List<LiteralInline> run, ILibraryNoteResolver library, LibraryPath from, string markdown)
    {
        if (!MarkdownRenderer.HasUsableSpans(run, markdown))
        {
            return;
        }

        int runStart = run[0].Span.Start;
        int runEndExclusive = run[^1].Span.End + 1;
        IReadOnlyList<WikiLink> links = WikiLinkParser.ParseSlice(markdown.Substring(runStart, runEndExclusive - runStart));
        if (links.Count == 0)
        {
            return;
        }

        List<(int Start, int Length, Func<string, Inline> Build)> matches = [.. links.Select(link =>
            (runStart + link.Start, link.Length, (Func<string, Inline>)(rawToken => MarkdownRenderer.CreateWikiLinkInline(library, from, link, rawToken))))];
        MarkdownRenderer.SpliceRunMatches(run, matches, markdown);
    }

    /// <summary>
    /// Splices <paramref name="run"/> around each of <paramref name="matches"/> (given as raw-source offsets, in
    /// ascending order), replacing each match's span with the <see cref="Inline"/> its own builder produces and
    /// keeping every portion in between as the original <see cref="LiteralInline"/> content (or a
    /// <see cref="StringSlice"/> sub-range of it, via <see cref="AppendKeptRange"/>). Shared by
    /// <see cref="LinkWikiLinksInRun"/> and the Library path pass, so the raw-slice scanning and splicing logic
    /// exists exactly once.
    /// </summary>
    /// <param name="run">Consecutive sibling literals to splice; left untouched when empty.</param>
    /// <param name="matches">Non-overlapping matches in ascending <c>Start</c> order, each with its own replacement builder.</param>
    /// <param name="markdown">The original raw Markdown text.</param>
    private static void SpliceRunMatches(List<LiteralInline> run, List<(int Start, int Length, Func<string, Inline> Build)> matches, string markdown)
    {
        if (run.Count == 0 || matches.Count == 0)
        {
            return;
        }

        List<(LiteralInline Literal, int Start, int EndExclusive)> positions = [.. run.Select(literal => (literal, literal.Span.Start, literal.Span.End + 1))];
        int runStart = positions[0].Start;
        int runEndExclusive = positions[^1].EndExclusive;

        List<Inline> replacements = [];
        int cursor = runStart;
        int literalIndex = 0;
        foreach ((int start, int length, Func<string, Inline> build) in matches)
        {
            MarkdownRenderer.AppendKeptRange(replacements, positions, ref literalIndex, cursor, start);
            Inline built = build(markdown.Substring(start, length));
            if (built is LiteralInline)
            {
                // A declined match comes back as a literal holding the raw token exactly, so it keeps its exact
                // raw-source position and a later literal-run pass (Mentions) can still scan this run.
                built.Span = new SourceSpan(start, start + length - 1);
            }

            replacements.Add(built);
            cursor = start + length;
        }

        MarkdownRenderer.AppendKeptRange(replacements, positions, ref literalIndex, cursor, runEndExclusive);

        Inline previous = run[0];
        foreach (Inline replacement in replacements)
        {
            previous.InsertAfter(replacement);
            previous = replacement;
        }

        foreach (LiteralInline literal in run)
        {
            literal.Remove();
        }
    }

    /// <summary>
    /// Finds absolute file paths, <c>file:</c> URLs and UNC paths in <paramref name="document"/> and links each
    /// one into a <c>library-ref</c> <see cref="LinkInline"/> when <paramref name="library"/> resolves it (Spec
    /// §6.6): a whole <see cref="CodeInline"/> whose content is exactly one such path (spaces allowed), and every
    /// space-free occurrence in plain literal-run text (correction B5 item 18, H5).
    /// </summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    /// <param name="library">The resolver for chat-text paths.</param>
    /// <param name="markdown">The original raw Markdown text.</param>
    private static void LinkLibraryPaths(MarkdownDocument document, ILibraryReferenceResolver library, string markdown)
    {
        MarkdownRenderer.LinkCodeSpanLibraryPaths(document, library);
        MarkdownRenderer.ForEachLiteralRun(document, run => MarkdownRenderer.LinkLibraryPathsInRun(run, library, markdown));
    }

    /// <summary>
    /// Wraps a whole <see cref="CodeInline"/> in a <c>library-ref</c> <see cref="LinkInline"/> when its entire
    /// content, spaces included, is exactly one path <see cref="LibraryPathPatterns.TryMatchWhole"/> recognises
    /// and <paramref name="library"/> resolves. The code element itself is kept as the link's only child, so no
    /// backtick ever appears in the rendered text.
    /// </summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    /// <param name="library">The resolver for chat-text paths.</param>
    private static void LinkCodeSpanLibraryPaths(MarkdownDocument document, ILibraryReferenceResolver library)
    {
        foreach (CodeInline code in document.Descendants<CodeInline>().ToList())
        {
            if (code.ContainsParentOfType<LinkInline>())
            {
                continue;
            }

            if (!LibraryPathPatterns.TryMatchWhole(code.Content, out string? path))
            {
                continue;
            }

            LibraryReference? reference = library.ResolvePath(path);
            if (reference is null)
            {
                continue;
            }

            LinkInline link = new(MarkdownRenderer.BuildLibraryHref(reference.RootId, reference.RelativePath), reference.RelativePath);
            link.GetAttributes().AddClass("library-ref");
            if (!reference.Exists)
            {
                link.GetAttributes().AddClass("library-ref-missing");
            }

            // A file in a message is its name, not its absolute path in monospace; the relative path is the tooltip (audit B5b).
            code.InsertBefore(link);
            code.Remove();
            link.AppendChild(new LiteralInline(MarkdownRenderer.FileNameOf(path)));
        }
    }

    /// <summary>
    /// Whether <paramref name="run"/> can be mapped back to raw source: non-empty, and every literal's Span set,
    /// in order and inside <paramref name="markdown"/>. Every literal should have one under the precise-location
    /// pipeline (judgement 40), but a run that doesn't is skipped (left unlinked) rather than allowed to throw
    /// out of a chat render.
    /// </summary>
    private static bool HasUsableSpans(List<LiteralInline> run, string markdown)
    {
        if (run.Count == 0)
        {
            return false;
        }

        int previousEnd = -1;
        foreach (LiteralInline literal in run)
        {
            if (literal.Span.Start < 0 || literal.Span.End < literal.Span.Start || literal.Span.End >= markdown.Length || literal.Span.Start <= previousEnd)
            {
                return false;
            }

            previousEnd = literal.Span.End;
        }

        return true;
    }

    /// <summary>Scans one literal run's raw source slice for space-free paths via <see cref="LibraryPathPatterns.Find"/>
    /// and splices in a <c>library-ref</c> link for each one <paramref name="library"/> resolves, via <see cref="SpliceRunMatches"/>.</summary>
    /// <param name="run">Consecutive sibling literals to scan; left untouched when empty or no path is found.</param>
    /// <param name="library">The resolver for chat-text paths.</param>
    /// <param name="markdown">The original raw Markdown text.</param>
    private static void LinkLibraryPathsInRun(List<LiteralInline> run, ILibraryReferenceResolver library, string markdown)
    {
        if (!MarkdownRenderer.HasUsableSpans(run, markdown))
        {
            return;
        }

        int runStart = run[0].Span.Start;
        int runEndExclusive = run[^1].Span.End + 1;
        IReadOnlyList<(int Index, int Length, string Path)> found = LibraryPathPatterns.Find(markdown.Substring(runStart, runEndExclusive - runStart));
        if (found.Count == 0)
        {
            return;
        }

        List<(int Start, int Length, Func<string, Inline> Build)> matches = [.. found.Select(m =>
            (runStart + m.Index, m.Length, (Func<string, Inline>)(rawToken => MarkdownRenderer.CreateLibraryPathLink(library, rawToken))))];
        MarkdownRenderer.SpliceRunMatches(run, matches, markdown);
    }

    /// <summary>
    /// Wraps every Mention of one of <paramref name="mentions"/>' handles written in plain literal-run text in a
    /// <see cref="MentionInline"/>. Names and Aliases are sorted together, longest first, as
    /// <see cref="MentionParser"/> sorts them, so "@Emily Lee" marks "Emily Lee" and not "Emily" in a Room that
    /// holds both; an Agent's handle precedes an equal-length own handle.
    /// </summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    /// <param name="mentions">The handles to mark.</param>
    /// <param name="markdown">The original raw Markdown text.</param>
    private static void MarkMentions(MarkdownDocument document, MentionMarks mentions, string markdown)
    {
        List<(string Handle, bool Own)> candidates = [.. mentions.Handles
            .Select(static handle => (Handle: handle, Own: false))
            .Concat(mentions.OwnHandles.Select(static handle => (Handle: handle, Own: true)))
            .Where(static candidate => candidate.Handle.Length > 0)
            .OrderByDescending(static candidate => candidate.Handle.Length)];
        if (candidates.Count == 0)
        {
            return;
        }

        MarkdownRenderer.ForEachLiteralRun(document, run => MarkdownRenderer.MarkMentionsInRun(run, candidates, markdown));
    }

    /// <summary>
    /// Scans one literal run's raw source slice for Mentions, deciding each one with
    /// <see cref="MentionParser.CanStartMention"/> and <see cref="MentionParser.MatchesHandleAt"/> against the
    /// whole of <paramref name="markdown"/> - so the characters either side of the run count, just as they do when
    /// the Message is parsed for Mentions - and splices a <see cref="MentionInline"/> in for each via
    /// <see cref="SpliceRunMatches"/>. A match must end inside the run, and never overlaps a literal whose text is
    /// not its raw source character for character (an escape such as <c>\@</c>), so it cannot be mis-sliced.
    /// </summary>
    /// <param name="run">Consecutive sibling literals to scan; left untouched when empty or no Mention is found.</param>
    /// <param name="candidates">Every handle to mark, longest first, with whether it is one of the Human's own.</param>
    /// <param name="markdown">The original raw Markdown text.</param>
    private static void MarkMentionsInRun(List<LiteralInline> run, List<(string Handle, bool Own)> candidates, string markdown)
    {
        if (!MarkdownRenderer.HasUsableSpans(run, markdown))
        {
            return;
        }

        int runStart = run[0].Span.Start;
        int runEndExclusive = run[^1].Span.End + 1;
        List<(int Start, int Length, Func<string, Inline> Build)> matches = [];
        for (int i = runStart; i < runEndExclusive; i++)
        {
            if (!MentionParser.CanStartMention(markdown, i))
            {
                continue;
            }

            foreach ((string handle, bool own) in candidates)
            {
                int end = i + 1 + handle.Length;
                if (end > runEndExclusive
                    || !MentionParser.MatchesHandleAt(markdown, i + 1, handle)
                    || MarkdownRenderer.OverlapsRemappedLiteral(run, i, end))
                {
                    continue;
                }

                Func<string, Inline> build = own ? MarkdownRenderer.CreateOwnMention : MarkdownRenderer.CreateMention;
                matches.Add((i, end - i, build));

                // Resume past the handle just consumed, as MentionParser does, so a word inside a multi-word Name
                // cannot be re-read as a Mention of someone else.
#pragma warning disable S127 // Deliberate scan-advance past the matched handle, mirroring MentionParser.Parse.
                i = end - 1;
#pragma warning restore S127
                break;
            }
        }

        MarkdownRenderer.SpliceRunMatches(run, matches, markdown);
    }

    /// <summary>Whether <c>[start, endExclusive)</c> overlaps a literal in <paramref name="run"/> whose raw source
    /// span differs in length from its text (an escape such as <c>\@</c>).</summary>
    /// <param name="run">The literal run being scanned.</param>
    /// <param name="start">The match's raw-source start, inclusive.</param>
    /// <param name="endExclusive">The match's raw-source end, exclusive.</param>
    private static bool OverlapsRemappedLiteral(List<LiteralInline> run, int start, int endExclusive) =>
        run.Exists(literal => literal.Span.Length != literal.Content.Length
            && literal.Span.Start < endExclusive
            && literal.Span.End >= start);

    /// <summary>Builds the pill for a Mention of an Agent.</summary>
    /// <param name="rawToken">The Mention exactly as typed, <c>@</c> included.</param>
    private static MentionInline CreateMention(string rawToken) => MarkdownRenderer.CreateMentionInline(rawToken, own: false);

    /// <summary>Builds the pill for a Mention of the Human, which also carries <c>mention--me</c>.</summary>
    /// <param name="rawToken">The Mention exactly as typed, <c>@</c> included.</param>
    private static MentionInline CreateOwnMention(string rawToken) => MarkdownRenderer.CreateMentionInline(rawToken, own: true);

    /// <summary>Builds a <see cref="MentionInline"/> classed <c>mention</c> (and <c>mention--me</c> when
    /// <paramref name="own"/>) whose only child is a literal holding <paramref name="rawToken"/>, so the
    /// renderer HTML-escapes the text like any other literal.</summary>
    /// <param name="rawToken">The Mention exactly as typed, <c>@</c> included.</param>
    /// <param name="own">Whether the handle is one of the Human's own.</param>
    private static MentionInline CreateMentionInline(string rawToken, bool own)
    {
        MentionInline mention = new();
        mention.GetAttributes().AddClass("mention");
        if (own)
        {
            mention.GetAttributes().AddClass("mention--me");
        }

        mention.AppendChild(new LiteralInline(rawToken));
        return mention;
    }

    /// <summary>A Mention in Message text, rendered by <see cref="MentionInlineRenderer"/> as a <c>span</c>.</summary>
    private sealed class MentionInline : ContainerInline;

    /// <summary>
    /// Renders a <see cref="MentionInline"/> as <c>&lt;span class="mention"&gt;…&lt;/span&gt;</c>. The tag and
    /// class names are constants; the text is the inline's literal child, which Markdig escapes, so no
    /// authored character ever reaches the page as markup.
    /// </summary>
    private sealed class MentionInlineRenderer : HtmlObjectRenderer<MentionInline>
    {
        /// <summary>Writes <paramref name="obj"/> as a <c>span</c> carrying its classes, or just its text when HTML output is off.</summary>
        /// <param name="renderer">The HTML renderer being written to.</param>
        /// <param name="obj">The Mention to write.</param>
        protected override void Write(Markdig.Renderers.HtmlRenderer renderer, MentionInline obj)
        {
            if (renderer.EnableHtmlForInline)
            {
                renderer.Write("<span").WriteAttributes(obj).Write('>');
            }

            renderer.WriteChildren(obj);
            if (renderer.EnableHtmlForInline)
            {
                renderer.Write("</span>");
            }
        }
    }

    /// <summary>The name at the end of a chat-text path, for either separator or a <c>file:</c> URL; the whole text when it has no separator.</summary>
    /// <param name="path">The matched path text.</param>
    private static string FileNameOf(string path)
    {
        string name = path[(path.AsSpan().LastIndexOfAny('\\', '/') + 1)..];
        return name.Length > 0 ? name : path;
    }

    /// <summary>Resolves <paramref name="path"/> through <paramref name="library"/>: a <c>library-ref</c>
    /// <see cref="LinkInline"/> when it resolves (dimmed via <c>library-ref-missing</c> when the file no longer
    /// exists), or a plain literal holding <paramref name="path"/> exactly as written when it does not.</summary>
    /// <param name="library">The resolver for chat-text paths.</param>
    /// <param name="path">The matched path text, exactly as it appears in the source.</param>
    private static Inline CreateLibraryPathLink(ILibraryReferenceResolver library, string path)
    {
        LibraryReference? reference = library.ResolvePath(path);
        if (reference is null)
        {
            return new LiteralInline(path);
        }

        LinkInline link = new(MarkdownRenderer.BuildLibraryHref(reference.RootId, reference.RelativePath), reference.RelativePath);
        link.AppendChild(new LiteralInline(MarkdownRenderer.FileNameOf(path)));
        link.SetData(MarkdownRenderer.AsWrittenKey, path);
        link.GetAttributes().AddClass("library-ref");
        if (!reference.Exists)
        {
            link.GetAttributes().AddClass("library-ref-missing");
        }

        return link;
    }

    /// <summary>
    /// In each level-2 "Evidence" section of <paramref name="document"/> (up to the next heading of any level), replaces the
    /// file name shown by every bare-path <c>library-ref</c> link with the path as written. Href, class and tooltip are kept.
    /// </summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    private static void ShowFullPathsInEvidence(MarkdownDocument document)
    {
        bool inEvidence = false;
        foreach (Block block in document)
        {
            if (block is HeadingBlock heading)
            {
                inEvidence = heading.Level == 2 && string.Equals(MarkdownRenderer.HeadingText(heading), "Evidence", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if (!inEvidence)
            {
                continue;
            }

            foreach (LinkInline link in block.Descendants<LinkInline>().ToList())
            {
                if (link.GetData(MarkdownRenderer.AsWrittenKey) is string path)
                {
                    link.Clear();
                    link.AppendChild(new LiteralInline(path));
                }
            }
        }
    }

    /// <summary>The plain text of <paramref name="heading"/>, trimmed.</summary>
    /// <param name="heading">The heading block.</param>
    private static string HeadingText(HeadingBlock heading) =>
        heading.Inline is null ? string.Empty : string.Concat(heading.Inline.Descendants<LiteralInline>().Select(static literal => literal.Content.ToString())).Trim();

    /// <summary>
    /// Appends the kept (non-wikilink) inlines covering <c>[fromInclusive, toExclusive)</c> in raw-source
    /// coordinates: a whole original literal's <see cref="LiteralInline.Content"/> (wrapped in a fresh node)
    /// when its computed position lies entirely inside the range, or a new <see cref="LiteralInline"/> built
    /// from a <see cref="StringSlice"/> sub-range of it when a boundary falls inside it. <paramref name="literalIndex"/>
    /// tracks how far into <paramref name="positions"/> the scan has advanced, since ranges are visited in
    /// ascending order across one run.
    /// </summary>
    private static void AppendKeptRange(List<Inline> replacements, List<(LiteralInline Literal, int Start, int EndExclusive)> positions, ref int literalIndex, int fromInclusive, int toExclusive)
    {
        while (fromInclusive < toExclusive && literalIndex < positions.Count)
        {
            (LiteralInline literal, int literalStart, int literalEndExclusive) = positions[literalIndex];

            if (literalEndExclusive <= fromInclusive)
            {
                literalIndex++;
                continue;
            }

            if (literalStart >= toExclusive)
            {
                break;
            }

            int overlapStart = Math.Max(literalStart, fromInclusive);
            int overlapEndExclusive = Math.Min(literalEndExclusive, toExclusive);

            if (overlapStart == literalStart && overlapEndExclusive == literalEndExclusive)
            {
                // A fresh node wrapping the SAME Content StringSlice (a value type: no aliasing risk) - the
                // original literal cannot be reused directly, since it is still attached to the tree at this
                // point and InsertAfter refuses a node that already has a parent.
                replacements.Add(new LiteralInline(literal.Content) { Span = literal.Span });
            }
            else
            {
                int contentStart = literal.Content.Start + (overlapStart - literalStart);
                int contentEnd = contentStart + (overlapEndExclusive - overlapStart) - 1;
                if (contentStart >= literal.Content.Start && contentEnd <= literal.Content.End)
                {
                    LiteralInline kept = new(new StringSlice(literal.Content.Text, contentStart, contentEnd));
                    if (literal.Span.Length == literal.Content.Length)
                    {
                        // Carried over only when the raw source maps 1:1 to the text, as CreatePositionedLiteral does.
                        kept.Span = new SourceSpan(overlapStart, overlapEndExclusive - 1);
                    }

                    replacements.Add(kept);
                }
                else
                {
                    // The literal's Content doesn't map 1:1 to its computed position (an escape literal, e.g.
                    // "\*" -> "*"): keep the whole original text rather than mis-slice it. Not reachable by a
                    // wikilink boundary, since "[[", "]]" and "![[" are never themselves an escaped character.
                    replacements.Add(new LiteralInline(literal.Content));
                }
            }

            fromInclusive = overlapEndExclusive;
            if (overlapEndExclusive >= literalEndExclusive)
            {
                literalIndex++;
            }
        }
    }

    /// <summary>Formats the exact title for a wikilink that resolved to no note (Spec §6.5 rule 4).</summary>
    private static readonly CompositeFormat UnresolvedNoteTitleFormat =
        CompositeFormat.Parse("No note named \"{0}\". Click to create it.");

    /// <summary>Formats the exact title for a wikilink that tied between several notes (Spec §6.5 rule 3, D9 item 39).</summary>
    private static readonly CompositeFormat AmbiguousNoteTitleFormat =
        CompositeFormat.Parse("Several notes match \"{0}\"; showing the closest.");

    /// <summary>
    /// Builds the <c>library-ref</c> <see cref="LinkInline"/> for one parsed <paramref name="link"/>, or - when
    /// <paramref name="library"/> declines to resolve it at all (the Library disabled) - a plain literal holding
    /// <paramref name="rawToken"/> exactly as authored, so the token is neither linked nor altered.
    /// </summary>
    /// <param name="library">The resolver for wikilinks.</param>
    /// <param name="from">The Library note the wikilink was written in.</param>
    /// <param name="link">The parsed wikilink.</param>
    /// <param name="rawToken">The wikilink's exact raw source text, used only when <paramref name="library"/> returns <see langword="null"/>.</param>
    private static Inline CreateWikiLinkInline(ILibraryNoteResolver library, LibraryPath from, WikiLink link, string rawToken)
    {
        LibraryReference? reference = library.ResolveWikiLink(from, link);
        if (reference is null)
        {
            return new LiteralInline(rawToken);
        }

        string text = MarkdownRenderer.WikiLinkLabel(link);
        string? title = MarkdownRenderer.WikiLinkTitle(reference, link.Target);

        LinkInline result = new(MarkdownRenderer.BuildLibraryHref(reference.RootId, reference.RelativePath), title ?? string.Empty);
        result.AppendChild(new LiteralInline(text));
        result.GetAttributes().AddClass("library-ref");
        if (!reference.Exists)
        {
            result.GetAttributes().AddClass("library-ref-missing");
        }

        return result;
    }

    /// <summary>The text a wikilink shows: its alias when it has one, otherwise its target with the heading appended. Shared with the Properties block so a link in a property reads as it does in the body.</summary>
    /// <param name="link">The parsed wikilink.</param>
    internal static string WikiLinkLabel(WikiLink link) =>
        link.Alias ?? (link.Heading is null ? link.Target : string.Concat(link.Target, "#", link.Heading));

    /// <summary>The title of a wikilink that resolved to no note or tied between several, or <see langword="null"/> for a link that resolved cleanly (Spec §6.5 rules 3 and 4).</summary>
    /// <param name="reference">What the wikilink resolved to.</param>
    /// <param name="target">The link's target as written.</param>
    internal static string? WikiLinkTitle(LibraryReference reference, string target)
    {
        if (!reference.Exists)
        {
            return string.Format(CultureInfo.InvariantCulture, MarkdownRenderer.UnresolvedNoteTitleFormat, target);
        }

        return reference.IsAmbiguous
            ? string.Format(CultureInfo.InvariantCulture, MarkdownRenderer.AmbiguousNoteTitleFormat, target)
            : null;
    }

    /// <summary>Builds a <c>?library=</c> href: the root id, then the relative path with each <c>/</c>-separated
    /// segment individually percent-encoded (so a literal <c>/</c> stays a path separator; Spec §6.6). The
    /// heading, when the wikilink had one, is never included - v1 links to the file only.</summary>
    /// <param name="rootId">The Library root id.</param>
    /// <param name="relativePath">The forward-slash relative path from the root.</param>
    internal static string BuildLibraryHref(string rootId, string relativePath) =>
        MarkdownRenderer.BuildRootRelativeHref("?library=", rootId, relativePath);

    /// <summary>Builds a <c>/library-files/</c> href (Task 12.8's endpoint) for an image: the root id, then the
    /// relative path with each <c>/</c>-separated segment individually percent-encoded.</summary>
    /// <param name="rootId">The Library root id.</param>
    /// <param name="relativePath">The forward-slash relative path from the root.</param>
    private static string BuildLibraryFilesHref(string rootId, string relativePath) =>
        MarkdownRenderer.BuildRootRelativeHref("/library-files/", rootId, relativePath);

    /// <summary>Shared by <see cref="BuildLibraryHref"/> and <see cref="BuildLibraryFilesHref"/>: <paramref name="prefix"/>,
    /// then the root id, then the relative path with each segment individually percent-encoded.</summary>
    /// <param name="prefix">The href prefix, including any trailing separator or <c>=</c>.</param>
    /// <param name="rootId">The Library root id.</param>
    /// <param name="relativePath">The forward-slash relative path from the root.</param>
    private static string BuildRootRelativeHref(string prefix, string rootId, string relativePath) =>
        string.Concat(prefix, rootId, "/", string.Join('/', relativePath.Split('/').Select(Uri.EscapeDataString)));

    /// <summary>
    /// The prefix marking a <c>/library-files/</c> href this render resolved for an image, stripped by
    /// <see cref="RewriteUrl"/> before it reaches the page; see <see cref="RewriteRelativeLinks"/>.
    /// </summary>
    private const string LibraryFilesPrefix = "/library-files/";

    /// <summary>
    /// Resolves <see cref="Markdig.Renderers.HtmlRenderer.LinkRewriter"/> for one URL: a
    /// <paramref name="trustToken"/>-marked href (an image this render resolved through
    /// <see cref="RewriteRelativeLinks"/>) is admitted for the <c>/library-files/</c> route - after
    /// stripping the marker and a syntactic re-check (corrections-B6 item 30) - and anything else falls
    /// through to <see cref="IsSafe"/>, which never admits that route: the identical URL text written as
    /// a plain <c>a href</c> carries no marker and still renders <c>#</c>.
    /// </summary>
    /// <param name="url">The candidate link target, as written by <see cref="Markdig.Renderers.HtmlRenderer"/>.</param>
    /// <param name="trustToken">This render call's marker.</param>
    private static string RewriteUrl(string? url, string trustToken)
    {
        if (url is not null && url.StartsWith(trustToken, StringComparison.Ordinal))
        {
            string href = url[trustToken.Length..];
            // A page's own address, built by LinkPageAnchors from this render's note and carrying the marker.
            if (href.StartsWith("/library?root=", StringComparison.Ordinal) && href.Contains("#doc-h-", StringComparison.Ordinal))
            {
                return href;
            }

            return href.StartsWith(MarkdownRenderer.LibraryFilesPrefix, StringComparison.Ordinal) &&
                MarkdownRenderer.IsSafeLibraryFilesHref(href[MarkdownRenderer.LibraryFilesPrefix.Length..])
                    ? href
                    : "#";
        }

        return MarkdownRenderer.IsSafe(url) ? url! : "#";
    }

    /// <summary>
    /// Whether <paramref name="url"/> may reach the rendered page unchanged: an <c>http:</c>,
    /// <c>https:</c> or <c>mailto:</c> link, or a bare Task reference - <c>/tasks/item/</c> followed
    /// by exactly a valid <see cref="TaskId"/>'s canonical text and nothing else (Spec §13.13.2
    /// warning). The <c>/library-files/</c> route is never admitted here - only <see cref="RewriteUrl"/>'s
    /// marker check admits it, for an image (corrections-B6 item 30). Anything else, including a
    /// path-traversal attempt dressed up as one, is rewritten to <c>#</c>.
    /// </summary>
    /// <param name="url">The candidate link target.</param>
    private static bool IsSafe(string? url)
    {
        if (url is null)
        {
            return false;
        }

        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        const string LibraryQueryPrefix = "?library=";
        if (url.StartsWith(LibraryQueryPrefix, StringComparison.Ordinal))
        {
            return MarkdownRenderer.IsSafeLibraryHref(url[LibraryQueryPrefix.Length..]);
        }

        const string TaskItemPrefix = "/tasks/item/";
        if (!url.StartsWith(TaskItemPrefix, StringComparison.Ordinal))
        {
            // The only other admitted shapes are the Room and Team addresses (spec §7, D-10); the one parser
            // in ReferenceText decides, so there is no second reading of "what a Room address is" here.
            return ReferenceText.TryParseRoomHref(url, out _) || ReferenceText.TryParseTeamHref(url, out _);
        }

        string remainder = url[TaskItemPrefix.Length..];
        return TaskId.TryParse(remainder, out TaskId id) && string.Equals(remainder, id.ToString(), StringComparison.Ordinal);
    }


    /// <summary>
    /// Whether the text after <c>?library=</c> is exactly the admitted shape (corrections-B5 item 23): a raw
    /// <c>&amp;</c> or <c>#</c> would start a second query parameter or a fragment, so either refuses outright
    /// before decoding; once decoded, the value is <c>rootId/relative</c> with the root id matching
    /// <see cref="LibraryRootIdRegex"/> and no <c>.</c>, <c>..</c>, empty or backslash-bearing segment. This
    /// check stays syntactic - the click handler re-resolves the path for real - so it never touches the disk.
    /// </summary>
    /// <param name="encodedValue">The text of the query string after <c>?library=</c>.</param>
    /// <remarks>Internal (not <see langword="private"/>) so <c>LibraryLinkRouter</c> reuses this exact
    /// syntactic check for its own <c>?library=</c> handling instead of copying it (Task 13.2).</remarks>
    internal static bool IsSafeLibraryHref(string encodedValue)
    {
        if (encodedValue.IndexOfAny(['&', '#']) >= 0)
        {
            return false;
        }

        return MarkdownRenderer.IsSafeRootRelativeValue(encodedValue);
    }

    /// <summary>
    /// Whether the text after <c>/library-files/</c> is exactly the admitted shape (corrections-B6 item 30): a
    /// syntactic mirror of <see cref="IsSafeLibraryHref"/> for the image-only route - decode first, then
    /// <c>rootId/relative</c> with the root id matching <see cref="LibraryRootIdRegex"/> and no <c>.</c>,
    /// <c>..</c>, empty or backslash-bearing segment. Called only when <paramref name="encodedValue"/>'s full
    /// href is already known to be one this render generated for an image (<see cref="IsSafe"/>'s set check).
    /// </summary>
    /// <param name="encodedValue">The text of the URL after <c>/library-files/</c>.</param>
    private static bool IsSafeLibraryFilesHref(string encodedValue) =>
        MarkdownRenderer.IsSafeRootRelativeValue(encodedValue);

    /// <summary>Shared by <see cref="IsSafeLibraryHref"/> and <see cref="IsSafeLibraryFilesHref"/>: decodes
    /// <paramref name="encodedValue"/> and checks it is <c>rootId/relative</c> with the root id matching
    /// <see cref="LibraryRootIdRegex"/> and no <c>.</c>, <c>..</c>, empty or backslash-bearing segment. This
    /// check stays syntactic - the click handler (or the <c>/library-files/</c> endpoint itself) re-resolves the
    /// path for real - so it never touches the disk.</summary>
    /// <param name="encodedValue">The text of the URL after its <c>?library=</c> or <c>/library-files/</c> prefix.</param>
    private static bool IsSafeRootRelativeValue(string encodedValue)
    {
        string decoded = Uri.UnescapeDataString(encodedValue);
        if (decoded.Contains('\\', StringComparison.Ordinal))
        {
            return false;
        }

        string[] segments = decoded.Split('/');
        if (segments.Length < 2 || !MarkdownRenderer.LibraryRootIdRegex().IsMatch(segments[0]))
        {
            return false;
        }

        for (int i = 1; i < segments.Length; i++)
        {
            if (segments[i] is "" or "." or "..")
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Matches a Library root id: lower-case letters, digits and hyphens only.</summary>
    [GeneratedRegex("^[a-z0-9-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex LibraryRootIdRegex();
}
