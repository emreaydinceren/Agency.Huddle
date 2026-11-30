using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Teams;

namespace Agency.Huddle.App.Skills;

/// <summary>
/// The two rules every way of giving a hired Agent a Skill shares (ADR-0114): how <c>skills:</c> is written, and when the write
/// restarts the Agent. The Chief of Staff's <c>give_skills</c> tool and the Team page's Add button both use them.
/// </summary>
internal static class SkillsGiven
{
    /// <summary>The frontmatter key the Skills are written under.</summary>
    private const string SkillsKey = "skills";

    /// <summary>Why giving Skills restarts the Agent, if it does.</summary>
    /// <param name="held">The Skills the Agent holds now.</param>
    /// <param name="fresh">The Skills it would be given.</param>
    /// <param name="availability">Says which Skills grant App Tools.</param>
    /// <returns>
    /// <see cref="SkillRestart.NoSkillYet"/> when it holds none (its host started without <c>read_skill</c>),
    /// <see cref="SkillRestart.NewTools"/> when one of <paramref name="fresh"/> grants App Tools, otherwise <see cref="SkillRestart.None"/>.
    /// </returns>
    public static SkillRestart RestartOf(IReadOnlyList<string> held, IEnumerable<string> fresh, ISkillAvailability availability)
    {
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(fresh);
        ArgumentNullException.ThrowIfNull(availability);

        if (held.Count == 0)
        {
            return SkillRestart.NoSkillYet;
        }

        return fresh.Any(availability.GrantsTools) ? SkillRestart.NewTools : SkillRestart.None;
    }

    /// <summary>Writes the Skills after the ones the Agent holds, only when its file still holds the text they were read from.</summary>
    /// <param name="personas">Where the Agent's file is.</param>
    /// <param name="name">The Agent's Name.</param>
    /// <param name="readText">The file text as it was read.</param>
    /// <param name="held">The Skills the text holds.</param>
    /// <param name="fresh">The Skills to add.</param>
    /// <returns><see langword="false"/> when the file changed meanwhile, in which case nothing was written.</returns>
    public static bool TryWrite(PersonaStore personas, string name, string readText, IReadOnlyList<string> held, IEnumerable<string> fresh)
    {
        ArgumentNullException.ThrowIfNull(personas);
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(fresh);

        string text = PersonaFrontmatter.WriteListField(readText, SkillsKey, [.. held, .. fresh]);
        return personas.TryReplaceText(name, readText, text);
    }
}
