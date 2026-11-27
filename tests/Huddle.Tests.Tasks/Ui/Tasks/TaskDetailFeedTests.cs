using Bunit;
using Bunit.Rendering;
using MudBlazor;
using MudBlazor.Extensions;
using Agency.Huddle.App.Components.Tasks;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.Tests.Acp.Tools;
using static Agency.Huddle.Tests.Ui.Tasks.TaskDetailFieldsTestSupport;

namespace Agency.Huddle.Tests.Ui.Tasks;

/// <summary>Pins the "Show changes in the Feed" checkbox of the Task panel (Feed scopes W2, R-1).</summary>
public sealed class TaskDetailFeedTests
{
    /// <summary>The "Show changes in the Feed" checkbox.</summary>
    private static IRenderedComponent<MudCheckBox<bool>> FeedBox(IRenderedComponent<ContainerFragment> cut) =>
        cut.FindComponents<MudCheckBox<bool>>().Single(s => string.Equals(s.Instance.Label, TaskFeedFollowCopy.Label,StringComparison.Ordinal));

    /// <summary>Ticking the box buffers the change, and Save writes <c>Feed</c> to the Task.</summary>
    [Fact]
    public async Task FeedCheckbox_Toggled_SavesPatch()
    {
        using TaskToolHarness harness = new();
        TaskItem task = CreateTask(harness);
        await using MudBunitContext ctx = UiTestHost.Create().WithHarness(harness);
        IRenderedComponent<ContainerFragment> cut = RenderDetail(ctx, task.Id);
        Assert.False(cut.FindComponent<TaskDetail>().Instance.HasPending);

        await cut.InvokeAsync(() => FeedBox(cut).Instance.ValueChanged.InvokeAsync(true));

        Assert.True(cut.FindComponent<TaskDetail>().Instance.HasPending);
        Assert.False(Assert.IsType<TaskItem>(harness.Store.Get(task.Id)).Feed);

        await cut.InvokeAsync(() => FindButton(cut, "Save").ClickAsync());

        Assert.True(Assert.IsType<TaskItem>(harness.Store.Get(task.Id)).Feed);
        Assert.True(FeedBox(cut).Instance.GetState(x => x.Value));
    }

    /// <summary>The helper line under the box is rendered exactly as the shared copy says.</summary>
    [Fact]
    public async Task FeedCheckbox_HelperText_IsRenderedExactly()
    {
        using TaskToolHarness harness = new();
        TaskItem task = CreateTask(harness);
        await using MudBunitContext ctx = UiTestHost.Create().WithHarness(harness);
        IRenderedComponent<ContainerFragment> cut = RenderDetail(ctx, task.Id);

        Assert.Equal(TaskFeedFollowCopy.Helper, TextOf(cut, ".task-feed-follow-helper"));
        Assert.Equal("Every change an Agent makes to this Task appears under Worth knowing.", TaskFeedFollowCopy.Helper);
    }

    /// <summary>A Task that is already followed opens with the box ticked.</summary>
    [Fact]
    public async Task FeedCheckbox_FollowedTask_IsChecked()
    {
        using TaskToolHarness harness = new();
        TaskItem task = Assert.IsType<TaskResult.Saved>(harness.Service.Create(
            new TaskDraft("T", "Platform", null, TaskState.ToDo) { Feed = true },
            TaskActors.Human(harness.Options.Value))).Task;
        await using MudBunitContext ctx = UiTestHost.Create().WithHarness(harness);
        IRenderedComponent<ContainerFragment> cut = RenderDetail(ctx, task.Id);

        Assert.True(FeedBox(cut).Instance.GetState(x => x.Value));
    }
}
