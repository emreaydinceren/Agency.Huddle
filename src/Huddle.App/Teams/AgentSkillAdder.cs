using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.SkillSources;

namespace Agency.Huddle.App.Teams;

/// <summary>
/// Gives an existing Agent one more Skill through the write the Agent card's Save makes: the Skill is copied into <c>Skills/</c> if
/// it is not there, then the Agent's file is rewritten with it in <c>skills:</c>, which restarts the Agent with a fresh memory.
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

        if (copier is not null)
        {
            IReadOnlyList<SkillSetupItem> notReady = await copier.EnsureAvailableAsync([skill], ct).ConfigureAwait(false);
            if (notReady.Count > 0)
            {
                return $"{skill} is not ready, so {member} was not given it. Install it from Settings › Skills › Get more.";
            }
        }

        if (personas.Get(member) is not { } persona || !PersonaFrontmatter.TryReadIdentity(persona.Text, out PersonaIdentity? identity, out _))
        {
            return $"{member} could not be found.";
        }

        IReadOnlyList<string> held = identity.Skills ?? [];
        if (held.Contains(skill, StringComparer.Ordinal))
        {
            return null;
        }

        string text = PersonaFrontmatter.WriteListField(persona.Text, "skills", [.. held, skill]);
        try
        {
            // The Agent restarts when its file changes, so the write runs off the caller's thread.
            _ = await Task.Run(() => personas.Update(persona.Name, text, persona.Model, persona.Effort, persona.WorkMode), ct).ConfigureAwait(false);
        }
        catch (ChatException ex)
        {
            return ex.Message;
        }

        return null;
    }
}
