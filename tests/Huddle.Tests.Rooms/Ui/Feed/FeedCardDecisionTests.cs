using System.Reflection;
using Agency.Huddle.App.Components.Feed;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.App.Tasks.HumanGate;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Tasks;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using ReasonDialog = Agency.Huddle.App.Components.Tasks.ReasonDialog;

namespace Agency.Huddle.Tests.Ui;

/// <summary>
/// Renders <see cref="FeedCard"/> expanded and pins what Feed spec §13.3 adds: the decision block of a waiting Task, the spend cap block, a notice's
/// Dismiss, the one primary button, the fresh data and the subscriptions behind it, and <see cref="FeedList"/> not grouping when told not to.
/// </summary>
public sealed class FeedCardDecisionTests
{
    private const string Conflict = "This Task changed while you were reading it.";
    private static readonly DateTimeOffset Now = FeedTestData.Now;

    private static string Words(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static FeedItem AskItem(string id = "GRO-1", bool resolved = false) =>
        FeedTestData.Item(
            FeedSourceType.TaskNeedsYou,
            new TaskNeedsYouPayload(id, "Draft the pricing page", "Growth", 1, 2),
            notify: true,
            at: Now.AddMinutes(-20),
            resolved: resolved ? Now.AddMinutes(-5) : null) with { TargetKey = id };

    private static FeedItem CapItem(string scope = NeedsYouCaps.GlobalKey, bool resolved = false) =>
        FeedTestData.Item(
            FeedSourceType.SpendCapReached,
            new SpendCapReachedPayload(scope, null, 5m, "Huddle has spent 5.00 USD running inside the Team, its cap. Let it spend another 5.00 USD?"),
            notify: true,
            at: Now.AddMinutes(-10),
            resolved: resolved ? Now.AddMinutes(-5) : null,
            actor: FeedActor.Huddle) with { TargetKey = scope };

    private static FeedPayload NoticePayload(FeedSourceType type) => type switch
    {
        FeedSourceType.JobGaveUp => new JobGaveUpPayload("job-1", "Weekly review", "It failed three times", null),
        FeedSourceType.SecondBrainOverCap => new SecondBrainOverCapPayload("C:/Brain", "The Second Brain is over its cap"),
        FeedSourceType.TeamRenameStuck => new TeamRenameStuckPayload("Growth", "The rename is stuck"),
        _ => new BuiltinAgentUpdatePayload("Nova", "A newer Nova is available"),
    };

    /// <summary>Renders the card; only the first render in a context may ask for <paramref name="dialogs"/>, because the providers can be present once.</summary>
    private static IRenderedComponent<ContainerFragment> Render(MudBunitContext ctx, FeedItem item, bool expanded = true, bool dialogs = false, bool inNeedsYou = false) =>
        Render(ctx, new FeedGroup([item]), expanded, dialogs, inNeedsYou);

    private static IRenderedComponent<ContainerFragment> Render(MudBunitContext ctx, FeedGroup group, bool expanded = true, bool dialogs = false, bool inNeedsYou = false)
    {
        RenderFragment content = builder =>
        {
            builder.OpenComponent<FeedCard>(0);
            builder.AddComponentParameter(1, nameof(FeedCard.Group), group);
            builder.AddComponentParameter(2, nameof(FeedCard.Expanded), expanded);
            builder.AddComponentParameter(3, nameof(FeedCard.InNeedsYou), inNeedsYou);
            builder.CloseComponent();
        };
        return dialogs ? ctx.RenderWithPopovers(content) : ctx.Render(content);
    }

    private static void AssertBlock(IRenderedComponent<ContainerFragment> cut) =>
        Assert.Single(cut.FindAll(".feed-card-decision .task-decision-card"));

    private static int Subscribers(object source)
    {
        FieldInfo field = source.GetType().GetField("Changed", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("The Changed event has no backing field.");
        return field.GetValue(source) is Delegate handlers ? handlers.GetInvocationList().Length : 0;
    }

    private static IElement CardButton(IRenderedComponent<ContainerFragment> cut, string text) =>
        cut.Find(".task-decision-card").QuerySelectorAll("button").First(b => string.Equals(b.TextContent.Trim(), text, StringComparison.Ordinal));

    private static IElement DialogButton(IRenderedComponent<ContainerFragment> cut, string text) =>
        cut.Find(".mud-dialog").QuerySelectorAll("button").First(b => string.Equals(b.TextContent.Trim(), text, StringComparison.Ordinal));

    private static Task Press(IRenderedComponent<ContainerFragment> cut, string text) =>
        cut.InvokeAsync(() => CardButton(cut, text).ClickAsync(new MouseEventArgs()));

    private static async Task AnswerReasonAsync(IRenderedComponent<ContainerFragment> cut, string confirm, string note)
    {
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindComponents<ReasonDialog>()));
        MudTextField<string> field = cut.FindComponent<MudTextField<string>>().Instance;
        await cut.InvokeAsync(() => field.ValueChanged.InvokeAsync(note));
        cut.WaitForAssertion(() => Assert.False(DialogButton(cut, confirm).HasAttribute("disabled")));
        await cut.InvokeAsync(() => DialogButton(cut, confirm).ClickAsync(new MouseEventArgs()));
    }

    private static TaskActor Human(FeedCardHost host) => TaskActors.Human(host.Tasks.Options.Value);

    private static void WaitForBlockToLeave(IRenderedComponent<ContainerFragment> cut) =>
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".task-decision-card")), TimeSpan.FromSeconds(5));

    /// <summary>A waiting Task's unresolved item draws the decision card between the preview and "In the Feed", inside one wrapper.</summary>
    [Fact]
    public async Task Block_WaitingTask_IsDrawnBetweenPreviewAndRelated()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        _ = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        _ = host.Post(FeedSourceType.TaskCreated, "GRO-1", new TaskCreatedPayload("GRO-1", "Draft the pricing page", "Growth", null), minutesAgo: 30);
        await using MudBunitContext ctx = host.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem() with { Id = 99 });

        AssertBlock(cut);
        string markup = cut.Markup;
        int preview = markup.IndexOf("feed-preview-title", StringComparison.Ordinal);
        int block = markup.IndexOf("feed-card-decision", StringComparison.Ordinal);
        int related = markup.IndexOf("feed-related", StringComparison.Ordinal);
        Assert.True(preview >= 0 && preview < block && block < related);
    }

    /// <summary>
    /// No block for a resolved item, a Task in progress, an ungated Task, an accepted one, a closed one, an Activity item, a deleted Task or a collapsed
    /// card. Each of these is true today, so this test is green on arrival and is kept for the mutation proof.
    /// </summary>
    [Fact]
    public async Task Block_NotDrawn_WhenTheTaskDoesNotWaitOrTheItemIsNotAnOpenAsk()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        _ = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        _ = host.SeedTask("GRO-2", TaskState.InProgress, gated: true);
        _ = host.SeedTask("GRO-3", TaskState.NeedsYou, gated: false);
        TaskItem accepted = TestTasks.Make(id: "GRO-4", title: "Draft the pricing page", status: TaskState.NeedsYou, assignee: "Nova", description: "Body", location: new TaskLocation("Growth", null, false)) with { HumanGate = true };
        string hash = ContentFingerprint.Of(accepted.Title, accepted.Action, accepted.Description);
        _ = host.Tasks.SeedOnDisk(accepted with { ChangeLog = [TestTasks.Entry("2026-10-19T09:00:00Z", "Nova", "status: In Progress → Needs You"), TestTasks.Entry("2026-10-19T10:00:00Z", "You", "accepted " + hash)] });
        _ = host.Tasks.SeedOnDisk(TestTasks.Make(id: "GRO-5", title: "Draft the pricing page", status: TaskState.NeedsYou, assignee: "Nova", description: "Body", location: new TaskLocation("Growth", null, true)) with { HumanGate = true });
        await using MudBunitContext ctx = host.NewContext();

        IRenderedComponent<ContainerFragment>[] none =
        [
            Render(ctx, AskItem(resolved: true)),
            Render(ctx, AskItem("GRO-2")),
            Render(ctx, AskItem("GRO-3")),
            Render(ctx, AskItem("GRO-4")),
            Render(ctx, AskItem("GRO-5")),
            Render(ctx, FeedTestData.Item(FeedSourceType.TaskCreated, new TaskCreatedPayload("GRO-1", "T", "Growth", null)) with { TargetKey = "GRO-1" }),
            Render(ctx, AskItem("GRO-404")),
            Render(ctx, AskItem(), expanded: false),
        ];

        Assert.All(none, cut => Assert.Empty(cut.FindAll(".task-decision-card")));
    }

    /// <summary>Accept saves through <c>TaskService.Decide</c> with the card's own version, and the block leaves because the Task no longer waits.</summary>
    [Fact]
    public async Task Accept_SavesThroughDecide_AndTheBlockLeaves()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.CompleteProof();
        TaskItem task = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem());
        AssertBlock(cut);

        await Press(cut, "Accept");

        cut.WaitForAssertion(() => Assert.Equal(TaskState.Done, host.Tasks.Store.Get(task.Id)?.Status), TimeSpan.FromSeconds(5));
        WaitForBlockToLeave(cut);
    }

    /// <summary>Request changes asks for a reason, saves through <c>Decide</c> with it, sends the Task back In Progress and the block leaves.</summary>
    [Fact]
    public async Task RequestChanges_SavesThroughDecide_AndTheBlockLeaves()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        TaskItem task = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem(), dialogs: true);
        AssertBlock(cut);

        await Press(cut, "Request changes");
        await AnswerReasonAsync(cut, "Request changes", "Cite the second source");

        cut.WaitForAssertion(() => Assert.Equal(TaskState.InProgress, host.Tasks.Store.Get(task.Id)?.Status), TimeSpan.FromSeconds(5));
        Assert.Contains(host.Tasks.Store.Get(task.Id)?.ChangeLog ?? [], e => string.Equals(e.Summary, "changes requested: Cite the second source", StringComparison.Ordinal)); // contains-ok: a Change log entry found by exact summary.
        WaitForBlockToLeave(cut);
    }

    /// <summary>Decline, from the overflow menu, asks for a reason, saves through <c>Decide</c> with it, the Task is Rejected and the block leaves.</summary>
    [Fact]
    public async Task Decline_SavesThroughDecide_AndTheBlockLeaves()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        TaskItem task = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem(), dialogs: true);
        AssertBlock(cut);

        await cut.InvokeAsync(() => cut.Find("button[aria-label='More decisions']").ClickAsync(new MouseEventArgs()));
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("div.mud-menu-item"), e => string.Equals(e.TextContent.Trim(), "Decline", StringComparison.Ordinal)));
        await cut.InvokeAsync(() => cut.FindAll("div.mud-menu-item").First(e => string.Equals(e.TextContent.Trim(), "Decline", StringComparison.Ordinal)).ClickAsync(new MouseEventArgs()));
        await AnswerReasonAsync(cut, "Decline", "Out of scope");

        cut.WaitForAssertion(() => Assert.Equal(TaskState.Rejected, host.Tasks.Store.Get(task.Id)?.Status), TimeSpan.FromSeconds(5));
        WaitForBlockToLeave(cut);
    }

    /// <summary>
    /// A Task edited behind the card (the source stops forwarding events, so the edit has not reached it) is refused: the conflict message shows,
    /// survives the card re-reading the Task, the preview shows the new title, and the next Accept uses the new version and saves.
    /// </summary>
    [Fact]
    public async Task Accept_TaskChangedUnderTheCard_IsRefused_ThenTheNextPressUsesTheNewVersion()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.CompleteProof();
        TaskItem task = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem());
        AssertBlock(cut);
        host.TaskSource.Dispose();
        TaskResult edit = host.Tasks.Service.Update(task.Id, new TaskPatch { Title = "Renamed behind the card" }, null, Human(host));
        Assert.IsType<TaskResult.Saved>(edit);

        await Press(cut, "Accept");

        cut.WaitForAssertion(() => Assert.Equal("Renamed behind the card", Words(cut.Find(".feed-preview-title").TextContent)), TimeSpan.FromSeconds(5));
        Assert.Equal(Conflict, cut.Find(".task-decision-message").TextContent.Trim());
        Assert.Equal(TaskState.NeedsYou, host.Tasks.Store.Get(task.Id)?.Status);
        await Press(cut, "Accept");
        cut.WaitForAssertion(() => Assert.Equal(TaskState.Done, host.Tasks.Store.Get(task.Id)?.Status), TimeSpan.FromSeconds(5));
    }

    /// <summary>A decision made elsewhere removes the block without a press.</summary>
    [Fact]
    public async Task Block_TaskDecidedElsewhere_LeavesWithoutAPress()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        TaskItem task = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem());
        AssertBlock(cut);

        TaskResult result = host.Tasks.Service.Decide(task.Id, TaskDecision.RequestChanges, "redo", task.Version, Human(host));

        Assert.IsType<TaskResult.Saved>(result);
        WaitForBlockToLeave(cut);
    }

    /// <summary>A Task whose Proof completes while the card is open unlocks Accept: the card reads the Proof again on each change.</summary>
    [Fact]
    public async Task Accept_ProofCompletesWhileExpanded_Unlocks()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        _ = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem());
        AssertBlock(cut);
        Assert.True(CardButton(cut, "Accept").HasAttribute("disabled"));

        host.CompleteProof();
        host.Tasks.Events.RaiseTasksReloaded();

        cut.WaitForAssertion(() => Assert.False(CardButton(cut, "Accept").HasAttribute("disabled")), TimeSpan.FromSeconds(5));
    }

    /// <summary>The preview shows the re-read Task too: a rename made through the service shows in the open card.</summary>
    [Fact]
    public async Task Preview_TaskChanged_ShowsTheReReadTask()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        TaskItem task = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem());
        AssertBlock(cut);

        _ = host.Tasks.Service.Update(task.Id, new TaskPatch { Title = "Renamed through the service" }, null, Human(host));

        cut.WaitForAssertion(() => Assert.Equal("Renamed through the service", Words(cut.Find(".feed-preview-title").TextContent)), TimeSpan.FromSeconds(5));
        AssertBlock(cut);
    }

    private const string AcceptSentence = "Accepting marks it Done; nothing is sent or published.";

    private static int Occurrences(string text, string part) =>
        (Words(text).Length - Words(text).Replace(part, string.Empty, StringComparison.Ordinal).Length) / part.Length;

    /// <summary>
    /// While the decision block is drawn the preview leaves its gate sentence to the block, so the sentence is in the card once, inside the block.
    /// When the Task is decided elsewhere the block leaves and the preview's sentence is back.
    /// </summary>
    [Fact]
    public async Task Preview_GateSentence_IsLeftToTheBlockWhileItIsDrawn_AndReturnsWhenItLeaves()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        TaskItem task = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem());
        AssertBlock(cut);

        Assert.Empty(cut.FindAll(".feed-preview-footer"));
        Assert.Equal(1, Occurrences(cut.Find(".feed-card").TextContent, AcceptSentence));
        Assert.Equal(1, Occurrences(cut.Find(".task-decision-card").TextContent, AcceptSentence));

        TaskResult result = host.Tasks.Service.Decide(task.Id, TaskDecision.RequestChanges, "redo", task.Version, Human(host));

        Assert.IsType<TaskResult.Saved>(result);
        WaitForBlockToLeave(cut);
        cut.WaitForAssertion(() => Assert.Equal("1 of 2 Proof items are in. " + AcceptSentence, Words(cut.Find(".feed-preview-footer").TextContent)), TimeSpan.FromSeconds(5));
    }

    /// <summary>The Helper's line stays in the preview while the decision block is drawn.</summary>
    [Fact]
    public async Task Preview_HelperLine_StaysWhileTheBlockIsDrawn()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        _ = host.Tasks.SeedOnDisk(TestTasks.Make(
            id: "GRO-1",
            title: "Draft the pricing page",
            status: TaskState.NeedsYou,
            assignee: "Nova",
            location: new TaskLocation("Growth", null, false),
            changeLog: [TestTasks.Entry("2026-10-20T11:00:00Z", "Scripted (Helper)", "human gate on (reason: Sends a document outside the Team)")]) with { HumanGate = true });
        await using MudBunitContext ctx = host.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem());

        AssertBlock(cut);
        Assert.Equal(
            "Turned on by the Scripted Helper: Sends a document outside the Team. If you turn it off, the Helper won't ask about this Task again.",
            Words(cut.Find(".feed-preview-helper-line").TextContent));
        Assert.Single(cut.FindAll(".feed-preview-footer"));
    }

    /// <summary>The cap block is drawn while the question is pending. With nothing pending for its scope, or once resolved, nothing is drawn.</summary>
    [Fact]
    public async Task CapBlock_DrawnOnlyWhilePending()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.AskCap();
        await using MudBunitContext ctx = host.NewContext();

        IRenderedComponent<ContainerFragment> pending = Render(ctx, CapItem());
        IRenderedComponent<ContainerFragment> otherScope = Render(ctx, CapItem("team:other"));
        IRenderedComponent<ContainerFragment> resolved = Render(ctx, CapItem(resolved: true));

        Assert.Single(pending.FindAll(".feed-card-decision .needs-you-cap-ask"));
        Assert.Empty(otherScope.FindAll(".needs-you-cap-ask"));
        Assert.Empty(resolved.FindAll(".needs-you-cap-ask"));
    }

    /// <summary>Yes on the cap block answers <c>NeedsYouCaps</c>: one more cap is allowed, nothing is pending and the block leaves.</summary>
    [Fact]
    public async Task CapBlock_Grant_AnswersTheCaps_AndLeaves()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.AskCap();
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, CapItem());
        Assert.Single(cut.FindAll(".feed-card-decision .needs-you-cap-ask"));

        await cut.InvokeAsync(() => cut.Find(".needs-you-cap-grant").ClickAsync(new MouseEventArgs()));

        Assert.Empty(host.Caps.Pending);
        Assert.Equal(10m, host.CapStore.Get(NeedsYouCaps.GlobalKey)?.Allowance);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".needs-you-cap-ask")));
    }

    /// <summary>No on the cap block answers <c>NeedsYouCaps</c>: the scope stays declined, nothing is pending and the block leaves.</summary>
    [Fact]
    public async Task CapBlock_Decline_AnswersTheCaps_AndLeaves()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.AskCap();
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, CapItem());
        Assert.Single(cut.FindAll(".feed-card-decision .needs-you-cap-ask"));

        await cut.InvokeAsync(() => cut.Find(".needs-you-cap-decline").ClickAsync(new MouseEventArgs()));

        Assert.Empty(host.Caps.Pending);
        Assert.True(host.CapStore.Get(NeedsYouCaps.GlobalKey)?.Declined);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".needs-you-cap-ask")));
    }

    /// <summary>A question answered elsewhere removes the cap block without a press.</summary>
    [Fact]
    public async Task CapBlock_AnsweredElsewhere_Leaves()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.AskCap();
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, CapItem());
        Assert.Single(cut.FindAll(".feed-card-decision .needs-you-cap-ask"));

        Assert.True(host.Caps.Grant(NeedsYouCaps.GlobalKey));

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".needs-you-cap-ask")), TimeSpan.FromSeconds(5));
    }

    /// <summary>Each notice type shows a Quiet Dismiss, including the ones with no target, whose buttons row then holds Dismiss alone.</summary>
    /// <param name="type">The notice source type.</param>
    [Theory]
    [InlineData(FeedSourceType.JobGaveUp)]
    [InlineData(FeedSourceType.SecondBrainOverCap)]
    [InlineData(FeedSourceType.TeamRenameStuck)]
    [InlineData(FeedSourceType.BuiltinAgentUpdateAvailable)]
    public async Task Dismiss_ShownForEveryNoticeType_AlsoWithNoTarget(FeedSourceType type)
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        FeedItem notice = host.Post(type, "k", NoticePayload(type), notify: true);
        await using MudBunitContext ctx = host.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx, notice);

        Assert.Equal("Dismiss", Words(Assert.Single(cut.FindAll(".feed-card-buttons .feed-btn-dismiss")).TextContent));
        Assert.Empty(cut.FindAll(".feed-card-buttons .feed-btn-open"));
    }

    /// <summary>A notice that has a Room draws both Dismiss and Open Room. Green on arrival, kept for the mutation proof.</summary>
    [Fact]
    public async Task Dismiss_AndOpenRoom_BothDrawn_ForANoticeWithARoom()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        FeedItem notice = host.Post(FeedSourceType.JobGaveUp, "job-1", new JobGaveUpPayload("job-1", "Weekly review", "It failed three times", "room-1"), notify: true);
        await using MudBunitContext ctx = host.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx, notice);

        Assert.Single(cut.FindAll(".feed-card-buttons .feed-btn-dismiss"));
        Assert.Single(cut.FindAll(".feed-card-buttons .feed-btn-open"));
    }

    /// <summary>
    /// Every card carries Dismiss at its right, collapsed too, in the main column rather than the expanded details: an Activity item, an ask, a
    /// spend cap and a resolved notice alike. It is the outlined Secondary button the radar uses.
    /// </summary>
    [Fact]
    public async Task Dismiss_ShownOnEveryCard_CollapsedInTheMainColumn()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.AskCap();
        FeedItem resolved = FeedTestData.Item(FeedSourceType.SecondBrainOverCap, NoticePayload(FeedSourceType.SecondBrainOverCap), notify: true, resolved: Now.AddMinutes(-1));
        FeedItem activity = host.Post(FeedSourceType.TaskCreated, "GRO-1", new TaskCreatedPayload("GRO-1", "Draft the pricing page", "Growth", null));
        await using MudBunitContext ctx = host.NewContext();

        IRenderedComponent<ContainerFragment>[] cards =
            [Render(ctx, activity, expanded: false), Render(ctx, AskItem(), expanded: false), Render(ctx, CapItem(), expanded: false), Render(ctx, resolved, expanded: false)];

        Assert.All(cards, cut => Assert.Equal("Dismiss", Words(Assert.Single(cut.FindAll(".feed-card-main > .feed-card-dismiss > .feed-btn-dismiss.mud-button-outlined")).TextContent)));
    }

    /// <summary>
    /// No Dismiss where it would do nothing: on an open ask in the Needs you list, which keeps waiting there when dismissed, and on an item
    /// already dismissed. A notice in Needs you keeps it, because dismissing a notice ends it.
    /// </summary>
    [Fact]
    public async Task Dismiss_HiddenForAnOpenAskInNeedsYou_AndForADismissedItem()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        FeedItem notice = FeedTestData.Item(FeedSourceType.SecondBrainOverCap, NoticePayload(FeedSourceType.SecondBrainOverCap), notify: true);
        FeedItem dismissed = AskItem() with { DismissedAt = Now.AddMinutes(-1) };
        await using MudBunitContext ctx = host.NewContext();

        Assert.Empty(Render(ctx, AskItem(), inNeedsYou: true).FindAll(".feed-btn-dismiss"));
        Assert.Empty(Render(ctx, dismissed).FindAll(".feed-btn-dismiss"));
        Assert.Single(Render(ctx, notice, inNeedsYou: true).FindAll(".feed-btn-dismiss"));
    }

    /// <summary>Dismiss on a grouped card queues one dismissal for each item it draws, so the whole group leaves the list.</summary>
    [Fact]
    public async Task Dismiss_OnAGroup_QueuesEveryItem()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        FeedItem first = host.Post(FeedSourceType.TaskCreated, "GRO-1", new TaskCreatedPayload("GRO-1", "Draft the pricing page", "Growth", null), minutesAgo: 2);
        FeedItem second = host.Post(FeedSourceType.TaskCreated, "GRO-2", new TaskCreatedPayload("GRO-2", "Draft the launch post", "Growth", null), minutesAgo: 1);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, new FeedGroup([second, first]), expanded: false);

        await cut.InvokeAsync(() => cut.Find(".feed-btn-dismiss").ClickAsync(new MouseEventArgs()));

        IReadOnlyList<long> ids = [.. host.Feed.ApplyQueued().OfType<DismissCommand>().Select(static command => command.Id).Order()];
        Assert.Equal([first.Id, second.Id], ids);
    }

    /// <summary>Dismiss queues exactly one <c>DismissCommand</c> for the lead item, and once the store applies it the item leaves the Needs you count.</summary>
    [Fact]
    public async Task Dismiss_QueuesOneCommand_AndTheItemLeavesNeedsYou()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        FeedItem notice = host.Post(FeedSourceType.SecondBrainOverCap, "C:/Brain", NoticePayload(FeedSourceType.SecondBrainOverCap), notify: true);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, notice);
        Assert.Equal(1, host.Feed.Store.Counts(null, null).NeedsYou);

        await cut.InvokeAsync(() => cut.Find(".feed-btn-dismiss").ClickAsync(new MouseEventArgs()));

        DismissCommand dismiss = Assert.IsType<DismissCommand>(Assert.Single(host.Feed.ApplyQueued()));
        Assert.Equal(notice.Id, dismiss.Id);
        Assert.Equal(0, host.Feed.Store.Counts(null, null).NeedsYou);
    }

    /// <summary>Open Task is outlined while the decision block is drawn, so the block's own button is the one primary, and filled otherwise.</summary>
    [Fact]
    public async Task OpenTask_IsSecondaryWhileTheBlockIsDrawn_PrimaryOtherwise()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        _ = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        _ = host.SeedTask("GRO-2", TaskState.InProgress, gated: true);
        await using MudBunitContext ctx = host.NewContext();

        IRenderedComponent<ContainerFragment> withBlock = Render(ctx, AskItem());
        IRenderedComponent<ContainerFragment> without = Render(ctx, AskItem("GRO-2"));

        AssertBlock(withBlock);
        Assert.Contains("mud-button-outlined", withBlock.Find(".feed-btn-open").ClassList);
        Assert.Contains("mud-button-filled", without.Find(".feed-btn-open").ClassList);
    }

    /// <summary>A spend cap card draws no Open button, with the question pending or not. True today (the target is unread): green on arrival.</summary>
    [Fact]
    public async Task SpendCapCard_DrawsNoOpenButton()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.AskCap();
        await using MudBunitContext ctx = host.NewContext();

        IRenderedComponent<ContainerFragment> pending = Render(ctx, CapItem());
        IRenderedComponent<ContainerFragment> gone = Render(ctx, CapItem("team:other"));

        Assert.Empty(pending.FindAll(".feed-btn-open"));
        Assert.Empty(gone.FindAll(".feed-btn-open"));
    }

    /// <summary>One subscription while a block is drawn: to the Task source for a Task, to the caps for a cap, never both.</summary>
    [Fact]
    public async Task Subscriptions_OneWhileDrawn_ToTheSourceTheBlockNeeds()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        _ = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        host.AskCap();
        await using MudBunitContext ctx = host.NewContext();
        Assert.Equal((0, 0), (Subscribers(host.TaskSource), Subscribers(host.Caps)));

        IRenderedComponent<ContainerFragment> task = Render(ctx, AskItem());
        Assert.Equal((1, 0), (Subscribers(host.TaskSource), Subscribers(host.Caps)));
        IRenderedComponent<ContainerFragment> cap = Render(ctx, CapItem());

        Assert.Equal((1, 1), (Subscribers(host.TaskSource), Subscribers(host.Caps)));
        Assert.NotNull(task);
        Assert.NotNull(cap);
    }

    /// <summary>Ten redraws and ten source events leave exactly one subscription.</summary>
    [Fact]
    public async Task Subscriptions_StillOneAfterTenRedraws()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        _ = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem());
        FeedCard card = cut.FindComponent<FeedCard>().Instance;
        Assert.Equal(1, Subscribers(host.TaskSource));

        for (int i = 0; i < 10; i++)
        {
            await cut.InvokeAsync(card.RefreshAgeAsync);
            host.Tasks.Events.RaiseTasksReloaded();
        }

        cut.WaitForAssertion(() => AssertBlock(cut));
        Assert.Equal(1, Subscribers(host.TaskSource));
    }

    /// <summary>Collapsing the card in a list drops its subscription, and expanding it again takes exactly one.</summary>
    [Fact]
    public async Task Subscriptions_NoneAfterCollapse()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        _ = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<FeedList> list = ctx.Render<FeedList>(parameters =>
        {
            parameters.Add(l => l.Items, [AskItem()]);
            parameters.Add(l => l.Mode, FeedListMode.Cards);
        });

        list.Find("button[aria-label='Show details']").Click();
        Assert.Equal(1, Subscribers(host.TaskSource));
        list.Find("button[aria-label='Show details']").Click();

        Assert.Equal(0, Subscribers(host.TaskSource));
        list.Find("button[aria-label='Show details']").Click();
        Assert.Equal(1, Subscribers(host.TaskSource));
    }

    /// <summary>Disposing the card drops its subscription.</summary>
    [Fact]
    public async Task Subscriptions_NoneAfterDispose()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        _ = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        host.AskCap();
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> task = Render(ctx, AskItem());
        IRenderedComponent<ContainerFragment> cap = Render(ctx, CapItem());
        Assert.Equal((1, 1), (Subscribers(host.TaskSource), Subscribers(host.Caps)));

        await ctx.DisposeComponentsOnDispatcherAsync();

        Assert.Equal((0, 0), (Subscribers(host.TaskSource), Subscribers(host.Caps)));
        Assert.NotNull(task);
        Assert.NotNull(cap);
    }

    /// <summary>When the block leaves because the Task was decided elsewhere, the subscription goes with it.</summary>
    [Fact]
    public async Task Subscriptions_NoneAfterTheBlockLeaves()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        TaskItem task = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        host.AskCap();
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> taskCard = Render(ctx, AskItem());
        IRenderedComponent<ContainerFragment> capCard = Render(ctx, CapItem());
        Assert.Equal((1, 1), (Subscribers(host.TaskSource), Subscribers(host.Caps)));

        _ = host.Tasks.Service.Decide(task.Id, TaskDecision.RequestChanges, "redo", task.Version, Human(host));
        _ = host.Caps.Grant(NeedsYouCaps.GlobalKey);

        WaitForBlockToLeave(taskCard);
        capCard.WaitForAssertion(() => Assert.Empty(capCard.FindAll(".needs-you-cap-ask")), TimeSpan.FromSeconds(5));
        Assert.Equal((0, 0), (Subscribers(host.TaskSource), Subscribers(host.Caps)));
    }

    /// <summary>When the card is given another lead item that has no block, the subscription is dropped.</summary>
    [Fact]
    public async Task Subscriptions_NoneAfterTheLeadChanges()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        _ = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem());
        Assert.Equal(1, Subscribers(host.TaskSource));
        FeedItem activity = FeedTestData.Item(FeedSourceType.TaskCreated, new TaskCreatedPayload("GRO-1", "T", "Growth", null), id: 2) with { TargetKey = "GRO-1" };

        await cut.InvokeAsync(() => cut.FindComponent<FeedCard>().Render(parameters => parameters.Add(card => card.Group, new FeedGroup([activity]))));

        Assert.Equal(0, Subscribers(host.TaskSource));
        Assert.Empty(cut.FindAll(".task-decision-card"));
    }

    /// <summary>
    /// With a waiting Task and a pending cap drawn, and the Task's origin Room holding a Message, no card shows that Message's text (Feed spec policy 2).
    /// The sentinel to match is the Room's Message from the Room preview test; the DB-level sentinel test is <c>FeedNoMessageTextTests</c>.
    /// </summary>
    [Fact]
    public async Task Blocks_Drawn_ShowNoMessageText()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        using FeedCardHost host = await FeedCardHost.CreateAsync(ct);
        Agency.Huddle.App.Data.Room room = await NeedsYouTaskTestHost.WaitingRoomAsync(host.NeedsYou, ct);
        _ = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true, originRoomId: room.Id);
        host.AskCap();
        await using MudBunitContext ctx = host.NewContext();

        IRenderedComponent<ContainerFragment> task = Render(ctx, AskItem());
        IRenderedComponent<ContainerFragment> cap = Render(ctx, CapItem());
        IRenderedComponent<ContainerFragment> roomCard = Render(ctx, FeedTestData.Item(FeedSourceType.RoomMention, new RoomWaitPayload(room.Id, room.Name, "Growth"), notify: true));
        roomCard.WaitForAssertion(() => Assert.NotEmpty(roomCard.FindAll(".feed-room-member")));

        AssertBlock(task);
        Assert.Single(cap.FindAll(".needs-you-cap-ask"));
        Assert.All([task, cap, roomCard], cut => Assert.DoesNotContain("which database", cut.Markup, StringComparison.Ordinal));
    }

    private static FeedItem Archived(long id, int minutesAgo) =>
        FeedTestData.Item(FeedSourceType.RoomArchived, new RoomArchivedPayload("r" + id, "Room" + id, null), at: Now.AddMinutes(-minutesAgo), id: id);

    /// <summary>With <c>Grouped</c> false every item is its own card, though the same three items group into one card by default.</summary>
    [Fact]
    public async Task List_GroupedFalse_DrawsOneCardPerItem()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        await using MudBunitContext ctx = host.NewContext();
        IReadOnlyList<FeedItem> items = [Archived(3, 0), Archived(2, 1), Archived(1, 2)];

        IRenderedComponent<FeedList> ungrouped = ctx.Render<FeedList>(parameters =>
        {
            parameters.Add(l => l.Items, items);
            parameters.Add(l => l.Mode, FeedListMode.Cards);
            parameters.Add(l => l.Grouped, false);
        });

        Assert.Equal(3, ungrouped.FindAll(".feed-card").Count);
        Assert.Empty(ungrouped.FindAll(".feed-card-more"));
        Assert.Single(ungrouped.FindAll(".feed-day-heading"));
    }

    /// <summary>The default still groups: the same three items are one card with "and 2 more". True today: green on arrival.</summary>
    [Fact]
    public async Task List_Default_StillGroups()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        await using MudBunitContext ctx = host.NewContext();
        IReadOnlyList<FeedItem> items = [Archived(3, 0), Archived(2, 1), Archived(1, 2)];

        IRenderedComponent<FeedList> list = ctx.Render<FeedList>(parameters =>
        {
            parameters.Add(l => l.Items, items);
            parameters.Add(l => l.Mode, FeedListMode.Cards);
        });

        Assert.Single(list.FindAll(".feed-card"));
        Assert.Equal("and 2 more Rooms", Words(list.Find(".feed-card-more").TextContent));
    }
}
