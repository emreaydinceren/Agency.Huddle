using Agency.Huddle.App.Tasks;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Acp.Tools;
using static Agency.Huddle.Tests.Tasks.TaskGateText;

namespace Agency.Huddle.Tests.Tasks.HumanGate;

/// <summary>The <c>feed</c> flag travels through <see cref="TaskService"/> create and update, and through <see cref="TaskPatch"/> (Feed scopes WP-9).</summary>
public sealed class TaskServiceFeedTests
{
    private static readonly DateTimeOffset Noon = new(2026, 10, 20, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Builds the harness on a fixed clock.</summary>
    private static TaskToolHarness Build() => new(clock: new ManualTimeProvider(Noon), proof: new FixedProofSource(FixedProofSource.Complete));

    /// <summary>A create with <c>Feed = true</c> stores the flag and the saved Task composes to a file holding <c>feed: true</c>.</summary>
    [Fact]
    public void Create_FeedTrue_StoresFlag()
    {
        using TaskToolHarness harness = Build();
        TaskDraft draft = new("Reply to Acme", Team, null, TaskState.InProgress) { Feed = true };

        TaskItem task = Assert.IsType<TaskResult.Saved>(harness.Service.Create(draft, TaskActors.Human(harness.Options.Value))).Task;

        Assert.True(task.Feed);
        Assert.Contains("feed: true", TaskFileFormat.Compose(task).Split('\n'));
    }

    /// <summary>A patch setting Feed turns it on; a later patch that leaves Feed unset keeps it on.</summary>
    [Fact]
    public void Update_FeedSetThenUnset_StaysOn()
    {
        using TaskToolHarness harness = Build();
        TaskActor human = TaskActors.Human(harness.Options.Value);
        TaskItem task = Assert.IsType<TaskResult.Saved>(harness.Service.Create(new TaskDraft("Reply to Acme", Team, null, TaskState.InProgress), human)).Task;

        TaskItem on = Assert.IsType<TaskResult.Saved>(harness.Service.Update(task.Id, new TaskPatch { Feed = Optional<bool>.Set(true) }, task.Version, human)).Task;
        TaskItem after = Assert.IsType<TaskResult.Saved>(harness.Service.Update(task.Id, new TaskPatch { Title = "Reply to Acme today" }, on.Version, human)).Task;

        Assert.True(on.Feed);
        Assert.True(after.Feed);
    }

    /// <summary>A patch that sets only Feed is not empty and lists <see cref="TaskField.Feed"/>.</summary>
    [Fact]
    public void Patch_OnlyFeed_IsNotEmptyAndListsFeed()
    {
        TaskPatch patch = new() { Feed = Optional<bool>.Set(true) };

        Assert.False(patch.IsEmpty);
        Assert.Contains(TaskField.Feed, patch.Fields());
    }
}
