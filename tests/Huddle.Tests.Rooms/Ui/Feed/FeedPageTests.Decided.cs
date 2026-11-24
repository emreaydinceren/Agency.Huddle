using Agency.Huddle.App.Components.Shared;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.App.Tasks.HumanGate;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using ReasonDialog = Agency.Huddle.App.Components.Tasks.ReasonDialog;

namespace Agency.Huddle.Tests.Ui;

/// <summary>In the Needs you view a card the Human decided stays where it is, expanded and redrawn as resolved, until the list is loaded again (Feed spec 6.9).</summary>
public sealed partial class FeedPageTests
{
    private const string FocusCall = "Blazor._internal.domWrapper.focus";
    private const string AskId = "GRO-9";

    /// <summary>Holds the Feed page with a Category the test can change, as the Tab's address does.</summary>
    private sealed class CategoryHost : ComponentBase
    {
        private string? category = "needs-you";

        /// <summary>Gives the page another Category.</summary>
        /// <param name="next">The wire name, or <see langword="null"/> for All.</param>
        public void Choose(string? next)
        {
            this.category = next;
            this.StateHasChanged();
        }

        /// <inheritdoc />
        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenComponent<Agency.Huddle.App.Components.Pages.FeedPage>(0);
            builder.AddAttribute(1, nameof(Agency.Huddle.App.Components.Pages.FeedPage.Category), this.category);
            builder.CloseComponent();
        }
    }

    private static FeedItem PostGatedAsk(FeedCardHost host, int minutesAgo = 0)
    {
        _ = host.SeedTask(AskId, TaskState.NeedsYou, gated: true);
        return host.Post(FeedSourceType.TaskNeedsYou, AskId, new TaskNeedsYouPayload(AskId, "Draft the pricing page", "Growth", 1, 2), notify: true, minutesAgo: minutesAgo);
    }

    private static string CardSelector(FeedItem item) => $"[data-feed-id='{item.Id}']";

    private static int KeptFocusCalls(MudBunitContext ctx) =>
        ctx.JSInterop.Invocations.Count(static call => string.Equals(call.Identifier, FocusCall, StringComparison.Ordinal) && call.Arguments.Count == 2 && call.Arguments[1] is true);

    private static async Task ExpandAsync(IRenderedComponent<ContainerFragment> cut, FeedItem item)
    {
        await cut.InvokeAsync(() => cut.Find($"{CardSelector(item)} button[aria-label='Show details']").ClickAsync(new MouseEventArgs()));
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll($"{CardSelector(item)}.feed-card-expanded")));
    }

    private static IElement DecisionButton(IRenderedComponent<ContainerFragment> cut, string text) =>
        cut.Find(".task-decision-card").QuerySelectorAll("button").First(b => string.Equals(b.TextContent.Trim(), text, StringComparison.Ordinal));

    private static IElement DialogButton(IRenderedComponent<ContainerFragment> cut, string text) =>
        cut.Find(".mud-dialog").QuerySelectorAll("button").First(b => string.Equals(b.TextContent.Trim(), text, StringComparison.Ordinal));

    private static async Task DecideAsync(IRenderedComponent<ContainerFragment> cut, TaskDecision decision)
    {
        switch (decision)
        {
            case TaskDecision.Accept:
                await cut.InvokeAsync(() => DecisionButton(cut, "Accept").ClickAsync(new MouseEventArgs()));
                break;
            case TaskDecision.RequestChanges:
                await cut.InvokeAsync(() => DecisionButton(cut, "Request changes").ClickAsync(new MouseEventArgs()));
                await ConfirmReasonAsync(cut, "Request changes", "Cite the second source");
                break;
            default:
                await cut.InvokeAsync(() => cut.Find("button[aria-label='More decisions']").ClickAsync(new MouseEventArgs()));
                cut.WaitForAssertion(() => Assert.Single(cut.FindAll("div.mud-menu-item"), e => string.Equals(e.TextContent.Trim(), "Decline", StringComparison.Ordinal)));
                await cut.InvokeAsync(() => cut.FindAll("div.mud-menu-item").First(e => string.Equals(e.TextContent.Trim(), "Decline", StringComparison.Ordinal)).ClickAsync(new MouseEventArgs()));
                await ConfirmReasonAsync(cut, "Decline", "Out of scope");
                break;
        }

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".task-decision-card")), TimeSpan.FromSeconds(5));
    }

    private static async Task ConfirmReasonAsync(IRenderedComponent<ContainerFragment> cut, string confirm, string note)
    {
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindComponents<ReasonDialog>()));
        MudTextField<string> field = cut.FindComponent<MudTextField<string>>().Instance;
        await cut.InvokeAsync(() => field.ValueChanged.InvokeAsync(note));
        cut.WaitForAssertion(() => Assert.False(DialogButton(cut, confirm).HasAttribute("disabled")));
        await cut.InvokeAsync(() => DialogButton(cut, confirm).ClickAsync(new MouseEventArgs()));
    }

    private static async Task ResolveAndRefreshAsync(FeedCardHost host, IRenderedComponent<ContainerFragment> cut, FeedItem item)
    {
        host.Feed.Resolve(item);
        await cut.InvokeAsync(() => host.Feed.Events.RaiseItemsChanged());
    }

    /// <summary>
    /// The Human presses Accept in the expanded card, then the ask resolves and the Feed reports the change: the card is still there with the
    /// same id, expanded and resolved with its result line and a Done pill, focus moved once, the other cards untouched and the count down by one.
    /// </summary>
    [Fact]
    public async Task Accept_InNeedsYou_KeepsTheCardExpandedAndResolved()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.CompleteProof();
        FeedItem ask = PostGatedAsk(host);
        _ = host.Feed.PostNeedsYou(1);
        await using MudBunitContext ctx = NewContext(host);
        IRenderedComponent<ContainerFragment> cut = Render(ctx, category: "needs-you");
        long[] before = CardIds(cut);
        await ExpandAsync(cut, ask);
        Assert.Equal("Needs you 2", Segments(cut)[1]);
        int focusBefore = KeptFocusCalls(ctx);

        await DecideAsync(cut, TaskDecision.Accept);
        await ResolveAndRefreshAsync(host, cut, ask);

        cut.WaitForAssertion(() => Assert.Equal("Needs you 1", Segments(cut)[1]));
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll($"{CardSelector(ask)}.feed-card-expanded.feed-card-resolved")));
        Assert.Equal(before, CardIds(cut));
        Assert.Equal("You accepted this today 12:00.", Text(cut.Find($"{CardSelector(ask)} .feed-card-decision .feed-card-result")));
        Assert.Single(cut.FindAll($"{CardSelector(ask)} .feed-pill-done"));
        Assert.Empty(cut.FindAll(".task-decision-card"));
        Assert.Single(cut.FindAll(".feed-card-resolved"));
        Assert.Equal(focusBefore + 1, KeptFocusCalls(ctx));
    }

    /// <summary>Request changes and Decline keep the card the same way, with no result line.</summary>
    /// <param name="decision">The decision made.</param>
    [Theory]
    [InlineData(TaskDecision.RequestChanges)]
    [InlineData(TaskDecision.Decline)]
    public async Task OtherDecisions_InNeedsYou_KeepTheCardWithoutAResultLine(TaskDecision decision)
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.CompleteProof();
        FeedItem ask = PostGatedAsk(host);
        _ = host.Feed.PostNeedsYou(1);
        await using MudBunitContext ctx = NewContext(host);
        IRenderedComponent<ContainerFragment> cut = Render(ctx, category: "needs-you");
        long[] before = CardIds(cut);
        await ExpandAsync(cut, ask);

        await DecideAsync(cut, decision);
        await ResolveAndRefreshAsync(host, cut, ask);

        cut.WaitForAssertion(() => Assert.Equal("Needs you 1", Segments(cut)[1]));
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll($"{CardSelector(ask)}.feed-card-expanded.feed-card-resolved")));
        Assert.Equal(before, CardIds(cut));
        Assert.Empty(cut.FindAll(".feed-card-result"));
        Assert.Single(cut.FindAll($"{CardSelector(ask)} .feed-pill-done"));
        Assert.Single(cut.FindAll(".feed-card-resolved"));
    }

    /// <summary>A kept card stays through a second change report and after it is collapsed and opened again.</summary>
    [Fact]
    public async Task KeptCard_StaysThroughAnotherChange_AndACollapse()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.CompleteProof();
        FeedItem ask = PostGatedAsk(host);
        _ = host.Feed.PostNeedsYou(1);
        await using MudBunitContext ctx = NewContext(host);
        IRenderedComponent<ContainerFragment> cut = Render(ctx, category: "needs-you");
        await ExpandAsync(cut, ask);
        await DecideAsync(cut, TaskDecision.Accept);
        await ResolveAndRefreshAsync(host, cut, ask);
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll($"{CardSelector(ask)}.feed-card-resolved")));

        await cut.InvokeAsync(() => host.Feed.Events.RaiseItemsChanged());
        await cut.InvokeAsync(() => cut.Find($"{CardSelector(ask)} button[aria-label='Show details']").ClickAsync(new MouseEventArgs()));
        await cut.InvokeAsync(() => host.Feed.Events.RaiseItemsChanged());

        Assert.Single(cut.FindAll($"{CardSelector(ask)}.feed-card-resolved"));
        Assert.Empty(cut.FindAll($"{CardSelector(ask)}.feed-card-expanded"));
        await ExpandAsync(cut, ask);
        Assert.Equal("You accepted this today 12:00.", Text(cut.Find($"{CardSelector(ask)} .feed-card-result")));
    }

    /// <summary>The kept card is gone once the filter changes and Needs you is chosen again, because the list is loaded afresh.</summary>
    [Fact]
    public async Task KeptCard_IsGone_AfterTheFilterChangesAndComesBack()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.CompleteProof();
        FeedItem ask = PostGatedAsk(host);
        _ = host.Feed.PostNeedsYou(1);
        await using MudBunitContext ctx = NewContext(host);
        IRenderedComponent<ContainerFragment> cut = ctx.RenderWithPopovers(builder =>
        {
            builder.OpenComponent<CategoryHost>(0);
            builder.CloseComponent();
        });
        CategoryHost filter = cut.FindComponent<CategoryHost>().Instance;
        await ExpandAsync(cut, ask);
        await DecideAsync(cut, TaskDecision.Accept);
        await ResolveAndRefreshAsync(host, cut, ask);
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll($"{CardSelector(ask)}.feed-card-resolved")));

        await cut.InvokeAsync(() => filter.Choose(null));
        Assert.Equal("All", Text(cut.Find(".segmented-active-item")));
        Assert.Contains(ask.Id, CardIds(cut));
        await cut.InvokeAsync(() => filter.Choose("needs-you"));

        Assert.DoesNotContain(ask.Id, CardIds(cut));
        Assert.Single(CardIds(cut));
    }

    /// <summary>The only row of the list, once decided, stays and the empty state does not appear.</summary>
    [Fact]
    public async Task KeptCard_AsTheOnlyRow_ShowsNoEmptyState()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.CompleteProof();
        FeedItem ask = PostGatedAsk(host);
        await using MudBunitContext ctx = NewContext(host);
        IRenderedComponent<ContainerFragment> cut = Render(ctx, category: "needs-you");
        await ExpandAsync(cut, ask);

        await DecideAsync(cut, TaskDecision.Accept);
        await ResolveAndRefreshAsync(host, cut, ask);

        cut.WaitForAssertion(() => Assert.Equal("Needs you 0", Segments(cut)[1]));
        Assert.Single(cut.FindAll($"{CardSelector(ask)}.feed-card-resolved"));
        Assert.Empty(cut.FindAll(".empty-state"));
    }

    /// <summary>A row that arrived live, drawn by the list itself, is kept the same way when the Human decides it.</summary>
    [Fact]
    public async Task KeptCard_ThatArrivedLive_Stays()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.CompleteProof();
        _ = host.Feed.PostNeedsYou(1);
        await using MudBunitContext ctx = NewContext(host);
        ctx.Module(JsModule.Feed).Setup<bool>("isScrolled", _ => true).SetResult(false);
        IRenderedComponent<ContainerFragment> cut = Render(ctx, category: "needs-you");
        FeedItem ask = PostGatedAsk(host);
        await cut.InvokeAsync(() => host.Feed.Events.RaiseItemsAdded([ask]));
        cut.WaitForAssertion(() => Assert.Contains(ask.Id, CardIds(cut)));
        await ExpandAsync(cut, ask);

        await DecideAsync(cut, TaskDecision.Accept);
        await ResolveAndRefreshAsync(host, cut, ask);

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll($"{CardSelector(ask)}.feed-card-expanded.feed-card-resolved")));
        Assert.Equal("You accepted this today 12:00.", Text(cut.Find($"{CardSelector(ask)} .feed-card-result")));
        await cut.InvokeAsync(() => host.Feed.Events.RaiseItemsChanged());
        Assert.Contains(ask.Id, CardIds(cut));
    }

    /// <summary>A row resolved somewhere else still leaves by itself while another card is kept.</summary>
    [Fact]
    public async Task RowResolvedElsewhere_StillLeaves_WhileAnotherIsKept()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.CompleteProof();
        FeedItem ask = PostGatedAsk(host);
        FeedItem elsewhere = host.Feed.PostNeedsYou(1);
        await using MudBunitContext ctx = NewContext(host);
        IRenderedComponent<ContainerFragment> cut = Render(ctx, category: "needs-you");
        await ExpandAsync(cut, ask);
        await DecideAsync(cut, TaskDecision.Accept);

        host.Feed.Resolve(elsewhere);
        await ResolveAndRefreshAsync(host, cut, ask);

        cut.WaitForAssertion(() => Assert.Equal([ask.Id], CardIds(cut)));
        Assert.Single(cut.FindAll(".feed-card-resolved"));
    }
}
