using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.DocHistory;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Helpers;
using Agency.Huddle.App.Radar;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.App.Tasks.Views;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Seeder.Model;
using Agency.Huddle.Tests.Acp.Fakes;

namespace Agency.Huddle.Tests.Seeder;

/// <summary>The seeded Feed loads through Huddle's own <see cref="FeedStore"/>, and every unresolved Notification is still true of the rest of the seed. Seeder spec SEED-SC-11, SEED-INV-13.</summary>
public sealed class SeedFeedTests
{
    /// <summary>SEED-SC-11, SEED-INV-13: Every planned item is stored, and the Notifications that wait are the ones the plan leaves unresolved.</summary>
    [Fact]
    public async Task Feed_StoresEveryItem_AndTheWaitingNotificationsMatchThePlan()
    {
        using SeededFolder seed = await SeededFolder.CreateAsync(TestContext.Current.CancellationToken);
        SeedPlan plan = seed.Summary.Plan;
        FeedStore store = new(seed.Options());

        IReadOnlyList<FeedItem> all = store.Page(new FeedQuery(null, 1000, null, null));
        IReadOnlyList<FeedItem> waiting = [.. all.Where(static item => item.Notify && item.ResolvedAt is null)];

        Assert.Equal(plan.Feed.Count, all.Count);
        Assert.Equal(plan.Feed.Count(static item => item.Notify && item.ResolvedMinutesAgo is null), waiting.Count);
        Assert.NotEmpty(waiting);
        Assert.Contains(all, static item => item.Notify && item.ResolvedAt is not null);
        Assert.Contains(all, static item => item.Actor.Kind == FeedActorKind.Helper);
        Assert.Equal(5, all.Count(static item => item.SourceType == FeedSourceType.TaskCreated && item.Actor.Name == "Owen"));
    }

    /// <summary>A Team's Feed is not empty: it reads the Team's own key and each of its Projects' keys, and every item it returns carries one of them.</summary>
    [Fact]
    public async Task TeamFeed_OfPlatform_HoldsItsOwnAndItsProjectsItems()
    {
        using SeededFolder seed = await SeededFolder.CreateAsync(TestContext.Current.CancellationToken);
        FeedScopes scopes = new(new ScopeIdStore(seed.Options()));
        FeedStore store = new(seed.Options());
        IReadOnlyList<string> keys = scopes.ForTeam("Platform");

        IReadOnlyList<FeedItem> items = store.Page(new FeedQuery(null, 1000, null, null, Scopes: keys));

        Assert.NotEmpty(items);
        Assert.All(items, item => Assert.Contains(item.Scope, keys));
        Assert.Contains(ExpectedKey(scopes, "Platform", null), items.Select(static item => item.Scope));
        Assert.Contains(ExpectedKey(scopes, "Platform", "API v2"), items.Select(static item => item.Scope));
    }

    /// <summary>A Project's Feed is not empty, and holds only items stored under that Project's key.</summary>
    [Fact]
    public async Task ProjectFeed_OfGrowthOnboarding_IsNotEmptyAndHoldsOnlyItsKey()
    {
        using SeededFolder seed = await SeededFolder.CreateAsync(TestContext.Current.CancellationToken);
        FeedScopes scopes = new(new ScopeIdStore(seed.Options()));
        FeedStore store = new(seed.Options());
        string key = ExpectedKey(scopes, "Growth", "Onboarding Revamp");

        IReadOnlyList<FeedItem> items = store.Page(new FeedQuery(null, 1000, null, null, Scopes: scopes.ForProject("Growth", "Onboarding Revamp")));

        Assert.NotEmpty(items);
        Assert.All(items, item => Assert.Equal(key, item.Scope));
    }

    /// <summary>The Feed holds exactly the seven seeded changes to followed items: three task-changed, two task-commented and two note-changed.</summary>
    [Fact]
    public async Task Followed_HoldsTheSeededFollowedItems()
    {
        using SeededFolder seed = await SeededFolder.CreateAsync(TestContext.Current.CancellationToken);
        FeedStore store = new(seed.Options());

        List<FeedItem> items = Followed(store);

        Assert.Equal(7, items.Count);
        Assert.All(items, static item => Assert.Equal(FeedActorKind.Agent, item.Actor.Kind));
        Assert.Equal(3, items.Count(static item => item.SourceType == FeedSourceType.TaskChanged));
        Assert.Equal(2, items.Count(static item => item.SourceType == FeedSourceType.TaskCommented));
        Assert.Equal(2, items.Count(static item => item.SourceType == FeedSourceType.NoteChanged));
    }

    /// <summary>The Tasks the followed-item changes are about are followed in their Task files, and the notes they are about say <c>feed: true</c>.</summary>
    [Fact]
    public async Task FollowedTasksAndNotes_AreMarkedInTheirFiles()
    {
        using SeededFolder seed = await SeededFolder.CreateAsync(TestContext.Current.CancellationToken);
        var options = seed.Options();
        using PersonaStore personas = new(new AgentPaths(options), new PersonaModelStore(options), new PersonaEffortStore(options), new PersonaWorkModeStore(options), NullLogger<PersonaStore>.Instance);
        using TaskStore tasks = new(options, personas, TimeProvider.System, NullLogger<TaskStore>.Instance);
        FeedStore store = new(options);

        IReadOnlyList<FeedItem> items = Followed(store);
        Assert.NotEmpty(items);

        Assert.Equal(["GROW-0002", "PLAT-0004", "PLAT-0013"], tasks.All.Where(static task => task.Feed).Select(static task => task.Id.ToString()).Order(StringComparer.Ordinal));
        foreach (FeedItem item in items.Where(static item => item.SourceType != FeedSourceType.NoteChanged))
        {
            Assert.True(TaskId.TryParse(item.TargetKey, out TaskId id));
            Assert.True(tasks.Get(id)?.Feed);
        }

        foreach (FeedItem item in items.Where(static item => item.SourceType == FeedSourceType.NoteChanged))
        {
            Assert.Equal(["---", "feed: true", "---"], File.ReadLines(item.TargetKey).Take(3));
        }
    }

    /// <summary>At least one note-changed item carries sources: a web address on example.com and a Library page.</summary>
    [Fact]
    public async Task NoteChanged_CarriesSources()
    {
        using SeededFolder seed = await SeededFolder.CreateAsync(TestContext.Current.CancellationToken);
        FeedStore store = new(seed.Options());

        IReadOnlyList<FeedItem> items = Followed(store);

        DocHistorySource[] sources = [.. items.Select(static item => item.Payload).OfType<NoteChangedPayload>().SelectMany(static payload => payload.Sources)];
        Assert.Equal(
            ["https://example.com/docs/token-bucket", "/library?root=teams&path=Platform%2FEngineering-Handbook.md"],
            sources.Select(static source => source.Url));
    }

    /// <summary>Every stored item is under the exact key its Team or Project gives: a Task's Project else its Team, a Room's Project else its Team else global, a document's Team folder or Project subfolder, anything else global.</summary>
    [Fact]
    public async Task EveryItem_IsStoredUnderTheKeyOfWhatItBelongsTo()
    {
        using SeededFolder seed = await SeededFolder.CreateAsync(TestContext.Current.CancellationToken);
        SeedPlan plan = seed.Summary.Plan;
        FeedScopes scopes = new(new ScopeIdStore(seed.Options()));
        IReadOnlyList<FeedItem> all = new FeedStore(seed.Options()).Page(new FeedQuery(null, 1000, null, null));

        foreach (FeedItem item in all)
        {
            (string? team, string? project) = Belongs(plan, item);
            string expected = team is null ? NeedsYouCaps.GlobalKey : ExpectedKey(scopes, team, project);
            Assert.Equal(expected, item.Scope);
        }

        Assert.Contains(ExpectedKey(scopes, "Platform", "API v2"), all.Select(static item => item.Scope));
        Assert.Contains(ExpectedKey(scopes, "Platform", null), all.Select(static item => item.Scope));
        Assert.Contains(all, static item => item.Scope == NeedsYouCaps.GlobalKey);
    }

    /// <summary>A Team's own Feed view is marked seen under its scope key, so it shows an unseen bar that differs from the global one.</summary>
    [Fact]
    public async Task TeamView_HasItsOwnSeenMark()
    {
        using SeededFolder seed = await SeededFolder.CreateAsync(TestContext.Current.CancellationToken);
        FeedScopes scopes = new(new ScopeIdStore(seed.Options()));
        FeedStore store = new(seed.Options());
        string key = ExpectedKey(scopes, "Platform", null);

        long teamMark = store.TabSeenUpTo(key);

        long[] ids = [.. store.Page(new FeedQuery(null, 1000, null, null, Scopes: scopes.ForTeam("Platform"))).Select(static item => item.Id).Order()];
        Assert.Equal(ids[^3], teamMark);
        Assert.Equal(2, ids.Count(id => id > teamMark));
        Assert.NotEqual(store.TabSeenUpTo(null), teamMark);
    }

    /// <summary>Feed spec §6.15: every planned radar item is open on the seed's today, each under its Project's, its Team's or the global scope key, dated ones soonest first.</summary>
    [Fact]
    public async Task Radar_StoresEveryItem_UnderItsScope()
    {
        using SeededFolder seed = await SeededFolder.CreateAsync(TestContext.Current.CancellationToken);
        SeedPlan plan = seed.Summary.Plan;
        FeedScopes scopes = new(new ScopeIdStore(seed.Options()));
        RadarStore store = new(seed.Options(), new RadarEvents(), new ManualTimeProvider(new DateTimeOffset(SeededFolder.Today.ToDateTime(new TimeOnly(15, 0)), TimeSpan.Zero), TimeZoneInfo.Utc));

        IReadOnlyList<RadarItem> open = store.Open(null);

        Assert.Equal(plan.Radar.Count, open.Count);
        Assert.All(open, item => Assert.Equal(item.Team is null ? NeedsYouCaps.GlobalKey : ExpectedKey(scopes, item.Team, item.Project), item.Scope));
        Assert.Contains(open, static item => item.Project is not null);
        DateOnly?[] dated = [.. open.Where(static item => !item.IsHeadsUp).Select(static item => item.On)];
        Assert.Equal([.. plan.Radar.Where(static item => item.DaysFromToday is not null).Select(static item => (DateOnly?)SeededFolder.Today.AddDays(item.DaysFromToday ?? 0)).Order()], dated);
    }

    /// <summary>The stored changes to followed Tasks and notes, which the Feed lists under All.</summary>
    private static List<FeedItem> Followed(FeedStore store) =>
        [.. store.Page(new FeedQuery(null, 1000, null, null)).Where(static item => item.SourceType is FeedSourceType.TaskChanged or FeedSourceType.TaskCommented or FeedSourceType.NoteChanged)];

    private static string ExpectedKey(FeedScopes scopes, string team, string? project) =>
        (project is null ? scopes.TeamKeyOf(team) : scopes.ProjectKeyOf(team, project))
        ?? throw new InvalidOperationException($"No scope id was minted for {team}/{project}.");

    private static (string? Team, string? Project) Belongs(SeedPlan plan, FeedItem item)
    {
        switch (item.Payload)
        {
            case DocumentChangedPayload document:
                return Document(document.RelativePath);
            case NoteChangedPayload note:
                return Document(note.RelativePath);
            case RoomCreatedPayload created:
                return RoomOf(plan, created.RoomName, created.Team);
            case RoomJoinedPayload joined:
                return RoomOf(plan, joined.RoomName, joined.Team);
            case RoomArchivedPayload archived:
                return RoomOf(plan, archived.RoomName, archived.Team);
            case RoomWaitPayload wait:
                return RoomOf(plan, wait.RoomName ?? string.Empty, wait.Team);
            case HelperPausedPayload or HelperFailingPayload:
                return (null, null);
            default:
                SeedTask task = plan.Tasks.Single(t => string.Equals(t.Id, item.TargetKey, StringComparison.Ordinal));
                return (task.Location.Team, task.Location.Project);
        }
    }

    private static (string? Team, string? Project) RoomOf(SeedPlan plan, string name, string? team)
    {
        SeedRoom room = plan.Rooms.First(r => string.Equals(r.Name, name, StringComparison.Ordinal) && string.Equals(r.Team, team, StringComparison.Ordinal));
        return (room.Team, room.Project);
    }

    /// <summary>The pinned owner of each seeded document: a file in the Platform folder belongs to the Team, one in <c>API v2</c> to that Project.</summary>
    private static (string? Team, string? Project) Document(string relativePath) => relativePath switch
    {
        "Platform/API v2/Pagination.md" or "Platform/API v2/Rate-Limiting.md" => ("Platform", "API v2"),
        "Platform/Engineering-Handbook.md" or "Platform/Release-Calendar.md" => ("Platform", null),
        "Home and Family/Home Maintenance/Maintenance-Calendar.md" => ("Home and Family", "Home Maintenance"),
        "Home and Family/Kids and School/outputs/School-Feed.md" => ("Home and Family", "Kids and School"),
        "Home and Family/Meals/Grocery-List.md" => ("Home and Family", "Meals"),
        "Home and Family/Holidays and Events/Trip-Budget.md" => ("Home and Family", "Holidays and Events"),
        "Storefront/Checkout/Checkout-Design.md" => ("Storefront", "Checkout"),
        "Storefront/outputs/Gift-card-release-notes.md" => ("Storefront", null),
        _ => throw new InvalidOperationException($"No pinned owner for {relativePath}."),
    };

    /// <summary>SEED-INV-13: The Helper's stored state says it is at its cap and failing, so its Feed items still hold when Huddle starts.</summary>
    [Fact]
    public async Task HelperState_MatchesItsWaitingFeedItems()
    {
        using SeededFolder seed = await SeededFolder.CreateAsync(TestContext.Current.CancellationToken);
        HelperId id = new("NeedsHuman");
        var options = seed.Options();

        HelperStatus status = new HelperStatusStore(options).Get(id);
        HelperBudget budget = new(new HelperUsageStore(options));

        Assert.Equal(3, status.ConsecutiveFailures);
        Assert.True(budget.IsPaused(id, 50));
    }

    /// <summary>SEED-INV-13: The Tasks the waiting Task Notifications name are in the state those Notifications need, so the startup reconciler leaves them alone.</summary>
    [Fact]
    public async Task WaitingTaskNotifications_HoldAgainstTheSeededTasks()
    {
        using SeededFolder seed = await SeededFolder.CreateAsync(TestContext.Current.CancellationToken);
        var options = seed.Options();
        using PersonaStore personas = new(new AgentPaths(options), new PersonaModelStore(options), new PersonaEffortStore(options), new PersonaWorkModeStore(options), NullLogger<PersonaStore>.Instance);
        using TaskStore tasks = new(options, personas, TimeProvider.System, NullLogger<TaskStore>.Instance);
        FeedStore store = new(options);
        string human = seed.Summary.Plan.HumanName;

        foreach (FeedSourceType type in new[] { FeedSourceType.TaskAssignedToYou, FeedSourceType.TaskGateOn, FeedSourceType.TaskNeedsYou })
        {
            IReadOnlyList<FeedItem> items = store.Unresolved(type);
            Assert.NotEmpty(items);
            foreach (FeedItem item in items)
            {
                Assert.True(TaskId.TryParse(item.TargetKey, out TaskId id));
                TaskItem? task = tasks.Get(id);
                Assert.NotNull(task);
                Assert.True(TaskFeedRules.Holds(type, task, human, static _ => false, item.Payload), $"{item.TargetKey} no longer holds {type}");
            }
        }
    }

    /// <summary>SEED-INV-13: Every seeded Task that waits on the Human has an unresolved <c>task-needs-you</c> item, because start-up posts one for any that lacks it and would add to the seeded Feed.</summary>
    [Fact]
    public async Task EveryTaskWaitingOnTheHuman_HasAnOpenNeedsYouItem()
    {
        using SeededFolder seed = await SeededFolder.CreateAsync(TestContext.Current.CancellationToken);
        var options = seed.Options();
        using PersonaStore personas = new(new AgentPaths(options), new PersonaModelStore(options), new PersonaEffortStore(options), new PersonaWorkModeStore(options), NullLogger<PersonaStore>.Instance);
        using TaskStore tasks = new(options, personas, TimeProvider.System, NullLogger<TaskStore>.Instance);
        FeedStore store = new(options);

        HashSet<string> open = new(store.Unresolved(FeedSourceType.TaskNeedsYou).Select(static item => item.TargetKey), StringComparer.Ordinal);
        string[] waiting = [.. tasks.All.Where(TaskQuery.WaitsOnHuman).Select(static task => task.Id.ToString()).Order(StringComparer.Ordinal)];

        Assert.NotEmpty(waiting);
        Assert.All(waiting, id => Assert.Contains(id, open));
    }
}
