using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Agency.Huddle.App.Components.Tasks;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.Tests.Acp.Tools;
using Agency.Huddle.Tests.Tasks;
using Agency.Huddle.Tests.Tasks.HumanGate;

namespace Agency.Huddle.Tests.Ui.Tasks;

/// <summary>
/// Pins the keyboard focus after a decision made in the Task panel: when the decision card goes, the button that held focus goes with it
/// and focus would drop to the page, so the host moves it to its own stable element. Not on the first render.
/// </summary>
public sealed class TaskDecisionFocusTests
{
    private const string FocusCall = "Blazor._internal.domWrapper.focus";

    /// <summary>A gated Task with no Action waiting in Needs You, on a harness whose Proof is complete so Accept is open.</summary>
    /// <param name="harness">The Tasks stack.</param>
    private static TaskItem Waiting(TaskToolHarness harness) =>
        harness.SeedOnDisk(TestTasks.Make(
            id: "PLAT-0042",
            title: "Write the reply",
            status: TaskState.NeedsYou,
            changeLog: [TestTasks.Entry("2026-11-14T09:00:00Z", "Nova", "status: In Progress → Needs You")]) with { HumanGate = true });

    /// <summary>How many times the page asked the browser to move focus.</summary>
    /// <param name="ctx">The context whose JS calls are counted.</param>
    private static int FocusCalls(MudBunitContext ctx) => ctx.JSInterop.Invocations.Count(static call => string.Equals(call.Identifier, FocusCall, StringComparison.Ordinal));

    /// <summary>The Accept button of the decision card.</summary>
    /// <param name="cut">The rendered host.</param>
    private static IElement AcceptButton(IRenderedComponent<ContainerFragment> cut) =>
        cut.Find(".task-decision-card").QuerySelectorAll("button").First(static button => string.Equals(button.TextContent.Trim(), "Accept", StringComparison.Ordinal));

    /// <summary>Renders the host that <paramref name="editForm"/> picks: the edit form or the read view.</summary>
    /// <param name="ctx">The context.</param>
    /// <param name="id">The Task.</param>
    /// <param name="editForm">Whether to render <see cref="TaskDetail"/> (otherwise <see cref="TaskReadView"/>).</param>
    private static IRenderedComponent<ContainerFragment> Render(MudBunitContext ctx, TaskId id, bool editForm) =>
        ctx.RenderWithPopovers(builder =>
        {
            if (editForm)
            {
                builder.OpenComponent<TaskDetail>(0);
                builder.AddAttribute(1, nameof(TaskDetail.Id), (TaskId?)id);
            }
            else
            {
                builder.OpenComponent<TaskReadView>(0);
                builder.AddAttribute(1, nameof(TaskReadView.Id), id);
            }

            builder.CloseComponent();
        });

    /// <summary>The host asks for focus once the Accept it hosts is saved, and not when it first renders.</summary>
    /// <param name="editForm">Whether the edit form hosts the card (otherwise the read view).</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Accept_MovesFocusToTheHostsOwnElement_NotOnFirstRender(bool editForm)
    {
        using TaskToolHarness harness = new(proof: new FixedProofSource(FixedProofSource.Complete));
        TaskItem task = Waiting(harness);
        await using MudBunitContext ctx = UiTestHost.Create().WithHarness(harness);
        IRenderedComponent<ContainerFragment> cut = Render(ctx, task.Id, editForm);
        Assert.Equal(0, FocusCalls(ctx));

        await cut.InvokeAsync(() => AcceptButton(cut).ClickAsync());

        cut.WaitForAssertion(() => Assert.Equal(TaskState.Done, harness.Store.Get(task.Id)?.Status));
        cut.WaitForAssertion(() => Assert.Equal(1, FocusCalls(ctx)));
        Assert.Equal("-1", cut.Find(editForm ? ".task-detail" : ".task-read-view").GetAttribute("tabindex"));
    }
}
