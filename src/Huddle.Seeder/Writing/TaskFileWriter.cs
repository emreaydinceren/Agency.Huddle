using Agency.Huddle.App.Tasks;
using Agency.Huddle.Seeder.Model;
using System.Globalization;
using System.Text;

namespace Agency.Huddle.Seeder.Writing;

/// <summary>Turns a <see cref="SeedTask"/> into the Markdown the Tasks feature reads, and decides where it goes. Seeder spec §5, step 7; SEED-INV-3 to -5.</summary>
internal static class TaskFileWriter
{
    private const string Empty = "—";

    /// <summary>The path of the Task file below the data folder, using <c>/</c>.</summary>
    /// <param name="task">The Task.</param>
    /// <returns>For example <c>Teams/Platform/API v2/_tasks/_closed/PLAT-0001.md</c>.</returns>
    internal static string RelativePath(SeedTask task)
    {
        List<string> parts = ["Teams", task.Location.Team];
        if (task.Location.Project is not null)
        {
            parts.Add(task.Location.Project);
        }

        parts.Add("_tasks");
        if (task.Closed)
        {
            parts.Add("_closed");
        }

        parts.Add(task.Id + ".md");
        return string.Join('/', parts);
    }

    /// <summary>
    /// Builds the timeline, every entry an <c>event</c>. The first entry is the Created date, the last is the Updated date, and a
    /// closed Task ends with a <c>closed</c> event, which is what the app reads as the Closed date.
    /// </summary>
    /// <param name="task">The Task.</param>
    /// <param name="today">The run date the offsets are measured from.</param>
    /// <returns>The entries, oldest first, spread evenly between the creation and last-touched times.</returns>
    internal static IReadOnlyList<TimelineEntry> BuildTimeline(SeedTask task, DateOnly today)
    {
        string worker = task.Assignee ?? task.Creator;
        List<(string Actor, TimelineEntryKind Kind, string Summary)> steps = [(task.Creator, TimelineEntryKind.Event, "created")];

        if (task.Assignee is not null)
        {
            steps.Add((task.Creator, TimelineEntryKind.Event, $"assignee: {Empty} → {task.Assignee}"));
        }

        foreach (string tag in task.Tags)
        {
            steps.Add((task.Creator, TimelineEntryKind.Event, $"tags: +{tag}"));
        }

        string[] statusChanges = [.. StatusChanges(task.Status)];
        for (int index = 0; index < statusChanges.Length; index++)
        {
            // Entries that come before the last status change (Evidence on a finished Task) are written just ahead of it.
            if (index == statusChanges.Length - 1)
            {
                steps.AddRange(task.ExtraEvents.Where(static e => e.BeforeLastStatus).Select(static e => (e.Actor, e.Kind, e.Summary)));
            }

            steps.Add((worker, TimelineEntryKind.Event, $"status: {statusChanges[index]}"));
        }

        steps.AddRange(task.ExtraEvents.Where(e => !e.BeforeLastStatus || statusChanges.Length == 0).Select(static e => (e.Actor, e.Kind, e.Summary)));

        if (task.Closed)
        {
            steps.Add((worker, TimelineEntryKind.Event, "closed"));
        }

        DateTimeOffset start = At(today, -task.CreatedDaysAgo, "09:00");
        DateTimeOffset end = At(today, -task.LastTouchedDaysAgo, "16:00");
        List<TimelineEntry> timeline = new(steps.Count);
        for (int i = 0; i < steps.Count; i++)
        {
            DateTimeOffset at = steps.Count == 1 ? start : start + ((end - start) * i / (steps.Count - 1));
            timeline.Add(new TimelineEntry(new DateTimeOffset(at.Year, at.Month, at.Day, at.Hour, at.Minute, 0, TimeSpan.Zero), steps[i].Actor, steps[i].Kind, steps[i].Summary));
        }

        return timeline;
    }

    private static void AppendRequest(StringBuilder text, SeedTaskRequest request)
    {
        text.Append("request: ").Append(request.Kind).Append('\n');
        text.Append("from_team: ").Append(Scalar(request.FromTeam)).Append('\n');
        text.Append("requester: ").Append(Scalar(request.Requester)).Append('\n');
        text.Append("triage: ").Append(Scalar(request.Triage)).Append('\n');
        text.Append("decline_reason: ").Append(Scalar(request.DeclineReason)).Append('\n');
        text.Append("confirmed_by: ").Append(Scalar(request.ConfirmedBy)).Append('\n');
    }


    /// <summary>Renders the whole Task file: front matter, description and timeline.</summary>
    /// <param name="task">The Task.</param>
    /// <param name="today">The run date the offsets are measured from.</param>
    /// <param name="originRoomId">The id of the Room named by <see cref="SeedTask.OriginRoom"/>, or <see langword="null"/>.</param>
    /// <param name="dataDir">The data folder, which turns <see cref="SeedTask.Attachments"/> into absolute paths.</param>
    /// <returns>The file text, ending in a newline.</returns>
    internal static string Render(SeedTask task, DateOnly today, string? originRoomId, string dataDir)
    {
        StringBuilder text = new();
        text.Append("---\n");
        text.Append("id: ").Append(task.Id).Append('\n');
        text.Append("title: ").Append(Scalar(task.Title)).Append('\n');
        text.Append("status: ").Append(task.Status).Append('\n');
        text.Append("priority: ").Append(task.Priority).Append('\n');
        text.Append("creator: ").Append(Scalar(task.Creator)).Append('\n');
        AppendIfPresent(text, "assignee", task.Assignee is null ? null : Scalar(task.Assignee));
        AppendIfPresent(text, "origin", originRoomId);
        AppendIfPresent(text, "parent", task.Parent);
        if (task.BlockedBy.Count > 0)
        {
            text.Append("blocked_by: [").Append(string.Join(", ", task.BlockedBy)).Append("]\n");
        }

        AppendIfPresent(text, "duplicate_of", task.DuplicateOf);
        if (task.Tags.Count > 0)
        {
            text.Append("tags:\n");
            foreach (string tag in task.Tags)
            {
                text.Append("  - ").Append(tag).Append('\n');
            }
        }

        AppendIfPresent(text, "start_date", task.StartOffset is { } start ? Date(today, start) : null);
        AppendIfPresent(text, "due_date", task.DueOffset is { } due ? Date(today, due) : null);
        AppendIfPresent(text, "sprint", task.Sprint);
        AppendIfPresent(text, "action", task.Action is null ? null : Scalar(task.Action));
        if (task.HumanGate)
        {
            text.Append("human_gate: true\n");
        }

        if (task.Feed)
        {
            text.Append("feed: true\n");
        }

        if (task.Request is { } request)
        {
            AppendRequest(text, request);
        }

        text.Append("---\n");

        string body = Description(task, dataDir);
        if (body.Length > 0)
        {
            text.Append(body).Append("\n\n");
        }

        text.Append(TaskFileFormat.TimelineHeading).Append('\n');
        foreach (TimelineEntry entry in BuildTimeline(task, today))
        {
            text.Append(TaskFileFormat.FormatTimelineEntry(entry)).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>Formats a run-date offset as <c>yyyy-MM-dd</c>.</summary>
    /// <param name="today">The run date.</param>
    /// <param name="offset">Whole days from the run date.</param>
    /// <returns>The date text.</returns>
    internal static string Date(DateOnly today, int offset) =>
        today.AddDays(offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>
    /// The description: the body, then each attachment as its own code-span line holding the absolute path. Mirrors
    /// <c>TaskAttachmentText.AppendPathLine</c>: a blank line separates the run of paths from the prose, and the paths follow
    /// one another directly.
    /// </summary>
    /// <param name="task">The Task.</param>
    /// <param name="dataDir">The data folder the attachment paths are below.</param>
    /// <returns>The description without trailing line breaks; empty when the Task has neither.</returns>
    internal static string Description(SeedTask task, string dataDir)
    {
        StringBuilder body = new(task.Body.ReplaceLineEndings("\n").Trim());
        bool afterPath = false;
        foreach (string attachment in task.Attachments)
        {
            if (body.Length > 0)
            {
                body.Append(afterPath ? "\n" : "\n\n");
            }

            body.Append('`').Append(SeedIo.Resolve(dataDir, attachment)).Append('`');
            afterPath = true;
        }

        return body.ToString();
    }

    /// <summary>A UTC instant on a run-date offset.</summary>
    /// <param name="day">The run date.</param>
    /// <param name="offset">Whole days from the run date.</param>
    /// <param name="time">The UTC time of day, <c>HH:mm</c>.</param>
    /// <returns>The instant.</returns>
    internal static DateTimeOffset At(DateOnly day, int offset, string time)
    {
        TimeOnly timeOfDay = TimeOnly.ParseExact(time, "HH:mm", CultureInfo.InvariantCulture);
        return new DateTimeOffset(day.AddDays(offset).ToDateTime(timeOfDay), TimeSpan.Zero);
    }

    private static void AppendIfPresent(StringBuilder text, string key, string? value)
    {
        if (value is not null)
        {
            text.Append(key).Append(": ").Append(value).Append('\n');
        }
    }

    private static IEnumerable<string> StatusChanges(string status) => status switch
    {
        "In Progress" => ["To Do → In Progress"],
        "Done" => ["To Do → In Progress", "In Progress → Done"],
        "Cancelled" or "Rejected" or "Duplicate" => [$"To Do → {status}"],
        _ => [],
    };

    private static string Scalar(string value)
    {
        bool needsQuotes = value.Length == 0 || value.IndexOfAny([':', '#', '\'', '"', '[', ']', '{', '}']) >= 0;
        return needsQuotes ? "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'" : value;
    }
}
