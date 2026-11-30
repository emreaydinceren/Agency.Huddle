namespace Agency.Huddle.App.Acp;

/// <summary>
/// Decides whether an edit to a running Persona changed only its <c>skills:</c> in a way the running session can take without a
/// restart (ADR-0114). The Agent reads a Skill through <c>read_skill</c>, which checks the live file, and
/// <c>SkillsChangedTurnHook</c> tells each Room's conversation what changed. Two things are fixed when the host starts and still
/// need a restart: whether <c>read_skill</c> is offered at all, which needs one Skill held at the start, and the App Tools the held
/// Skills grant.
/// </summary>
internal static class SkillsOnlyChange
{
    /// <summary>The frontmatter key the comparison leaves out.</summary>
    private const string SkillsKey = "skills";

    /// <summary>Whether <paramref name="persona"/> differs from <paramref name="started"/> only in Skills that need no restart.</summary>
    /// <param name="persona">The Persona as its file reads now.</param>
    /// <param name="started">The Persona the running host was started with.</param>
    /// <param name="grantsOf">The App Tools a Skill of that name grants; empty for one that grants none or does not exist.</param>
    /// <returns><see langword="true"/> when the texts differ only in <c>skills:</c>, every other field is equal, the host started with at
    /// least one Skill and the granted App Tools are the same; <see langword="false"/> otherwise, including when nothing changed.</returns>
    /// <param name="skillsOf">The Skills a session holds for an identity: its <c>skills:</c> and the built-in Skills of its role (ADR-0115), so an Agent whose role carries a built-in Skill is never taken to have started with none; <see langword="null"/> reads the file's <c>skills:</c> alone.</param>
    public static bool Applies(Persona persona, Persona started, Func<string, IReadOnlyCollection<string>> grantsOf, Func<PersonaIdentity, IReadOnlyList<string>>? skillsOf = null)
    {
        ArgumentNullException.ThrowIfNull(persona);
        ArgumentNullException.ThrowIfNull(started);
        ArgumentNullException.ThrowIfNull(grantsOf);

        if (persona == started || persona with { Text = WithoutSkills(persona.Text) } != started with { Text = WithoutSkills(started.Text) })
        {
            return false;
        }

        if (!PersonaFrontmatter.TryReadIdentity(persona.Text, out PersonaIdentity? now, out _)
            || !PersonaFrontmatter.TryReadIdentity(started.Text, out PersonaIdentity? then, out _))
        {
            return false;
        }

        IReadOnlyList<string> before = skillsOf is null ? then.Skills ?? [] : skillsOf(then);
        IReadOnlyList<string> after = skillsOf is null ? now.Skills ?? [] : skillsOf(now);
        return before.Count > 0 && Grants(before, grantsOf).SetEquals(Grants(after, grantsOf));
    }

    /// <summary>The text with its <c>skills:</c> line removed, so two texts that differ only there compare equal.</summary>
    /// <param name="text">A Persona's raw file text.</param>
    private static string WithoutSkills(string text) => PersonaFrontmatter.WriteListField(text, SkillsKey, []);

    /// <summary>Every App Tool the named Skills grant.</summary>
    /// <param name="skills">The Skill names.</param>
    /// <param name="grantsOf">The App Tools one Skill grants.</param>
    private static HashSet<string> Grants(IReadOnlyList<string> skills, Func<string, IReadOnlyCollection<string>> grantsOf) =>
        new(skills.SelectMany(grantsOf), StringComparer.Ordinal);
}
