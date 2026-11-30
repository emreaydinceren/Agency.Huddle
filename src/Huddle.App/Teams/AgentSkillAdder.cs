using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Skills;
using Agency.Huddle.App.SkillSources;

namespace Agency.Huddle.App.Teams;

/// <summary>
/// Gives an existing Agent one more Skill the way the Chief of Staff's <c>give_skills</c> does (ADR-0114): the Skill is copied into
/// <c>Skills/</c> if it is not there, then <c>skills:</c> is written through <see cref="SkillsGiven.TryWrite"/>, which replaces the
/// file only if it is unchanged since it was read. Whether the Agent restarts is <see cref="SkillsGiven.RestartOf"/>'s rule.
/// </summary>
/// <param name="personas">Where the Agent's file is written.</param>
/// <param name="copier">Copies the Skill into <c>Skills/</c>; <see langword="null"/> when the app has none.</param>
internal sealed class AgentSkillAdder(PersonaStore personas, ISkillCopier? copier)
{
    /// <summary>Adds the Skill to the Agent's <c>skills:</c>.</summary>
    /// <param name="member">The Agent's Name.</param>
    /// <param name="skill">The Skill's name.</param>
    /// <param name="ct">Cancels the copy.</param>
    /// <returns>Why the Skill was not added, in words the Human can read, or <see langword="null"/> when it was.</returns>
    public async Task<string?> AddAsync(string member, string skill, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(member);
        ArgumentException.ThrowIfNullOrWhiteSpace(skill);

        // The file is read before the copy, as give_skills does, so a change made while the copy runs is noticed at the write.
        if (personas.Get(member) is not { } persona || !PersonaFrontmatter.TryReadIdentity(persona.Text, out PersonaIdentity? identity, out _))
        {
            return $"{member} could not be found.";
        }

        IReadOnlyList<string> held = identity.Skills ?? [];
        if (held.Contains(skill, StringComparer.Ordinal))
        {
            return null;
        }

        if (copier is not null)
        {
            IReadOnlyList<SkillSetupItem> notReady = await copier.EnsureAvailableAsync([skill], ct).ConfigureAwait(false);
            if (notReady.Count > 0)
            {
                return $"{skill} is not ready, so {member} was not given it. Install it from Settings › Skills › Get more.";
            }
        }

        try
        {
            return SkillsGiven.TryWrite(personas, persona.Name, persona.Text, held, [skill])
                ? null
                : $"{member}'s file changed while this ran, so {skill} was not added. Try again.";
        }
        catch (ChatException ex)
        {
            return ex.Message;
        }
    }
}
