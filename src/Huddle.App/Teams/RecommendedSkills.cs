using Agency.Huddle.App.Skills;
using Agency.Huddle.App.TeamTypes;

namespace Agency.Huddle.App.Teams;

/// <summary>
/// The Skills a role recommends that an Agent does not hold. Skills never block a hire (ADR-0115), so an Agent can lack some of its
/// role's Skills, and a Skill installed later is not given to Agents already hired; the Team page's Agents tab shows the gap.
/// </summary>
internal static class RecommendedSkills
{
    /// <summary>The role's Skills the Agent does not hold, each with what can be done about it, in the role's order.</summary>
    /// <param name="recommended">The Skills the Agent's role has in the hiring catalog; empty for an Agent with no role.</param>
    /// <param name="held">The Agent's own <c>skills:</c>.</param>
    /// <param name="skills">What this computer knows about each Skill.</param>
    /// <returns>
    /// One entry per missing Skill. A built-in Skill is never listed, because a role's built-in Skills are always on (ADR-0115), and the restart rule counts them as held. A mapped third-party Skill that grants App Tools is never listed, because no hire is ever given it.
    /// </returns>
    public static IReadOnlyList<MissingSkill> Missing(IReadOnlyList<SkillRef> recommended, IReadOnlyList<string> held, ISkillAvailability skills)
    {
        ArgumentNullException.ThrowIfNull(recommended);
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(skills);

        // The role's built-in Skills are always on, so a session started holding them: an Agent whose file lists no Skill still has
        // read_skill and is not restarted by an Add (ADR-0115).
        IReadOnlyList<string> inSession = BuiltinRoleSkills.Combine(held, [.. recommended.Select(static skill => skill.Name).Where(static name => SkillCatalog.All.ContainsKey(name))]);
        List<MissingSkill> missing = [];
        foreach (SkillRef skill in recommended.DistinctBy(static skill => skill.Name, StringComparer.Ordinal))
        {
            if (SkillCatalog.All.ContainsKey(skill.Name) || held.Contains(skill.Name, StringComparer.Ordinal) || UsableSkills.GrantsTools(skill.Name, skill.Mapped, skills))
            {
                continue;
            }

            missing.Add(new MissingSkill(skill.Name, RecommendedSkills.KindOf(skills.Of(skill.Name)), SkillsGiven.RestartOf(inSession, [skill.Name], skills)));
        }

        return missing;
    }

    private static MissingSkillKind KindOf(SkillAvailability availability) => availability switch
    {
        SkillAvailability.Present or SkillAvailability.Copyable => MissingSkillKind.Installed,
        SkillAvailability.Broken or SkillAvailability.Withdrawn => MissingSkillKind.Unavailable,
        _ => MissingSkillKind.NotInstalled,
    };
}
