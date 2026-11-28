using Agency.Huddle.App.Tasks;

namespace Agency.Huddle.App.Feed;

/// <summary>
/// The plain sentence a followed Task's Worth knowing card shows under the Task's title, built from the field changes
/// (Feed spec §6.15). The Task history keeps its terse line from <see cref="TaskDiff.Summarise"/>; this is only for the card.
/// </summary>
internal static class TaskChangeSentence
{
    private const string ListSeparator = "; ";

    /// <summary>Which change leads when a save changes several fields: the one a reader cares about most comes first.</summary>
    private static readonly TaskField[] Order =
    [
        TaskField.Status,
        TaskField.Title,
        TaskField.Assignee,
        TaskField.Priority,
        TaskField.BlockedBy,
        TaskField.Tags,
        TaskField.Action,
        TaskField.HumanGate,
        TaskField.DueDate,
        TaskField.StartDate,
        TaskField.Location,
        TaskField.Description,
    ];

    /// <summary>The sentence for a save, without the actor's Name.</summary>
    /// <param name="changes">The field changes of the save; the Show in Feed change is ignored.</param>
    /// <returns>The first change as a sentence, followed by "and N more changes" when there are others; <see langword="null"/> when nothing but the Feed switch changed.</returns>
    public static string? Of(IReadOnlyList<FieldChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        List<FieldChange> shown = [.. changes.Where(static change => change.Field != TaskField.Feed).OrderBy(static change => RankOf(change.Field))];
        if (shown.Count == 0)
        {
            return null;
        }

        int more = shown.Count - 1;

        // A tag change that both adds and removes already holds an "and"; with a count after it, a comma keeps the sentence from having two.
        string first = One(shown[0], more > 0 ? ", " : " and ");
        return more switch
        {
            0 => first,
            1 => first + " and 1 more change",
            _ => first + " and " + more.ToString(System.Globalization.CultureInfo.InvariantCulture) + " more changes",
        };
    }

    /// <summary>The position of a field in <see cref="Order"/>; a field not listed follows every listed one. <c>OrderBy</c> is stable, so those keep the order they came in.</summary>
    /// <param name="field">The field.</param>
    private static int RankOf(TaskField field)
    {
        int index = Array.IndexOf(Order, field);
        return index < 0 ? Order.Length : index;
    }

    /// <summary>One change as a sentence.</summary>
    /// <param name="change">The change.</param>
    /// <param name="both">What joins the two parts of a list change.</param>
    private static string One(FieldChange change, string both) => change.Field switch
    {
        TaskField.Tags => ListChange(change, static items => (items.Count == 1 ? "the tag " : "the tags ") + string.Join(", ", items), "added ", "removed ", both),
        TaskField.BlockedBy => ListChange(change, static items => string.Join(", ", items), "marked it blocked by ", "removed the block on ", both),
        TaskField.Status => $"moved it from {change.Old} to {change.New}",
        TaskField.Description => "edited the description",
        TaskField.Title => $"renamed it from {change.Old}",
        TaskField.Assignee => Assignee(change),
        TaskField.Location => "moved it to " + (change.New ?? string.Empty).Replace("/", " / ", StringComparison.Ordinal),
        TaskField.HumanGate => change.New is null ? "turned the human gate off" : "turned the human gate on",
        TaskField.Action => string.IsNullOrEmpty(change.New) ? "cleared the action" : "set the action: " + change.New,
        TaskField.Unknown => "edited " + change.Old,
        TaskField.DuplicateOf => string.IsNullOrEmpty(change.New) ? "cleared the duplicate mark" : "marked it a duplicate of " + change.New,
        TaskField.Rank => "moved it in the order",
        TaskField.Origin => "changed where it came from",
        _ => Scalar(change),
    };

    /// <summary>"assigned it to Marcus", "unassigned Marcus" or "reassigned it from Marcus to Owen".</summary>
    /// <param name="change">The Assignee change.</param>
    private static string Assignee(FieldChange change) => (change.Old, change.New) switch
    {
        (null or "", { Length: > 0 } to) => "assigned it to " + to,
        ({ Length: > 0 } was, null or "") => "unassigned " + was,
        _ => $"reassigned it from {change.Old} to {change.New}",
    };

    /// <summary>The sentence of a field with a value that is set, changed or cleared: "set the sprint to S-1".</summary>
    /// <param name="change">The change.</param>
    private static string Scalar(FieldChange change)
    {
        string label = TaskDiff.FieldLabel(change.Field).Replace('_', ' ');
        return (change.Old, change.New) switch
        {
            (null or "", { } to) => $"set the {label} to {to}",
            (not (null or ""), null or "") => $"cleared the {label}",
            _ => $"changed the {label} from {change.Old} to {change.New}",
        };
    }

    /// <summary>The sentence of a list field: what was added, what was removed, or both joined with <paramref name="both"/>.</summary>
    /// <param name="change">The change; its values are the lists joined with "; ".</param>
    /// <param name="name">Names a list of items, such as "the tags a, b".</param>
    /// <param name="addedVerb">Opens the added part.</param>
    /// <param name="removedVerb">Opens the removed part.</param>
    /// <param name="both">Joins the two parts.</param>
    private static string ListChange(FieldChange change, Func<List<string>, string> name, string addedVerb, string removedVerb, string both)
    {
        string[] before = Split(change.Old);
        string[] after = Split(change.New);
        List<string> added = [.. after.Except(before, StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        List<string> removed = [.. before.Except(after, StringComparer.Ordinal).Order(StringComparer.Ordinal)];

        List<string> parts = [];
        if (added.Count > 0)
        {
            parts.Add(addedVerb + name(added));
        }

        if (removed.Count > 0)
        {
            parts.Add(removedVerb + name(removed));
        }

        return string.Join(both, parts);
    }

    private static string[] Split(string? value) =>
        string.IsNullOrEmpty(value) ? [] : value.Split(ListSeparator, StringSplitOptions.None);
}
