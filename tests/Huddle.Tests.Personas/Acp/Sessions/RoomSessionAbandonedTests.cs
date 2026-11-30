using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Acp.Sessions;
using Agency.Huddle.Contracts;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Acp.Sessions.Fakes;
using Agency.Huddle.Tests.Waiting;

namespace Agency.Huddle.Tests.Acp.Sessions;

/// <summary>
/// What a <see cref="RoomSession"/> does with a session abandoned because the Agent never answered a cancelled prompt:
/// it closes it and resumes the same conversation, or asks for an Adapter restart when the close is not confirmed.
/// </summary>
public sealed class RoomSessionAbandonedTests
{
    private static readonly WorkItem FirstItem = new("room-1", "Room 1", "Bob", "first", [], TriggerMessageId: "trigger-1");
    private static readonly WorkItem SecondItem = new("room-1", "Room 1", "Bob", "second", [], TriggerMessageId: "trigger-2");

    /// <summary>
    /// After a Stop the Agent ignored and a confirmed close, the next item resumes the same conversation instead of
    /// opening an empty one: a per-Room session from its stored entry, a shared session from the id it abandoned.
    /// </summary>
    [Theory]
    [InlineData("room-1")]
    [InlineData(null)]
    public async Task CloseConfirmed_NextItemResumesTheSameConversation(string? roomId)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeAgentSession stuck = new() { AbandonsWhenCancelled = true };
        stuck.EnqueueReplyThenHang("partial");
        FakeAgentSession resumed = new();
        resumed.EnqueueReply("back");
        FakePersonaHost host = new(stuck, ClaudeProfile()) { CanResume = true };
        host.ResumeHandler = id => string.Equals(id, stuck.SessionId, StringComparison.Ordinal) ? resumed : null;
        using TempDataDir dataDir = new();
        FakeRoomSessionOwner owner = new();
        await using RoomSessionHarness harness = CreateHarness(owner, host, roomId, dataDir);

        await RunStoppedTurnAsync(harness.Room, owner, stuck, ct);
        harness.Room.Enqueue(new QueuedWork(2, SecondItem));
        await Eventually.UntilAsync(() => owner.Written.OfType<PostMessage>().Any(posted => posted.Text == "back"), ct, timeout: TestBudgets.Standard);

        Assert.True(stuck.Disposed);
        Assert.Equal(stuck.SessionId, Assert.Single(host.ResumeCalls));
        Assert.Single(host.Sessions);
        Assert.DoesNotContain(nameof(IRoomSessionOwner.RequestAdapterRestart), owner.ReportCalls);
    }

    /// <summary>
    /// A close the Agent does not confirm asks for an Adapter restart, and nothing more runs on this session: the next
    /// item is neither opened for nor acknowledged, so the queue can deliver it to the replacement runner.
    /// </summary>
    [Fact]
    public async Task CloseNotConfirmed_AsksForARestartAndRunsNothingMore()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeAgentSession stuck = new() { AbandonsWhenCancelled = true, CloseConfirmed = false };
        stuck.EnqueueReplyThenHang("partial");
        FakePersonaHost host = new(stuck, ClaudeProfile()) { CanResume = true };
        using TempDataDir dataDir = new();
        FakeRoomSessionOwner owner = new();
        RecordingTurnScheduler scheduler = new();
        await using RoomSessionHarness harness = CreateHarness(owner, host, "room-1", dataDir, scheduler);

        await RunStoppedTurnAsync(harness.Room, owner, stuck, ct);
        await Eventually.UntilAsync(() => owner.ReportCalls.Contains(nameof(IRoomSessionOwner.RequestAdapterRestart)), ct, timeout: TestBudgets.Standard);
        harness.Room.Enqueue(new QueuedWork(2, SecondItem));

        // The wait for the restart is the first thing an admitted item does, so a short pause is enough to catch a run.
        await Task.Delay(TimeSpan.FromMilliseconds(200), ct);

        Assert.Single(host.Sessions);
        Assert.Empty(host.ResumeCalls);
        Assert.DoesNotContain(owner.Written.OfType<QueueAck>(), ack => ack.MessageIds.Contains("trigger-2"));
    }

    /// <summary>Stops a Turn only once its partial reply is out, so the Turn is known to have had activity.</summary>
    private static async Task RunStoppedTurnAsync(RoomSession room, FakeRoomSessionOwner owner, FakeAgentSession stuck, CancellationToken ct)
    {
        room.Enqueue(new QueuedWork(1, FirstItem));
        await Eventually.UntilAsync(() => owner.Written.OfType<MessageDelta>().Any(delta => delta.Text.Length > 0), ct, timeout: TestBudgets.Standard);
        await room.StopAsync("room-1", mark: 1, ct);
        await Eventually.UntilAsync(() => stuck.Disposed, ct, timeout: TestBudgets.Standard);
    }

    private static RoomSessionHarness CreateHarness(
        FakeRoomSessionOwner owner, FakePersonaHost host, string? roomId, TempDataDir dataDir, ITurnScheduler? scheduler = null) =>
        RoomSessionHarness.Create(owner, host.OpenAsync, new()
        {
            RoomId = roomId,
            Persona = new Persona("nova", "You are Nova."),
            RoomSessions = new RoomSessionStore(dataDir.Options(), NullLogger<RoomSessionStore>.Instance),
            Host = host,
            Scheduler = scheduler,
        });

    private static AdapterProfile ClaudeProfile() => new(
        Id: "claude",
        DisplayName: "Claude",
        Description: null,
        Command: "claude-agent-acp",
        Args: null,
        AdapterPath: null,
        UsesToolNamePrefix: true,
        EnvironmentOverrides: null,
        ReadsFiles: true,
        IsolateUserSettings: true,
        SessionPerRoom: true);
}
