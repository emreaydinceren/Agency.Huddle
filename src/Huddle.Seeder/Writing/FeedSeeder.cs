using System.Globalization;
using Agency.Huddle.App;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Helpers;
using Agency.Huddle.App.Radar;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Seeder.Model;
using Agency.Huddle.Seeder.Scenarios;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace Agency.Huddle.Seeder.Writing;

/// <summary>
/// Stores the plan's Feed through Huddle's own <see cref="FeedStore"/> (so the schema stays the app's business), and gives the Helper
/// the usage and status its Feed items describe: at its daily cap, and failing.
/// Seeder spec §5, step 4; SEED-INV-13.
/// </summary>
internal static class FeedSeeder
{
    private const int HelperCap = 50;

    /// <summary>When the seeded Feed's newest item happened: the run's own time, or three in the afternoon of a pinned <c>--today</c>.</summary>
    /// <param name="plan">The plan, which holds the run date.</param>
    /// <param name="clock">The clock.</param>
    /// <returns>The instant every item's <c>MinutesAgo</c> is measured from.</returns>
    internal static DateTimeOffset SeedTime(SeedPlan plan, TimeProvider clock)
    {
        DateTimeOffset now = clock.GetUtcNow();
        return DateOnly.FromDateTime(now.UtcDateTime) == plan.Today
            ? now
            : new DateTimeOffset(plan.Today.ToDateTime(new TimeOnly(15, 0)), TimeSpan.Zero);
    }

    /// <summary>Writes the Feed items and the Helper's state. A plan with no Feed writes nothing.</summary>
    /// <param name="plan">What to create.</param>
    /// <param name="dataDir">The data folder, which already holds <c>team.db</c>.</param>
    /// <param name="ids">The Room ids the database assigned.</param>
    /// <param name="clock">The clock the seed time comes from.</param>
    internal static void Write(SeedPlan plan, string dataDir, DatabaseResult ids, TimeProvider clock)
    {
        if (plan.Feed.Count == 0 && plan.Radar.Count == 0)
        {
            return;
        }

        IOptions<TeamOptions> options = Options.Create(new TeamOptions { DataDir = dataDir, HumanName = plan.HumanName });
        DateTimeOffset seedTime = SeedTime(plan, clock);
        try
        {
            if (plan.Feed.Count > 0)
            {
                WriteFeed(plan, dataDir, ids, options, seedTime);
            }

            // Only a Feed that tells the Helper's story gets its usage and failures; another scenario's Helper stays clean.
            if (plan.Feed.Any(static i => string.Equals(i.Target, SoftwareCoFeed.HelperId, StringComparison.Ordinal)))
            {
                WriteHelperState(options, seedTime, clock);
            }

            WriteRadar(plan, options, seedTime);
        }
        finally
        {
            SqliteConnection.ClearPool(new SqliteConnection($"Data Source={Path.Combine(dataDir, "team.db")}"));
        }
    }

    /// <summary>
    /// Stores the radar through Huddle's own <see cref="RadarStore"/>, each item under its Project's or else its Team's Feed scope key, on a clock stopped at the seed
    /// time, so every day is counted from the plan's today and a pinned <c>--today</c> gives the same list.
    /// </summary>
    private static void WriteRadar(SeedPlan plan, IOptions<TeamOptions> options, DateTimeOffset seedTime)
    {
        FeedScopes scopes = new(new ScopeIdStore(options));
        RadarStore store = new(options, new RadarEvents(), new StoppedClock(seedTime));
        foreach (SeedRadarItem item in plan.Radar)
        {
            DateOnly? on = item.DaysFromToday is { } days ? plan.Today.AddDays(days) : null;
            _ = store.Add(scopes.KeyOf(item.Team, item.Project), item.Team, item.Project, item.Title, item.Detail, on, item.Agent);
        }
    }

    private static void WriteFeed(SeedPlan plan, string dataDir, DatabaseResult ids, IOptions<TeamOptions> options, DateTimeOffset seedTime)
    {
        // Chronological, so a Notification resolved before a newer one of the same type and target was posted resolves only the older.
        List<(DateTimeOffset At, FeedCommand Command)> commands = [];
        FeedScopes scopes = new(new ScopeIdStore(options));
        foreach (SeedFeedItem item in plan.Feed)
        {
            FeedMessage message = Message(plan, item, dataDir, ids, scopes);
            commands.Add((seedTime.AddMinutes(-item.MinutesAgo), new PostCommand(message, seedTime.AddMinutes(-item.MinutesAgo))));
            if (item.ResolvedMinutesAgo is { } resolved)
            {
                DateTimeOffset at = seedTime.AddMinutes(-resolved);
                commands.Add((at, new ResolveCommand(message.TargetKey, item.Type, at)));
            }
        }

        FeedStore store = new(options);
        FeedApplyResult result = store.Apply([.. commands.OrderBy(static entry => entry.At).Select(static entry => entry.Command)]);

        // The Feed Tab marks what it has shown as seen: leave the newest eight unseen, so the bell has a count and the cards show their bar.
        IReadOnlyList<FeedItem> added = result.Added;
        if (added.Count > 8)
        {
            _ = store.Apply([new MarkTabSeenCommand(added[^9].Id, seedTime)]);
        }

        MarkFirstTeamViewSeen(plan, scopes, store, added, seedTime);
    }

    /// <summary>
    /// Marks the first Team's own Feed view seen up to its third-newest item, so that view shows an unseen bar of two items that differs from
    /// the global one. A Team with fewer than three items in its view is skipped.
    /// </summary>
    private static void MarkFirstTeamViewSeen(SeedPlan plan, FeedScopes scopes, FeedStore store, IReadOnlyList<FeedItem> added, DateTimeOffset seedTime)
    {
        foreach (SeedTeam team in plan.Teams)
        {
            IReadOnlyList<string> keys = scopes.ForTeam(team.Name);
            FeedItem[] inView = [.. added.Where(item => keys.Contains(item.Scope, StringComparer.Ordinal))];
            if (inView.Length >= 3 && scopes.TeamKeyOf(team.Name) is { } teamKey)
            {
                _ = store.Apply([new MarkTabSeenCommand(inView[^3].Id, seedTime, teamKey)]);
                return;
            }
        }
    }

    /// <summary>The Team and Project a seeded item belongs to, as its real producer would scope it; both <see langword="null"/> for a global one.</summary>
    private static (string? Team, string? Project) Belongs(SeedPlan plan, string dataDir, SeedFeedItem item)
    {
        switch (item.Type)
        {
            case FeedSourceType.DocumentChanged or FeedSourceType.NoteChanged:
                return DocumentBelongs(plan, dataDir, item.Target);
            case FeedSourceType.HelperPaused or FeedSourceType.HelperFailing:
                return (null, null);
            case FeedSourceType.RoomMention or FeedSourceType.RoomQuestion or FeedSourceType.RoomForm or FeedSourceType.RoomBudget or FeedSourceType.RoomJob
                or FeedSourceType.RoomCreated or FeedSourceType.RoomJoined or FeedSourceType.RoomArchived:
                SeedRoom room = plan.Rooms.First(r => string.Equals(r.Key, item.Target, StringComparison.Ordinal));
                return (room.Team, room.Project);
            default:
                SeedTask task = plan.Tasks.First(t => string.Equals(t.Id, item.Target, StringComparison.Ordinal));
                return (task.Location.Team, task.Location.Project);
        }
    }

    /// <summary>The document rule of <c>DocHistoryStore</c>: a file below a Team's folder belongs to its Project when it sits in one of the Team's Project folders, else to the Team; a file at the top of <c>Teams/</c> is global.</summary>
    private static (string? Team, string? Project) DocumentBelongs(SeedPlan plan, string dataDir, string relativePath)
    {
        string teamsRoot = TeamFolderPath.ResolveRoot(new TeamOptions { DataDir = dataDir });
        string fullPath = Path.GetFullPath(Path.Combine(teamsRoot, relativePath));
        if (TeamFolderPath.SegmentsBelowRoot(fullPath, teamsRoot).Length < 2
            || TeamFolderPath.Locate(fullPath, teamsRoot, (team, project) => ProjectExists(plan, team, project)) is not { } located
            || !plan.Teams.Any(team => string.Equals(team.Name, located.Team, StringComparison.OrdinalIgnoreCase)))
        {
            return (null, null);
        }

        return (located.Team, located.Project);
    }

    private static bool ProjectExists(SeedPlan plan, string team, string project) =>
        plan.Teams.Any(t => string.Equals(t.Name, team, StringComparison.OrdinalIgnoreCase) && t.Projects.Contains(project, StringComparer.OrdinalIgnoreCase));

    private static FeedMessage Message(SeedPlan plan, SeedFeedItem item, string dataDir, DatabaseResult ids, FeedScopes scopes)
    {
        FeedActor actor = new(item.ActorKind, item.Actor);
        (string target, FeedPayload payload) = item.Type switch
        {
            FeedSourceType.DocumentChanged => Document(item, dataDir),
            FeedSourceType.NoteChanged => Note(item, dataDir),
            FeedSourceType.HelperPaused => (HelperTarget(item), new HelperPausedPayload(item.Target, "Needs Human", HelperCap, 0)),
            FeedSourceType.HelperFailing => (HelperTarget(item), new HelperFailingPayload(item.Target, "Needs Human", 3, item.Detail ?? string.Empty)),
            FeedSourceType.RoomMention or FeedSourceType.RoomQuestion or FeedSourceType.RoomForm or FeedSourceType.RoomBudget or FeedSourceType.RoomJob
                or FeedSourceType.RoomCreated or FeedSourceType.RoomJoined or FeedSourceType.RoomArchived => Room(plan, item, ids),
            _ => TaskPayload(plan, item),
        };

        (string? team, string? project) = Belongs(plan, dataDir, item);
        return new FeedMessage(item.Type, target, actor, item.Notify, payload, scopes.KeyOf(team, project));
    }

    private static string HelperTarget(SeedFeedItem item) => HelperFeed.TargetOf(new HelperId(item.Target));

    private static (string Target, FeedPayload Payload) Document(SeedFeedItem item, string dataDir)
    {
        string path = Path.GetFullPath(Path.Combine(dataDir, "Teams", item.Target));
        return (path, new DocumentChangedPayload(path, "Teams", item.Target, item.Extra ?? "edited", item.Detail ?? string.Empty));
    }

    private static (string Target, FeedPayload Payload) Note(SeedFeedItem item, string dataDir)
    {
        string path = Path.GetFullPath(Path.Combine(dataDir, "Teams", item.Target));
        return (path, new NoteChangedPayload(path, "Teams", item.Target, item.Extra ?? "edited", item.Detail ?? string.Empty, item.Sources ?? []));
    }

    private static (string Target, FeedPayload Payload) Room(SeedPlan plan, SeedFeedItem item, DatabaseResult ids)
    {
        SeedRoom room = plan.Rooms.First(r => string.Equals(r.Key, item.Target, StringComparison.Ordinal));
        string id = ids.RoomIds[room.Key];
        FeedPayload payload = item.Type switch
        {
            FeedSourceType.RoomCreated => new RoomCreatedPayload(id, room.Name, room.Team, [plan.HumanName, .. room.Members]),
            FeedSourceType.RoomJoined => new RoomJoinedPayload(id, room.Name, room.Team, item.Actor),
            FeedSourceType.RoomArchived => new RoomArchivedPayload(id, room.Name, room.Team),
            _ => new RoomWaitPayload(id, room.Name, room.Team),
        };

        return (id, payload);
    }

    private static (string Target, FeedPayload Payload) TaskPayload(SeedPlan plan, SeedFeedItem item)
    {
        SeedTask task = plan.Tasks.First(t => string.Equals(t.Id, item.Target, StringComparison.Ordinal));
        string team = task.Location.Team;
        FeedPayload payload = item.Type switch
        {
            FeedSourceType.TaskAssignedToYou => new TaskAssignedPayload(task.Id, task.Title, team, null),
            FeedSourceType.TaskGateOn => item.ActorKind == FeedActorKind.Helper
                ? new TaskGatePayload(task.Id, task.Title, team, null, item.Detail)
                : new TaskGatePayload(task.Id, task.Title, team, item.Detail),
            FeedSourceType.TaskNeedsYou => NeedsYou(task, team, item.Extra),
            FeedSourceType.RequestAwaitsYou => new RequestAwaitsPayload(task.Id, task.Title, team, item.Extra ?? team, "bug"),
            FeedSourceType.GateDecisionDue => new GateDecisionPayload(task.Id, task.Title, team, item.Extra ?? "gate", item.Detail ?? string.Empty, "In Progress", "Done"),
            FeedSourceType.TaskChanged => new TaskChangedPayload(task.Id, task.Title, team, item.Extra ?? "edited", item.Detail),
            FeedSourceType.TaskCommented => new TaskCommentedPayload(task.Id, task.Title, team, item.Detail ?? "commented"),
            _ => new TaskCreatedPayload(task.Id, task.Title, team, task.Assignee),
        };

        return (task.Id, payload);
    }

    /// <summary>The Needs You payload; <paramref name="proof"/> is the Proof as <c>met/total</c> (such as <c>3/3</c>), or <see langword="null"/> for the default 4 of 4.</summary>
    private static TaskNeedsYouPayload NeedsYou(SeedTask task, string team, string? proof)
    {
        string[] parts = proof?.Split('/') ?? [];
        return parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int met)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int total)
            ? new TaskNeedsYouPayload(task.Id, task.Title, team, met, total)
            : new TaskNeedsYouPayload(task.Id, task.Title, team, 4, 4);
    }

    /// <summary>Gives the Needs Human Helper the day its items describe: its calls used up with two saves skipped, three failures in a row after a good run.</summary>
    private static void WriteHelperState(IOptions<TeamOptions> options, DateTimeOffset seedTime, TimeProvider clock)
    {
        HelperId id = new(SoftwareCoFeed.HelperId);
        HelperUsageStore usage = new(options);
        string day = clock.GetLocalNow().Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        for (int call = 0; call < HelperCap; call++)
        {
            usage.AddCall(id, day);
        }

        usage.AddSkipped(id, day);
        usage.AddSkipped(id, day);

        HelperStatusStore status = new(options);
        status.RecordSuccess(id, seedTime.AddMinutes(-38), "Turned the gate on for SUPP-0008");
        _ = status.RecordFailure(id, seedTime.AddMinutes(-13), "The adapter isn't signed in");
        _ = status.RecordFailure(id, seedTime.AddMinutes(-11), "The adapter isn't signed in");
        _ = status.RecordFailure(id, seedTime.AddMinutes(-9), "The adapter isn't signed in");
    }
}
