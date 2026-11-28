using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.Seeder.Model;

namespace Agency.Huddle.Seeder.Scenarios;

/// <summary>
/// The Feed of the <c>software-co</c> seed (Feed spec §2): what Agents and Huddle did, the asks that are waiting and the asks
/// that came and went. Every unresolved Notification is true of the rest of the seed, because Huddle resolves the ones that are not
/// when it starts: the Tasks assigned to the Human exist, the Launch crew Mention is unanswered, the gated Task carries the Helper's
/// line, and the Helper's usage and status say it is at its cap and failing.
/// Seeder spec SEED-SC-11, SEED-INV-13; Appendix A.2 (Add a Feed item).
/// </summary>
internal static class SoftwareCoFeed
{
    /// <summary>The Helper the Helper items are about.</summary>
    internal const string HelperId = "NeedsHuman";

    /// <summary>The Helper's name as it appears on a Task's timeline.</summary>
    internal const string HelperActor = "Needs Human (Helper)";

    /// <summary>
    /// Worth knowing's radar: six dated items across the next week and four heads-ups, over five Teams, three Projects and the
    /// Human's own scope, in the order an Agent added them (the last heads-up added is the first shown). Hattie's two school items are
    /// in the Kids and School Project, so that Project's Feed has a radar and the Team's Feed shows them with its own. Storefront's two
    /// are in its Checkout and Accessibility Projects, so a development Team's Feed has a radar too.
    /// </summary>
    internal static IReadOnlyList<SeedRadarItem> Radar { get; } =
    [
        new("Growth", "Pricing page review", "Maya wants your sign-off before the page is published.", 2, "Maya"),
        new("Platform", "API v2 freeze", "No breaking changes to the pagination endpoints after this day.", 5, "Marcus"),
        new(SoftwareCoHome.Team, "Museum trip consent form due", "HOME-0001: the form needs a parent's signature.", 1, "Hattie", SoftwareCoHome.Kids),
        new(SoftwareCoHome.Team, "Museum trip: Mia is back at 15:30, Sam collects", "HOME-0019. Theo packs a lunch with no nuts.", 6, "Hattie", SoftwareCoHome.Kids),
        new(SoftwareCoStorefront.Team, "Next release from main", "The coupon field and gift cards go out with it if their merges are accepted by then.", 6, "Priya", SoftwareCoStorefront.Checkout),
        new(null, "Quarterly planning", null, 0, "Owen"),
        new("Support", "Renewal emails bounced for two customers", "Dana is checking the addresses with the account owners.", null, "Dana"),
        new(SoftwareCoStorefront.Team, "Checkout has not had its contrast audit yet", "The audit lists it as not yet checked, and gift cards add to it. STOR-0010.", null, "Jonas", SoftwareCoStorefront.Accessibility),
        new(SoftwareCoHome.Team, "Bin collection moves to Wednesday this week", null, null, "Ravi"),
        new(null, "Your conference talk was accepted", "The organisers want the final slides two weeks before the event.", null, "Owen"),
    ];

    /// <summary>The Feed items, in no particular order: each says how long ago it happened.</summary>
    internal static IReadOnlyList<SeedFeedItem> All { get; } =
    [
        // Just now: a document an Agent edited, and a Helper that has started to fail.
        new(FeedSourceType.DocumentChanged, "Grace", FeedActorKind.Agent, "Platform/Engineering-Handbook.md", 3, Detail: "Added the on-call escalation steps", Extra: "edited"),
        new(FeedSourceType.HelperFailing, "Huddle", FeedActorKind.Huddle, HelperId, 9, Notify: true, Detail: "The adapter isn't signed in"),

        // Owen drafts the whole pricing breakdown: five items that the Feed Tab draws as one grouped card.
        new(FeedSourceType.TaskCreated, "Owen", FeedActorKind.Agent, "GROW-0008", 16),
        new(FeedSourceType.TaskCreated, "Owen", FeedActorKind.Agent, "GROW-0009", 15),
        new(FeedSourceType.TaskCreated, "Owen", FeedActorKind.Agent, "GROW-0010", 14),
        new(FeedSourceType.TaskCreated, "Owen", FeedActorKind.Agent, "GROW-0011", 13),
        new(FeedSourceType.TaskCreated, "Owen", FeedActorKind.Agent, "GROW-0012", 12),

        // Asks that are waiting for the Human.
        new(FeedSourceType.TaskAssignedToYou, "Grace", FeedActorKind.Agent, "PLAT-0012", 22, Notify: true),
        new(FeedSourceType.RoomMention, "Owen", FeedActorKind.Agent, "launch-crew", 31, Notify: true),
        // The two gated Tasks in Needs You: Huddle posts a task-needs-you for each at start-up when none is open (Feed spec 13.2), so the seed holds them.
        new(FeedSourceType.TaskNeedsYou, "Maya", FeedActorKind.Agent, "GROW-0017", 27, Notify: true, Extra: "0/0"),
        new(FeedSourceType.TaskNeedsYou, "Dana", FeedActorKind.Agent, "SUPP-0012", 33, Notify: true, Extra: "0/0"),
        new(FeedSourceType.TaskGateOn, SoftwareCoFeed.HelperActor, FeedActorKind.Helper, "SUPP-0008", 38, Notify: true, Detail: "Sends a follow-up to customers outside the Team"),
        new(FeedSourceType.HelperPaused, "Huddle", FeedActorKind.Huddle, HelperId, 47, Notify: true),
        new(FeedSourceType.TaskAssignedToYou, "Owen", FeedActorKind.Agent, "GROW-0013", 55, Notify: true),

        // Asks that came and went: the item stays, dimmed.
        new(FeedSourceType.TaskNeedsYou, "Maya", FeedActorKind.Agent, "GROW-0011", 70, Notify: true, ResolvedMinutesAgo: 52),
        new(FeedSourceType.GateDecisionDue, "Marcus", FeedActorKind.Agent, "PLAT-0007", 85, Notify: true, ResolvedMinutesAgo: 80, Detail: "Done needs a passing test run in the Task's Evidence.", Extra: "qa-evidence-before-done"),
        new(FeedSourceType.TaskGateOn, "Maya", FeedActorKind.Agent, "GROW-0012", 92, Detail: "Publish the pricing page"),
        new(FeedSourceType.RoomBudget, "Huddle", FeedActorKind.Huddle, "incident-0412", 120, Notify: true, ResolvedMinutesAgo: 104),
        new(FeedSourceType.HelperFailing, "Huddle", FeedActorKind.Huddle, HelperId, 600, Notify: true, ResolvedMinutesAgo: 560, Detail: "Timed out after 60 s"),

        // What happened in Rooms and documents earlier.
        new(FeedSourceType.RoomCreated, "Marcus", FeedActorKind.Agent, "chat-platform-pagination", 150),
        new(FeedSourceType.RoomJoined, "Lena", FeedActorKind.Agent, "chat-platform-pagination", 148),
        new(FeedSourceType.RoomArchived, "You", FeedActorKind.Human, "q2-retro", 200),
        new(FeedSourceType.DocumentChanged, "Alan", FeedActorKind.Agent, "Platform/API v2/Pagination.md", 260, Detail: "Checked the maximum page size against the gateway", Extra: "reviewed"),
        new(FeedSourceType.TaskCreated, "Marcus", FeedActorKind.Agent, "PLAT-0005", 300),
        new(FeedSourceType.TaskCreated, "Marcus", FeedActorKind.Agent, "PLAT-0002", 310),
        new(FeedSourceType.RequestAwaitsYou, "Dana", FeedActorKind.Agent, "PLAT-0018", 340, Notify: true, ResolvedMinutesAgo: 330, Extra: "Support"),

        // Worth knowing: changes to the three followed Tasks and two followed notes. All are older than the newest eight, so the seen mark leaves the unseen eight as they were.
        Changed("Grace", "PLAT-0004", 41, new FieldChange(TaskField.Priority, "Medium", "High")),
        new(FeedSourceType.TaskCommented, "Marcus", FeedActorKind.Agent, "PLAT-0004", 58, Detail: "Added a test for the ten-minute grace period on a rotated key."),
        new(FeedSourceType.NoteChanged, "Marcus", FeedActorKind.Agent, "Platform/API v2/Rate-Limiting.md", 66, Detail: "Documented the burst size and the key rotation window", Extra: "edited", Sources:
            [
                new("Token bucket algorithm", "https://example.com/docs/token-bucket"),
                new("Engineering handbook", "/library?root=teams&path=Platform%2FEngineering-Handbook.md"),
            ]),
        Changed("Sofia", "GROW-0002", 105, new FieldChange(TaskField.Tags, string.Empty, "onboarding")),
        new(FeedSourceType.TaskCommented, "Owen", FeedActorKind.Agent, "GROW-0002", 130, Detail: "Can the progress bar start filled by one step, so nobody sees an empty bar?"),
        Changed("Grace", "PLAT-0013", 175, new FieldChange(TaskField.Description, null, null)),
        new(FeedSourceType.NoteChanged, "Grace", FeedActorKind.Agent, "Platform/Release-Calendar.md", 230, Detail: "Moved the .NET 10 upgrade to the train in two weeks", Extra: "edited"),
    ];

    /// <summary>A followed Task's change as the live Feed posts it: the timeline line in <c>Extra</c> and the card's plain sentence in <c>Detail</c>, both built by the code the live Feed uses.</summary>
    /// <param name="actor">The Agent who changed it.</param>
    /// <param name="task">The Task id.</param>
    /// <param name="minutesAgo">How long ago.</param>
    /// <param name="change">What changed.</param>
    private static SeedFeedItem Changed(string actor, string task, int minutesAgo, FieldChange change) =>
        new(FeedSourceType.TaskChanged, actor, FeedActorKind.Agent, task, minutesAgo, Detail: TaskChangeSentence.Of([change]), Extra: TaskDiff.Summarise([change]));
}
