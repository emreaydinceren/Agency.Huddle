using Agency.Huddle.App.Skills.Ui;
using Agency.Huddle.SkillPacks.Resolving;

namespace Agency.Huddle.App.SkillSources;

/// <summary>Applies a Skill update (Skill Packs spec §6.9.8, "Update does"): copies the changed Skill into <c>Skills/</c>,
/// which every holder shares, then writes one <c>update-applied</c> log line. No Agent file is written. Callers rebuild the
/// registry afterwards.</summary>
internal sealed class SkillUpdater(SkillRegistry registry, ISkillCopier copier, SourceLog log)
{
    /// <summary>Applies <paramref name="plan"/>.</summary>
    public async Task<RemovalOutcome> ApplyAsync(SkillUpdatePlan plan, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ResolvedRegistry resolved = registry.Current.Resolved;
        List<SkillEntry> toCopy = [];
        foreach (SkillFileChange change in plan.FileChanges)
        {
            // A Skill can leave the registry between the plan and Update; a part-update would still read as done.
            if (resolved.FindSkill(change.Name) is not { } entry)
            {
                return new RemovalOutcome(false, $"{change.Name} is no longer available, so nothing was updated.");
            }

            toCopy.Add(entry);
        }

        CopyResult copied = await copier.CopyAsync(toCopy, ct).ConfigureAwait(false);
        if (!copied.Ok)
        {
            CopyFailure first = copied.Failed[0];
            return new RemovalOutcome(false, $"{first.Name} could not be copied: {first.Message}");
        }

        if (resolved.FindSkill(plan.Name)?.Source is { } source)
        {
            log.Append(source, new LogLine("update-applied", $"skill:{plan.Name}"));
        }

        return new RemovalOutcome(true, $"{plan.Name} updated.");
    }
}
