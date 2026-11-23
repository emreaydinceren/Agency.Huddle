using Agency.Huddle.Tests.Css;

namespace Agency.Huddle.Tests.Ui.Teams;

/// <summary>
/// Source-text guards for the card grids of the Hire section, on Build a team and on the Team page's Members tab (B9a, B9c, B12). A
/// browser is not rendered here, so each property is pinned in the stylesheet that carries it, as
/// <c>Library.LibrarySplitLayoutSourceTests</c> does. The team types, the roles and the roster all wrap
/// into rows of whole cards, and none of them scrolls sideways.
/// </summary>
public sealed class BuildTeamGridLayoutSourceTests
{
    /// <summary>The roles wrap into rows of whole cards (#474): an auto-fill grid of 230px-or-wider columns (200px plus 15%, so a card holds its Add button and Suggested pill on one line), never a sideways scroller that cuts a card through.</summary>
    [Fact]
    public void AppCss_RoleGrid_WrapsIntoWholeCards()
    {
        string body = CssText.RuleBody(CssText.AppCss(CssNewlines.AsIs), ".role-grid");

        Assert.Contains("grid-template-columns: repeat(auto-fill, minmax(230px, 1fr));", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.DoesNotContain("overflow-x", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.DoesNotContain("grid-auto-flow", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>The roster wraps into rows of whole cards (#774): an auto-fill grid of 20rem-or-wider columns with the gap of the spacing scale, so every Agent is on the page before Approve and none is cut through.</summary>
    [Fact]
    public void AppCss_RosterGrid_WrapsIntoWholeCards()
    {
        string body = CssText.RuleBody(CssText.AppCss(CssNewlines.AsIs), ".roster-grid");

        Assert.Contains("display: grid;", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.Contains("grid-template-columns: repeat(auto-fill, minmax(min(20rem, 100%), 1fr));", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.Contains("gap: 12px;", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>The roster has none of what made it a sideways row: no column flow, no row limit and no scrolling or clipping overflow.</summary>
    /// <param name="property">A property a sideways row relies on.</param>
    [Theory]
    [InlineData("overflow")]
    [InlineData("grid-auto-flow")]
    [InlineData("grid-auto-columns")]
    [InlineData("grid-template-rows")]
    public void AppCss_RosterGrid_NeverScrollsSideways(string property)
    {
        string body = CssText.RuleBody(CssText.AppCss(CssNewlines.AsIs), ".roster-grid");

        Assert.DoesNotContain(property, body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>The team types above keep wrapping into rows and never scroll sideways.</summary>
    [Fact]
    public void AppCss_TeamTypeGrid_StillWraps()
    {
        string body = CssText.RuleBody(CssText.AppCss(CssNewlines.AsIs), ".team-type-grid");

        Assert.Contains("grid-template-columns: repeat(auto-fill, minmax(16rem, 1fr));", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.DoesNotContain("overflow-x", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.DoesNotContain("grid-auto-flow", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>A role card shows the whole description: its tagline rule lifts the base two-line clamp rather than setting a line count, so nothing is cut with an ellipsis.</summary>
    [Fact]
    public void AppCss_RoleCardTagline_IsNotClamped()
    {
        string body = CssText.RuleBody(CssText.AppCss(CssNewlines.AsIs), ".role-card .team-type-tagline");

        Assert.Contains("line-clamp: none;", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.Contains("overflow: visible;", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.DoesNotContain("line-clamp: 3", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>Every role card is one size: the grid's rows are all as tall as the tallest card, not just the tallest in their own row.</summary>
    [Fact]
    public void AppCss_RoleGrid_RowsAreAllTheTallestCardsHeight()
    {
        string body = CssText.RuleBody(CssText.AppCss(CssNewlines.AsIs), ".role-grid");

        Assert.Contains("grid-auto-rows: 1fr;", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>The Add / Suggested row sits at the bottom of a role card, so footers line up across cards of one size.</summary>
    [Fact]
    public void AppCss_RoleCardFooter_SitsAtTheBottomOfTheCard()
    {
        string body = CssText.RuleBody(CssText.AppCss(CssNewlines.AsIs), ".role-card-footer");

        Assert.Contains("margin-top: auto;", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }
}
