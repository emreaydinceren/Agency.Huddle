using Agency.Huddle.Tests.Css;

namespace Agency.Huddle.Tests.Ui.Layout;

/// <summary>
/// Issue 793: below 600px the Top bar fits the window, so Notifications, the Right sidebar toggle and the mode toggle never lie past
/// its edge, and at 600px and wider the bar is exactly what it was. The browser measures the fit; these tests pin the rules that
/// do it, and that none of them leaks out of the one block for a window narrower than 600px.
/// </summary>
public sealed class TopBarNarrowTests
{
    private const string NarrowBlockStart = "@media not all and (min-width: 600px) {";

    /// <summary>The bar's three columns shrink below 600px: the trail may go to nothing, the search cell is one icon wide, the end cell is its content.</summary>
    [Fact]
    public void NarrowBlock_Grid_LetsTheTrailShrinkAndTheSearchCellBeAnIcon()
    {
        string body = CssText.RuleBodyLoose(NarrowBlock(), ".top-bar-grid");

        Assert.Contains("grid-template-columns: minmax(0, 1fr) 2.5rem auto;", body, StringComparison.Ordinal); // contains-ok: a source pin on the one declaration that lets the bar fit
    }

    /// <summary>
    /// Below 600px the pill's words are clipped out of view with the screen-reader-only technique (so the link keeps its full name),
    /// never taken out of the tree with <c>display: none</c>, which would leave the link named by its number alone.
    /// </summary>
    [Fact]
    public void NarrowBlock_PillWords_AreClippedNotRemoved()
    {
        string body = CssText.RuleBodyLoose(NarrowBlock(), ".tasks-need-you-words");

        Assert.Contains("clip: rect(0 0 0 0);", body, StringComparison.Ordinal); // contains-ok: a source pin on the one declaration that hides the words visually
        Assert.DoesNotContain("display: none", body, StringComparison.Ordinal);
        Assert.DoesNotContain("visibility", body, StringComparison.Ordinal);
    }

    /// <summary>
    /// The search box is an icon until its results are open (aria-expanded), then it grows over the whole bar so there is room to type and
    /// read them. It never keys on :focus-within: the box keeps focus after Escape and after a Library result, which left the bar covered.
    /// </summary>
    [Fact]
    public void NarrowBlock_Search_ShrinksToTheIconAndGrowsWhileOpen()
    {
        Assert.DoesNotContain(":focus-within", NarrowBlock(), StringComparison.Ordinal);
        string focused = CssText.RuleBodyLoose(NarrowBlock(), ".top-bar-center .search-bar:has(input[aria-expanded=\"true\"])");
        string hint = CssText.RuleBodyLoose(NarrowBlock(), ".top-bar-center .search-shortcut-hint");

        Assert.Contains("position: absolute;", focused, StringComparison.Ordinal); // contains-ok: a source pin on the declaration that lifts the box out of its one-icon cell
        Assert.Contains("left: 8px;", focused, StringComparison.Ordinal); // contains-ok: a source pin on the window-edge inset the box grows to
        Assert.Contains("right: 8px;", focused, StringComparison.Ordinal); // contains-ok: a source pin on the window-edge inset the box grows to
        Assert.Contains("display: none;", hint, StringComparison.Ordinal); // contains-ok: a source pin on the hidden "Ctrl K" hint
    }

    /// <summary>600px and wider keep the three wide columns, show the pill's words and never grow the search box over the bar.</summary>
    [Fact]
    public void OutsideTheNarrowBlock_TheBarIsUnchanged()
    {
        string outside = OutsideNarrowBlock();

        Assert.Contains("grid-template-columns: minmax(8rem, 1fr) minmax(8rem, 32rem) minmax(max-content, 1fr);", CssText.RuleBodyLoose(outside, ".top-bar-grid"), StringComparison.Ordinal); // contains-ok: a source pin on the wide columns in a rule that holds other declarations
        Assert.Contains("column-gap: 16px;", CssText.RuleBodyLoose(outside, ".top-bar-grid"), StringComparison.Ordinal); // contains-ok: a source pin on the wide gap in a rule that holds other declarations
        Assert.DoesNotContain(".tasks-need-you-words", outside, StringComparison.Ordinal);
        Assert.DoesNotContain(".top-bar-center .search-bar", outside, StringComparison.Ordinal);
        Assert.DoesNotContain(".top-bar-center .search-shortcut-hint", outside, StringComparison.Ordinal);
    }

    /// <summary>The stylesheet without comments, newlines as LF.</summary>
    private static string Css() => CssText.StripComments(CssText.AppCss(CssNewlines.Lf));

    /// <summary>The first block for a window narrower than 600px, at-rule prelude and both braces included.</summary>
    private static string NarrowBlock()
    {
        string css = Css();
        int start = css.IndexOf(NarrowBlockStart, StringComparison.Ordinal);
        Assert.True(start >= 0, "the below-600px block is missing");
        int depth = 0;
        for (int i = css.IndexOf('{', start); i < css.Length; i++)
        {
            if (css[i] == '{')
            {
                depth++;
            }
            else if (css[i] == '}')
            {
                depth--;
            }

            if (depth == 0)
            {
                return css[start..(i + 1)];
            }
        }

        Assert.Fail("the below-600px block is not closed");
        return string.Empty;
    }

    /// <summary>The stylesheet with the block for a window narrower than 600px cut out.</summary>
    private static string OutsideNarrowBlock() => Css().Replace(NarrowBlock(), string.Empty, StringComparison.Ordinal);
}
