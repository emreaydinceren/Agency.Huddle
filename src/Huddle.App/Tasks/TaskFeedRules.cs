using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Tasks.HumanGate;
using Agency.Huddle.App.Tasks.Views;
using Agency.Huddle.App.Teams;

namespace Agency.Huddle.App.Tasks;

/// <summary>What one Task change means for the Feed (Feed spec §6.5.1). Pure: no I/O, no clock, no queue.</summary>
internal static class TaskFeedRules
{
    /// <summary>The longest a comment's first line runs in a Worth knowing item before it is cut.</summary>
    private const int CommentLineLimit = 200;

    /// <summary>The items to post and the Notifications to resolve for <paramref name="change"/>.</summary>
    /// <param name="change">The change that was just written.</param>
    /// <param name="scope">The scope key every post carries: the Task's Project, or its Team when it has none.</param>
    /// <param name="humanName">The Human's current Name.</param>
    /// <param name="teamHasConfirmer">Whether a Team has a member who can call <c>confirm_request</c>.</param>
    /// <param name="proofOf">Evaluates a Task's Proof, for the count on a Needs You item.</param>
    /// <returns>The effects, which may be empty.</returns>
    public static FeedEffects For(TaskChange change, string scope, string humanName, Func<string, bool> teamHasConfirmer, Func<TaskItem, Proof> proofOf)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(humanName);
        ArgumentNullException.ThrowIfNull(teamHasConfirmer);
        ArgumentNullException.ThrowIfNull(proofOf);

        TaskItem? before = change.Before;
        TaskItem after = change.After;
        string id = after.Id.ToString();
        string team = after.Location.Team;
        bool byHuman = change.Actor.Kind == TaskActorKind.Human;
        FeedActor actor = ActorOf(change.Actor);
        List<FeedMessage> posts = [];
        List<FeedResolution> resolutions = [];

        if (before is null)
        {
            posts.Add(new(FeedSourceType.TaskCreated, id, actor, false, new TaskCreatedPayload(id, after.Title, team, after.Assignee), scope));
        }

        AddRelease(change, scope, actor, posts);
        AddFollowed(change, scope, actor, posts);
        bool waits = Waits(after);
        bool waited = before is not null && Waits(before);
        if (after.IsGated && before?.IsGated != true && !byHuman)
        {
            bool byHelper = change.Actor.Kind == TaskActorKind.Helper;

            // When the same change makes the Task wait in Needs You, that Notification carries the ask (one ask per Task at a time),
            // so the gate-on stays Activity with its reason rather than a Notification born resolved.
            bool notify = byHelper && !(waits && !waited);
            posts.Add(new(FeedSourceType.TaskGateOn, id, actor, notify, new TaskGatePayload(id, after.Title, team, after.Action, byHelper ? change.Reason : null), scope));
        }

        if (before is not null && GateAskEnded(change, waits && before.IsGated, waited))
        {
            resolutions.Add(new(id, FeedSourceType.TaskGateOn));
        }

        // Whoever moved it: the Human's own move is the one exception to "no Notification for the Human's own action" (Feed spec §13.2).
        if (waits && !waited)
        {
            Proof proof = proofOf(after);
            posts.Add(new(FeedSourceType.TaskNeedsYou, id, actor, true, new TaskNeedsYouPayload(id, after.Title, team, proof.MetCount, proof.Total), scope));
        }

        if (waited && !waits)
        {
            resolutions.Add(new(id, FeedSourceType.TaskNeedsYou));
        }

        AddHumanAsks(change, scope, humanName, teamHasConfirmer, actor, posts, resolutions);

        if (before is not null && (before.Status != after.Status || after.Location.Closed))
        {
            resolutions.Add(new(id, FeedSourceType.GateDecisionDue));
        }

        return new FeedEffects(posts, resolutions);
    }

    /// <summary>Adds the Activity item for a release (ADR-0088): Huddle let the Task's merge into main go ahead without an Accept.</summary>
    /// <param name="change">The change.</param>
    /// <param name="scope">The scope key the item carries.</param>
    /// <param name="actor">Who made the change.</param>
    /// <param name="posts">Receives the item.</param>
    private static void AddRelease(TaskChange change, string scope, FeedActor actor, List<FeedMessage> posts)
    {
        if (NeedsYouRelease.ScopeWordOf(change.Entry.Summary) is { } scopeWord)
        {
            string id = change.After.Id.ToString();
            posts.Add(new(FeedSourceType.TaskProceeded, id, actor, false, new TaskProceededPayload(id, change.After.Title, change.After.Location.Team, scopeWord), scope));
        }
    }

    /// <summary>
    /// Adds the Worth knowing item for a change to a Task the Human follows. Only an Agent or a Helper posts: Huddle cannot tell an
    /// outside edit from the Human's own, so neither is told. A save that changes only the <c>feed</c> switch posts nothing.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <param name="scope">The scope key the item carries.</param>
    /// <param name="actor">Who made the change.</param>
    /// <param name="posts">Receives the item.</param>
    private static void AddFollowed(TaskChange change, string scope, FeedActor actor, List<FeedMessage> posts)
    {
        TaskItem after = change.After;
        if (!after.Feed || change.Actor.Kind is not (TaskActorKind.Agent or TaskActorKind.Helper) || change.Actor == TaskActors.Huddle)
        {
            return;
        }

        string id = after.Id.ToString();
        string team = after.Location.Team;
        if (change.Kind == TaskChangeKind.Comment)
        {
            if (FirstLineOf(change.Comment) is { Length: > 0 } firstLine)
            {
                posts.Add(new(FeedSourceType.TaskCommented, id, actor, false, new TaskCommentedPayload(id, after.Title, team, firstLine), scope));
            }
        }
        else if (change.Kind == TaskChangeKind.Edit && change.Before is not null && change.Changes.Any(static field => field.Field != TaskField.Feed))
        {
            posts.Add(new(FeedSourceType.TaskChanged, id, actor, false, new TaskChangedPayload(id, after.Title, team, SummaryWithoutFeed(change), TaskChangeSentence.Of(change.Changes)), scope));
        }
    }

    /// <summary>The timeline line of a change without its "Show in Feed turned on/off" part, which the Feed card has no use for.</summary>
    /// <param name="change">The change.</param>
    private static string SummaryWithoutFeed(TaskChange change)
    {
        FieldChange? feed = change.Changes.FirstOrDefault(static field => field.Field == TaskField.Feed);
        if (feed is null)
        {
            return change.Entry.Summary;
        }

        string feedPart = TaskDiff.Summarise([feed]);
        return string.Join("; ", change.Entry.Summary.Split("; ").Where(part => !string.Equals(part, feedPart, StringComparison.Ordinal)));
    }

    /// <summary>The first line of a comment, trimmed and cut at <see cref="CommentLineLimit"/> characters with an ellipsis added when it was cut.</summary>
    /// <param name="comment">The comment text, or <see langword="null"/>.</param>
    private static string FirstLineOf(string? comment)
    {
        string text = (comment ?? string.Empty).Trim();
        int lineEnd = text.IndexOfAny(['\r', '\n']);
        string line = lineEnd < 0 ? text : text[..lineEnd].TrimEnd();
        return line.Length > CommentLineLimit ? line[..CommentLineLimit] + "…" : line;
    }

    /// <summary>
    /// Whether this change ends the question a Helper's gate-on Notification asks the Human: the gate went off, the Human decided,
    /// the Task started waiting in Needs You (that Notification supersedes this one), or the Task closed.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <param name="waits">Whether the Task now waits in Needs You.</param>
    /// <param name="waited">Whether it waited before.</param>
    private static bool GateAskEnded(TaskChange change, bool waits, bool waited) =>
        (change.Before?.IsGated == true && !change.After.IsGated)
        || change.Decision is not null
        || (waits && !waited)
        || change.After.Location.Closed;

    /// <summary>Adds the Notifications about a Task assigned to the Human and about a Request only the Human can confirm.</summary>
    /// <param name="change">The change.</param>
    /// <param name="scope">The scope key each item carries.</param>
    /// <param name="humanName">The Human's current Name.</param>
    /// <param name="teamHasConfirmer">Whether a Team has a member who can call <c>confirm_request</c>.</param>
    /// <param name="actor">Who made the change.</param>
    /// <param name="posts">Receives the items to post.</param>
    /// <param name="resolutions">Receives the Notifications to resolve.</param>
    private static void AddHumanAsks(TaskChange change, string scope, string humanName, Func<string, bool> teamHasConfirmer, FeedActor actor, List<FeedMessage> posts, List<FeedResolution> resolutions)
    {
        TaskItem? before = change.Before;
        TaskItem after = change.After;
        string id = after.Id.ToString();
        bool byHuman = change.Actor.Kind == TaskActorKind.Human;

        bool assigned = TaskQuery.NeedsYou(after, humanName);
        bool wasAssigned = before is not null && TaskQuery.NeedsYou(before, humanName);
        if (assigned && !wasAssigned && !byHuman)
        {
            posts.Add(new(FeedSourceType.TaskAssignedToYou, id, actor, true, new TaskAssignedPayload(id, after.Title, after.Location.Team, before?.Assignee), scope));
        }

        if (wasAssigned && !assigned)
        {
            resolutions.Add(new(id, FeedSourceType.TaskAssignedToYou));
        }

        bool awaits = AwaitsConfirmation(after, teamHasConfirmer, out RequestFields? fields);
        bool awaited = before is not null && AwaitsConfirmation(before, teamHasConfirmer, out _);
        if (awaits && !awaited && fields is not null)
        {
            posts.Add(new(FeedSourceType.RequestAwaitsYou, id, actor, true, new RequestAwaitsPayload(id, after.Title, after.Location.Team, fields.FromTeam, KindWord(fields.Kind)), scope));
        }

        if (awaited && !awaits)
        {
            resolutions.Add(new(id, FeedSourceType.RequestAwaitsYou));
        }
    }

    /// <summary>Whether the Notification of <paramref name="type"/> about <paramref name="task"/> still holds; used by the startup reconciler.</summary>
    /// <param name="type">The Notification's source type.</param>
    /// <param name="task">The Task now.</param>
    /// <param name="humanName">The Human's current Name.</param>
    /// <param name="teamHasConfirmer">Whether a Team has a member who can call <c>confirm_request</c>.</param>
    /// <param name="payload">The payload the Notification was written with.</param>
    /// <param name="agentExists">Whether an Agent by this Name exists; <see langword="null"/> when the caller cannot tell, which counts as it does.</param>
    /// <returns><see langword="true"/> when the Notification should stay unresolved.</returns>
    public static bool Holds(FeedSourceType type, TaskItem task, string humanName, Func<string, bool> teamHasConfirmer, FeedPayload? payload, Func<string, bool>? agentExists = null)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(humanName);
        ArgumentNullException.ThrowIfNull(teamHasConfirmer);

        return type switch
        {
            FeedSourceType.TaskWakesPaused => task.Status != TaskState.Done
                && !task.Location.Closed
                && payload is TaskWakesPausedPayload paused
                && (agentExists is null || agentExists(paused.Waiting)),
            FeedSourceType.TaskNeedsYou => Waits(task),
            FeedSourceType.TaskAssignedToYou => TaskQuery.NeedsYou(task, humanName),
            FeedSourceType.RequestAwaitsYou => AwaitsConfirmation(task, teamHasConfirmer, out _),
            FeedSourceType.TaskGateOn => task.IsGated && !task.Location.Closed && !Waits(task) && !DecidedSinceGateOn(task),
            FeedSourceType.GateDecisionDue => !task.Location.Closed
                && payload is GateDecisionPayload gate
                && string.Equals(task.Status.ToWire(), gate.FromStatus, StringComparison.Ordinal),
            _ => false,
        };
    }

    /// <summary>The Feed actor for a Task actor.</summary>
    /// <param name="actor">Who changed the Task.</param>
    private static FeedActor ActorOf(TaskActor actor) => new(
        actor.Kind switch
        {
            TaskActorKind.Human => FeedActorKind.Human,
            TaskActorKind.Agent => FeedActorKind.Agent,
            TaskActorKind.Helper => FeedActorKind.Helper,
            TaskActorKind.OutsideHuddle => FeedActorKind.OutsideHuddle,
            _ => throw new ArgumentOutOfRangeException(nameof(actor)),
        },
        actor.Name);

    /// <summary>Whether the Human accepted, asked for changes or declined after the Task's latest "human gate on" entry.</summary>
    /// <param name="task">The Task.</param>
    private static bool DecidedSinceGateOn(TaskItem task)
    {
        for (int i = task.ChangeLog.Count - 1; i >= 0; i--)
        {
            string summary = task.ChangeLog[i].Summary;
            if (summary.Contains("human gate on", StringComparison.Ordinal))
            {
                return false;
            }

            if (summary.StartsWith("accepted ", StringComparison.Ordinal)
                || summary.StartsWith("changes requested: ", StringComparison.Ordinal)
                || summary.StartsWith("declined: ", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The rule <c>NeedsYouTaskSource</c> lists by (<see cref="TaskQuery.WaitsOnHuman"/>), for a Task that is not Closed.</summary>
    /// <param name="task">The Task.</param>
    private static bool Waits(TaskItem task) =>
        !task.Location.Closed && TaskQuery.WaitsOnHuman(task);

    /// <summary>A Request in Done that is neither declined nor confirmed and that no Agent of the requesting Team can confirm.</summary>
    /// <param name="task">The Task.</param>
    /// <param name="teamHasConfirmer">Whether a Team has a member who can call <c>confirm_request</c>.</param>
    /// <param name="fields">The Request fields when the Task is a Request.</param>
    private static bool AwaitsConfirmation(TaskItem task, Func<string, bool> teamHasConfirmer, out RequestFields? fields)
    {
        if (!RequestFields.TryRead(task, out fields) || fields is null)
        {
            return false;
        }

        return task.Status == TaskState.Done
            && !task.Location.Closed
            && fields.Triage != TriageState.Declined
            && fields.ConfirmedBy.Length == 0
            && !teamHasConfirmer(fields.FromTeam);
    }

    /// <summary>The lower-case word for a Request kind.</summary>
    /// <param name="kind">The kind.</param>
    private static string KindWord(RequestKind kind) => kind switch
    {
        RequestKind.Bug => "bug",
        RequestKind.Feature => "feature",
        RequestKind.Feedback => "feedback",
        _ => "question",
    };
}
