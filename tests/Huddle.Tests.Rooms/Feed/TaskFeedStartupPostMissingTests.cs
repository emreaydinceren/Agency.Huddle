using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Profile;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.App.Tasks.HumanGate;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Acp.Tools;
using Agency.Huddle.Tests.Tasks.HumanGate;

namespace Agency.Huddle.Tests.Feed;

/// <summary>At startup an open Task that waits on the Human and has no open <c>task-needs-you</c> row gets one, from Huddle (Feed spec §13.2).</summary>
public sealed class TaskFeedStartupPostMissingTests
{
    private static readonly DateTimeOffset Noon = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
    private static readonly TaskActor Nova = new(TaskActorKind.Agent, "Nova", "nova-id");

    /// <summary>A Task waiting in Needs You with no row is posted once: actor Huddle, a Notification, with its Proof counts.</summary>
    [Fact]
    public void Reconcile_WaitingTaskWithNoRow_PostsOneAskFromHuddleWithProof()
    {
        using Rig rig = new();
        TaskItem task = rig.Waiting();

        rig.Start().Reconcile();

        FeedMessage post = Assert.Single(rig.Recorder.Posts);
        Assert.Equal(FeedSourceType.TaskNeedsYou, post.SourceType);
        Assert.Equal(task.Id.ToString(), post.TargetKey);
        Assert.Equal(FeedActor.Huddle, post.Actor);
        Assert.True(post.Notify);
        TaskNeedsYouPayload payload = Assert.IsType<TaskNeedsYouPayload>(post.Payload);
        Assert.Equal((task.Id.ToString(), 3, 4), (payload.Id, payload.ProofMet, payload.ProofTotal));
    }

    /// <summary>The ask the start posts for a waiting Task carries the Task's Team scope.</summary>
    [Fact]
    public void Reconcile_WaitingTaskWithNoRow_PostsUnderTheTasksScope()
    {
        using Rig rig = new();
        using TempDataDir dir = new();
        FeedScopes scopes = new(new ScopeIdStore(dir.Options()));
        _ = rig.Waiting();

        rig.Start(scopes: scopes).Reconcile();

        Assert.Equal(scopes.KeyOf("Platform", null), Assert.Single(rig.Recorder.Posts).Scope);
    }

    /// <summary>An unresolved row, dismissed or not, means the Task is not posted again: the Human dismissed it on purpose.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reconcile_OpenRow_PostsNothing(bool dismissed)
    {
        using Rig rig = new();
        TaskItem task = rig.Waiting();
        FeedItem row = rig.Store(task);
        if (dismissed)
        {
            _ = rig.Harness.Store.Apply([new DismissCommand(row.Id, Noon)]);
        }

        rig.Start().Reconcile();

        Assert.Empty(rig.Recorder.Posts);
    }

    /// <summary>A row that was resolved earlier does not count: the Task waits again, so it is posted.</summary>
    [Fact]
    public void Reconcile_ResolvedOnlyRow_CountsAsMissing()
    {
        using Rig rig = new();
        TaskItem task = rig.Waiting();
        _ = rig.Store(task);
        _ = rig.Harness.Store.Apply([new ResolveCommand(task.Id.ToString(), FeedSourceType.TaskNeedsYou, Noon)]);

        rig.Start().Reconcile();

        Assert.Equal(task.Id.ToString(), Assert.Single(rig.Recorder.Posts).TargetKey);
    }

    /// <summary>A Task that does not wait on the Human (not gated, still being worked, closed, accepted) is not posted.</summary>
    [Fact]
    public void Reconcile_TasksThatDoNotWait_PostNothing()
    {
        using Rig rig = new();
        TaskItem notGated = Assert.IsType<TaskResult.Saved>(rig.Tasks.Service.Create(new TaskDraft("Plain", "Platform", null, TaskState.InProgress), rig.Human)).Task;
        Assert.False(notGated.IsGated);
        TaskItem working = Assert.IsType<TaskResult.Saved>(rig.Tasks.Service.Create(new TaskDraft("Working", "Platform", null, TaskState.InProgress) { HumanGate = true }, rig.Human)).Task;
        TaskItem closed = rig.Waiting();
        _ = Assert.IsType<TaskResult.Saved>(rig.Tasks.Service.Close(closed.Id, rig.Human));
        TaskItem accepted = rig.Waiting();
        _ = Assert.IsType<TaskResult.Saved>(rig.Tasks.Service.Decide(accepted.Id, TaskDecision.Accept, null, rig.Tasks.Store.Get(accepted.Id)?.Version ?? string.Empty, rig.Human));

        rig.Start().Reconcile();

        Assert.Equal(TaskState.InProgress, rig.Tasks.Store.Get(working.Id)?.Status);
        Assert.Empty(rig.Recorder.Posts);
    }

    /// <summary>A second start, after the first one's post reached the store, posts nothing more.</summary>
    [Fact]
    public void Reconcile_SecondStartAfterThePostWasStored_PostsNothing()
    {
        using Rig rig = new();
        _ = rig.Waiting();
        rig.Start().Reconcile();
        FeedMessage first = Assert.Single(rig.Recorder.Posts);
        _ = rig.Harness.Store.Apply([new PostCommand(first, Noon)]);
        RecordingFeedPublisher second = new();

        rig.Start(second).Reconcile();

        Assert.Empty(second.Posts);
    }

    /// <summary>
    /// A Task changed after the start began is left to the live rule, even inside the same second: a Task's times are whole seconds, so a
    /// change a fraction after the start still reads as that second.
    /// </summary>
    [Theory]
    [InlineData(900)]
    [InlineData(5000)]
    public void Reconcile_TaskChangedAfterTheStartBegan_IsLeftAlone(int millisecondsAfter)
    {
        using Rig rig = new();
        TaskItem task = Assert.IsType<TaskResult.Saved>(rig.Tasks.Service.Create(new TaskDraft("Late", "Platform", null, TaskState.InProgress) { HumanGate = true }, rig.Human)).Task;
        TaskFeedStartup startup = rig.Start(startMilliseconds: 60_700);
        rig.Clock.UtcNow = Noon.AddMilliseconds(60_000 + millisecondsAfter);
        _ = Assert.IsType<TaskResult.Saved>(rig.Tasks.Service.Update(task.Id, new TaskPatch { Status = TaskState.NeedsYou }, null, Nova));

        startup.Reconcile();

        Assert.Empty(rig.Recorder.Posts);
    }

    /// <summary>The start also asks the spend caps to post a pending question that has no open row.</summary>
    [Fact]
    public void Reconcile_PendingSpendCapQuestion_IsPostedThroughTheCaps()
    {
        using Rig rig = new();
        using TempDataDir dir = new();
        new NeedsYouCapStore(dir.Options()).Save(new CapRow(NeedsYouCaps.GlobalKey, 5m, 0m, 5m, true, false));
        RecordingFeedPublisher capPosts = new();
        NeedsYouCaps caps = new(new NeedsYouCapStore(dir.Options()), new ScopeIdStore(dir.Options()), new NeedsYouSpendStore(dir.Options()), new RoomSpendStore(dir.Options()), capPosts);
        TaskFeedStartup startup = new(
            rig.Harness.Store,
            rig.Tasks.Store,
            rig.Recorder,
            new NoConfirmers(),
            new ConfiguredHumanIdentity(rig.Tasks.Options.Value.HumanName),
            NullLogger<TaskFeedStartup>.Instance,
            caps: caps,
            timeProvider: rig.Clock);

        startup.Reconcile();

        Assert.Equal(NeedsYouCaps.GlobalKey, Assert.Single(capPosts.Posts).TargetKey);
    }

    /// <summary>A real store and Task service on a manual clock, a recorder for what startup posts, and a Proof of three met of four.</summary>
    private sealed class Rig : IDisposable
    {
        public Rig()
        {
            this.Clock = new ManualTimeProvider(Noon);
            this.Tasks = new TaskToolHarness(clock: this.Clock, proof: new FixedProofSource(FixedProofSource.Complete));
            this.Harness = new FeedHarness();
            this.Recorder = new RecordingFeedPublisher();
            this.Human = TaskActors.Human(this.Tasks.Options.Value);
        }

        public ManualTimeProvider Clock { get; }

        public TaskToolHarness Tasks { get; }

        public FeedHarness Harness { get; }

        public RecordingFeedPublisher Recorder { get; }

        public TaskActor Human { get; }

        /// <summary>Creates a gated Task and moves it into Needs You, at <see cref="Noon"/>.</summary>
        public TaskItem Waiting()
        {
            TaskDraft draft = new("Write the reply", "Platform", null, TaskState.InProgress) { HumanGate = true };
            TaskItem task = Assert.IsType<TaskResult.Saved>(this.Tasks.Service.Create(draft, this.Human)).Task;
            return Assert.IsType<TaskResult.Saved>(this.Tasks.Service.Update(task.Id, new TaskPatch { Status = TaskState.NeedsYou }, null, Nova)).Task;
        }

        /// <summary>Puts a <c>task-needs-you</c> row for the Task in the Feed's store.</summary>
        public FeedItem Store(TaskItem task) => FeedTestSupport.Post(
            this.Harness.Store,
            new FeedMessage(FeedSourceType.TaskNeedsYou, task.Id.ToString(), FeedTestSupport.Agent(), true, new TaskNeedsYouPayload(task.Id.ToString(), task.Title, "Platform", 3, 4)));

        /// <summary>Builds the reconciler, by default a minute after the Tasks were made.</summary>
        public TaskFeedStartup Start(RecordingFeedPublisher? recorder = null, int startMilliseconds = 60_000, FeedScopes? scopes = null)
        {
            this.Clock.UtcNow = Noon.AddMilliseconds(startMilliseconds);
            return new TaskFeedStartup(
                this.Harness.Store,
                this.Tasks.Store,
                recorder ?? this.Recorder,
                new NoConfirmers(),
                new ConfiguredHumanIdentity(this.Tasks.Options.Value.HumanName),
                NullLogger<TaskFeedStartup>.Instance,
                proofs: new FixedProofSource(FixedProofSource.ThreeOfFour),
                timeProvider: this.Clock,
                scopes: scopes);
        }

        public void Dispose()
        {
            this.Harness.Dispose();
            this.Tasks.Dispose();
        }
    }

    /// <summary>A directory in which no Team has a member who can confirm a Request.</summary>
    private sealed class NoConfirmers : IRequestConfirmers
    {
        /// <inheritdoc />
        public bool IsVerifierOf(string team, string member) => false;

        /// <inheritdoc />
        public bool TeamHasConfirmer(string team) => false;
    }
}
