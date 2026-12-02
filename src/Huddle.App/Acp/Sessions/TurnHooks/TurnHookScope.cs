namespace Agency.Huddle.App.Acp.Sessions.TurnHooks;

/// <summary>Who a pipeline serves; computed once by PersonaSupervisor.</summary>
/// <param name="PersonaName">The Persona the pipeline serves.</param>
/// <param name="ReadsFiles">Whether the Persona's Adapter reads files.</param>
/// <param name="FileChangesOn">Whether File Changes is on for this Persona.</param>
/// <param name="DeclaredWatches">The watches the Persona declares.</param>
/// <param name="Clean">Whether the pipeline serves a goldfish possession: no hook applies.</param>
/// <param name="StartedSkills">The Skills the host was started with, which a fresh session's system prompt lists; null when not
/// known. Trailing and optional, so every existing construction is unchanged.</param>
/// <param name="UsesToolNamePrefix">Whether the Persona's Adapter names Huddle's tools behind the <c>mcp__team__</c> prefix, so a
/// notice can name a tool as the Agent sees it. Trailing and optional, like <paramref name="StartedSkills"/>.</param>
internal sealed record TurnHookScope(
    string PersonaName,
    bool ReadsFiles,
    bool FileChangesOn,
    IReadOnlyList<string> DeclaredWatches,
    bool Clean = false,
    IReadOnlyList<string>? StartedSkills = null,
    bool UsesToolNamePrefix = true);
