using Agency.Huddle.App.Skills;
using Agency.Huddle.App.TeamTypes;

namespace Agency.Huddle.App.Teams;

/// <summary>
/// The rule that Skills never block a hire (ADR-0115): a Skill is given when it is in <c>Skills/</c> or can be copied there, and is
/// otherwise left off without holding the hire back. A Skill the role mapping file added is also left off when it grants an App
/// Tool, which that file is not allowed to do for a Skill of a Source; a built-in Skill is Huddle's own and may. A Skill can change after it is named, so every place that hands out Skills asks here again.
/// </summary>
internal static class UsableSkills
{
    /// <summary>Why a Skill is not given to a new hire right now.</summary>
    /// <param name="name">The Skill's name.</param>
    /// <param name="mapped">Whether only the role mapping file added it to the role.</param>
    /// <param name="skills">What this computer knows about each Skill.</param>
    /// <returns>The reason in words a user can read, or <see langword="null"/> when the Skill is given.</returns>
    public static string? SkipReason(string name, bool mapped, ISkillAvailability skills)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(skills);

        if (UsableSkills.GrantsTools(name, mapped, skills))
        {
            return $"'{name}' would give an Agent extra abilities inside Huddle, which this file is not allowed to do. New hires don't get it.";
        }

        string? what = skills.Of(name) switch
        {
            SkillAvailability.Present or SkillAvailability.Copyable => null,
            SkillAvailability.NotDownloaded => $"'{name}' is listed in a catalog but has not been downloaded.",
            SkillAvailability.Broken => $"'{name}' is broken, as Settings › Skills shows.",
            SkillAvailability.Withdrawn => $"'{name}' was withdrawn by its Source.",
            _ => $"There is no Skill called '{name}' here or in any catalog. Check the spelling, or add its Source.",
        };

        return what is null ? null : what + " New hires don't get it.";
    }

    /// <summary>Whether a Skill is never given, whatever its availability, because the role mapping file added it and it grants an
    /// App Tool without being built in.</summary>
    /// <param name="name">The Skill's name.</param>
    /// <param name="mapped">Whether only the role mapping file added it to the role.</param>
    /// <param name="skills">What this computer knows about each Skill.</param>
    /// <returns><see langword="true"/> when the Skill is never given.</returns>
    public static bool GrantsTools(string name, bool mapped, ISkillAvailability skills)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(skills);

        return mapped && !SkillCatalog.All.ContainsKey(name) && skills.GrantsTools(name);
    }

    /// <summary>Whether a Skill on a role, card or draft is not given right now.</summary>
    /// <param name="skill">The ref on the role, card or draft.</param>
    /// <param name="skills">What this computer knows about each Skill.</param>
    /// <returns><see langword="true"/> when the Skill is left off.</returns>
    public static bool IsSkipped(SkillRef skill, ISkillAvailability skills)
    {
        ArgumentNullException.ThrowIfNull(skill);

        return UsableSkills.SkipReason(skill.Name, skill.Mapped, skills) is not null;
    }

    /// <summary>The refs without the ones that are not given right now, in their order.</summary>
    /// <param name="refs">The refs on the role, card or draft.</param>
    /// <param name="skills">What this computer knows about each Skill.</param>
    /// <returns>The refs that count.</returns>
    public static IReadOnlyList<SkillRef> Usable(IReadOnlyList<SkillRef> refs, ISkillAvailability skills)
    {
        ArgumentNullException.ThrowIfNull(refs);

        return [.. refs.Where(skill => !UsableSkills.IsSkipped(skill, skills))];
    }
}
