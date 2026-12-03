using Agency.Huddle.App.Feed;

namespace Agency.Huddle.Tests.Feed;

/// <summary>Every Notification ends: an ask when its producer resolves it, a notice when the Human dismisses it (Feed spec §13.1).</summary>
public sealed class FeedNoticeTests
{
    private static readonly DateTimeOffset T0 = FeedTestSupport.T0;

    private static readonly FeedSourceType[] Asks =
    [
        FeedSourceType.TaskNeedsYou,
        FeedSourceType.TaskGateOn,
        FeedSourceType.TaskAssignedToYou,
        FeedSourceType.RequestAwaitsYou,
        FeedSourceType.GateDecisionDue,
        FeedSourceType.TaskWakesPaused,
        FeedSourceType.RoomMention,
        FeedSourceType.RoomQuestion,
        FeedSourceType.RoomForm,
        FeedSourceType.RoomBudget,
        FeedSourceType.RoomJob,
        FeedSourceType.RoomMentionHeld,
        FeedSourceType.SpendCapReached,
        FeedSourceType.PairingRequested,
        FeedSourceType.AdminRequested,
        FeedSourceType.HelperPaused,
        FeedSourceType.HelperFailing,
    ];

    private static readonly FeedSourceType[] ActivityOnly =
    [
        FeedSourceType.TaskCreated,
        FeedSourceType.RoomCreated,
        FeedSourceType.RoomJoined,
        FeedSourceType.RoomArchived,
        FeedSourceType.DocumentChanged,
        FeedSourceType.TeamMemoryNotFiled,
        FeedSourceType.AgentsMdChangeSkipped,
        FeedSourceType.DevicePaired,
        FeedSourceType.DeviceRevoked,
        FeedSourceType.TaskProceeded,
        FeedSourceType.SprintProceeded,
        FeedSourceType.TeamArchived,
        FeedSourceType.AgentConnectorsChanged,
        FeedSourceType.AgentConnectorToolGrantChanged,
        FeedSourceType.AgentBrowserChanged,
        FeedSourceType.MemoryTidied,
        FeedSourceType.JobFollowUpSet,
        FeedSourceType.TaskChanged,
        FeedSourceType.TaskCommented,
        FeedSourceType.NoteChanged,
    ];

    private static readonly FeedSourceType[] Notices =
    [
        FeedSourceType.JobGaveUp,
        FeedSourceType.SecondBrainOverCap,
        FeedSourceType.TeamRenameStuck,
        FeedSourceType.BuiltinAgentUpdateAvailable,
    ];

    /// <summary>The four notice types of the table, as a Theory's rows.</summary>
    public static TheoryData<FeedSourceType> NoticeTypes => [.. Notices];

    private static FeedMessage Notification(FeedSourceType type, string target) =>
        new(type, target, FeedActor.Huddle, true, FeedTestSupport.SamplePayload(type));

    /// <summary>Every source type is exactly one of ask, notice or activity-only, and the notices are the four of §13.1; a new unclassified type fails here.</summary>
    [Fact]
    public void SourceTypes_EachIsInExactlyOneOfAsksNoticesActivityOnly()
    {
        foreach (FeedSourceType type in Enum.GetValues<FeedSourceType>())
        {
            int kinds = (Asks.Contains(type) ? 1 : 0) + (FeedSourceTypes.IsNotice(type) ? 1 : 0) + (ActivityOnly.Contains(type) ? 1 : 0);
            Assert.True(kinds == 1, type + " is in " + kinds + " of asks, notices and activity-only; it must be in exactly one.");
        }

        Assert.Equal(Notices.Order(), Enum.GetValues<FeedSourceType>().Where(FeedSourceTypes.IsNotice).Order());
        Assert.Equal(Enum.GetValues<FeedSourceType>().Length, Asks.Length + Notices.Length + ActivityOnly.Length);
    }

    /// <summary>Dismissing a notice also resolves it, so it leaves the Needs you list.</summary>
    [Theory]
    [MemberData(nameof(NoticeTypes))]
    public void Dismiss_Notice_SetsDismissedAndResolvedAndLeavesNeedsYou(FeedSourceType type)
    {
        using FeedHarness harness = new();
        FeedItem item = FeedTestSupport.Post(harness.Store, Notification(type, "n-1"), T0);
        Assert.Single(harness.Store.Unresolved(type));

        _ = harness.Store.Apply([new DismissCommand(item.Id, T0.AddMinutes(5))]);

        FeedItem stored = Assert.Single(harness.Store.Page(new FeedQuery(null, 10, null, null)));
        Assert.Equal(T0.AddMinutes(5), stored.DismissedAt);
        Assert.Equal(T0.AddMinutes(5), stored.ResolvedAt);
        Assert.Empty(harness.Store.Unresolved(type));
    }

    /// <summary>A notice resolved before it was dismissed keeps its earlier resolution time.</summary>
    [Theory]
    [MemberData(nameof(NoticeTypes))]
    public void Dismiss_NoticeResolvedEarlier_KeepsTheEarlierResolvedAt(FeedSourceType type)
    {
        using FeedHarness harness = new();
        FeedItem item = FeedTestSupport.Post(harness.Store, Notification(type, "n-1"), T0);
        _ = harness.Store.Apply([new ResolveCommand("n-1", type, T0.AddMinutes(1))]);

        _ = harness.Store.Apply([new DismissCommand(item.Id, T0.AddMinutes(5))]);

        FeedItem stored = Assert.Single(harness.Store.Page(new FeedQuery(null, 10, null, null)));
        Assert.Equal(T0.AddMinutes(1), stored.ResolvedAt);
        Assert.Equal(T0.AddMinutes(5), stored.DismissedAt);
    }

    /// <summary>Dismissing an ask leaves it unresolved, so it stays in the Needs you list.</summary>
    [Fact]
    public void Dismiss_Ask_LeavesResolvedAtNullAndStaysInNeedsYou()
    {
        using FeedHarness harness = new();
        FeedItem item = FeedTestSupport.Post(harness.Store, FeedTestSupport.NeedsYou("GRO-1"), T0);

        _ = harness.Store.Apply([new DismissCommand(item.Id, T0.AddMinutes(5))]);

        FeedItem stored = Assert.Single(harness.Store.Page(new FeedQuery(null, 10, null, null)));
        Assert.Equal(T0.AddMinutes(5), stored.DismissedAt);
        Assert.Null(stored.ResolvedAt);
        Assert.Single(harness.Store.Unresolved(FeedSourceType.TaskNeedsYou));
    }

    /// <summary>A dismissed notice is resolved by its dismissal, so the clean-up deletes it once the retention has passed and not before.</summary>
    [Fact]
    public void RunCleanup_DismissedNotice_IsDeletedAfterRetention()
    {
        using FeedHarness harness = new();
        FeedItem item = FeedTestSupport.Post(harness.Store, Notification(FeedSourceType.JobGaveUp, "n-1"), T0.AddDays(-100));
        _ = harness.Store.Apply([new DismissCommand(item.Id, T0)]);

        harness.Clock.UtcNow = T0.AddDays(30).AddSeconds(-1);
        harness.Writer.RunCleanup();
        Assert.Single(harness.Store.Page(new FeedQuery(null, 10, null, null)));

        harness.Clock.UtcNow = T0.AddDays(30).AddSeconds(1);
        harness.Writer.RunCleanup();
        Assert.Empty(harness.Store.Page(new FeedQuery(null, 10, null, null)));
    }
}
