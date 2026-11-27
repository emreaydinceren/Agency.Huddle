using System.Globalization;
using Microsoft.Extensions.Logging;
using Agency.Huddle.App;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Tasks;
using static Agency.Huddle.Tests.Tasks.TaskTriggerTestSupport;

namespace Agency.Huddle.Tests.Tasks;

/// <summary>
/// The outcome a wake-up reports back and what it records in the Task's activity: offline assignees,
/// spent Budgets and failed sends. Split from the former single <c>TaskTriggerServiceTests</c> class;
/// the shared harness lives in <see cref="TaskTriggerTestSupport"/>.
/// </summary>
public sealed class TaskTriggerOutcomeTests
{
    /// <summary>The Prompt the Wake button's change line is rendered from (#353).</summary>
    private const string RestartMessageKey = "task.wake.restart";

    /// <summary>
    /// Spec §10.4: an assignee who is a known Persona but has never registered (no user row) stops the
    /// wake - nothing is posted and no Room is created - while another Task's wake still posts. Green
    /// on arrival (9.4).
    /// </summary>
    [Fact]
    public async Task AssigneeNeverRegistered_NothingPosted()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        using Harness harness = await CreateHarnessAsync(dir, new TeamOptions { HumanName = "You" }, ct);
        AgentPair agents = await RegisterAgentsAsync(harness, ct);
        _ = harness.Personas.Add(new PersonaIdentity("Zeta", "Zeta", "zeta", ["Platform"]), "You are Zeta.");
        Room direct = await harness.Directory.CreateRoomAsync("Direct", [KnownIds.Human, agents.Nova.Id], ct);
        harness.Prompts.SetOverride(WakeMessageKey, "{{taskId}}");
        TaskItem blocked = harness.Seed(TestTasks.Make(id: "PLAT-0001", creator: "You", assignee: "Zeta"));
        TaskItem control = harness.Seed(TestTasks.Make(id: "PLAT-0002", creator: "You", assignee: "Nova", originRoomId: direct.Id));
        int roomsBefore = (await harness.Directory.GetRoomsAsync(ct)).Count;

        harness.Raise(blocked, HumanActor, "Status: To Do → In Progress");
        harness.Raise(control, HumanActor, "Kept");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        MessagePostedEvent post = Assert.Single(harness.Posts);
        Assert.Equal("PLAT-0002", post.Message.Text);
        Assert.Equal(roomsBefore, (await harness.Directory.GetRoomsAsync(ct)).Count);
    }

    /// <summary>Corrections-B3 D9 item 12: an Agent actor whose <see cref="TaskActor.UserId"/> is null is resolved by Name, and the wake is posted as that Agent. Green on arrival (9.4).</summary>
    [Fact]
    public async Task AgentActorWithoutUserId_ResolvedByName_PostedAsThatAgent()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        using Harness harness = await CreateHarnessAsync(dir, new TeamOptions { HumanName = "You" }, ct);
        AgentPair agents = await RegisterAgentsAsync(harness, ct);
        Room origin = await harness.Directory.CreateRoomAsync("Origin", [KnownIds.Human, agents.Kai.Id, agents.Nova.Id], ct);
        TaskItem task = harness.Seed(TestTasks.Make(creator: "You", assignee: "Nova", originRoomId: origin.Id));

        harness.Raise(task, new TaskActor(TaskActorKind.Agent, "Kai", null), "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        MessagePostedEvent post = Assert.Single(harness.Posts);
        Assert.Equal(agents.Kai.Id, post.Message.SenderId);
    }

    /// <summary>
    /// Corrections-B3 D9 item 12: an Agent actor with no user id and no user by that Name posts
    /// nothing - never falling back to the Human - while another Task's Human change still posts.
    /// Green on arrival (9.4).
    /// </summary>
    [Fact]
    public async Task AgentActorUnknown_NothingPosted_NeverAsHuman()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        using Harness harness = await CreateHarnessAsync(dir, new TeamOptions { HumanName = "You" }, ct);
        AgentPair agents = await RegisterAgentsAsync(harness, ct);
        Room origin = await harness.Directory.CreateRoomAsync("Origin", [KnownIds.Human, agents.Kai.Id, agents.Nova.Id], ct);
        harness.Prompts.SetOverride(WakeMessageKey, "{{taskId}}");
        TaskItem blocked = harness.Seed(TestTasks.Make(id: "PLAT-0001", creator: "You", assignee: "Nova", originRoomId: origin.Id));
        TaskItem control = harness.Seed(TestTasks.Make(id: "PLAT-0002", creator: "You", assignee: "Nova", originRoomId: origin.Id));

        harness.Raise(blocked, new TaskActor(TaskActorKind.Agent, "Phantom", null), "Status: To Do → In Progress");
        harness.Raise(control, HumanActor, "Kept");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        MessagePostedEvent post = Assert.Single(harness.Posts);
        Assert.Equal("PLAT-0002", post.Message.Text);
        Assert.Equal(KnownIds.Human, post.Message.SenderId);
    }

    /// <summary>
    /// Spec §10.5 outcomes and §10.7: a wake posted while the assignee is online is recorded as
    /// <see cref="WakeOutcome.Woken"/> with the Task, the assignee, the Room's id and name and the
    /// fire time, and <see cref="TaskActivity.Woken"/> is raised once with that record.
    /// </summary>
    [Fact]
    public async Task Woken_RecordedInTaskActivity_WithRoomName()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        using Harness harness = await CreateHarnessAsync(dir, new TeamOptions { HumanName = "You" }, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        harness.Gateway.SetOnline(cast.Nova.Id);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));
        List<WakeRecord> raised = [];
        harness.Activity.Woken += raised.Add;

        harness.Raise(task, HumanActor, "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        Assert.Single(harness.Posts);
        WakeRecord? record = harness.Activity.LastWake(task.Id);
        Assert.NotNull(record);
        Assert.Equal(WakeOutcome.Woken, record.Outcome);
        Assert.Equal("Nova", record.Assignee);
        Assert.Equal(cast.Room.Id, record.RoomId);
        Assert.Equal("Platform", record.RoomName);
        Assert.Equal(harness.Clock.GetUtcNow(), record.At);
        Assert.Equal(record, Assert.Single(raised));
    }

    /// <summary>Spec §10.5: an offline assignee is still posted to, and the outcome is <see cref="WakeOutcome.Offline"/>, with the Room recorded.</summary>
    [Fact]
    public async Task AssigneeOffline_PostedAndOutcomeOffline()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        using Harness harness = await CreateHarnessAsync(dir, new TeamOptions { HumanName = "You" }, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));

        harness.Raise(task, cast.KaiActor, "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        Assert.Single(harness.Posts);
        WakeRecord? record = harness.Activity.LastWake(task.Id);
        Assert.NotNull(record);
        Assert.Equal(WakeOutcome.Offline, record.Outcome);
        Assert.Equal(cast.Room.Id, record.RoomId);
    }

    /// <summary>
    /// Spec §10.5 and corrections-B3 D9 item 14: the Room's Budget is spent by an Agent-authored
    /// Message after the last Human one, so Kai's wake is refused with <c>BudgetExhausted</c>. The
    /// outcome is <see cref="WakeOutcome.BudgetSpent"/> with the Room recorded, nothing escapes as an
    /// error, and the Task wake is refunded.
    /// </summary>
    [Fact]
    public async Task RoomBudgetSpent_OutcomeBudgetSpent_NoThrow()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You", AgentMessageBudget = 1 };
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        _ = await harness.Chat.PostAsync(cast.Room.Id, cast.Kai.Id, "Working on it.", ct: ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));

        harness.Raise(task, cast.KaiActor, "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        MessagePostedEvent only = Assert.Single(harness.Posts);
        Assert.Equal("Working on it.", only.Message.Text);
        WakeRecord? record = harness.Activity.LastWake(task.Id);
        Assert.NotNull(record);
        Assert.Equal(WakeOutcome.BudgetSpent, record.Outcome);
        Assert.Equal(cast.Room.Id, record.RoomId);
        Assert.Equal("Platform", record.RoomName);
        Assert.Equal(0, harness.Activity.Budget(task.Id).Used);
        Assert.DoesNotContain(harness.Logger.Entries, e => e.Level >= LogLevel.Error);
    }

    /// <summary>Spec §10.6: an Agent's change to a Task whose wake budget is spent is <see cref="WakeOutcome.WakePaused"/> - recorded with no Room, and nothing posted.</summary>
    [Fact]
    public async Task WakeBudgetSpent_OutcomeWakePaused_NoRoom()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You" };
        options.Tasks.AgentWakeBudget = 1;
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));
        Assert.True(harness.Activity.TryConsumeAgentWake(task.Id));

        harness.Raise(task, cast.KaiActor, "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        Assert.Empty(harness.Posts);
        WakeRecord? record = harness.Activity.LastWake(task.Id);
        Assert.NotNull(record);
        Assert.Equal(WakeOutcome.WakePaused, record.Outcome);
        Assert.Equal("Nova", record.Assignee);
        Assert.Null(record.RoomId);
        Assert.Null(record.RoomName);
    }

    /// <summary>The pause Notification about a Task carries that Task's Team scope.</summary>
    [Fact]
    public async Task WakeBudgetSpent_Notification_CarriesTheTasksScope()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You" };
        options.Tasks.AgentWakeBudget = 1;
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        harness.Prompts.SetOverride(WakeMessageKey, "{{taskId}}");
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id, location: new TaskLocation("Platform", "Site", false)));
        Assert.True(harness.Activity.TryConsumeAgentWake(task.Id));

        harness.Raise(task, cast.KaiActor, "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        FeedMessage notice = Assert.Single(harness.Feed.Posts);
        Assert.Equal(harness.Scopes.KeyOf("Platform", "Site"), notice.Scope);
        Assert.NotEqual(Agency.Huddle.App.Teams.NeedsYouCaps.GlobalKey, notice.Scope);
        Assert.NotEqual(harness.Scopes.KeyOf("Platform", null), notice.Scope);
    }

    /// <summary>
    /// A hand-off refused by a Task's spent wake budget is not lost: the Human gets one Notification for the pause however many
    /// changes it refuses, and allowing more delivers the hand-off and closes the Notification.
    /// </summary>
    [Fact]
    public async Task WakeBudgetSpent_AllowMore_DeliversTheHandOffAndClosesTheNotification()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You" };
        options.Tasks.AgentWakeBudget = 1;
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        harness.Prompts.SetOverride(WakeMessageKey, "{{taskId}}");
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));
        Assert.True(harness.Activity.TryConsumeAgentWake(task.Id));

        harness.Raise(task, cast.KaiActor, "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();
        harness.Raise(task, cast.KaiActor, "Status: In Progress → Review");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        Assert.Empty(harness.Posts);
        FeedMessage notice = Assert.Single(harness.Feed.Posts);
        Assert.Equal(FeedSourceType.TaskWakesPaused, notice.SourceType);
        Assert.True(notice.Notify);
        Assert.Equal(task.Id.ToString(), notice.TargetKey);

        harness.Activity.Grant(task.Id);
        await harness.Trigger.WhenIdleAsync();

        MessagePostedEvent post = Assert.Single(harness.Posts);
        Assert.Equal(task.Id.ToString(), post.Message.Text);
        Assert.Equal(cast.Kai.Id, post.Message.SenderId);
        Assert.Equal(new FeedResolution(task.Id.ToString(), FeedSourceType.TaskWakesPaused), Assert.Single(harness.Feed.Resolutions));
        Assert.Equal(WakeOutcome.Offline, harness.Activity.LastWake(task.Id)?.Outcome);
    }

    /// <summary>
    /// #353: after a restart the open pause Notification is handed back to the service. That delivers nothing, posts nothing and wakes no Agent,
    /// and a Human's change to the Task then closes the Notification.
    /// </summary>
    [Fact]
    public async Task RestorePaused_DeliversNothing_AndAHumanChangeClosesTheNotification()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You" };
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));

        harness.Trigger.RestorePaused(task.Id);
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        Assert.Empty(harness.Posts);
        Assert.Empty(harness.Feed.Posts);
        Assert.Empty(harness.Feed.Resolutions);
        Assert.Null(harness.Activity.LastWake(task.Id));

        harness.Raise(task, HumanActor, "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        Assert.Equal(new FeedResolution(task.Id.ToString(), FeedSourceType.TaskWakesPaused), Assert.Single(harness.Feed.Resolutions));
    }

    /// <summary>#353: Allow more on a Task whose pause was restored after a restart closes the Notification, and delivers nothing because the hand-off is gone.</summary>
    [Fact]
    public async Task RestorePaused_AllowMore_ClosesTheNotificationAndDeliversNothing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You" };
        options.Tasks.AgentWakeBudget = 1;
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));
        Assert.True(harness.Activity.TryConsumeAgentWake(task.Id));
        harness.Trigger.RestorePaused(task.Id);

        harness.Activity.Grant(task.Id);
        await harness.Trigger.WhenIdleAsync();

        Assert.Equal(new FeedResolution(task.Id.ToString(), FeedSourceType.TaskWakesPaused), Assert.Single(harness.Feed.Resolutions));
        Assert.Empty(harness.Posts);
    }

    /// <summary>#353: a hand-off the wake budget refused is held, so the Wake button stays hidden; after a restart nothing is held and it shows.</summary>
    [Fact]
    public async Task IsHeld_TrueWhileAHandOffIsHeld_FalseAfterARestart()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You" };
        options.Tasks.AgentWakeBudget = 1;
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));
        TaskItem restarted = harness.Seed(TestTasks.Make(id: "PLAT-0002", assignee: "Nova", originRoomId: cast.Room.Id));
        Assert.True(harness.Activity.TryConsumeAgentWake(task.Id));

        harness.Raise(task, cast.KaiActor, "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();
        harness.Trigger.RestorePaused(restarted.Id);

        Assert.True(harness.Trigger.IsHeld(task.Id));
        Assert.False(harness.Trigger.IsHeld(restarted.Id));
    }

    /// <summary>#353: Wake after a restart wakes the Agent once, as the Human, with the general message, and closes the Notification.</summary>
    [Fact]
    public async Task WakeAsync_AfterARestart_WakesTheAgentOnceAsTheHumanAndClosesTheNotification()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You" };
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        harness.Prompts.SetOverride(WakeMessageKey, "{{assignee}}|{{taskId}}|{{actor}}|{{changes}}");
        harness.Prompts.SetOverride(RestartMessageKey, "LOST {{taskId}}");
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));
        harness.Trigger.RestorePaused(task.Id);

        string? woken = await harness.Trigger.WakeAsync(task.Id, "Nova", ct);
        string? again = await harness.Trigger.WakeAsync(task.Id, "Nova", ct);

        Assert.Equal("Nova", woken);
        Assert.Null(again);
        Assert.Equal($"Nova|{task.Id}|You|- LOST {task.Id}", Assert.Single(harness.Posts).Message.Text);
        Assert.Equal(new FeedResolution(task.Id.ToString(), FeedSourceType.TaskWakesPaused), Assert.Single(harness.Feed.Resolutions));
    }

    /// <summary>#353: a Task now assigned to someone else wakes the current assignee, and the answer names that Agent.</summary>
    [Fact]
    public async Task WakeAsync_TaskReassigned_WakesTheCurrentAssignee()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You" };
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        harness.Prompts.SetOverride(WakeMessageKey, "{{assignee}}");
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));
        harness.Trigger.RestorePaused(task.Id);

        string? woken = await harness.Trigger.WakeAsync(task.Id, "Zeta", ct);

        Assert.Equal("Nova", woken);
        Assert.Equal("Nova", Assert.Single(harness.Posts).Message.Text);
    }

    /// <summary>#353: with wake-ups off, a Wake does nothing and leaves the Notification open.</summary>
    [Fact]
    public async Task WakeAsync_WakeUpsOff_WakesNobodyAndKeepsTheNotification()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You" };
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));
        harness.Trigger.RestorePaused(task.Id);
        options.Tasks.WakeEnabled = false;

        string? woken = await harness.Trigger.WakeAsync(task.Id, "Nova", ct);

        Assert.Null(woken);
        Assert.Empty(harness.Posts);
        Assert.Empty(harness.Feed.Resolutions);
    }

    /// <summary>
    /// #353: a hand-off refused by a paused Room posts one pause Notification per Task and Agent, naming the Room and pointing at Continue,
    /// however many changes the Room refuses. Continue closes it and delivers the hand-off.
    /// </summary>
    [Fact]
    public async Task RoomBudgetSpent_PostsOneNotification_AndContinueClosesItAndDelivers()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You", AgentMessageBudget = 1 };
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        harness.Prompts.SetOverride(WakeMessageKey, "{{taskId}}");
        _ = await harness.Chat.PostAsync(cast.Room.Id, cast.Kai.Id, "Working on it.", ct: ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));

        harness.Raise(task, cast.KaiActor, "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();
        harness.Raise(task, cast.KaiActor, "Status: In Progress → Review");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        FeedMessage notice = Assert.Single(harness.Feed.Posts);
        Assert.Equal(FeedSourceType.TaskWakesPaused, notice.SourceType);
        Assert.True(notice.Notify);
        Assert.Equal(task.Id.ToString(), notice.TargetKey);
        TaskWakesPausedPayload payload = Assert.IsType<TaskWakesPausedPayload>(notice.Payload);
        Assert.Equal("Nova", payload.Waiting);
        Assert.Equal(cast.Room.Id, payload.RoomId);
        Assert.Empty(harness.Feed.Resolutions);

        _ = await harness.Chat.ExtendBudgetAsync(cast.Room.Id, ct);
        await harness.Trigger.WhenIdleAsync();

        Assert.Equal(task.Id.ToString(), harness.Posts[^1].Message.Text);
        Assert.Equal(new FeedResolution(task.Id.ToString(), FeedSourceType.TaskWakesPaused), Assert.Single(harness.Feed.Resolutions));
    }

    /// <summary>A Human's change wakes the assignee itself, so the hand-off that was waiting is dropped, not delivered as a second wake, and the pause is over.</summary>
    [Fact]
    public async Task WakeBudgetSpent_HumanChange_WakesOnceAndClosesTheNotification()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You" };
        options.Tasks.AgentWakeBudget = 1;
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));
        Assert.True(harness.Activity.TryConsumeAgentWake(task.Id));
        harness.Raise(task, cast.KaiActor, "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        harness.Raise(task, HumanActor, "Status: In Progress → To Do");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        // Spent again, because Grant does nothing on a Task with budget left: a hand-off still held would go out here.
        Assert.True(harness.Activity.TryConsumeAgentWake(task.Id));
        harness.Activity.Grant(task.Id);
        await harness.Trigger.WhenIdleAsync();

        MessagePostedEvent post = Assert.Single(harness.Posts);
        Assert.Equal(KnownIds.Human, post.Message.SenderId);
        Assert.Equal(new FeedResolution(task.Id.ToString(), FeedSourceType.TaskWakesPaused), Assert.Single(harness.Feed.Resolutions));
    }

    /// <summary>A hand-off refused by a paused Room is delivered when the Human presses Continue, which itself re-delivers only the Room's last Message.</summary>
    [Fact]
    public async Task RoomBudgetSpent_Continue_DeliversTheHandOff()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You", AgentMessageBudget = 1 };
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        harness.Prompts.SetOverride(WakeMessageKey, "{{taskId}}");
        _ = await harness.Chat.PostAsync(cast.Room.Id, cast.Kai.Id, "Working on it.", ct: ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));
        harness.Raise(task, cast.KaiActor, "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();
        Assert.Equal(WakeOutcome.BudgetSpent, harness.Activity.LastWake(task.Id)?.Outcome);
        Assert.Single(harness.Posts);

        _ = await harness.Chat.ExtendBudgetAsync(cast.Room.Id, ct);
        await harness.Trigger.WhenIdleAsync();

        Assert.Equal(2, harness.Posts.Count);
        Assert.Equal(task.Id.ToString(), harness.Posts[^1].Message.Text);
        Assert.Equal(WakeOutcome.Offline, harness.Activity.LastWake(task.Id)?.Outcome);
    }

    /// <summary>A waiting hand-off goes stale when the Task is reassigned: allowing more does not wake the previous assignee.</summary>
    [Fact]
    public async Task WakeBudgetSpent_ReassignedMeanwhile_DoesNotWakeThePreviousAssignee()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You" };
        options.Tasks.AgentWakeBudget = 1;
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));
        Assert.True(harness.Activity.TryConsumeAgentWake(task.Id));
        harness.Raise(task, cast.KaiActor, "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        _ = harness.Replace(task with { Assignee = "Kai" });
        harness.Activity.Grant(task.Id);
        await harness.Trigger.WhenIdleAsync();

        Assert.Empty(harness.Posts);
    }

    /// <summary>Spec §10.6: ten Agent-made wakes are posted; the eleventh change is still saved, but is <see cref="WakeOutcome.WakePaused"/> and posts nothing.</summary>
    [Fact]
    public async Task TenAgentWakes_EleventhPaused_ChangeStillSaved()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        using Harness harness = await CreateHarnessAsync(dir, new TeamOptions { HumanName = "You" }, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));

        for (int i = 1; i <= 11; i++)
        {
            TaskItem saved = harness.Replace(task with { Title = string.Create(CultureInfo.InvariantCulture, $"Step {i}") });
            harness.Raise(saved, cast.KaiActor, "Title changed");
            harness.Clock.Advance(DefaultWindow);
            await harness.Trigger.WhenIdleAsync();
        }

        Assert.Equal(10, harness.Posts.Count);
        Assert.Equal("Step 11", harness.Store.Get(task.Id)?.Title);
        WakeRecord? record = harness.Activity.LastWake(task.Id);
        Assert.NotNull(record);
        Assert.Equal(WakeOutcome.WakePaused, record.Outcome);
    }

    /// <summary>Spec §10.6: <see cref="TaskActivity.Grant"/> on a paused Task lets the next Agent-made change wake the assignee again.</summary>
    [Fact]
    public async Task Grant_ResumesWaking()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You" };
        options.Tasks.AgentWakeBudget = 1;
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));

        await RaiseAndFireAsync(harness, task, cast.KaiActor, "First");
        await RaiseAndFireAsync(harness, task, cast.KaiActor, "Paused");
        WakeRecord? paused = harness.Activity.LastWake(task.Id);
        harness.Activity.Grant(task.Id);
        await harness.Trigger.WhenIdleAsync();

        Assert.Equal(2, harness.Posts.Count);
        Assert.Equal(WakeOutcome.WakePaused, paused?.Outcome);
        Assert.Equal(WakeOutcome.Offline, harness.Activity.LastWake(task.Id)?.Outcome);
    }

    /// <summary>Spec §10.6: a Human change resets the Task's wake budget, so a paused Task's next Agent-made change wakes the assignee again.</summary>
    [Fact]
    public async Task HumanChange_ResetsBudget()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You" };
        options.Tasks.AgentWakeBudget = 1;
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        harness.Prompts.SetOverride(WakeMessageKey, "{{changes}}");
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));
        Assert.True(harness.Activity.TryConsumeAgentWake(task.Id));

        await RaiseAndFireAsync(harness, task, HumanActor, "By the Human");
        await RaiseAndFireAsync(harness, task, cast.KaiActor, "By Kai");

        string[] expected = ["- By the Human", "- By Kai"];
        Assert.Equal(expected, harness.Posts.Select(p => p.Message.Text));
        Assert.Equal(1, harness.Activity.Budget(task.Id).Used);
    }

    /// <summary>Corrections-B3 D9 item 15: the budget is reset when a Human change is <b>received</b> - before any window elapses, and even when a guard (here, the Task is assigned to the Human) blocks the wake itself.</summary>
    [Fact]
    public async Task HumanChange_GuardBlocked_StillResetsBudgetOnReceipt()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        TeamOptions options = new() { HumanName = "You" };
        options.Tasks.AgentWakeBudget = 1;
        using Harness harness = await CreateHarnessAsync(dir, options, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "You", originRoomId: cast.Room.Id));
        Assert.True(harness.Activity.TryConsumeAgentWake(task.Id));

        harness.Raise(task, HumanActor, "Priority: Medium → High");
        WakeBudget onReceipt = harness.Activity.Budget(task.Id);
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        Assert.Equal(0, onReceipt.Used);
        Assert.False(onReceipt.Exhausted);
        Assert.Empty(harness.Posts);
    }

    /// <summary>Corrections-B3 D9 item 12 and Spec §10.5: an Agent actor with no user to post as is <see cref="WakeOutcome.Failed"/>, recorded with no Room - never posted as the Human.</summary>
    [Fact]
    public async Task UnknownAgentSender_OutcomeFailed_NoRoom()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        using Harness harness = await CreateHarnessAsync(dir, new TeamOptions { HumanName = "You" }, ct);
        Cast cast = await StartWakingAsync(harness, ct);
        TaskItem task = harness.Seed(TestTasks.Make(assignee: "Nova", originRoomId: cast.Room.Id));

        harness.Raise(task, new TaskActor(TaskActorKind.Agent, "Phantom", null), "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        Assert.Empty(harness.Posts);
        WakeRecord? record = harness.Activity.LastWake(task.Id);
        Assert.NotNull(record);
        Assert.Equal(WakeOutcome.Failed, record.Outcome);
        Assert.Equal("Nova", record.Assignee);
        Assert.Null(record.RoomId);
        Assert.Null(record.RoomName);
    }

    /// <summary>
    /// Spec §10.5: a <see cref="ChatException"/> other than <c>BudgetExhausted</c> - here from
    /// <see cref="ChatService.CreateRoomForAsync(IReadOnlyList{string}, CancellationToken)"/> meeting a stale Agent while creating step 4's Room -
    /// is <see cref="WakeOutcome.Failed"/>, recorded with no Room, and Kai's Task wake is not left counted.
    /// </summary>
    [Fact]
    public async Task StaleAgentWhileCreatingRoom_OutcomeFailed_NoRoom()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        using Harness harness = await CreateHarnessAsync(dir, new TeamOptions { HumanName = "You" }, ct);
        AgentPair agents = await RegisterAgentsAsync(harness, ct);
        TaskItem task = harness.Seed(TestTasks.Make(creator: "Kai", assignee: "Nova"));
        harness.Directory.HideUserId = agents.Kai.Id;

        harness.Raise(task, agents.KaiActor, "Status: To Do → In Progress");
        harness.Clock.Advance(DefaultWindow);
        await harness.Trigger.WhenIdleAsync();

        Assert.Empty(harness.Posts);
        WakeRecord? record = harness.Activity.LastWake(task.Id);
        Assert.NotNull(record);
        Assert.Equal(WakeOutcome.Failed, record.Outcome);
        Assert.Null(record.RoomId);
        Assert.Null(record.RoomName);
        Assert.Equal(0, harness.Activity.Budget(task.Id).Used);
    }
}