using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Agency.Huddle.App.Library;

namespace Agency.Huddle.App.Services;

/// <summary>A link to a heading of the page it is on (<c>[Create one](#create-one)</c>) works in a Library note.</summary>
public static partial class MarkdownRenderer
{
    /// <summary>
    /// Points every in-page link at the heading it names. A bare <c>#slug</c> would resolve against the page's
    /// <c>&lt;base href="/"&gt;</c> and leave the Library, so the link becomes this note's own page address plus the heading's
    /// id (<see cref="MarkdownOutline.Slug"/> gives the ids), which the browser treats as a jump within the page. A link whose
    /// fragment is anything but letters, digits and hyphens is left alone, and so renders <c>#</c> as before.
    /// </summary>
    /// <param name="document">The parsed Markdown document, mutated in place.</param>
    /// <param name="from">The Library note the text was read from.</param>
    /// <param name="trustToken">This render call's marker, which lets <see cref="RewriteUrl"/> admit the address.</param>
    private static void LinkPageAnchors(MarkdownDocument document, LibraryPath from, string trustToken)
    {
        string page = LibraryLinkQuery.BuildPageUri(from.Root.Id, from.RelativePath);
        foreach (LinkInline link in document.Descendants<LinkInline>())
        {
            if (link is { IsImage: false, Url: { Length: > 1 } url } && url[0] == '#' && url.AsSpan(1).IndexOfAnyExcept(PageAnchorChars) < 0)
            {
                string slug = string.Join('-', url[1..].ToLowerInvariant().Split('-', StringSplitOptions.RemoveEmptyEntries));
                link.Url = string.Concat(trustToken, page, "#", MarkdownOutline.Slug(slug.Replace('-', ' ')));
            }
        }
    }

    private static readonly System.Buffers.SearchValues<char> PageAnchorChars =
        System.Buffers.SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-");
}
