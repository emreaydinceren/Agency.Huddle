using Agency.Huddle.App.Tasks;
using Agency.Huddle.Tests.Acp.Tools;
using Agency.Huddle.Tests.Factories;
using Agency.Huddle.Tests.Tasks;
using NeedsYouTaskSource = Agency.Huddle.App.NeedsYou.NeedsYouTaskSource;

namespace Agency.Huddle.Tests.NeedsYou;

/// <summary>
/// Pins <see cref="NeedsYouTaskSource"/> (Feed spec §13): it only reports, through <see cref="NeedsYouTaskSource.Changed"/>,
/// that a Task event may have changed which Tasks wait on the Human, once per event, and stops after it is disposed. Which Tasks
/// wait is pinned by <c>TaskQueryNeedsHumanTests</c>.
/// </summary>
public sealed class NeedsYouTaskSourceTests
{
    private const string Entered = "status: Review → Needs You (Proof 4/4)";
    private const string FirstEntry = "2026-10-01T09:00:00Z";

    /// <summary>Seeds a gated Task in Needs You, entered once at <see cref="FirstEntry"/>.</summary>
    /// <param name="harness">The harness whose store receives the Task.</param>
    private static TaskItem SeedWaiting(TaskToolHarness harness) =>
        harness.SeedOnDisk(TestTasks.Make(
            id: "PLAT-0001",
            title: "Write the summary PLAT-0001",
            status: TaskState.NeedsYou,
            description: "Body",
            changeLog: [TestTasks.Entry(FirstEntry, "Ada", Entered)]) with { HumanGate = true });

    /// <summary>One <see cref="TaskEvents.TaskChanged"/> raises <see cref="NeedsYouTaskSource.Changed"/> exactly once.</summary>
    [Fact]
    public void TaskChanged_RaisesChangedOnce()
    {
        using TaskToolHarness harness = new();
        TaskItem task = SeedWaiting(harness);
        using NeedsYouTaskSource source = new(harness.Events);
        int changes = 0;
        source.Changed += () => changes++;

        harness.Events.RaiseTaskChanged(new TaskChange(task, task, [], harness.HumanActor(), task.ChangeLog[^1]));

        Assert.Equal(1, changes);
    }

    /// <summary>One <see cref="TaskEvents.TasksReloaded"/> raises <see cref="NeedsYouTaskSource.Changed"/> exactly once.</summary>
    [Fact]
    public void TasksReloaded_RaisesChangedOnce()
    {
        using TaskToolHarness harness = new();
        using NeedsYouTaskSource source = new(harness.Events);
        int changes = 0;
        source.Changed += () => changes++;

        harness.Events.RaiseTasksReloaded();

        Assert.Equal(1, changes);
    }

    /// <summary>After <see cref="NeedsYouTaskSource.Dispose"/> neither Task event raises <see cref="NeedsYouTaskSource.Changed"/>.</summary>
    [Fact]
    public void Dispose_UnsubscribesFromTaskEvents()
    {
        using TaskToolHarness harness = new();
        TaskItem task = SeedWaiting(harness);
        NeedsYouTaskSource source = new(harness.Events);
        int changes = 0;
        source.Changed += () => changes++;
        source.Dispose();

        harness.Events.RaiseTaskChanged(new TaskChange(task, task, [], harness.HumanActor(), task.ChangeLog[^1]));
        harness.Events.RaiseTasksReloaded();

        Assert.Equal(0, changes);
    }
}
