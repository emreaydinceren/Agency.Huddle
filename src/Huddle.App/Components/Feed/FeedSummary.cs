using System.Globalization;
using Agency.Huddle.App.Acp;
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

        // Every item about one thing reads the same way: that thing alone as the title, and under it a quiet line saying who
        // did what. Only an item that is a message and nothing else keeps a single line.
        string who = item.Actor.Kind == FeedActorKind.Human ? "You" : item.Actor.Name;
        return TaskLine(who, item) ?? RoomLine(who, item) ?? SystemLine(item);
    }

    /// <summary>An item about a Task or a document, or <see langword="null"/> for any other item.</summary>
    private static FeedSummaryLine? TaskLine(string who, FeedItem item) => item.Payload switch
    {
        TaskCreatedPayload p => Titled(TaskChip(p.Id, p.Title), who + " created it", InTeam(p.Team)),
        NoteChangedPayload p => Titled(new(FeedSegmentKind.Document, p.RelativePath, p.Path), DocumentDetail(who, p.Kind, p.Summary), null),
        DocumentChangedPayload p => Titled(DocumentChip(p), DocumentDetail(who, p.Kind, p.Summary), null),
        TaskChangedPayload p => TaskChanged(who, p),
        TaskCommentedPayload p => Titled(TaskChip(p.Id, p.Title), who + " commented: " + p.FirstLine, InTeam(p.Team)),
        TaskGatePayload p => TaskGate(who, p),
        TaskProceededPayload p => Titled(TaskChip(p.Id, p.Title), who + " proceeded under " + p.Scope + " level Run inside the Team: it merges into main without an Accept", InTeam(p.Team)),
        TaskNeedsYouPayload p => Titled(TaskChip(p.Id, p.Title), NeedsYouDetail(who, item.Actor.Kind), InTeam(p.Team)),
        TaskAssignedPayload p => Titled(TaskChip(p.Id, p.Title), who + " assigned it to you", null),
        TaskWakesPausedPayload { RoomId: not null } p => Titled(
            TaskChip(p.Id, p.Title),
            $"{who} held a hand-off: its Room is paused. The hand-off to {p.Waiting} waits. Press Continue on the Room's Budget card",
            null),
        TaskWakesPausedPayload p => Titled(
            TaskChip(p.Id, p.Title),
            $"{who} paused wake-ups: Agents changed it too many times. The hand-off to {p.Waiting} waits. Open the Task and press Allow more, or change the Task yourself",
            null),
        RequestAwaitsPayload p => Titled(TaskChip(p.Id, p.Title), who + " finished the Request from " + p.FromTeam + ": only you can confirm it", null),
        GateDecisionPayload p => Titled(TaskChip(p.Id, p.Title), who + " was stopped by a gate moving it to " + p.ToStatus + WithReason(p.Message), null),
        _ => null,
    };

    /// <summary>An item about a Room, a Sprint or a Job, or <see langword="null"/> for any other item.</summary>
    private static FeedSummaryLine? RoomLine(string who, FeedItem item) => item.Payload switch
    {
        SprintProceededPayload p => Titled(Strong("Sprint " + p.Name), who + " proceeded under " + p.Scope + " level Run inside the Team: approved without the Human", InTeam(p.Team)),
        RoomWaitPayload p => Titled(RoomChip(p.RoomId, p.RoomName ?? "a Room that was deleted"), RoomWaitDetail(who, item.SourceType), null),
        RoomMentionHeldPayload p => Titled(
            RoomChip(p.RoomId, p.RoomName ?? "a Room that was deleted"),
            $"{who} held a request to {p.Waiting}: the Room's Budget ran out. Nothing was sent to {p.Waiting}. Continue on the Room's Budget card sends it; after a restart that card is gone, so use Wake {p.Waiting}",
            null),
        RoomCreatedPayload p => Titled(RoomChip(p.RoomId, p.RoomName), who + " created it" + (Agents(p) is { } agents ? " with " + agents : string.Empty), null),
        RoomJoinedPayload p => Titled(RoomChip(p.RoomId, p.RoomName), p.Member + " joined", null),
        RoomArchivedPayload p => Titled(RoomChip(p.RoomId, p.RoomName), who + " archived it", null),
        JobGaveUpPayload p => Titled(Strong(p.Title), "Did not run: " + p.Reason, null),
        JobFollowUpSetPayload p => Titled(RoomChip(p.RoomId, p.RoomName), p.AgentName + " set a Follow-up for " + p.When, null),
        _ => null,
    };

    /// <summary>An item from a Helper, a device or Huddle itself.</summary>
    private static FeedSummaryLine SystemLine(FeedItem item) => item.Payload switch
    {
        HelperPausedPayload p => Titled(
            HelperChip(p.HelperId, p.Name),
            string.Create(CultureInfo.InvariantCulture, $"Paused: its daily cap of {p.DailyCap + p.Granted} calls is reached. Agents' Tasks are not judged until you continue or the day ends"),
            null),
        HelperFailingPayload p => Titled(
            HelperChip(p.HelperId, p.Name),
            string.Create(CultureInfo.InvariantCulture, $"Failed {p.Failures} times in a row") + WithReason(p.LastError),
            null),
        TeamMemoryNotFiledPayload p => Titled(
            HelperChip(p.HelperId, p.Name),
            "Didn't file " + p.Proposer + "'s proposal for " + p.Team + ": " + p.Reason + (p.Fact.Length > 0 ? ". The proposal: " + p.Fact : string.Empty),
            null),
        AgentsMdChangeSkippedPayload p => Titled(HelperChip(p.HelperId, p.Name), "Didn't tell Agents about " + p.Path + ": " + p.Reason, null),
        MemoryTidiedPayload p => Titled(HelperChip(p.HelperId, p.Name), MemoryTidiedDetail(p), null),
        PairingRequestedPayload p => Titled(DeviceChip(p.DeviceName), "Wants to use Huddle", null),
        AdminRequestedPayload p => Titled(DeviceChip(p.DeviceName), "Asks for admin access", null),
        DevicePairedPayload p => Titled(DeviceChip(p.DeviceName), "Was paired", null),
        DeviceRevokedPayload p => Titled(DeviceChip(p.DeviceName), DeviceEnded(p.Action), null),
        AgentConnectorsPayload p => Titled(Strong(p.Name), p.On ? "You turned on account connectors" : "You turned off account connectors", null),
        AgentConnectorToolGrantPayload p => Titled(
            Strong(p.Name),
            (p.Granted ? "You always allowed " : "You removed always allow for ") + ConnectorApprovalForm.ToolLabel(p.Server, p.Tool),
            null),
        AgentBrowserPayload p => Titled(Strong(p.Name), p.On ? "You turned its browser on" : "You turned its browser off", null),
        SecondBrainOverCapPayload p => new([Text(p.Message)], null, OmitActor: true),
        SpendCapReachedPayload p => new([Text(p.Message)], null, OmitActor: true),
        TeamArchivedPayload p => new([Text(p.Message)], null, OmitActor: true),
        TeamRenameStuckPayload p => new([Text(p.Message)], null, OmitActor: true),
        BuiltinAgentUpdatePayload p => new([Text(p.Message)], null, OmitActor: true),
        _ => new([Text("Something happened")], null, OmitActor: true),
    };

    /// <summary>The one card shape: <paramref name="title"/> alone on the first line, <paramref name="detail"/> under it.</summary>
    private static FeedSummaryLine Titled(FeedSegment title, string detail, string? context) => new([title], context, OmitActor: true, Detail: detail);

    private static string WithReason(string? reason) => reason is { Length: > 0 } ? ": " + reason : string.Empty;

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

    /// <summary>What Memory Tidy did, in the pass's own words (<c>Tidied 4 topic files and dropped 2 in 3 Memory folders.</c>), then any note on the pass.</summary>
    private static string MemoryTidiedDetail(MemoryTidiedPayload p)
    {
        string sentence = new MemoryTidyCounts(p.Tidied, p.Dropped, p.Folders).Sentence();
        string text = sentence.Length > 0 ? char.ToUpperInvariant(sentence[0]) + sentence[1..] : string.Empty;
        string stopped = p.Stopped ? " It stopped before it had looked at every folder." : string.Empty;
        string first = p.First ? " It runs once a week and keeps a copy of everything it changes. You can turn it off in Settings › Helpers." : string.Empty;
        return stopped.Length + first.Length > 0 ? text + "." + stopped + first : text;
    }

    private static string DeviceEnded(string action) => action switch
    {
        "removed" => "Was removed",
        "rotated" => "Got a new token",
        _ => "Was revoked",
    };

    private static FeedSegment DeviceChip(string name) => new(FeedSegmentKind.Device, name);

    /// <summary>The line of a Task waiting in Needs You (Feed spec §13.5): by the Human's own move, by Huddle at startup, by an edit outside Huddle (no name, since an Agent also edits files with its own tools), or by an Agent or Helper as before.</summary>
    private static string NeedsYouDetail(string who, FeedActorKind actor) => actor switch
    {
        FeedActorKind.Human => "You moved it to Needs you",
        FeedActorKind.Huddle => "It is waiting for your approval",
        FeedActorKind.OutsideHuddle => "It was moved to Needs you outside Huddle",
        _ => who + " stopped to wait for your approval",
    };

    /// <summary>
    /// A followed Task's change: the Task's title leads and the plain sentence sits under it, with the actor's Name in the sentence alone. An item stored
    /// before the sentence existed keeps the timeline's terse line under the title.
    /// </summary>
    private static FeedSummaryLine TaskChanged(string who, TaskChangedPayload p) => p.Sentence is { Length: > 0 } sentence
        ? Titled(TaskChip(p.Id, p.Title), who + " " + sentence, InTeam(p.Team))
        : Titled(TaskChip(p.Id, p.Title), who + " changed it: " + p.Summary, InTeam(p.Team));

    private static FeedSummaryLine TaskGate(string who, TaskGatePayload p)
    {
        string did = p.Action is { Length: > 0 } action ? " set the Action \"" + action + "\"" : " turned on Requires your acceptance";
        return Titled(TaskChip(p.Id, p.Title), who + did + WithReason(p.Reason), InTeam(p.Team));
    }

    private static string RoomWaitDetail(string who, FeedSourceType? type) => type switch
    {
        FeedSourceType.RoomMention => who + " mentioned you",
        FeedSourceType.RoomQuestion => who + " asked you a Question",
        FeedSourceType.RoomForm => who + " is waiting for you to fill in a Form",
        FeedSourceType.RoomJob => who + " ran a scheduled Job for you",
        _ => "It reached its Budget",
    };

    /// <summary>A document's change under its chip: <c>Marcus edited: &lt;summary&gt;</c>, or <c>Marcus edited it</c> when there is no summary.</summary>
    private static string DocumentDetail(string who, string kind, string summary)
    {
        string verb = DocumentVerb(kind);
        if (summary.Length == 0)
        {
            return who + " " + verb + " it";
        }

        // "objected to" takes its object; before a colon it reads "objected".
        string bare = verb == "objected to" ? "objected" : verb;
        return who + " " + bare + ": " + summary;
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
