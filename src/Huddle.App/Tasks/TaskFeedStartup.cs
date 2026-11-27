using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Profile;
using Agency.Huddle.App.Tasks.HumanGate;
using Agency.Huddle.App.Teams;

namespace Agency.Huddle.App.Tasks;

/// <summary>
/// Resolves, once at startup, the Task Notifications whose condition ended while Huddle was stopped (Feed spec §6.10):
/// a Task file edited by hand, a Task accepted or moved on elsewhere. It calls <c>Resolve</c> and wakes no Agent. After that it posts the two
/// asks that can be missing (Feed spec §13.2): a waiting Task with no open <c>task-needs-you</c>, and a pending spend cap with no open <c>spend-cap-reached</c>.
/// </summary>
internal sealed class TaskFeedStartup(
    FeedStore feedStore,
    TaskStore tasks,
    IFeedPublisher feed,
    IRequestConfirmers confirmers,
    IHumanIdentity human,
    ILogger<TaskFeedStartup> logger,
    IWakePauses? pauses = null,
    IProofSource? proofs = null,
    NeedsYouCaps? caps = null,
    TimeProvider? timeProvider = null,
    FeedScopes? scopes = null) : BackgroundService
{
    /// <summary>The Notification types that have a resolution rule.</summary>
    private static readonly FeedSourceType[] ResolvableTypes =
    [
        FeedSourceType.TaskGateOn,
        FeedSourceType.TaskNeedsYou,
        FeedSourceType.TaskAssignedToYou,
        FeedSourceType.RequestAwaitsYou,
        FeedSourceType.GateDecisionDue,

        // The hand-off and the wake budget are in memory and start fresh, but the Notification is saved and stays while the Task is open and its Agent exists:
        // it is how the Human learns the hand-off was lost. Reconcile hands each one that stays back to the wake service, which delivers nothing.
        FeedSourceType.TaskWakesPaused,
    ];

    /// <summary>
    /// When this start began, to the whole second: a Task's times (<see cref="TaskItem.Updated"/>) are written to the second, so a Task
    /// changed at or after this was changed live, and the live rule has already decided what to post for it.
    /// </summary>
    private readonly DateTimeOffset startedAt = Truncate((timeProvider ?? TimeProvider.System).GetUtcNow());

    /// <summary>Resolves every unresolved Task Notification whose Task is gone or no longer meets its condition.</summary>
    /// <param name="stoppingToken">Stops the pass when the host shuts down.</param>
    /// <returns>A task that completes when every type has been checked.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        try
        {
            this.Reconcile();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The Feed could not reconcile its Task Notifications at startup.");
        }
    }

    /// <summary>Checks each unresolved Notification against the Task as it is now.</summary>
    internal void Reconcile()
    {
        string humanName = human.Name;
        Func<string, bool>? agentExists = pauses is null ? null : pauses.AgentExists;
        foreach (FeedSourceType type in ResolvableTypes)
        {
            foreach (FeedItem item in feedStore.Unresolved(type))
            {
                TaskItem? task = TaskId.TryParse(item.TargetKey, out TaskId id) ? tasks.Get(id) : null;
                if (task is null || !TaskFeedRules.Holds(type, task, humanName, confirmers.TeamHasConfirmer, item.Payload, agentExists))
                {
                    feed.Resolve(item.TargetKey, type);
                }
                else if (type == FeedSourceType.TaskWakesPaused)
                {
                    // Only remembers the pause is open, so a later Human change or Allow more closes it. Nothing is delivered and no Agent wakes.
                    pauses?.RestorePaused(id);
                }
            }
        }

        this.PostMissingNeedsYou(humanName);
        caps?.PostMissing(feedStore);
    }

    /// <summary>
    /// Posts a <c>task-needs-you</c> from Huddle for each open Task that waits on the Human and has no unresolved one (Feed spec §13.2). A Task
    /// changed since this start began is left to the live rule: the writer is asynchronous, so a post queued moments ago is not in the store yet
    /// and would be posted twice.
    /// </summary>
    /// <param name="humanName">The Human's current Name.</param>
    private void PostMissingNeedsYou(string humanName)
    {
        HashSet<string> open = new(feedStore.Unresolved(FeedSourceType.TaskNeedsYou).Select(static item => item.TargetKey), StringComparer.Ordinal);
        foreach (TaskItem task in tasks.All)
        {
            string id = task.Id.ToString();
            if (open.Contains(id)
                || (task.Updated is { } updated && updated >= this.startedAt)
                || !TaskFeedRules.Holds(FeedSourceType.TaskNeedsYou, task, humanName, confirmers.TeamHasConfirmer, null))
            {
                continue;
            }

            Proof proof = proofs?.For(task) ?? Proof.Empty;
            feed.Post(new FeedMessage(
                FeedSourceType.TaskNeedsYou,
                id,
                FeedActor.Huddle,
                true,
                new TaskNeedsYouPayload(id, task.Title, task.Location.Team, proof.MetCount, proof.Total),
                scopes?.KeyOf(task.Location.Team, task.Location.Project) ?? NeedsYouCaps.GlobalKey));
        }
    }

    /// <summary>Cuts a time to the whole second, the precision of a Task's Change log and comment times.</summary>
    /// <param name="value">The time.</param>
    private static DateTimeOffset Truncate(DateTimeOffset value) => value.AddTicks(-(value.Ticks % TimeSpan.TicksPerSecond));
}
