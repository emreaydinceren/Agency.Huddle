using Agency.Huddle.App.Components.Shared.Dialogs;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.SkillSources;

namespace Agency.Huddle.App.Skills.Ui;

/// <summary>The words of the confirm that removes a Source (Skill Packs spec §6.12.3). UI text.</summary>
internal static class RemovalText
{
    /// <summary>The title of the Remove confirm on a Source's row under Get more.</summary>
    public static string SourceTitle(string sourceId) => $"Remove \"{sourceId}\"?";

    /// <summary>The sentence above the points of that confirm.</summary>
    public const string SourceMessage = "This cannot be undone. Skills listed only by this Source stop being listed.";

    /// <summary>The points of that confirm: what is deleted, what stays and what breaks. A point that does not apply is left
    /// out.</summary>
    /// <param name="plan">What the removal would do.</param>
    /// <param name="skillSourcesDir">The Skill Sources folder, which paths inside it are shown relative to.</param>
    /// <param name="clone">The clone's path from <c>source.json</c>, or null when it names none.</param>
    public static IReadOnlyList<ConfirmPoint> SourcePoints(SourceRemovalPlan plan, string skillSourcesDir, string? clone)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(skillSourcesDir);
        List<ConfirmPoint> points = [];
        IReadOnlyList<string> deleted = [.. plan.Items.Where(static item => item.Inside).Select(item => $"{Name(item)} ({Path.GetRelativePath(skillSourcesDir, item.File)})")];
        if (deleted.Count > 0)
        {
            points.Add(new ConfirmPoint("Rows and files deleted:", $" {SkillStateText.AndList(deleted)}."));
        }

        bool cloneGoes = clone is not null && plan.Folder is not null && SkillSourcesRemover.IsInside(clone, plan.Folder)
            && !plan.SkillFolders.Any(kept => PathContainment.IsInside(clone, kept, includeRoot: true, StringComparison.OrdinalIgnoreCase));
        if (plan.Folder is { } folder)
        {
            points.Add(FolderPoint(folder, plan.SkillFolders, skillSourcesDir, cloneGoes ? clone : null));
        }

        foreach (SourceRemovalItem item in plan.Items.Where(static item => !item.Inside))
        {
            points.Add(new ConfirmPoint("Only the row removed:", $" {Name(item)}. Its file {item.File} is outside the Skill Sources folder, so it stays."));
        }

        string untouched = clone is null || cloneGoes ? string.Empty : $" Your AI tool's clone at {clone} is not touched.";
        points.Add(new ConfirmPoint("Stays:", $" downloaded Skills and Agents' copies.{untouched}"));
        points.Add(new ConfirmPoint("Shared folder:", " another Huddle that uses it loses these too."));
        return points;
    }

    /// <summary>What happens to the Source folder: it goes, apart from the downloaded Skill folders in it, which are
    /// named; or, when it is itself in a downloaded Skill folder, it stays.</summary>
    /// <param name="folder">The Source folder.</param>
    /// <param name="kept">The downloaded Skill folders that lie in it, or hold it.</param>
    /// <param name="skillSourcesDir">The Skill Sources folder, which paths are shown relative to.</param>
    /// <param name="goingClone">The clone's path when it goes with the folder, else null.</param>
    private static ConfirmPoint FolderPoint(string folder, IReadOnlyList<string> kept, string skillSourcesDir, string? goingClone)
    {
        string shown = Path.GetRelativePath(skillSourcesDir, folder);
        if (kept.Any(skill => PathContainment.IsInside(folder, skill, includeRoot: true, StringComparison.OrdinalIgnoreCase)))
        {
            return new ConfirmPoint("Folder kept:", $" {shown} is itself a downloaded Skill folder, so it stays with everything in it.");
        }

        string with = goingClone is null ? string.Empty : $" That includes its clone at {goingClone}.";
        string except = kept.Count == 0
            ? string.Empty
            : $" Except the downloaded Skill folders in it, which stay: {SkillStateText.AndList([.. kept.Select(skill => Path.GetRelativePath(skillSourcesDir, skill))])}.";
        return new ConfirmPoint("Folder deleted:", $" {shown}, with your AI tool's notes and everything else in it.{with}{except}");
    }

    /// <summary>"catalog "Extra"".</summary>
    private static string Name(SourceRemovalItem item) => $"catalog \"{item.Title}\"";
}
