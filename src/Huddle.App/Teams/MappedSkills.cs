using Agency.Huddle.App.TeamTypes;

namespace Agency.Huddle.App.Teams;

/// <summary>
/// The rule for a Skill that only the role mapping file added to a role (ADR-0113): it is given when it is in <c>Skills/</c> or can
/// be copied there and grants no App Tool, and is otherwise left off without holding the hire back. The file is written on the word
/// of a repository's content, and a Skill can change after it is named, so every place that hands out Skills asks here again.
/// </summary>
internal static class MappedSkills
{
    /// <summary>Why a mapped Skill is not given to a new hire right now.</summary>
    /// <param name="name">The Skill's name.</param>
    /// <param name="skills">What this computer knows about each Skill.</param>
    /// <returns>The reason in words a user can read, or <see langword="null"/> when the Skill is given.</returns>
    public static string? SkipReason(string name, ISkillAvailability skills)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(skills);

        if (skills.GrantsTools(name))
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

    /// <summary>Whether a role's Skill is a mapped one that is not given right now; a Skill the role itself names never is.</summary>
    /// <param name="skill">The ref on the role, card or draft.</param>
    /// <param name="skills">What this computer knows about each Skill.</param>
    /// <returns><see langword="true"/> when the Skill is left off.</returns>
    public static bool IsSkipped(SkillRef skill, ISkillAvailability skills)
    {
        ArgumentNullException.ThrowIfNull(skill);

        return skill.Mapped && MappedSkills.SkipReason(skill.Name, skills) is not null;
    }

    /// <summary>The refs without the mapped ones that are not given right now, in their order.</summary>
    /// <param name="refs">The refs on the role, card or draft.</param>
    /// <param name="skills">What this computer knows about each Skill.</param>
    /// <returns>The refs that count.</returns>
    public static IReadOnlyList<SkillRef> Usable(IReadOnlyList<SkillRef> refs, ISkillAvailability skills)
    {
        ArgumentNullException.ThrowIfNull(refs);

        return [.. refs.Where(skill => !MappedSkills.IsSkipped(skill, skills))];
    }
}
