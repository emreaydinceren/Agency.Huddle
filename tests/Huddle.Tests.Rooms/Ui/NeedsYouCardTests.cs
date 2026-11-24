using Bunit;
using AngleSharp.Dom;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Components;
using Agency.Huddle.App.Components.NeedsYou;
using Agency.Huddle.App.NeedsYou;
using Agency.Huddle.App.Tabs;
using Agency.Huddle.Tests.Acp.Tools;
using Agency.Huddle.Tests.NeedsYou;
using Agency.Huddle.Tests.Tasks;
using Agency.Huddle.Tests.Ui.Teams;

namespace Agency.Huddle.Tests.Ui;

/// <summary>
/// Pins the sidebar card <see cref="NeedsYouCard"/> after Feed spec 13.4: Rooms only, headed "Rooms waiting on you", linking
/// to the Feed's Needs you category without renaming the Feed Tab, counting Rooms and nothing else, and holding no
/// subscription to the Task source or the spend cap questions.
/// </summary>
public sealed class NeedsYouCardTests
{
    private const string FeedAddress = "/feed?category=needs-you";

    private static NeedsYouTaskSource NewSource(TaskToolHarness harness) =>
        new(harness.Events);

    /// <summary>The heading reads "Rooms waiting on you", the region says the same, and the link goes to the Feed's Needs you category.</summary>
    [Fact]
    public async Task Card_Heading_ReadsRoomsWaitingOnYou_AndLinksToTheFeed()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        using NeedsYouFixture fixture = await NeedsYouFixture.CreateAsync(ct);
        using TaskToolHarness harness = new();
        _ = await NeedsYouTaskTestHost.WaitingRoomAsync(fixture, ct);
        using NeedsYouTaskSource source = NewSource(harness);
        await using MudBunitContext ctx = NeedsYouTaskTestHost.NewContext(fixture, harness, source);

        IRenderedComponent<NeedsYouCard> cut = ctx.Render<NeedsYouCard>();

        IElement link = cut.Find(".needs-you-title a");
        Assert.Equal("Rooms waiting on you", link.TextContent.Trim());
        Assert.Equal(FeedAddress, link.GetAttribute("href"));
        Assert.Equal("Rooms waiting on you", cut.Find(".needs-you-card").GetAttribute("aria-label"));
    }

    /// <summary>The count is the Rooms waiting, with a waiting Task and a pending spend cap question present and not counted.</summary>
    [Fact]
    public async Task Card_Count_IsRoomsOnly_WithATaskAndACapPending()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        using NeedsYouFixture fixture = await NeedsYouFixture.CreateAsync(ct);
        using TaskToolHarness harness = new();
        _ = await NeedsYouTaskTestHost.WaitingRoomAsync(fixture, ct);
        _ = NeedsYouTaskTestHost.SeedWaiting(harness, "PLAT-0001", "Write the reply", NeedsYouTaskTestHost.FirstEntry);
        using NeedsYouTaskSource source = NewSource(harness);
        await using MudBunitContext ctx = NeedsYouTaskTestHost.NewContext(fixture, harness, source);
        using NeedsYouLevelUiRig rig = new(ctx);
        rig.OpenTheTeamQuestion();

        IRenderedComponent<NeedsYouCard> cut = ctx.Render<NeedsYouCard>();

        Assert.Equal("1", cut.Find(".needs-you-count").TextContent.Trim());
        Assert.Empty(cut.FindAll(".needs-you-task-row"));
        Assert.Empty(cut.FindAll(".needs-you-cap-row"));
    }

    /// <summary>A waiting Task alone does not show the card: it is hidden at a count of zero.</summary>
    [Fact]
    public async Task Card_OnlyAWaitingTask_IsHidden()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        using NeedsYouFixture fixture = await NeedsYouFixture.CreateAsync(ct);
        using TaskToolHarness harness = new();
        _ = NeedsYouTaskTestHost.SeedWaiting(harness, "PLAT-0001", "Write the reply", NeedsYouTaskTestHost.FirstEntry);
        using NeedsYouTaskSource source = NewSource(harness);
        await using MudBunitContext ctx = NeedsYouTaskTestHost.NewContext(fixture, harness, source);

        IRenderedComponent<NeedsYouCard> cut = ctx.Render<NeedsYouCard>();

        Assert.True(cut.Find(".needs-you-card").HasAttribute("hidden"));
        Assert.Equal("0", cut.Find(".needs-you-count").TextContent.Trim());
    }

    /// <summary>The card listens to neither the Task source nor the spend cap questions, so a Task event or a cap change repaints nothing here.</summary>
    [Fact]
    public async Task Card_HoldsNoSubscriptionToTheTaskSourceOrTheCaps()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        using NeedsYouFixture fixture = await NeedsYouFixture.CreateAsync(ct);
        using TaskToolHarness harness = new();
        using NeedsYouTaskSource source = NewSource(harness);
        await using MudBunitContext ctx = NeedsYouTaskTestHost.NewContext(fixture, harness, source);
        using NeedsYouLevelUiRig rig = new(ctx);

        IRenderedComponent<NeedsYouCard> cut = ctx.Render<NeedsYouCard>();

        Assert.NotNull(cut.Find(".needs-you-card"));
        Assert.Equal(0, TaskTriggerTestSupport.SubscriberCount(source, nameof(NeedsYouTaskSource.Changed)));
        Assert.Equal(0, TaskTriggerTestSupport.SubscriberCount(rig.Caps, nameof(rig.Caps.Changed)));
    }

    /// <summary>The heading link does not light while the Feed is the page shown: it is a quiet link, not an active one.</summary>
    [Fact]
    public async Task Card_Heading_DoesNotLightWhileTheFeedIsOpen()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        using NeedsYouFixture fixture = await NeedsYouFixture.CreateAsync(ct);
        using TaskToolHarness harness = new();
        _ = await NeedsYouTaskTestHost.WaitingRoomAsync(fixture, ct);
        using NeedsYouTaskSource source = NewSource(harness);
        await using MudBunitContext ctx = NeedsYouTaskTestHost.NewContext(fixture, harness, source);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(FeedAddress);

        IRenderedComponent<NeedsYouCard> cut = ctx.Render<NeedsYouCard>();

        IElement link = cut.Find(".needs-you-title a");
        Assert.DoesNotContain("active", link.ClassList);
        Assert.Contains("nav-tab-link-quiet", link.ClassList);
    }

    /// <summary>Clicking the heading with the Feed Tab open leaves that Tab titled "Feed", not "Needs you".</summary>
    [Fact]
    public async Task Card_HeadingClick_LeavesTheFeedTabTitledFeed()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        using NeedsYouFixture fixture = await NeedsYouFixture.CreateAsync(ct);
        using TaskToolHarness harness = new();
        _ = await NeedsYouTaskTestHost.WaitingRoomAsync(fixture, ct);
        using NeedsYouTaskSource source = NewSource(harness);
        await using MudBunitContext ctx = NeedsYouTaskTestHost.NewContext(fixture, harness, source);
        TabService tabs = ctx.Services.GetRequiredService<TabService>();
        _ = tabs.Open("/feed");
        IRenderedComponent<NeedsYouCard> cut = ctx.Render<NeedsYouCard>();

        await cut.InvokeAsync(() => cut.Find(".needs-you-title a").ClickAsync(new()));

        Tab active = tabs.Active ?? throw new InvalidOperationException("No Tab is active.");
        Assert.Equal("feed", active.Key);
        Assert.Equal("Feed", active.Title);
        Assert.Single(tabs.Tabs);
    }
}
