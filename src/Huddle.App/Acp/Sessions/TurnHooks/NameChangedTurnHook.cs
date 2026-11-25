using System.Text.Json;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.App.Services;
using Agency.Huddle.Contracts;

namespace Agency.Huddle.App.Acp.Sessions.TurnHooks;

/// <summary>
/// Tells an Agent that its own Name, another Agent's Name or its own Alias changed. A resumed session keeps the system prompt it
/// opened with, so a Turn addition is the only way it hears this. The state holds what the session was last told; Agents are
/// compared by user id, which a rename keeps (ADR-0011). A session with no stored value records what it sees and says nothing,
/// except the Alias, which no system prompt carries.
/// </summary>
/// <param name="directory">Lists a Room's Members.</param>
/// <param name="aliases">Supplies each Agent's current Alias.</param>
/// <param name="prompts">Supplies the notices' wording.</param>
internal sealed class NameChangedTurnHook(ITeamDirectory directory, IMentionAliasSource aliases, IPromptSource prompts)
    : TurnHook<NameChangedTurnHook.HeardNames>
{
    /// <summary>The hook's name, as the pipeline's production order and the session's hook state know it.</summary>
    internal const string HookName = "NameChanged";

    /// <summary>What a session has been told.</summary>
    /// <param name="Self">The Agent's own Name, or null when not yet recorded.</param>
    /// <param name="Alias">The Agent's own Alias, or null when none has been told.</param>
    /// <param name="Others">The other Agents' Names, keyed by user id.</param>
    internal sealed record HeardNames(string? Self, string? Alias, Dictionary<string, string> Others);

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

        // A fresh session's system prompt names the Agent as it is now. Recording that here, not at the first Message Turn,
        // catches a rename made while the session has only greeted.
        string? state = opening.Reason == SessionOpenReason.Fresh
            ? JsonSerializer.Serialize(new HeardNames(opening.Scope.PersonaName, null, []))
            : opening.State;
        return Task.FromResult(state);
    }

    /// <inheritdoc />
    public override async Task<TurnAddition?> BeforeTurnAsync(TurnStarting turn, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(turn);

        HeardNames heard = Parse(turn.State);
        string self = turn.Scope.PersonaName;
        List<string> notices = [];

        if (heard.Self is not null && !string.Equals(heard.Self, self, StringComparison.Ordinal))
        {
            notices.Add(prompts.Say("turn.selfRenamed", ("oldName", heard.Self), ("newName", self)));
        }

        string? alias = this.AliasOf(self);
        if (alias is not null && !string.Equals(alias, heard.Alias, StringComparison.Ordinal))
        {
            notices.Add(prompts.Say("turn.alias", ("alias", alias)));
        }

        Dictionary<string, string> others = new(heard.Others, StringComparer.Ordinal);
        IReadOnlyList<User> members = await directory.GetRoomMembersAsync(turn.RoomId, cancellationToken).ConfigureAwait(false);
        foreach (User member in members)
        {
            if (member.Kind != UserKind.Agent || string.Equals(member.Name, self, StringComparison.Ordinal))
            {
                continue;
            }

            if (others.TryGetValue(member.Id, out string? known) && !string.Equals(known, member.Name, StringComparison.Ordinal))
            {
                notices.Add(prompts.Say("turn.memberRenamed", ("oldName", known), ("newName", member.Name)));
            }

            others[member.Id] = member.Name;
        }

        string? text = notices.Count == 0 ? null : string.Join("\n\n", notices);
        return new TurnAddition(text, new HeardNames(self, alias, others));
    }

    /// <inheritdoc />
    protected override Task<string?> AfterTurnAsync(TurnEnded turn, HeardNames? carry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(turn);

        return Task.FromResult(carry is null ? turn.State : JsonSerializer.Serialize(carry));
    }

    /// <summary>Reads a stored state; none, or text that is not this hook's state, records nothing as heard.</summary>
    private static HeardNames Parse(string? state)
    {
        HeardNames empty = new(null, null, []);
        if (string.IsNullOrWhiteSpace(state))
        {
            return empty;
        }

        try
        {
            HeardNames? stored = JsonSerializer.Deserialize<HeardNames>(state);
            return stored is null ? empty : stored with { Others = stored.Others ?? [] };
        }
        catch (JsonException)
        {
            // Not this hook's state: the session is treated as one that has been told nothing.
            return empty;
        }
    }

    /// <summary>The Agent's Alias, or null when it has none that differs from its Name.</summary>
    private string? AliasOf(string name) => aliases.Aliases
        .FirstOrDefault(entry => string.Equals(entry.Name, name, StringComparison.Ordinal)
            && !string.Equals(entry.Alias, name, StringComparison.OrdinalIgnoreCase))
        ?.Alias;
}
