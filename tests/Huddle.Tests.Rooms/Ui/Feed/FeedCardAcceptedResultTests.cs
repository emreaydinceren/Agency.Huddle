using Agency.Huddle.App.Components.Feed;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.App.Tasks.HumanGate;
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
/// Pins what the Feed card says after a Task's decision: the result of an Accept in the decision block's own slot (read from the Task's
/// log, so also when the card is opened later, and only on the Task's Needs You ask), the past-tense sentence in the preview on other items,
/// and where keyboard focus goes when the block that held it leaves (Feed spec 6.13).
/// </summary>
public sealed class FeedCardAcceptedResultTests
{
    private const string FocusCall = "Blazor._internal.domWrapper.focus";
    private static readonly DateTimeOffset Now = FeedTestData.Now;

    private static string Words(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static FeedItem AskItem(string id = "GRO-1", bool resolved = false) =>
        FeedTestData.Item(
            FeedSourceType.TaskNeedsYou,
            new TaskNeedsYouPayload(id, "Draft the pricing page", "Growth", 1, 2),
            notify: true,
            at: Now.AddMinutes(-20),
            resolved: resolved ? Now.AddMinutes(-5) : null) with { TargetKey = id };

    private static FeedItem CreatedItem(string id) =>
        FeedTestData.Item(FeedSourceType.TaskCreated, new TaskCreatedPayload(id, "T", "Growth", null)) with { TargetKey = id };

    private static IRenderedComponent<ContainerFragment> Render(MudBunitContext ctx, FeedItem item, bool dialogs = false)
    {
        RenderFragment content = builder =>
        {
            builder.OpenComponent<FeedCard>(0);
            builder.AddComponentParameter(1, nameof(FeedCard.Group), new FeedGroup([item]));
            builder.AddComponentParameter(2, nameof(FeedCard.Expanded), true);
            builder.CloseComponent();
        };
        return dialogs ? ctx.RenderWithPopovers(content) : ctx.Render(content);
    }

    private static TaskActor Human(FeedCardHost host) => TaskActors.Human(host.Tasks.Options.Value);

    private static TaskItem AcceptThroughService(FeedCardHost host, TaskItem task) =>
        Assert.IsType<TaskResult.Saved>(host.Tasks.Service.Decide(task.Id, TaskDecision.Accept, null, task.Version, Human(host))).Task;

    private static string ResultText(IRenderedComponent<ContainerFragment> cut) =>
        Words(cut.Find(".feed-card-decision .feed-card-result[role='status']").TextContent);

    /// <summary>The focus requests made with <c>preventScroll</c> true: the card's own; the reason dialog's field asks for focus without it.</summary>
    private static int FocusCalls(MudBunitContext ctx) =>
        ctx.JSInterop.Invocations.Count(static call => string.Equals(call.Identifier, FocusCall, StringComparison.Ordinal) && call.Arguments.Count == 2 && call.Arguments[1] is true);

    private static IElement CardButton(IRenderedComponent<ContainerFragment> cut, string text) =>
        cut.Find(".task-decision-card").QuerySelectorAll("button").First(b => string.Equals(b.TextContent.Trim(), text, StringComparison.Ordinal));

    private static IElement DialogButton(IRenderedComponent<ContainerFragment> cut, string text) =>
        cut.Find(".mud-dialog").QuerySelectorAll("button").First(b => string.Equals(b.TextContent.Trim(), text, StringComparison.Ordinal));

    private static Task Press(IRenderedComponent<ContainerFragment> cut, string text) =>
        cut.InvokeAsync(() => CardButton(cut, text).ClickAsync(new MouseEventArgs()));

    private static async Task ConfirmReasonAsync(IRenderedComponent<ContainerFragment> cut, string confirm, string note)
    {
        MudTextField<string> field = cut.FindComponent<MudTextField<string>>().Instance;
        await cut.InvokeAsync(() => field.ValueChanged.InvokeAsync(note));
        cut.WaitForAssertion(() => Assert.False(DialogButton(cut, confirm).HasAttribute("disabled")));
        await cut.InvokeAsync(() => DialogButton(cut, confirm).ClickAsync(new MouseEventArgs()));
    }

    /// <summary>
    /// After Accept took a gated Task straight into Done, the card says what happened in the decision block's own slot, between the preview and
    /// "In the Feed": the moment, with a check icon, as a status. The preview leaves its own gate line out, so it is said once.
    /// </summary>
    [Fact]
    public async Task Result_AcceptedIntoDone_IsDrawnInTheDecisionSlot()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.CompleteProof();
        TaskItem task = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem());
        Assert.Single(cut.FindAll(".feed-card-decision .task-decision-card"));

        await Press(cut, "Accept");

        cut.WaitForAssertion(() => Assert.Equal("You accepted this today 12:00.", ResultText(cut)), TimeSpan.FromSeconds(5));
        Assert.NotEmpty(cut.FindAll(".feed-card-decision .feed-card-result .feed-card-result-icon"));
        Assert.Empty(cut.FindAll(".task-decision-card"));
        Assert.Empty(cut.FindAll(".feed-preview-footer"));
        string markup = cut.Markup;
        int preview = markup.IndexOf("feed-preview-title", StringComparison.Ordinal);
        int result = markup.IndexOf("feed-card-result", StringComparison.Ordinal);
        int buttons = markup.IndexOf("feed-card-buttons", StringComparison.Ordinal);
        Assert.True(preview >= 0 && preview < result && result < buttons, $"Order was preview {preview}, result {result}, buttons {buttons}.");
        Assert.Equal(TaskState.Done, host.Tasks.Store.Get(task.Id)?.Status);
    }

    /// <summary>An Accept of a Task with an Action leaves it in Needs You; the slot then says who accepted and what the assignee can now do.</summary>
    [Fact]
    public async Task Result_AcceptedWithAction_SaysWhoAcceptedAndWhatIsNext()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.CompleteProof();
        _ = host.Tasks.SeedOnDisk(TestTasks.Make(
            id: "GRO-1",
            title: "Draft the pricing page",
            status: TaskState.NeedsYou,
            assignee: "Nova",
            description: "Body",
            location: new TaskLocation("Growth", null, false),
            changeLog: [TestTasks.Entry("2026-10-12T10:00:00Z", "Nova", "status: In Progress → Needs You")]) with { HumanGate = true, Action = "Publish the pricing page" });
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem());
        Assert.Single(cut.FindAll(".feed-card-decision .task-decision-card"));

        await Press(cut, "Accept");

        cut.WaitForAssertion(() => Assert.Equal($"Accepted by {Human(host).Name}. Nova can now publish the pricing page.", ResultText(cut)), TimeSpan.FromSeconds(5));
        Assert.Empty(cut.FindAll(".task-decision-card"));
        Assert.Empty(cut.FindAll(".feed-preview-footer"));
    }

    /// <summary>The result is read from the Task's log, so a card opened after the decision, for the resolved ask, shows it too.</summary>
    [Fact]
    public async Task Result_CardOpenedLater_ShowsItFromTheLog()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.CompleteProof();
        _ = AcceptThroughService(host, host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true));
        await using MudBunitContext ctx = host.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem(resolved: true));

        Assert.Equal("You accepted this today 12:00.", ResultText(cut));
    }

    /// <summary>
    /// On an item that is not the Task's Needs You ask there is no result slot: the preview says it, in its own footer, in the past tense, and
    /// a Task that is Done but was not accepted into Done says nothing about the gate.
    /// </summary>
    [Fact]
    public async Task Result_OtherItemAboutTheTask_ShowsTheSentenceInThePreviewNotTheSlot()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.CompleteProof();
        _ = AcceptThroughService(host, host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true));
        _ = host.SeedTask("GRO-2", TaskState.Done, gated: true);
        await using MudBunitContext ctx = host.NewContext();

        IRenderedComponent<ContainerFragment> accepted = Render(ctx, CreatedItem("GRO-1"));
        IRenderedComponent<ContainerFragment> done = Render(ctx, CreatedItem("GRO-2"));

        Assert.Empty(accepted.FindAll(".feed-card-result"));
        Assert.Equal("You accepted this today 12:00.", Words(accepted.Find(".feed-preview-footer").TextContent));
        Assert.Empty(done.FindAll(".feed-preview-footer"));
    }

    /// <summary>A decision that sent the Task back (Request changes) draws no result: only an Accept has a result line.</summary>
    [Fact]
    public async Task Result_RequestedChanges_DrawsNoResult()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        TaskItem task = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        _ = host.Tasks.Service.Decide(task.Id, TaskDecision.RequestChanges, "redo", task.Version, Human(host));
        await using MudBunitContext ctx = host.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem(resolved: true));

        Assert.Empty(cut.FindAll(".feed-card-result"));
    }

    /// <summary>A Task whose Proof asks for nothing is previewed with "No Proof is needed.", not "All Proof is in.".</summary>
    [Fact]
    public async Task Preview_NoProofItems_SaysNoProofIsNeeded()
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.Proof = new Agency.Huddle.App.Tasks.HumanGate.Proof([]);
        _ = host.SeedTask("GRO-1", TaskState.InProgress, gated: true);
        await using MudBunitContext ctx = host.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx, CreatedItem("GRO-1"));

        Assert.Equal("No Proof is needed. Accepting marks it Done; nothing is sent or published.", Words(cut.Find(".feed-preview-footer").TextContent));
    }

    /// <summary>
    /// After a decision made in the card, when the block that held keyboard focus goes, focus moves to the card's own main element, without
    /// scrolling. It does not move on the first render.
    /// </summary>
    /// <param name="decision">The decision made.</param>
    [Theory]
    [InlineData(TaskDecision.Accept)]
    [InlineData(TaskDecision.RequestChanges)]
    [InlineData(TaskDecision.Decline)]
    public async Task Decision_MovesFocusToTheCardMain_NotOnFirstRender(TaskDecision decision)
    {
        using FeedCardHost host = await FeedCardHost.CreateAsync(Xunit.TestContext.Current.CancellationToken);
        host.CompleteProof();
        TaskItem task = host.SeedTask("GRO-1", TaskState.NeedsYou, gated: true);
        await using MudBunitContext ctx = host.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx, AskItem(), dialogs: true);
        Assert.Single(cut.FindAll(".feed-card-decision .task-decision-card"));
        Assert.Equal(0, FocusCalls(ctx));
        int before;

        switch (decision)
        {
            case TaskDecision.Accept:
                before = FocusCalls(ctx);
                await Press(cut, "Accept");
                break;
            case TaskDecision.RequestChanges:
                await Press(cut, "Request changes");
                cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindComponents<ReasonDialog>()));
                before = FocusCalls(ctx);
                await ConfirmReasonAsync(cut, "Request changes", "Cite the second source");
                break;
            default:
                await cut.InvokeAsync(() => cut.Find("button[aria-label='More decisions']").ClickAsync(new MouseEventArgs()));
                cut.WaitForAssertion(() => Assert.Single(cut.FindAll("div.mud-menu-item"), e => string.Equals(e.TextContent.Trim(), "Decline", StringComparison.Ordinal)));
                await cut.InvokeAsync(() => cut.FindAll("div.mud-menu-item").First(e => string.Equals(e.TextContent.Trim(), "Decline", StringComparison.Ordinal)).ClickAsync(new MouseEventArgs()));
                cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindComponents<ReasonDialog>()));
                before = FocusCalls(ctx);
                await ConfirmReasonAsync(cut, "Decline", "Out of scope");
                break;
        }

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".task-decision-card")), TimeSpan.FromSeconds(5));
        cut.WaitForAssertion(() => Assert.Equal(before + 1, FocusCalls(ctx)), TimeSpan.FromSeconds(5));
        Assert.NotEqual(TaskState.NeedsYou, host.Tasks.Store.Get(task.Id)?.Status);
    }
}
