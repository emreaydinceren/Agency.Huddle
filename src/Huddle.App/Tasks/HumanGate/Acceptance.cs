namespace Agency.Huddle.App.Tasks.HumanGate;

/// <summary>Reads whether the Human has accepted a Task from its Change log (Human gate Spec §6.5).</summary>
internal static class Acceptance
{
    private const string AcceptedPrefix = "accepted ";
    private const string OutsidePrefix = "edited outside Huddle: ";
    private const string StatusPrefix = "status: ";
    private const string IntoNeedsYou = " → Needs You";
    private const string OutOfNeedsYou = "status: Needs You → ";
    private const string PartSeparator = "; ";
    private const int HashLength = 12;

    /// <summary>The start of the Change log summary of an outside edit the Human gate refused; one after an acceptance voids it.</summary>
    public const string RefusedPrefix = "outside edit refused by Human gate: ";

    /// <summary>How many <c>accepted</c> entries the Task's Change log holds.</summary>
    /// <param name="task">The Task.</param>
    public static int AcceptedCount(TaskItem task)
    {
        ArgumentNullException.ThrowIfNull(task);
        return task.ChangeLog.Count(static entry => HashOf(entry.Summary) is not null);
    }

    /// <summary>Works out the acceptance of a Task.</summary>
    /// <param name="task">The Task.</param>
    /// <returns>
    /// <see cref="AcceptanceState.Valid"/> or <see cref="AcceptanceState.Stale"/> when the Task is in Needs You and its latest
    /// <c>accepted</c> entry follows its latest logged move into or out of Needs You (any <c>accepted</c> entry when the log holds
    /// neither) and no refused outside edit; otherwise <see cref="AcceptanceState.None"/>.
    /// </returns>
    public static AcceptanceInfo Of(TaskItem task)
    {
        ArgumentNullException.ThrowIfNull(task);

        if (task.Status != TaskState.NeedsYou)
        {
            return AcceptanceInfo.NoAcceptance;
        }

        IReadOnlyList<ChangeLogEntry> log = task.ChangeLog;
        int boundary = -1;
        int accepted = -1;
        int refused = -1;
        for (int index = 0; index < log.Count; index++)
        {
            if (log[index].Summary.StartsWith(RefusedPrefix, StringComparison.Ordinal))
            {
                refused = index;
            }

            if (MovesAcrossNeedsYou(log[index].Summary))
            {
                boundary = index;
            }

            if (HashOf(log[index].Summary) is not null)
            {
                accepted = index;
            }
        }

        // No boundary at all (a file edited while Huddle was off logs only a bare entry) leaves an accepted entry counting: Accept must never
        // refuse the entry it has itself just appended. A move out of Needs You voids an acceptance as a move in does (Spec §6.4).
        if (accepted < 0 || accepted < boundary || refused > accepted)
        {
            return AcceptanceInfo.NoAcceptance;
        }

        ChangeLogEntry entry = log[accepted];
        string? hash = HashOf(entry.Summary);
        string current = ContentFingerprint.Of(task.Title, task.Action, task.Description);
        AcceptanceState state = string.Equals(hash, current, StringComparison.Ordinal) ? AcceptanceState.Valid : AcceptanceState.Stale;
        return new AcceptanceInfo(state, entry.At, entry.Actor, hash);
    }

    /// <summary>
    /// When the Human's Accept took the Task straight to Done (a gated Task with no Action), read from its Change log: the
    /// Task is Done and its last two entries are <c>accepted</c> and the move out of Needs You, written together.
    /// </summary>
    /// <param name="task">The Task.</param>
    /// <returns>The time of that Accept, or <see langword="null"/> when the Task did not end that way.</returns>
    internal static DateTimeOffset? AcceptedIntoDoneAt(TaskItem task)
    {
        ArgumentNullException.ThrowIfNull(task);

        IReadOnlyList<ChangeLogEntry> log = task.ChangeLog;
        if (task.Status != TaskState.Done
            || log.Count < 2
            || HashOf(log[^2].Summary) is null
            || !string.Equals(log[^1].Summary, "status: Needs You → Done", StringComparison.Ordinal)
            || log[^1].At != log[^2].At
            || !string.Equals(log[^1].Actor, log[^2].Actor, StringComparison.Ordinal))
        {
            // Written together by one Accept means one time and one actor; a later move to Done by an Agent has its own.
            return null;
        }

        return log[^2].At;
    }

    /// <summary>
    /// What the Human reads for a Change log summary: <c>accepted</c> for an <c>accepted &lt;hash&gt;</c> entry, whose hash is the file's
    /// business and not the reader's, and the summary as it is for any other. The file, the log and the Agents' tools keep the hash.
    /// </summary>
    /// <param name="summary">The Change log summary.</param>
    public static string Display(string summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        return HashOf(summary) is null ? summary : AcceptedPrefix.TrimEnd();
    }

    /// <summary>True when a Change log summary records a move into or out of Needs You, also as a part of an outside edit's summary.</summary>
    /// <param name="summary">The summary.</param>
    private static bool MovesAcrossNeedsYou(string summary)
    {
        string text = summary.StartsWith(OutsidePrefix, StringComparison.Ordinal) ? summary[OutsidePrefix.Length..] : summary;
        foreach (string part in text.Split(PartSeparator))
        {
            if (part.StartsWith(StatusPrefix, StringComparison.Ordinal)
                && (part.Contains(IntoNeedsYou, StringComparison.Ordinal) || part.StartsWith(OutOfNeedsYou, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The hash of an <c>accepted &lt;hash&gt;</c> summary, or <see langword="null"/> when the summary is not one.</summary>
    /// <param name="summary">The summary.</param>
    private static string? HashOf(string summary)
    {
        if (!summary.StartsWith(AcceptedPrefix, StringComparison.Ordinal) || summary.Length != AcceptedPrefix.Length + HashLength)
        {
            return null;
        }

        string hash = summary[AcceptedPrefix.Length..];
        foreach (char c in hash)
        {
            if (!char.IsAsciiHexDigitLower(c))
            {
                return null;
            }
        }

        return hash;
    }
}
