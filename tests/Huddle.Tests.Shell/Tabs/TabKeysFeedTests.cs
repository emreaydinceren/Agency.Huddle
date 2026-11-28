namespace Agency.Huddle.App.Tabs;

/// <summary>Pins the <c>feed</c> arms of <see cref="TabKeys.Describe(string)"/> and <see cref="TabIcons.For(string)"/>, and how a Feed Tab's URL fills the page's parameters (Feed spec 6.9; ADR-0045).</summary>
public sealed class TabKeysFeedTests
{
    /// <summary>The Feed page opens as one Tab titled "Feed", whatever filter its address carries.</summary>
    /// <param name="url">A Feed address.</param>
    [Theory]
    [InlineData("/feed")]
    [InlineData("/feed?category=tasks")]
    [InlineData("/feed?category=needs-you&agent=Nova&team=Growth")]
    public void Describe_Feed_IsOneTabTitledFeed(string url)
    {
        TabDescriptor descriptor = TabKeys.Describe(url);

        Assert.Equal("feed", descriptor.Key);
        Assert.Equal("Feed", descriptor.Title);
        Assert.Equal("feed", descriptor.Icon);
    }

    /// <summary>The Feed Tab has an icon of its own, not the generic page icon.</summary>
    [Fact]
    public void Icon_Feed_IsNotTheGenericPageIcon()
    {
        Assert.NotEqual(TabIcons.For("page"), TabIcons.For("feed"));
    }

    /// <summary>A Feed Tab's remembered address reaches the page's Category, Agent and Team parameters, so a restored Tab shows the same filter.</summary>
    [Fact]
    public void Resolve_FeedAddress_FillsTheFilterParameters()
    {
        TabPageRoutes app = new(typeof(Agency.Huddle.App.ServiceCollectionExtensions).Assembly);

        TabPage? page = app.Resolve("/feed?category=gates&agent=Nova&team=Growth%20Team");

        Assert.NotNull(page);
        Assert.Equal(typeof(Agency.Huddle.App.Components.Pages.FeedPage), page.Component);
        Assert.Equal("gates", page.Parameters["Category"]);
        Assert.Equal("Nova", page.Parameters["Agent"]);
        Assert.Equal("Growth Team", page.Parameters["Team"]);
    }

    /// <summary>A Team's or a Project's Feed is a tab of its page, so its address opens in the page's own Tab, with any filter.</summary>
    [Fact]
    public void Describe_ScopedFeed_IsThePagesTab()
    {
        Assert.Equal("team:school", TabKeys.Describe("/teams/School/feed").Key);
        Assert.Equal("team:school", TabKeys.Describe("/teams/School/feed?category=needs-you").Key);
        Assert.Equal("project:school/science fair", TabKeys.Describe("/teams/School/projects/Science%20fair/feed").Key);
    }

    /// <summary>The Team page's other addresses keep the Team and Project keys they had.</summary>
    [Fact]
    public void Describe_TeamPage_Unchanged()
    {
        Assert.Equal("team:school", TabKeys.Describe("/teams/School").Key);
        Assert.Equal("team:school", TabKeys.Describe("/teams/School/files").Key);
        Assert.Equal("project:school/science fair", TabKeys.Describe("/teams/School/projects/Science%20fair").Key);
        Assert.Equal("project:school/science fair", TabKeys.Describe("/teams/School/projects/Science%20fair/files").Key);
    }

    /// <summary>The Tab router sends /teams/X/feed and the Project form to the Team page with the "feed" tab, which draws the scope's Feed.</summary>
    [Fact]
    public void Resolve_ScopedFeedAddresses_ReachTheTeamPagesFeedTab()
    {
        TabPageRoutes app = new(typeof(Agency.Huddle.App.ServiceCollectionExtensions).Assembly);

        TabPage? team = app.Resolve("/teams/Growth%20Team/feed");
        TabPage? project = app.Resolve("/teams/Growth/projects/Launch%20Plan/feed");

        Assert.NotNull(team);
        Assert.Equal(typeof(Agency.Huddle.App.Components.Pages.TeamPage), team.Component);
        Assert.Equal("Growth Team", team.Parameters["Team"]);
        Assert.Equal("feed", team.Parameters["Tab"]);
        Assert.NotNull(project);
        Assert.Equal(typeof(Agency.Huddle.App.Components.Pages.TeamPage), project.Component);
        Assert.Equal("Launch Plan", project.Parameters["Project"]);
        Assert.Equal("feed", project.Parameters["Tab"]);
    }

    /// <summary>No page answers <c>/needs-you</c> any more: the Needs You page and its route are gone, the Feed's Needs you category replaces it.</summary>
    [Fact]
    public void Resolve_NeedsYouAddress_FindsNoPage()
    {
        TabPageRoutes app = new(typeof(Agency.Huddle.App.ServiceCollectionExtensions).Assembly);

        TabPage? page = app.Resolve("/needs-you");

        Assert.Null(page);
    }
}
