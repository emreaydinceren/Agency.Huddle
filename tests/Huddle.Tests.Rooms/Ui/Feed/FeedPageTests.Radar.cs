using Agency.Huddle.App.Radar;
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
        Assert.Equal("Growth · Launch · from Keeper · now", Text(cut.Find(".radar-meta")));
    }
}
