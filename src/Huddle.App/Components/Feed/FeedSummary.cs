using System.Globalization;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Helpers.MemoryTidy;

namespace Agency.Huddle.App.Components.Feed;

/// <summary>
/// The interface copy of a Feed item: the words of its first line and of a Notification's status line (Feed spec §7). Pure,
/// so the wording is pinned by tests without rendering anything.
/// </summary>
internal static class FeedSummary
{
    /// <summary>The longest a Task title runs inside its chip before it is cut with an ellipsis.</summary>
    internal const int TaskTitleLimit = 32;

    /// <summary>What an item's first line says, after the actor's Name.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The line; an item this build cannot read says only that something happened.</returns>
    public static FeedSummaryLine Of(FeedItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return item.Payload switch
        {
            TaskCreatedPayload p => new([Text("created "), TaskChip(p.Id, p.Title)], InTeam(p.Team)),
            NoteChangedPayload p => NoteChanged(item.Actor.Name, p),
            TaskChangedPayload p => TaskChanged(item.Actor.Name, p),
            TaskCommentedPayload p => new([TaskChip(p.Id, p.Title)], InTeam(p.Team), OmitActor: true, Detail: item.Actor.Name + " commented: " + p.FirstLine),
            TaskGatePayload p => TaskGate(p),
            TaskProceededPayload p => new([Text("proceeded under " + p.Scope + " level Run inside the Team: "), TaskChip(p.Id, p.Title), Text(" merges into main without an Accept")], InTeam(p.Team)),
            SprintProceededPayload p => new([Text("proceeded under " + p.Scope + " level Run inside the Team: Sprint "), Strong(p.Name), Text(" approved without the Human")], InTeam(p.Team)),
            TaskNeedsYouPayload p => TaskNeedsYou(item.Actor.Kind, p),
            TaskAssignedPayload p => new([Text("assigned you "), TaskChip(p.Id, p.Title)], null),
            TaskWakesPausedPayload { RoomId: not null } p => new(
                [Text("held a hand-off on "), TaskChip(p.Id, p.Title), Text(": its Room is paused")],
                $"The hand-off to {p.Waiting} waits. Press Continue on the Room's Budget card"),
            TaskWakesPausedPayload p => new(
                [Text("paused wake-ups on "), TaskChip(p.Id, p.Title), Text(": Agents changed it too many times")],
                $"The hand-off to {p.Waiting} waits. Open the Task and press Allow more, or change the Task yourself"),
            RequestAwaitsPayload p => new([Text("finished the Request "), TaskChip(p.Id, p.Title), Text(" from "), Strong(p.FromTeam)], "only you can confirm it"),
            GateDecisionPayload p => new([Text("was stopped by a gate moving "), TaskChip(p.Id, p.Title), Text(" to " + p.ToStatus)], p.Message),
            RoomWaitPayload p => RoomWait(item.SourceType, p),
            RoomMentionHeldPayload p => new(
                [Text("held a request to "), Strong(p.Waiting), Text(" in "), RoomChip(p.RoomId, p.RoomName ?? "a Room that was deleted"), Text(": the Room's Budget ran out")],
                $"Nothing was sent to {p.Waiting}. Continue on the Room's Budget card sends it; after a restart that card is gone, so use Wake {p.Waiting}"),
            RoomCreatedPayload p => new([Text("created "), RoomChip(p.RoomId, p.RoomName)], Agents(p)),
            RoomJoinedPayload p => new([Strong(p.Member), Text(" joined "), RoomChip(p.RoomId, p.RoomName)], null, OmitActor: true),
            RoomArchivedPayload p => new([Text("archived "), RoomChip(p.RoomId, p.RoomName)], null),
            DocumentChangedPayload p => new([Text(DocumentVerb(p.Kind) + " "), DocumentChip(p)], p.Summary.Length > 0 ? p.Summary : null),
            HelperPausedPayload p => new(
                [Text("paused "), HelperChip(p.HelperId, p.Name), Text(string.Create(CultureInfo.InvariantCulture, $": its daily cap of {p.DailyCap + p.Granted} calls is reached"))],
                "Agents' Tasks are not judged until you continue or the day ends"),
            HelperFailingPayload p => new(
                [HelperChip(p.HelperId, p.Name), Text(string.Create(CultureInfo.InvariantCulture, $" failed {p.Failures} times in a row"))],
                p.LastError.Length > 0 ? p.LastError : null),
            TeamMemoryNotFiledPayload p => new(
                [HelperChip(p.HelperId, p.Name), Text(" didn't file "), Strong(p.Proposer), Text("'s proposal for "), Strong(p.Team), Text(": " + p.Reason)],
                p.Fact,
                OmitActor: true),
            AgentsMdChangeSkippedPayload p => new(
                [HelperChip(p.HelperId, p.Name), Text(" didn't tell Agents about "), Text(p.Path), Text(": " + p.Reason)],
                null,
                OmitActor: true),
            MemoryTidiedPayload p => new([HelperChip(p.HelperId, p.Name), Text(MemoryTidiedText(p))], MemoryTidiedContext(p), OmitActor: true),
            JobGaveUpPayload p => new([Strong(p.Title), Text(" did not run: " + p.Reason)], null, OmitActor: true),
            JobFollowUpSetPayload p => new([Strong(p.AgentName), Text(" set a Follow-up in "), RoomChip(p.RoomId, p.RoomName), Text(" for " + p.When)], null, OmitActor: true),
            PairingRequestedPayload p => new([DeviceChip(p.DeviceName), Text(" wants to use Huddle")], null, OmitActor: true),
            AdminRequestedPayload p => new([DeviceChip(p.DeviceName), Text(" asks for admin access")], null, OmitActor: true),
            DevicePairedPayload p => new([DeviceChip(p.DeviceName), Text(" was paired")], null, OmitActor: true),
            DeviceRevokedPayload p => new([DeviceChip(p.DeviceName), Text(DeviceEnded(p.Action))], null, OmitActor: true),
            SecondBrainOverCapPayload p => new([Text(p.Message)], null, OmitActor: true),
            SpendCapReachedPayload p => new([Text(p.Message)], null, OmitActor: true),
            TeamArchivedPayload p => new([Text(p.Message)], null, OmitActor: true),
            TeamRenameStuckPayload p => new([Text(p.Message)], null, OmitActor: true),
            BuiltinAgentUpdatePayload p => new([Text(p.Message)], null, OmitActor: true),
            AgentConnectorsPayload p => new([Text(p.On ? "You turned on account connectors for " : "You turned off account connectors for "), Strong(p.Name)], null, OmitActor: true),
            AgentBrowserPayload p => new([Text("You turned "), Strong(p.Name), Text(p.On ? "'s browser on" : "'s browser off")], null, OmitActor: true),
            _ => new([Text("Something happened")], null, OmitActor: true),
        };
    }

    /// <summary>The status line under a Notification, or <see langword="null"/> for an Activity item.</summary>
    /// <param name="item">The item.</param>
    /// <param name="zone">The Human's time zone, for the clock times.</param>
    /// <returns>The line, or <see langword="null"/> when the item is not a Notification.</returns>
    public static FeedStatusLine? StatusOf(FeedItem item, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(zone);

        if (!item.Notify)
        {
            return null;
        }

        string opening = item.SourceType switch
        {
            FeedSourceType.RoomBudget or FeedSourceType.HelperPaused or FeedSourceType.TaskWakesPaused or FeedSourceType.RoomMentionHeld => "Paused ",
            FeedSourceType.HelperFailing => "Since ",
            FeedSourceType.JobGaveUp => "Missed ",
            _ => "Asked ",
        } + Clock(item.At, zone);
        if (item.ResolvedAt is { } resolvedAt)
        {
            return new(true, opening + " · done " + Clock(resolvedAt, zone));
        }

        return new(false, opening + item.Payload switch
        {
            TaskNeedsYouPayload p => string.Create(CultureInfo.InvariantCulture, $" · proof {p.ProofMet}/{p.ProofTotal} · waiting for you"),
            GateDecisionPayload => " · only you can move it anyway",
            RoomWaitPayload when item.SourceType == FeedSourceType.RoomBudget => " · waiting for you to continue or wrap up",
            // An Action locks the gate on, so a Helper's gate that named the step cannot be turned off (#452).
            TaskGatePayload { Action.Length: > 0 } => " · accept or decline it on the Task",
            TaskGatePayload => " · you can turn it off on the Task",
            HelperPausedPayload => " · Continue is on the Helper's card",
            TaskWakesPausedPayload or RoomMentionHeldPayload => " · after a restart, Wake is on this card",
            HelperFailingPayload => " · Tasks are not being judged",
            JobGaveUpPayload => " · it was removed without running",
            _ => " · waiting for you",
        });
    }

    /// <summary>The Team an item is about, for grouping and filtering; <see langword="null"/> for a root Room, a document or an unreadable item.</summary>
    /// <param name="payload">The item's payload.</param>
    /// <returns>The Team Name, or <see langword="null"/>.</returns>
    public static string? TeamOf(FeedPayload? payload) => payload switch
    {
        TaskCreatedPayload p => p.Team,
        TaskChangedPayload p => p.Team,
        TaskCommentedPayload p => p.Team,
        TaskGatePayload p => p.Team,
        TaskProceededPayload p => p.Team,
        SprintProceededPayload p => p.Team,
        SpendCapReachedPayload p => p.Team,
        TaskNeedsYouPayload p => p.Team,
        TaskWakesPausedPayload p => p.Team,
        TaskAssignedPayload p => p.Team,
        RequestAwaitsPayload p => p.Team,
        GateDecisionPayload p => p.Team,
        RoomWaitPayload p => p.Team,
        RoomMentionHeldPayload p => p.Team,
        RoomCreatedPayload p => p.Team,
        RoomJoinedPayload p => p.Team,
        RoomArchivedPayload p => p.Team,
        TeamMemoryNotFiledPayload p => p.Team,
        _ => null,
    };

    /// <summary>The button of a grouped line, the noun in the singular for one and the plural for more: "and 1 more Task", "and 2 more Tasks".</summary>
    /// <param name="type">The group's source type.</param>
    /// <param name="count">How many items the line leaves out.</param>
    /// <returns>The words.</returns>
    public static string MoreOf(FeedSourceType? type, int count)
    {
        (string one, string many) = NounOf(type);
        return string.Create(CultureInfo.InvariantCulture, $"and {count} more {(count == 1 ? one : many)}");
    }

    /// <summary>The noun a group of items of one type is counted in, singular then plural: <c>Task</c> and <c>Tasks</c>.</summary>
    private static (string One, string Many) NounOf(FeedSourceType? type) => type switch
    {
        FeedSourceType.TaskCreated or FeedSourceType.TaskGateOn or FeedSourceType.TaskNeedsYou
            or FeedSourceType.TaskAssignedToYou or FeedSourceType.RequestAwaitsYou or FeedSourceType.GateDecisionDue or FeedSourceType.TaskWakesPaused or FeedSourceType.TaskProceeded
            or FeedSourceType.TaskChanged or FeedSourceType.TaskCommented => ("Task", "Tasks"),
        FeedSourceType.DocumentChanged or FeedSourceType.NoteChanged => ("document", "documents"),
        FeedSourceType.HelperPaused or FeedSourceType.HelperFailing => ("Helper", "Helpers"),
        FeedSourceType.TeamMemoryNotFiled => ("proposal", "proposals"),
        FeedSourceType.AgentsMdChangeSkipped => ("AGENTS.md file", "AGENTS.md files"),
        FeedSourceType.MemoryTidied => ("Memory Tidy list", "Memory Tidy lists"),
        FeedSourceType.PairingRequested or FeedSourceType.AdminRequested or FeedSourceType.DevicePaired or FeedSourceType.DeviceRevoked => ("device", "devices"),
        FeedSourceType.RoomMention or FeedSourceType.RoomQuestion or FeedSourceType.RoomForm or FeedSourceType.RoomBudget or FeedSourceType.RoomJob or FeedSourceType.RoomMentionHeld or FeedSourceType.JobGaveUp or FeedSourceType.JobFollowUpSet
            or FeedSourceType.RoomCreated or FeedSourceType.RoomJoined or FeedSourceType.RoomArchived => ("Room", "Rooms"),
        _ => ("item", "items"),
    };

    /// <summary>What Memory Tidy did, after its name: <c> tidied 4 topic files and dropped 2 in 3 Memory folders</c>; the same words as the pass's list.</summary>
    private static string MemoryTidiedText(MemoryTidiedPayload p) => " " + new MemoryTidyCounts(p.Tidied, p.Dropped, p.Folders).Sentence();

    private static string? MemoryTidiedContext(MemoryTidiedPayload p)
    {
        string stopped = p.Stopped ? "It stopped before it had looked at every folder." : string.Empty;
        string first = p.First ? "It runs once a week and keeps a copy of everything it changes. You can turn it off in Settings › Helpers." : string.Empty;
        string both = stopped.Length > 0 && first.Length > 0 ? stopped + " " + first : stopped + first;
        return both.Length > 0 ? both : null;
    }

    private static string DeviceEnded(string action) => action switch
    {
        "removed" => " was removed",
        "rotated" => " got a new token",
        _ => " was revoked",
    };

    private static FeedSegment DeviceChip(string name) => new(FeedSegmentKind.Device, name);

    /// <summary>The line of a Task waiting in Needs You (Feed spec §13.5): by the Human's own move, by Huddle at startup, by an edit outside Huddle (no name, since an Agent also edits files with its own tools), or by an Agent or Helper as before.</summary>
    private static FeedSummaryLine TaskNeedsYou(FeedActorKind actor, TaskNeedsYouPayload p) => actor switch
    {
        FeedActorKind.Human => new([Text("moved "), TaskChip(p.Id, p.Title), Text(" to Needs you")], InTeam(p.Team)),
        FeedActorKind.Huddle => new([TaskChip(p.Id, p.Title), Text(" is waiting for your approval")], InTeam(p.Team), OmitActor: true),
        FeedActorKind.OutsideHuddle => new([TaskChip(p.Id, p.Title), Text(" was moved to Needs you outside Huddle")], InTeam(p.Team), OmitActor: true),
        _ => new([Text("stopped to wait for your approval on "), TaskChip(p.Id, p.Title)], InTeam(p.Team)),
    };

    /// <summary>
    /// A followed Task's change: the Task's title leads and the plain sentence sits under it, with the actor's Name in the sentence alone. An item stored
    /// before the sentence existed keeps its first line, the Name, the title and the timeline's terse line.
    /// </summary>
    private static FeedSummaryLine TaskChanged(string actorName, TaskChangedPayload p) => p.Sentence is { Length: > 0 } sentence
        ? new([TaskChip(p.Id, p.Title)], InTeam(p.Team), OmitActor: true, Detail: actorName + " " + sentence)
        : new([TaskChip(p.Id, p.Title), Text(": " + p.Summary)], InTeam(p.Team));

    private static FeedSummaryLine TaskGate(TaskGatePayload p)
    {
        string? context = p.Reason is { Length: > 0 } reason ? reason : InTeam(p.Team);
        return p.Action is { Length: > 0 } action
            ? new([Text("set the Action \"" + action + "\" on "), TaskChip(p.Id, p.Title)], context)
            : new([Text("turned on Requires your acceptance for "), TaskChip(p.Id, p.Title)], context);
    }

    private static FeedSummaryLine RoomWait(FeedSourceType? type, RoomWaitPayload p)
    {
        FeedSegment room = RoomChip(p.RoomId, p.RoomName ?? "a Room that was deleted");
        return type switch
        {
            FeedSourceType.RoomMention => new([Text("mentioned you in "), room], null),
            FeedSourceType.RoomQuestion => new([Text("asked you a Question in "), room], null),
            FeedSourceType.RoomForm => new([Text("is waiting for you to fill in a Form in "), room], null),
            FeedSourceType.RoomJob => new([Text("ran a scheduled Job for you in "), room], null),
            _ => new([room, Text(" reached its Budget")], null, OmitActor: false),
        };
    }

    /// <summary>A followed note's card: the document alone as the title and, under it, <c>Marcus edited: &lt;summary&gt;</c>, or <c>Marcus edited it</c> when there is no summary.</summary>
    private static FeedSummaryLine NoteChanged(string actor, NoteChangedPayload p)
    {
        string verb = DocumentVerb(p.Kind);
        string detail = actor + " " + verb + " it";
        if (p.Summary.Length > 0)
        {
            // "objected to" takes its object; before a colon it reads "objected".
            detail = actor + " " + (verb == "objected to" ? "objected" : verb) + ": " + p.Summary;
        }

        return new([new(FeedSegmentKind.Document, p.RelativePath, p.Path)], null, OmitActor: true, Detail: detail);
    }

    private static string DocumentVerb(string kind) => kind switch
    {
        "created" => "created",
        "reviewed" => "reviewed",
        "objected" => "objected to",
        _ => "edited",
    };

    /// <summary>"3 Agents" for a group Room; nothing for a one-to-one, whose name already says who is in it.</summary>
    private static string? Agents(RoomCreatedPayload p)
    {
        int count = p.Members.Count - 1;
        return count > 1 ? string.Create(CultureInfo.InvariantCulture, $"{count} Agents") : null;
    }

    private static string? InTeam(string? team) => !string.IsNullOrEmpty(team) ? "in " + team : null;

    private static string Clock(DateTimeOffset at, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(at, zone).ToString("HH:mm", CultureInfo.InvariantCulture);

    private static FeedSegment Text(string text) => new(FeedSegmentKind.Text, text);

    private static FeedSegment Strong(string text) => new(FeedSegmentKind.Strong, text);

    private static FeedSegment RoomChip(string roomId, string label) => new(FeedSegmentKind.Room, label, roomId);

    private static FeedSegment HelperChip(string helperId, string name) => new(FeedSegmentKind.Helper, name, helperId);

    private static FeedSegment DocumentChip(DocumentChangedPayload p) => new(FeedSegmentKind.Document, p.RelativePath, p.Path);

    private static FeedSegment TaskChip(string id, string title) => new(
        FeedSegmentKind.Task,
        title.Length <= TaskTitleLimit ? title : title[..(TaskTitleLimit - 1)] + "…",
        id,
        title);
}
