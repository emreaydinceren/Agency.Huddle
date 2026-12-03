using Microsoft.Extensions.Options;

namespace Agency.Huddle.App.Acp;

/// <summary>
/// Holds the set of Adapters this installation can launch, and answers which one a Persona
/// means. Frozen at construction from <see cref="AcpOptions.Adapters"/>; when that list is null
/// or empty, exactly one profile is synthesised from the legacy <see cref="AcpOptions.Command"/>,
/// <see cref="AcpOptions.Args"/> and <see cref="AcpOptions.AdapterPath"/> keys, so a stock
/// installation behaves exactly as it does today (Spec §4, P6; Spec §6.1).
/// </summary>
internal sealed class AdapterCatalog
{
    /// <summary>Builds the catalog from configuration, throwing on a misconfigured profile.</summary>
    /// <param name="options">The bound <see cref="TeamOptions"/>, read once at construction.</param>
    /// <param name="logger">Receives the un-isolated Claude Warning; optional, so callers without a logger still construct.</param>
    public AdapterCatalog(IOptions<TeamOptions> options, ILogger<AdapterCatalog>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        AcpOptions acp = options.Value.Acp;
        List<AdapterProfile> profiles = AdapterCatalog.BuildProfiles(acp);
        AdapterCatalog.Validate(profiles);
        AdapterCatalog.WarnUnisolatedClaude(profiles, logger);
        this.Profiles = profiles;
    }

    /// <summary>
    /// Logs one Warning for each profile that launches Claude (<see cref="LaunchesClaude"/>) without isolating the Human's user settings.
    /// </summary>
    /// <param name="profiles">The built profiles, in configuration order.</param>
    /// <param name="logger">The logger to write to, or <see langword="null"/> to log nothing.</param>
    private static void WarnUnisolatedClaude(List<AdapterProfile> profiles, ILogger<AdapterCatalog>? logger)
    {
        foreach (AdapterProfile profile in profiles)
        {
            if (!profile.IsolateUserSettings && AdapterCatalog.LaunchesClaude(profile))
            {
                logger?.LogWarning(
                    "Adapter '{AdapterId}' prefixes tool names but does not isolate user settings, so the Human's Claude settings and memory may load into its sessions.",
                    profile.Id);
            }
        }
    }

    /// <summary>Whether a profile launches Claude, judged by its Command, AdapterPath or any Args entry.</summary>
    /// <param name="profile">The profile to inspect.</param>
    /// <returns><see langword="true"/> when one of those names <c>claude-agent-acp</c>.</returns>
    private static bool RunsClaude(AdapterProfile profile) =>
        AdapterCatalog.IsClaudeAgent(profile.Command)
        || AdapterCatalog.IsClaudeAgent(profile.AdapterPath)
        || (profile.Args is not null && profile.Args.Any(AdapterCatalog.IsClaudeAgent));

    /// <summary>
    /// Whether the host really launches claude-agent-acp for a profile: <see cref="RunsClaude"/>, or a profile that names
    /// none of it and so gets the bundled adapter (<see cref="AgentProcessOptionsFactory.TryCreate"/> falls through to
    /// <see cref="AdapterLocator"/> for exactly that shape, which is the stock install's synthesised profile).
    /// </summary>
    /// <param name="profile">The profile to inspect.</param>
    /// <returns><see langword="true"/> when the process the host starts for the profile is claude-agent-acp.</returns>
    internal static bool LaunchesClaude(AdapterProfile profile) =>
        AdapterCatalog.RunsClaude(profile) || AdapterCatalog.LaunchesBundledAdapter(profile);

    /// <summary>
    /// Whether the launcher resolves this profile to the bundled adapter: no Args, no AdapterPath, the <c>mcp__</c> prefix, and
    /// <c>node</c> as the Command, because the located adapter is a Node script and only a Node runtime runs it.
    /// </summary>
    /// <param name="profile">The profile to inspect.</param>
    /// <returns><see langword="true"/> when <see cref="AgentProcessOptionsFactory.TryCreate"/> would hand <see cref="AdapterLocator"/>'s script to Node.</returns>
    private static bool LaunchesBundledAdapter(AdapterProfile profile) =>
        profile.UsesToolNamePrefix
        && profile.Args is not { Count: > 0 }
        && string.IsNullOrWhiteSpace(profile.AdapterPath)
        && string.Equals(Path.GetFileNameWithoutExtension(profile.Command), "node", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a value names the <c>claude-agent-acp</c> adapter, ignoring case.</summary>
    /// <param name="value">The text to inspect, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when <paramref name="value"/> contains the adapter name.</returns>
    private static bool IsClaudeAgent(string? value) =>
        value is not null && value.Contains("claude-agent-acp", StringComparison.OrdinalIgnoreCase);

    /// <summary>Every configured Adapter, in configuration order.</summary>
    internal IReadOnlyList<AdapterProfile> Profiles { get; }

    /// <summary>The first profile in configuration order.</summary>
    internal AdapterProfile Default => this.Profiles[0];

    /// <summary>Looks up a profile by id, matching <see cref="StringComparer.OrdinalIgnoreCase"/>.</summary>
    /// <param name="id">The id to look up, or <see langword="null"/>.</param>
    /// <returns>The matching profile, or <see langword="null"/> when none matches.</returns>
    internal AdapterProfile? Find(string? id)
    {
        if (id is null)
        {
            return null;
        }

        foreach (AdapterProfile profile in this.Profiles)
        {
            if (string.Equals(profile.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return profile;
            }
        }

        return null;
    }

    private static List<AdapterProfile> BuildProfiles(AcpOptions acp)
    {
        if (acp.Adapters is not { Count: > 0 })
        {
            // No EnvironmentOverrides here, deliberately: the legacy Command/Args/AdapterPath keys
            // describe the Node adapter, which needs no injected configuration. An installation
            // that needs per-process environment declares an Adapters entry instead.
            return
            [
                new AdapterProfile(
                    Id: "claude",
                    DisplayName: "Claude",
                    Description: null,
                    Command: acp.Command,
                    Args: acp.Args,
                    AdapterPath: acp.AdapterPath,
                    UsesToolNamePrefix: true,
                    EnvironmentOverrides: null,
                    ReadsFiles: true,
                    IsolateUserSettings: true,
                    SessionPerRoom: true,
                    Commands: ["compact"],
                    PromptBlocks: true),
            ];
        }

        List<AdapterProfile> profiles = new(acp.Adapters.Count);
        foreach (AdapterProfileOptions entry in acp.Adapters)
        {
            profiles.Add(new AdapterProfile(
                Id: entry.Id,
                DisplayName: string.IsNullOrWhiteSpace(entry.DisplayName) ? entry.Id : entry.DisplayName,
                Description: entry.Description,
                Command: entry.Command,
                Args: entry.Args,
                AdapterPath: entry.AdapterPath,
                UsesToolNamePrefix: entry.UsesToolNamePrefix,
                EnvironmentOverrides: AdapterCatalog.CopyEnvironment(entry.EnvironmentOverrides),
                ReadsFiles: entry.ReadsFiles,
                IsolateUserSettings: entry.IsolateUserSettings,
                SessionPerRoom: entry.SessionPerRoom,
                Commands: AdapterCatalog.CopyCommands(entry.Commands),
                PromptBlocks: entry.PromptBlocks));
        }

        return profiles;
    }

    // Copies rather than aliases entry.EnvironmentOverrides: the catalog is frozen at construction
    // and AdapterProfile is handed to a Razor [Parameter], so a profile must not keep pointing at a
    // mutable IOptions-backed dictionary the binder (or a caller) could still change out from under
    // it. Empty normalises to null so AgentProcessLauncher's environment loop is skipped entirely,
    // keeping a stock install's launch byte-identical to before this feature existed.
    private static Dictionary<string, string>? CopyEnvironment(IReadOnlyDictionary<string, string>? overrides) =>
        overrides is { Count: > 0 } ? new Dictionary<string, string>(overrides, StringComparer.Ordinal) : null;

    /// <summary>
    /// Copies rather than aliases <paramref name="commands"/>, for the same reason as
    /// <see cref="CopyEnvironment"/>. Blank entries are dropped and an empty list normalises to
    /// <see langword="null"/>, so "absent" and "empty" both mean none.
    /// </summary>
    /// <param name="commands">The configured allowlist, or <see langword="null"/>.</param>
    /// <returns>The non-blank names, or <see langword="null"/> when there are none.</returns>
    private static string[]? CopyCommands(IReadOnlyList<string>? commands)
    {
        if (commands is null)
        {
            return null;
        }

        string[] names = [.. commands.Where(static name => !string.IsNullOrWhiteSpace(name))];
        return names.Length > 0 ? names : null;
    }

    // Fail-fast at startup, the same shape as the Team:Acp:PersonaDir rename guard in
    // ServiceCollectionExtensions: a misconfigured profile is a startup error, never a first-Turn
    // one (Spec §6.1, Constraints).
    private static void Validate(List<AdapterProfile> profiles)
    {
        HashSet<string> seenIds = new(StringComparer.OrdinalIgnoreCase);
        foreach (AdapterProfile profile in profiles)
        {
            if (string.IsNullOrWhiteSpace(profile.Command))
            {
                throw new InvalidOperationException(
                    $"Adapter '{profile.Id}' has a blank Command. Set 'Team:Acp:Adapters:*:Command' " +
                    "for every configured Adapter.");
            }

            if (!seenIds.Add(profile.Id))
            {
                throw new InvalidOperationException(
                    $"Adapter id '{profile.Id}' is configured more than once under 'Team:Acp:Adapters'. " +
                    "Adapter ids must be unique (compared case-insensitively).");
            }
        }
    }
}
