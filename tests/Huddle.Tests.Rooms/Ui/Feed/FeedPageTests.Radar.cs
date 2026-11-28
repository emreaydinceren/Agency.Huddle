using Agency.Huddle.App.Radar;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;

namespace Agency.Huddle.Tests.Ui;

/// <summary>Worth knowing on the Feed Tab and the Team page's Feed tab: the radar, not Feed items (Feed spec §6.15).</summary>
public sealed partial class FeedPageTests
{
    private static string[] RadarTitles(IRenderedComponent<ContainerFragment> cut, string group) =>
        [.. cut.FindAll($".{group} .radar-title").Select(Text)];

    /// <summary>Coming up lists dated items soonest first with how soon, Heads-up lists the rest newest first, and nothing is drawn as a Feed card.</summary>
    [Fact]
    public async Task WorthKnowing_ListsComingUpThenHeadsUp()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        RadarStore radar = host.Feed.Radar;
        DateOnly today = radar.Today;
        _ = radar.Add("global", null, null, "In three days", null, today.AddDays(3), "Keeper");
        _ = radar.Add("global", null, null, "Older news", null, null, "Keeper");
        _ = radar.Add("global", null, null, "Today's thing", null, today, "Keeper");
        _ = radar.Add("global", null, null, "Newer news", "From the teacher.", null, "Scout");
        _ = host.Feed.PostTaskCreated(1);
        await using MudBunitContext ctx = NewContext(host);

        IRenderedComponent<ContainerFragment> cut = Render(ctx, category: "worth-knowing");

        Assert.Equal(["Today's thing", "In three days"], RadarTitles(cut, "radar-coming-up"));
        Assert.Equal(["Today", "in 3 days"], cut.FindAll(".radar-when-soon").Select(Text));
        Assert.Equal(["Newer news", "Older news"], RadarTitles(cut, "radar-heads-up"));
        Assert.Equal("From the teacher.", Text(cut.Find(".radar-heads-up .radar-detail")));
        Assert.Empty(CardIds(cut));
    }

    /// <summary>All leads with the radar, above its Feed cards; the Agent filter narrows the radar too, and an empty radar says nothing there.</summary>
    [Fact]
    public async Task All_ShowsTheRadarAboveTheFeedItems()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        RadarStore radar = host.Feed.Radar;
        _ = radar.Add("global", null, null, "Parent evening", null, radar.Today.AddDays(1), "Keeper");
        _ = radar.Add("global", null, null, "Tardy slip", null, null, "Scout");
        long cardId = host.Feed.PostTaskCreated(1).Id;
        await using MudBunitContext ctx = NewContext(host);

        IRenderedComponent<ContainerFragment> all = Render(ctx);

        Assert.Equal(["Parent evening"], RadarTitles(all, "radar-coming-up"));
        Assert.Equal(["Tardy slip"], RadarTitles(all, "radar-heads-up"));
        Assert.Equal([cardId], CardIds(all));
        Assert.True(all.Find(".radar-list").CompareDocumentPosition(all.Find("[data-feed-id]")).HasFlag(DocumentPositions.Following));

        await using MudBunitContext scoutCtx = NewContext(host);
        IRenderedComponent<ContainerFragment> scout = Render(scoutCtx, agent: "Scout");
        Assert.Equal(["Tardy slip"], scout.FindAll(".radar-title").Select(Text));

        await using MudBunitContext nobodyCtx = NewContext(host);
        IRenderedComponent<ContainerFragment> nobody = Render(nobodyCtx, agent: "Nobody");
        Assert.Empty(nobody.FindAll(".radar-item"));
        Assert.Empty(nobody.FindAll(".radar-list .empty-state"));
    }

    /// <summary>Dismiss takes an item off the list, and an Agent's update brings it back with its new title.</summary>
    [Fact]
    public async Task WorthKnowing_Dismiss_RemovesTheItem_UntilAnUpdate()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        RadarItem item = host.Feed.Radar.Add("global", null, null, "Tardy slip", null, null, "Keeper");
        await using MudBunitContext ctx = NewContext(host);
        IRenderedComponent<ContainerFragment> cut = Render(ctx, category: "worth-knowing");

        await cut.Find(".radar-dismiss").ClickAsync(new());

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".radar-item")));
        _ = host.Feed.Radar.Update(item.Id, "Second tardy slip", null, null, "Keeper");
        cut.WaitForAssertion(() => Assert.Equal(["Second tardy slip"], RadarTitles(cut, "radar-heads-up")));
    }

    /// <summary>A Team's Feed tab shows the radar items of the Team and its Projects, not another Team's or the Human's own.</summary>
    [Fact]
    public async Task WorthKnowing_TeamTab_ShowsOnlyItsScopes()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        RadarStore radar = host.Feed.Radar;
        _ = radar.Add(host.Feed.Scopes.KeyOf("Growth", null), "Growth", null, "Team item", null, null, "Keeper");
        _ = radar.Add(host.Feed.Scopes.KeyOf("Growth", "Launch"), "Growth", "Launch", "Project item", null, null, "Keeper");
        _ = radar.Add(host.Feed.Scopes.KeyOf("Platform", null), "Platform", null, "Other team", null, null, "Keeper");
        _ = radar.Add("global", null, null, "Mine", null, null, "Keeper");
        await using MudBunitContext ctx = NewContext(host);

        IRenderedComponent<ContainerFragment> cut = Render(ctx, category: "worth-knowing", scopeTeam: "Growth");

        Assert.Equal(["Project item", "Team item"], RadarTitles(cut, "radar-heads-up"));
        IElement project = cut.Find(".radar-item");
        Assert.Equal("from Keeper", Text(Part(project, ".radar-meta .feed-meta-context")));
        Assert.Equal("Growth", Text(Part(project, ".radar-meta .feed-team-chip .feed-team-name")));
        Assert.Equal("Launch", Text(Part(project, ".radar-meta .radar-project")));
        Assert.Equal("now", Text(Part(project, ".feed-card-side .feed-card-age")));
        Assert.Empty(cut.FindAll(".radar-item")[1].QuerySelectorAll(".radar-project"));
    }

    /// <summary>
    /// A radar item wears the Feed card's shell: the filing Agent's avatar with a kind badge, the title as the summary, the detail and
    /// the meta line in the card's caption, and the age over the cross in the corner. Only a dated item carries the day pill.
    /// </summary>
    [Fact]
    public async Task WorthKnowing_DrawsEachItemAsAFeedCard()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        RadarStore radar = host.Feed.Radar;
        _ = radar.Add("global", null, null, "Parent evening", "Bring the form.", radar.Today.AddDays(1), "Keeper");
        _ = radar.Add("global", null, null, "Tardy slip", null, null, "Scout");
        await using MudBunitContext ctx = NewContext(host);

        IRenderedComponent<ContainerFragment> cut = Render(ctx, category: "worth-knowing");

        IElement dated = cut.Find(".radar-coming-up .feed-card.feed-kind-radar.radar-item");
        Assert.Equal("Show Keeper's profile", Part(dated, ".feed-card-top > .feed-card-avatar .profile-avatar-button").GetAttribute("aria-label"));
        Assert.Single(dated.QuerySelectorAll(".feed-card-avatar .profile-avatar-button .mud-avatar"));
        Assert.Equal("date", Part(dated, ".feed-card-avatar .feed-card-badge").GetAttribute("data-badge"));
        Assert.Equal("Parent evening", Text(Part(dated, ".feed-card-top > .feed-card-main > .feed-card-summary > .feed-card-actor.radar-title")));
        Assert.Equal("Bring the form.", Text(Part(dated, ".feed-card-main > .feed-card-meta.radar-detail")));
        Assert.Equal("Tomorrow", Text(Part(dated, ".feed-card-main > .feed-card-pills > .feed-pill.feed-pill-assigned .radar-when-soon")));
        IElement age = Part(dated, ".feed-card-top > .feed-card-side > :first-child");
        Assert.Equal("feed-card-age", age.ClassName);
        Assert.Equal("now", Text(age));
        Assert.Equal("Tue, Oct 20, 2026 12:00", age.GetAttribute("title"));
        Assert.Equal("Dismiss", Text(Part(dated, ".feed-card-main > .feed-card-buttons > .feed-btn.radar-dismiss.mud-button-outlined")));
        Assert.Empty(dated.QuerySelectorAll(".feed-card-side .radar-dismiss"));

        IElement headsUp = cut.Find(".radar-heads-up .feed-card.radar-item");
        Assert.Equal("Show Scout's profile", Part(headsUp, ".feed-card-avatar .profile-avatar-button").GetAttribute("aria-label"));
        Assert.Equal("heads-up", Part(headsUp, ".feed-card-avatar .feed-card-badge").GetAttribute("data-badge"));
        Assert.Empty(headsUp.QuerySelectorAll(".feed-pill"));
        Assert.Empty(headsUp.QuerySelectorAll(".radar-detail"));
    }

    /// <summary>The one element of a card that a selector names; the test fails when there is none, or more than one.</summary>
    private static IElement Part(IElement card, string selector) => Assert.Single(card.QuerySelectorAll(selector));
}
