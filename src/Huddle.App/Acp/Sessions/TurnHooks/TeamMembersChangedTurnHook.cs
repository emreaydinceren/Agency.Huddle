using System.Text.Json;
using Agency.Huddle.App.Acp.Tools;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.Contracts;

namespace Agency.Huddle.App.Acp.Sessions.TurnHooks;

/// <summary>
/// Tells an Agent that another Agent joined or left one of its Teams. A session keeps the system prompt it opened with, and that
/// prompt carries no roster, so this notice is how a running session learns to look at the Team again with <c>list_agents</c>. The
/// state holds, per Team of the Agent, the members the session was last told of, keyed by user id, which a rename keeps
/// (ADR-0011): a rename is neither a join nor a leave, and <see cref="NameChangedTurnHook"/> tells it. Only Teams the Agent was in
/// when told and is in now are compared, so the Agent's own joining or leaving tells nothing here (that edit restarts it into a
/// fresh system prompt naming its Teams), and nor does a Team rename, which <see cref="TeamRenamedTurnHook"/> tells.
/// </summary>
/// <param name="personas">Supplies each Agent's current Teams.</param>
/// <param name="directory">Supplies each Agent's user id, which a rename keeps.</param>
/// <param name="prompts">Supplies the notices' wording.</param>
internal sealed class TeamMembersChangedTurnHook(PersonaStore personas, ITeamDirectory directory, IPromptSource prompts)
    : TurnHook<TeamMembersChangedTurnHook.HeardMembers>
{
    /// <summary>The hook's name, as the pipeline's production order and the session's hook state know it.</summary>
    internal const string HookName = "TeamMembersChanged";

    /// <summary>The bare name of the tool the notices point to.</summary>
    private const string ListAgentsToolName = "list_agents";

    /// <summary>The key prefix of a member that has no user id yet, so the key cannot collide with an id.</summary>
    private const string NameKeyPrefix = "name:";

    /// <summary>What a session has been told.</summary>
    /// <param name="Teams">For each of the Agent's Teams, its other members' Names keyed by user id.</param>
    internal sealed record HeardMembers(Dictionary<string, Dictionary<string, string>> Teams);

    /// <inheritdoc />
    public override string Name => HookName;

    /// <inheritdoc />
    public override bool AppliesTo(TurnHookScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return !scope.Clean;
    }

    /// <inheritdoc />
    public override async Task<string?> OnSessionOpeningAsync(SessionOpening opening, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(opening);

        // A fresh session has been told nothing about its Teams' members and is pointed at list_agents by its system prompt, so it
        // starts from the members there are now. A resumed or compacted session keeps what it was told.
        if (opening.Reason != SessionOpenReason.Fresh)
        {
            return opening.State;
        }

        Snapshot? now = await this.TakeAsync(opening.Scope.PersonaName, cancellationToken).ConfigureAwait(false);
        return now is null ? opening.State : JsonSerializer.Serialize(now.Heard);
    }

    /// <inheritdoc />
    public override async Task<TurnAddition?> BeforeTurnAsync(TurnStarting turn, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(turn);

        Snapshot? now = await this.TakeAsync(turn.Scope.PersonaName, cancellationToken).ConfigureAwait(false);
        if (now is null)
        {
            return null;
        }

        HeardMembers? heard = Parse(turn.State);
        if (heard is null)
        {
            // Nothing to compare with: a session stored before this hook existed records what it sees and says nothing.
            return new TurnAddition(null, now.Heard);
        }

        string listAgentsTool = AppToolNames.Offered(ListAgentsToolName, turn.Scope.UsesToolNamePrefix);
        List<string> notices = [];
        foreach ((string team, Dictionary<string, string> members) in now.Heard.Teams)
        {
            if (heard.Teams.TryGetValue(team, out Dictionary<string, string>? before))
            {
                this.AddNotices(notices, team, before, members, now.Names, listAgentsTool);
            }
        }

        string? text = notices.Count == 0 ? null : string.Join("\n\n", notices);
        return new TurnAddition(text, now.Heard);
    }

    /// <inheritdoc />
    protected override Task<string?> AfterTurnAsync(TurnEnded turn, HeardMembers? carry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(turn);

        return Task.FromResult(carry is null ? turn.State : JsonSerializer.Serialize(carry));
    }

    /// <summary>Reads a stored state; none, or text that is not this hook's state, gives null.</summary>
    private static HeardMembers? Parse(string? state)
    {
        if (string.IsNullOrWhiteSpace(state))
        {
            return null;
        }

        try
        {
            HeardMembers? stored = JsonSerializer.Deserialize<HeardMembers>(state);
            if (stored?.Teams is null)
            {
                return null;
            }

            // The stored map loses its comparer: Team names compare ignoring case, as list_agents's filter does.
            return new HeardMembers(new(stored.Teams, StringComparer.OrdinalIgnoreCase));
        }
        catch (JsonException)
        {
            // Not this hook's state: the session is treated as one that has been told nothing.
            return null;
        }
    }

    /// <summary>
    /// Adds one notice per member who joined or left <paramref name="team"/>. A member whose key changed but whose Name did not is the
    /// same Agent that only now has a user id, so it is neither.
    /// </summary>
    private void AddNotices(
        List<string> notices,
        string team,
        Dictionary<string, string> before,
        Dictionary<string, string> after,
        Dictionary<string, string> names,
        string listAgentsTool)
    {
        foreach ((string key, string name) in after)
        {
            if (!before.ContainsKey(key) && !before.ContainsValue(name))
            {
                notices.Add(prompts.Say("turn.teamMemberJoined", ("name", name), ("team", team), ("listAgentsTool", listAgentsTool)));
            }
        }

        foreach ((string key, string name) in before)
        {
            if (!after.ContainsKey(key) && !after.ContainsValue(name))
            {
                // Named as the Agent is called now, when it still exists, so a rename and a leave together name it once, correctly.
                string current = names.GetValueOrDefault(key, name);
                notices.Add(prompts.Say("turn.teamMemberLeft", ("name", current), ("team", team), ("listAgentsTool", listAgentsTool)));
            }
        }
    }

    /// <summary>The Agent's Teams and their other members now; null when the Agent's file is not there to read.</summary>
    private async Task<Snapshot?> TakeAsync(string personaName, CancellationToken cancellationToken)
    {
        PersonaEntry? self = personas.ResolveByNameOrAlias(personaName);
        if (self is null)
        {
            return null;
        }

        IReadOnlyList<User> users = await directory.GetUsersAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<string, string> idsByName = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string> names = new(StringComparer.Ordinal);
        foreach (User user in users.Where(static user => user.Kind == UserKind.Agent))
        {
            idsByName[user.Name] = user.Id;
            names[user.Id] = user.Name;
        }

        Dictionary<string, Dictionary<string, string>> teams = new(StringComparer.OrdinalIgnoreCase);
        foreach (string team in self.Teams)
        {
            Dictionary<string, string> members = new(StringComparer.Ordinal);
            foreach (PersonaEntry entry in personas.Entries.Where(entry => IsOtherMember(entry, self, team)))
            {
                members[idsByName.GetValueOrDefault(entry.Name, NameKeyPrefix + entry.Name)] = entry.Name;
            }

            teams[team] = members;
        }

        return new Snapshot(new HeardMembers(teams), names);
    }

    /// <summary>Whether <paramref name="entry"/> is another Agent in <paramref name="team"/>.</summary>
    private static bool IsOtherMember(PersonaEntry entry, PersonaEntry self, string team) =>
        !string.Equals(entry.Name, self.Name, StringComparison.OrdinalIgnoreCase)
        && entry.Teams.Contains(team, StringComparer.OrdinalIgnoreCase);

    /// <summary>The members now, and every Agent's current Name by user id.</summary>
    /// <param name="Heard">The members now, as the state stores them.</param>
    /// <param name="Names">Every Agent's current Name, keyed by user id.</param>
    private sealed record Snapshot(HeardMembers Heard, Dictionary<string, string> Names);
}
