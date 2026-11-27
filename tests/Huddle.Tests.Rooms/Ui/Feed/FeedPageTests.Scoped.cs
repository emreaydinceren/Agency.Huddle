using Agency.Huddle.App.Components.Shared;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Tabs;
using Agency.Huddle.Tests.Feed;
using Bunit;
using Bunit.Rendering;
using Microsoft.Extensions.Time.Testing;

namespace Agency.Huddle.Tests.Ui;

/// <summary>The Team and Project Feed pages: <see cref="Agency.Huddle.App.Components.Pages.FeedPage"/> narrowed to one scope (Feed scopes WP-6).</summary>
public sealed partial class FeedPageTests
{
    /// <summary>A Team's Feed shows the items stored under the Team and its Projects, not another Team's or the global ones.</summary>
    [Fact]
    public async Task TeamRoute_ShowsTeamAndProjectItemsOnly()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        FeedItem own = PostIn(host, "GRO-1", host.Feed.Scopes.KeyOf("Growth", null));
        FeedItem inProject = PostIn(host, "GRO-2", host.Feed.Scopes.KeyOf("Growth", "Launch"));
        _ = PostIn(host, "PLA-1", host.Feed.Scopes.KeyOf("Platform", null));
        _ = PostIn(host, "GLO-1", "global");
        await using MudBunitContext ctx = NewContext(host);

        IRenderedComponent<ContainerFragment> cut = Render(ctx, scopeTeam: "Growth");

        Assert.Equal([inProject.Id, own.Id], CardIds(cut));
        Assert.Equal("Growth · Feed", Text(cut.Find("h1")));
        Assert.Empty(cut.FindAll(".feed-team-select"));
    }

    /// <summary>A Project's Feed shows only the items stored under that Project.</summary>
    [Fact]
    public async Task ProjectRoute_ShowsProjectItemsOnly()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        _ = PostIn(host, "GRO-1", host.Feed.Scopes.KeyOf("Growth", null));
        FeedItem inProject = PostIn(host, "GRO-2", host.Feed.Scopes.KeyOf("Growth", "Launch"));
        _ = PostIn(host, "GRO-3", host.Feed.Scopes.KeyOf("Growth", "Other"));
        await using MudBunitContext ctx = NewContext(host);

        IRenderedComponent<ContainerFragment> cut = Render(ctx, scopeTeam: "Growth", scopeProject: "Launch");

        Assert.Equal([inProject.Id], CardIds(cut));
        Assert.Equal("Growth / Launch · Feed", Text(cut.Find("h1")));
        Assert.Empty(cut.FindAll(".feed-team-select"));
    }

    /// <summary>A Project's Feed marks its own scope seen, under the Project's key.</summary>
    [Fact]
    public async Task ProjectRoute_MarksProjectSeen()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        string projectKey = host.Feed.Scopes.KeyOf("Growth", "Launch");
        FeedItem newest = PostIn(host, "GRO-1", projectKey);
        FakeTimeProvider clock = new(FeedTestData.Now);
        clock.SetLocalTimeZone(TimeZoneInfo.Utc);
        await using MudBunitContext ctx = NewContext(host, clock);
        _ = Render(ctx, scopeTeam: "Growth", scopeProject: "Launch");

        clock.Advance(TimeSpan.FromSeconds(3));

        MarkTabSeenCommand mark = Assert.IsType<MarkTabSeenCommand>(Assert.Single(host.Feed.ApplyQueued()));
        Assert.Equal(newest.Id, mark.UpToId);
        Assert.Equal(host.Feed.Scopes.ProjectKeyOf("Growth", "Launch"), mark.Scope);
    }

    /// <summary>The Needs you count of a scoped view counts only its scope: an ask under no scope of the view adds nothing, for a known scope and for one nothing has keyed by.</summary>
    [Fact]
    public async Task ScopedView_NeedsYouCount_IgnoresAsksOutsideItsScope()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        _ = host.Feed.Scopes.KeyOf("Growth", null);
        _ = host.Feed.PostNeedsYou();
        await using MudBunitContext known = NewContext(host);
        await using MudBunitContext unknown = NewContext(host);

        IRenderedComponent<ContainerFragment> growth = Render(known, scopeTeam: "Growth");
        IRenderedComponent<ContainerFragment> nowhere = Render(unknown, scopeTeam: "Nowhere");

        Assert.Equal("Needs you 0", Segments(growth)[1]);
        Assert.Equal("Needs you 0", Segments(nowhere)[1]);
    }

    /// <summary>A scoped view that opened before its Team had a key shows a live item of that Team once the key exists, and ignores one of another Team.</summary>
    [Fact]
    public async Task ScopedView_KeyMintedAfterOpen_ShowsLiveItemOfItsScopeOnly()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        await using MudBunitContext ctx = NewContext(host);
        ctx.Module(JsModule.Feed).Setup<bool>("isScrolled", _ => true).SetResult(true);
        IRenderedComponent<ContainerFragment> cut = Render(ctx, scopeTeam: "Fresh");
        Assert.Empty(CardIds(cut));
        FeedItem mine = PostIn(host, "FRE-1", host.Feed.Scopes.KeyOf("Fresh", null));
        FeedItem other = PostIn(host, "PLA-1", host.Feed.Scopes.KeyOf("Platform", null));

        await cut.InvokeAsync(() => host.Feed.Events.RaiseItemsAdded([other, mine]));

        cut.WaitForAssertion(() => Assert.Equal("↑ 1 new item", Text(cut.Find(".feed-new-pill"))));
    }

    /// <summary>A scoped address ignores <c>?team=</c>: the Team in the path decides, so an unknown Team stays empty though another Team has legacy rows without a scope.</summary>
    [Fact]
    public async Task ScopedView_IgnoresTeamQuery()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        FeedItem legacy = Post(host, "Nova", "Growth", 1, "GRO-1");
        FeedTestSupport.Exec(host.Feed.DataPath, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"DELETE FROM feed_event_scopes WHERE event_id = {legacy.Id};"));
        await using MudBunitContext ctx = NewContext(host);
        TabPageContext page = OpenFeedTab(ctx, "/teams/Nowhere/feed?team=Growth");

        IRenderedComponent<ContainerFragment> cut = Render(ctx, page: page, scopeTeam: "Nowhere");

        Assert.Empty(CardIds(cut));
        Assert.Empty(cut.FindAll(".feed-team-select"));
    }

    /// <summary>A scoped view reads its own seen mark when it opens, so a global mark above its items does not clear their unseen bar.</summary>
    [Fact]
    public async Task ScopedView_GlobalSeenMark_DoesNotClearUnseenBar()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        _ = PostIn(host, "GRO-1", host.Feed.Scopes.KeyOf("Growth", null));
        _ = host.Feed.Store.Apply([new MarkTabSeenCommand(9999, FeedTestData.Now)]);
        await using MudBunitContext ctx = NewContext(host);

        IRenderedComponent<ContainerFragment> cut = Render(ctx, scopeTeam: "Growth");

        Assert.Single(cut.FindAll(".feed-card-bar"));
    }

    /// <summary>A Team or Project that nothing has keyed by shows the empty state, never every item, and mints no id.</summary>
    [Fact]
    public async Task UnknownScope_ShowsEmptyStateNotEveryItem()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        _ = PostIn(host, "GLO-1", "global");
        await using MudBunitContext teamCtx = NewContext(host);
        await using MudBunitContext projectCtx = NewContext(host);

        IRenderedComponent<ContainerFragment> team = Render(teamCtx, scopeTeam: "Nowhere");
        IRenderedComponent<ContainerFragment> project = Render(projectCtx, scopeTeam: "Nowhere", scopeProject: "Nothing");

        Assert.Empty(CardIds(team));
        Assert.Empty(CardIds(project));
        Assert.Equal("Nothing yet", Text(team.Find(".empty-state-title")));
        Assert.Equal("What Agents do here appears here.", Text(project.Find(".empty-state-text")));
        Assert.Null(host.Feed.Ids.FindTeamId("Nowhere"));
    }

    /// <summary>A Team's Feed marks its own scope seen, under the Team's key, and the global mark is left alone.</summary>
    [Fact]
    public async Task TeamRoute_MarksTeamSeen_NotGlobal()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        string teamKey = host.Feed.Scopes.KeyOf("Growth", null);
        FeedItem newest = PostIn(host, "GRO-1", teamKey);
        FakeTimeProvider clock = new(FeedTestData.Now);
        clock.SetLocalTimeZone(TimeZoneInfo.Utc);
        await using MudBunitContext ctx = NewContext(host, clock);
        _ = Render(ctx, scopeTeam: "Growth");

        clock.Advance(TimeSpan.FromSeconds(3));

        MarkTabSeenCommand mark = Assert.IsType<MarkTabSeenCommand>(Assert.Single(host.Feed.ApplyQueued()));
        Assert.Equal(newest.Id, mark.UpToId);
        Assert.Equal(teamKey, mark.Scope);
    }

    /// <summary>On the global Feed, choosing a Team shows its documents too: they carry no Team in the payload but are stored under the Team's scope.</summary>
    [Fact]
    public async Task TeamSelect_ShowsTeamDocuments()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        FeedItem document = PostIn(
            host,
            "lib/a.md",
            host.Feed.Scopes.KeyOf("Growth", null),
            new DocumentChangedPayload("C:/lib/a.md", "lib", "a.md", "edit", "Fixed a typo"),
            FeedSourceType.DocumentChanged);
        _ = PostIn(host, "PLA-1", host.Feed.Scopes.KeyOf("Platform", null));
        await using MudBunitContext ctx = NewContext(host);

        IRenderedComponent<ContainerFragment> cut = Render(ctx, team: "Growth");

        Assert.Equal([document.Id], CardIds(cut));
    }
}
