using System.Text.Json.Nodes;
using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.App.Skills;
using Agency.Huddle.App.SkillSources;
using Agency.Huddle.App.TeamTypes;
using Agency.Huddle.App.Teams;

namespace Agency.Huddle.App.Acp.Tools;

/// <summary>
/// Gives an Agent already hired into a role Skills that role names, so a Skill installed after the hire reaches it (ADR-0114).
/// Offered only to a Persona holding a Skill that lists it, as the Chief of Staff's <c>install-skill</c> does
/// (<see cref="Agency.Huddle.App.Skills.SkillGrants"/>). The Human's yes is asked for in the conversation, during the install; the
/// tool cannot check it, so it limits what a call can do instead: only Skills of the Agent's own role, only installed ones, only
/// the mapped ones that grant no App Tool, all or nothing. It writes <c>skills:</c> the way the Edit card does, and only when the
/// file has not changed since it was read.
/// </summary>
/// <param name="personas">The Agent files.</param>
/// <param name="types">The team types, for the Agent's role and the Skills it names.</param>
/// <param name="copier">Copies a downloaded Skill into <c>Skills/</c>, as a hire does.</param>
/// <param name="availability">Says whether each Skill is ready and whether it grants App Tools.</param>
/// <param name="prompts">Supplies the tool's description.</param>
/// <param name="roleSkills">Adds the built-in Skills of the Agent's role to the Skills it held when it started; <see langword="null"/> counts the file's alone.</param>
internal sealed class GiveSkillsTool(
    PersonaStore personas,
    TeamTypeCatalog types,
    ISkillCopier copier,
    ISkillAvailability availability,
    IPromptSource prompts,
    BuiltinRoleSkills? roleSkills = null) : IAppTool
{
    /// <summary>The most Skills one call may give.</summary>
    private const int MaxSkills = 20;

    /// <summary>What every refusal ends with, so the model never reads a partial change into it.</summary>
    private const string NothingChanged = "Nothing was changed.";

    /// <inheritdoc />
    public string Name => "give_skills";

    /// <inheritdoc />
    public string Description => prompts.Render("tool.giveSkills.description");

    /// <inheritdoc />
    public JsonObject InputSchema => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["agent"] = new JsonObject { ["type"] = "string" },
            ["skills"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } },
        },
        ["required"] = new JsonArray { "skills" },
    };

    /// <inheritdoc />
    public async Task<string> InvokeAsync(JsonObject arguments, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        if (!TaskToolText.TryGetString(arguments, "agent", out string? agent, out string agentRefusal))
        {
            return agentRefusal;
        }

        if (!TryReadSkillNames(arguments["skills"], out List<string> wanted, out string skillsRefusal))
        {
            return skillsRefusal;
        }

        if (string.IsNullOrWhiteSpace(agent))
        {
            return this.WhoFits(wanted);
        }

        PersonaEntry? entry = personas.ResolveByNameOrAlias(agent);
        if (entry is null)
        {
            return $"There is no Agent called '{agent}'. {NothingChanged}";
        }

        if (this.RoleOf(entry, out string roleRefusal) is not { } role)
        {
            return roleRefusal;
        }

        List<string> fresh = [.. wanted.Where(name => !(entry.Skills ?? []).Contains(name, StringComparer.Ordinal))];
        if (fresh.Count == 0)
        {
            string held = string.Join(", ", wanted);
            return $"{entry.Name} already has {held}. {NothingChanged}";
        }

        List<string> problems = [.. fresh.Select(name => this.ProblemOf(name, entry.Name, role)).OfType<string>()];
        if (problems.Count > 0)
        {
            return string.Join('\n', [.. problems, NothingChanged]);
        }

        return await this.GiveAsync(entry, fresh, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The read-only answer when no Agent is named: for each Skill, the hired Agents whose role names it, split into those that
    /// could get it and those that already have it. It changes nothing, so the Chief of Staff can ask before it asks the Human.
    /// </summary>
    /// <param name="wanted">The Skill names.</param>
    /// <returns>One line per Skill.</returns>
    private string WhoFits(List<string> wanted)
    {
        List<(PersonaEntry Agent, RoleSpec Role)> hired = [];
        foreach (PersonaEntry entry in personas.Entries)
        {
            if (this.RoleOf(entry, out _) is { } role)
            {
                hired.Add((entry, role));
            }
        }

        List<string> lines = [];
        foreach (string name in wanted)
        {
            List<(PersonaEntry Agent, RoleSpec Role)> fits = [.. hired.Where(pair => pair.Role.Skills?.Any(skill => string.Equals(skill.Name, name, StringComparison.Ordinal)) == true)];
            string could = string.Join(", ", fits.Where(pair => !(pair.Agent.Skills ?? []).Contains(name, StringComparer.Ordinal)).Select(static pair => $"{pair.Agent.Name} ({pair.Role.Title})"));
            string has = string.Join(", ", fits.Where(pair => (pair.Agent.Skills ?? []).Contains(name, StringComparer.Ordinal)).Select(static pair => pair.Agent.Name));
            lines.Add((could.Length, has.Length) switch
            {
                (0, 0) => $"{name}: no hired Agent's role names it.",
                (0, _) => $"{name}: every Agent whose role names it has it already ({has}).",
                (_, 0) => $"{name}: could be given to {could}.",
                _ => $"{name}: could be given to {could}; already held by {has}.",
            });
        }

        return string.Join('\n', [.. lines, "Nothing was changed. Name an Agent to give it Skills."]);
    }

    /// <summary>Reads the <c>skills</c> argument: one to <see cref="MaxSkills"/> names, each said once.</summary>
    /// <param name="node">The argument as the model sent it.</param>
    /// <param name="names">The names, in order, without repeats.</param>
    /// <param name="refusal">Why the argument was refused, when it was.</param>
    /// <returns><see langword="true"/> when the argument holds usable names.</returns>
    private static bool TryReadSkillNames(JsonNode? node, out List<string> names, out string refusal)
    {
        names = [];
        refusal = string.Empty;
        if (node is not JsonArray array || array.Count is 0 or > MaxSkills)
        {
            refusal = $"The 'skills' argument must list one to {MaxSkills} Skill names.";
            return false;
        }

        foreach (JsonNode? item in array)
        {
            string? name = item is JsonValue value && value.TryGetValue(out string? text) ? text.Trim() : null;
            if (string.IsNullOrEmpty(name))
            {
                refusal = "Every entry of 'skills' must be a Skill's name.";
                return false;
            }

            if (!names.Contains(name, StringComparer.Ordinal))
            {
                names.Add(name);
            }
        }

        return true;
    }

    /// <summary>The role the Agent was hired into, as its type defines it now.</summary>
    /// <param name="entry">The Agent.</param>
    /// <param name="refusal">Why there is none, when there is none.</param>
    /// <returns>The role, or <see langword="null"/>.</returns>
    private RoleSpec? RoleOf(PersonaEntry entry, out string refusal)
    {
        refusal = string.Empty;
        if (entry.Role is not { } roleRef)
        {
            refusal = $"{entry.Name} was not hired into a role, so only the Human can give it Skills, on its Edit card. {NothingChanged}";
            return null;
        }

        RoleSpec? role = types.Find(roleRef.TypeId)?.Roles.FirstOrDefault(spec => string.Equals(spec.Id, roleRef.RoleId, StringComparison.Ordinal));
        if (role is null)
        {
            refusal = $"{entry.Name}'s role, {roleRef.RoleId}, is no longer part of team type {roleRef.TypeId}. {NothingChanged}";
        }

        return role;
    }

    /// <summary>What stops one Skill from being given, or <see langword="null"/> when nothing does.</summary>
    /// <param name="name">The Skill's name.</param>
    /// <param name="agent">The Agent's Name, for the wording.</param>
    /// <param name="role">The Agent's role.</param>
    private string? ProblemOf(string name, string agent, RoleSpec role)
    {
        SkillRef? skill = role.Skills?.FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.Ordinal));
        if (skill is null)
        {
            return $"'{name}' is not one of the Skills of {agent}'s role, {role.Title}. Only those can be given here; the Human can give any other on {agent}'s Edit card.";
        }

        if (skill.Mapped && availability.GrantsTools(name))
        {
            return $"'{name}' would give {agent} extra abilities inside Huddle, which a role mapping may not do.";
        }

        return availability.Of(name) switch
        {
            SkillAvailability.Present or SkillAvailability.Copyable => null,
            SkillAvailability.NotDownloaded => $"'{name}' is listed in a catalog but has not been downloaded. Install it first.",
            SkillAvailability.Broken => $"'{name}' is broken, as Settings › Skills shows.",
            SkillAvailability.Withdrawn => $"'{name}' was withdrawn by its Source.",
            _ => $"There is no Skill called '{name}' on this computer.",
        };
    }

    /// <summary>Copies the Skills into <c>Skills/</c> and writes them on the Agent, unless its file changed meanwhile.</summary>
    /// <param name="entry">The Agent as it was read.</param>
    /// <param name="fresh">The Skills it does not hold yet, each checked.</param>
    /// <param name="cancellationToken">Cancels the copy.</param>
    /// <returns>What happened, in words the model passes on.</returns>
    private async Task<string> GiveAsync(PersonaEntry entry, List<string> fresh, CancellationToken cancellationToken)
    {
        IReadOnlyList<SkillSetupItem> missing = await copier.EnsureAvailableAsync(fresh, cancellationToken).ConfigureAwait(false);
        if (missing.Count > 0)
        {
            return string.Join('\n', [.. missing.Select(static item => string.IsNullOrWhiteSpace(item.Detail)
                ? $"'{item.Name}' could not be copied into Skills/."
                : $"'{item.Name}' could not be copied into Skills/: {item.Detail}"), NothingChanged]);
        }

        IReadOnlyList<string> held = entry.Skills ?? [];
        // The restart rule counts the built-in Skills of the Agent's role as held (ADR-0115); what is written stays the file's own list.
        IReadOnlyList<string> inSession = roleSkills is null ? held : roleSkills.Effective(entry.Role, entry.Teams, held);
        bool restarts = SkillsGiven.RestartOf(inSession, fresh, availability) != SkillRestart.None;
        if (!SkillsGiven.TryWrite(personas, entry.Name, entry.Text, held, fresh))
        {
            return $"{entry.Name}'s file changed while this ran. {NothingChanged} Read it again and retry.";
        }

        string skills = string.Join(", ", fresh);
        string given = $"Gave {entry.Name} {skills}.";
        return restarts
            ? $"{given} {entry.Name} restarts now with a fresh memory, because it needs a new set of tools."
            : $"{given} {entry.Name} keeps working and remembers its conversations; it is told about the new Skills on its next Turn in each Room.";
    }
}
