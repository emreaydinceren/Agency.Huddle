using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Skills;
using Agency.Huddle.App.TeamTypes;

namespace Agency.Huddle.App.Teams;

/// <summary>
/// The built-in Skills an Agent's role carries. They are always on at run time: never written to the Agent's file, never removable,
/// and never listed as missing (ADR-0115). A session's Skills are the file's <c>skills:</c> followed by these.
/// </summary>
/// <param name="teams">Finds each Team the Agent is on, and so its Team type.</param>
/// <param name="types">Finds the Team type's roles.</param>
internal sealed class BuiltinRoleSkills(ITeamCatalog teams, TeamTypeCatalog types)
{
    /// <summary>The built-in Skills the Agent's role carries in the Team types of its Teams.</summary>
    /// <param name="role">The Agent's <c>_role</c>, or <see langword="null"/> for an Agent with none.</param>
    /// <param name="teamNames">The Teams the Agent is on.</param>
    /// <returns>The built-in Skill names, in the role's order; empty when no typed Team has the role.</returns>
    public IReadOnlyList<string> For(RoleRef? role, IReadOnlyList<string> teamNames)
    {
        ArgumentNullException.ThrowIfNull(teamNames);
        if (role is null)
        {
            return [];
        }

        List<TeamTypeManifest> manifests = [];
        foreach (string team in teamNames)
        {
            if (teams.Find(team)?.TeamType is { } typeRef && types.Find(typeRef.Id) is { } manifest)
            {
                manifests.Add(manifest);
            }
        }

        return BuiltinRoleSkills.Of(role, manifests);
    }

    /// <summary>The Skills an Agent has in a session: its file's <c>skills:</c>, then the built-in Skills of its role it does not already hold.</summary>
    /// <param name="identity">The Agent's identity, or <see langword="null"/> for a file with none.</param>
    /// <returns>The Skill names, each once; empty for no identity.</returns>
    public IReadOnlyList<string> Effective(PersonaIdentity? identity) =>
        identity is null ? [] : this.Effective(identity.Role, identity.Teams, identity.Skills);

    /// <summary>The Skills an Agent has in a session: its file's <c>skills:</c>, then the built-in Skills of its role it does not already hold.</summary>
    /// <param name="role">The Agent's <c>_role</c>.</param>
    /// <param name="teamNames">The Teams the Agent is on.</param>
    /// <param name="held">The Agent's own <c>skills:</c>.</param>
    /// <returns>The Skill names, each once.</returns>
    public IReadOnlyList<string> Effective(RoleRef? role, IReadOnlyList<string> teamNames, IReadOnlyList<string>? held) =>
        BuiltinRoleSkills.Combine(held ?? [], this.For(role, teamNames));

    /// <summary>The held Skills followed by the built-in ones not among them, compared ordinally.</summary>
    /// <param name="held">The Agent's own <c>skills:</c>.</param>
    /// <param name="builtins">The built-in Skills of its role.</param>
    /// <returns>A new list.</returns>
    public static IReadOnlyList<string> Combine(IReadOnlyList<string> held, IReadOnlyList<string> builtins)
    {
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(builtins);

        List<string> all = [.. held];
        foreach (string name in builtins)
        {
            if (!all.Contains(name, StringComparer.Ordinal))
            {
                all.Add(name);
            }
        }

        return all;
    }

    /// <summary>The pure core: the built-in Skills of the role in the given Team types.</summary>
    /// <param name="role">The Agent's <c>_role</c>.</param>
    /// <param name="manifests">The Team types of the Agent's Teams.</param>
    /// <returns>The built-in Skill names the role lists, each once, in order.</returns>
    public static IReadOnlyList<string> Of(RoleRef role, IEnumerable<TeamTypeManifest> manifests)
    {
        ArgumentNullException.ThrowIfNull(role);
        ArgumentNullException.ThrowIfNull(manifests);

        List<string> found = [];
        foreach (TeamTypeManifest manifest in manifests.Where(manifest => string.Equals(manifest.Id, role.TypeId, StringComparison.Ordinal)))
        {
            RoleSpec? spec = (manifest.Roles ?? []).FirstOrDefault(candidate => string.Equals(candidate.Job ?? candidate.Id, role.RoleId, StringComparison.Ordinal));
            foreach (SkillRef skill in spec?.Skills ?? [])
            {
                if (SkillCatalog.All.ContainsKey(skill.Name) && !found.Contains(skill.Name, StringComparer.Ordinal))
                {
                    found.Add(skill.Name);
                }
            }
        }

        return found;
    }
}
