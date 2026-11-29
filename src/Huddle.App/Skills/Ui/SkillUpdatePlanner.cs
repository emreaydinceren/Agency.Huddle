using Agency.Huddle.App.SkillSources;
using Agency.Huddle.SkillPacks;
using Agency.Huddle.SkillPacks.Folders;
using Agency.Huddle.SkillPacks.Resolving;

namespace Agency.Huddle.App.Skills.Ui;

/// <summary>Works out a Skill's update (Skill Packs spec §6.9.8). Pure apart from reading through <see cref="IFileReader"/>.</summary>
internal static class SkillUpdatePlanner
{
    /// <summary>The plan for one Skill; empty when the registry has no newer files for it.</summary>
    public static SkillUpdatePlan Plan(string skillName, SkillRegistry registry, SkillStore skills, IFileReader files)
    {
        ArgumentNullException.ThrowIfNull(skillName);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(files);
        SkillEntry? entry = registry.Current.Resolved.FindSkill(skillName);
        IReadOnlyList<SkillFileChange> changes = entry is { HasUpdate: true } ? [FileChange(entry, registry, skills, files)] : [];
        return new SkillUpdatePlan(skillName, changes);
    }

    /// <summary>The short commit of a <c>…/tree/{commit}/…</c> origin, or empty.</summary>
    private static string CommitOf(string? origin)
    {
        return origin is null ? string.Empty : SkillOriginText.Parts(origin).ShortCommit;
    }

    /// <summary>One Skill's file change.</summary>
    private static SkillFileChange FileChange(SkillEntry entry, SkillRegistry registry, SkillStore skills, IFileReader files)
    {
        Skill? copy = skills.Get(entry.Name);
        string from = copy?.Provenance?.Commit is { Length: > 0 } commit ? commit[..Math.Min(7, commit.Length)] : string.Empty;
        string to = CommitOf(entry.Origin);
        if (to.Length == 0 && entry.Source is { } source && registry.Current.Resolved.FindSource(source)?.File?.Commit is { Length: > 0 } sourceCommit)
        {
            to = sourceCommit[..Math.Min(7, sourceCommit.Length)];
        }

        int changed = copy?.FolderPath is { } copyFolder && entry.FolderPath is { } pointer
            ? SkillFolderHash.ChangedFiles(SkillFolderHash.FileHashes(files, copyFolder), SkillFolderHash.FileHashes(files, pointer))
            : 0;
        return new SkillFileChange(entry.Name, from, to, changed, copy?.ModifiedLocally == true, registry.HolderNames(entry));
    }
}
