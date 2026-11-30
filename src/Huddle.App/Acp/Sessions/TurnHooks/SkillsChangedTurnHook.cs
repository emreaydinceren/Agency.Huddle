using System.Text.Json;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.App.Skills;
using Agency.Huddle.App.Teams;

namespace Agency.Huddle.App.Acp.Sessions.TurnHooks;

/// <summary>
/// Tells an Agent which Skills it gained or lost since its session was told (ADR-0114). A change to <c>skills:</c> alone no longer
/// restarts a running Agent, and a session keeps the system prompt it opened with, so a Turn addition is the only way it hears this.
/// The Skills are read from the Agent's file at each Turn, whoever changed it: the Chief of Staff, the Edit card or an editor. The
/// state holds what the session was last told and is kept with the session, so a change made while Huddle was off is told on the
/// first Turn after a resume. A Skill named in the file but not in <c>Skills/</c> is told once it arrives.
/// </summary>
/// <param name="personas">Supplies each Agent's current Skills.</param>
/// <param name="skills">Supplies each Skill's description and says whether it exists.</param>
/// <param name="prompts">Supplies the notices' wording.</param>
/// <param name="roleSkills">Adds the built-in Skills of an Agent's role to what its file lists, as the session's start did (ADR-0115), so they are never told as removed; <see langword="null"/> reads the file alone.</param>
internal sealed class SkillsChangedTurnHook(PersonaStore personas, SkillStore skills, IPromptSource prompts, BuiltinRoleSkills? roleSkills = null)
    : TurnHook<SkillsChangedTurnHook.HeardSkills>
{
    /// <summary>The hook's name, as the pipeline's production order and the session's hook state know it.</summary>
    internal const string HookName = "SkillsChanged";

    /// <summary>What a session has been told.</summary>
    /// <param name="Skills">The Skills the session knows it holds.</param>
    internal sealed record HeardSkills(IReadOnlyList<string> Skills);

    /// <inheritdoc />
    public override string Name => HookName;

    /// <inheritdoc />
    public override bool AppliesTo(TurnHookScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return !scope.Clean;
    }

    /// <inheritdoc />
    public override Task<string?> OnSessionOpeningAsync(SessionOpening opening, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(opening);

        // A fresh session's system prompt lists the Skills the host started with, which may already differ from the file. A
        // resumed or compacted session keeps what it was told; one stored before this hook existed starts from the host's list.
        string? state = opening.Reason == SessionOpenReason.Fresh || opening.State is null
            ? Serialize(opening.Scope.StartedSkills)
            : opening.State;
        return Task.FromResult(state);
    }

    /// <inheritdoc />
    public override Task<TurnAddition?> BeforeTurnAsync(TurnStarting turn, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(turn);

        PersonaEntry? entry = personas.ResolveByNameOrAlias(turn.Scope.PersonaName);
        if (entry is null)
        {
            return Task.FromResult<TurnAddition?>(null);
        }

        // The built-in Skills of the Agent's role are in the session's starting Skills without being in its file, so they count here
        // too: they are never told as added or removed.
        IReadOnlyList<string> inFile = roleSkills is null ? entry.Skills ?? [] : roleSkills.Effective(entry.Role, entry.Teams, entry.Skills);
        IReadOnlyList<string> heard = Parse(turn.State) ?? turn.Scope.StartedSkills ?? inFile;
        List<string> removed = [.. heard.Where(name => !inFile.Contains(name, StringComparer.Ordinal))];
        List<Skill> added = [.. inFile
            .Where(name => !heard.Contains(name, StringComparer.Ordinal))
            .Select(skills.Get)
            .OfType<Skill>()];

        List<string> notices = [];
        if (added.Count > 0)
        {
            notices.Add(prompts.Say("turn.skillsAdded", ("skills", string.Join('\n', added.Select(static skill => $"- {skill.Name}: {skill.Description}")))));
        }

        if (removed.Count > 0)
        {
            notices.Add(prompts.Say("turn.skillsRemoved", ("skills", string.Join(", ", removed))));
        }

        HeardSkills now = new([.. heard.Except(removed, StringComparer.Ordinal), .. added.Select(static skill => skill.Name)]);
        string? text = notices.Count == 0 ? null : string.Join("\n\n", notices);
        return Task.FromResult<TurnAddition?>(new TurnAddition(text, now));
    }

    /// <inheritdoc />
    protected override Task<string?> AfterTurnAsync(TurnEnded turn, HeardSkills? carry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(turn);

        return Task.FromResult(carry is null ? turn.State : Serialize(carry.Skills));
    }

    /// <summary>The stored form of a list of Skills; null when there is no list.</summary>
    private static string? Serialize(IReadOnlyList<string>? heard) =>
        heard is null ? null : JsonSerializer.Serialize(new HeardSkills(heard));

    /// <summary>Reads a stored state; none, or text that is not this hook's state, gives null.</summary>
    private static IReadOnlyList<string>? Parse(string? state)
    {
        if (string.IsNullOrWhiteSpace(state))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<HeardSkills>(state)?.Skills;
        }
        catch (JsonException)
        {
            // Not this hook's state: the session is treated as one that knows only the host's list.
            return null;
        }
    }
}
