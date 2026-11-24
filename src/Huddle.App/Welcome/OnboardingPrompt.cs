using Agency.Huddle.App.Gateway;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.App.SkillSources;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.Extensions.Options;

namespace Agency.Huddle.App.WelcomePrefs;

/// <summary>
/// The prompt the Welcome page offers for the Human to paste into their own AI assistant, which then reads
/// <c>onboarding/START.md</c> and takes over (docs/Huddle.Welcome-Specifications.md section 8). The wording is the one Prompt
/// <c>welcomePrompt.onboarding</c>, so Settings › Prompts can reword it; this class only works out the values and fills them in.
/// It contains no secret: never the desktop stop token and never a bootstrap link.
/// </summary>
internal sealed class OnboardingPrompt
{
    /// <summary>The key of the Prompt that holds the wording.</summary>
    public const string PromptKey = "welcomePrompt.onboarding";

    private const string ReleaseInfoFile = "release-info.json";

    private readonly IPromptSource prompts;
    private readonly IOptions<TeamOptions> team;
    private readonly IServer server;
    private readonly GatewayListener? gateway;
    private readonly string baseDirectory;

    /// <summary>Creates the builder over the app's own folders and listening address.</summary>
    /// <param name="prompts">Resolves the wording, with any override from Settings › Prompts.</param>
    /// <param name="team">Supplies <see cref="TeamOptions.DataDir"/>.</param>
    /// <param name="server">The web server, for the address it listens on.</param>
    /// <param name="gateway">The recorded listeners; its app URL wins over the server's address list.</param>
    /// <param name="baseDirectory">The folder the application's files are in; <see cref="AppContext.BaseDirectory"/> unless a test says otherwise.</param>
    public OnboardingPrompt(IPromptSource prompts, IOptions<TeamOptions> team, IServer server, GatewayListener? gateway = null, string? baseDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(prompts);
        ArgumentNullException.ThrowIfNull(team);
        ArgumentNullException.ThrowIfNull(server);

        this.prompts = prompts;
        this.team = team;
        this.server = server;
        this.gateway = gateway;
        this.baseDirectory = baseDirectory ?? AppContext.BaseDirectory;
    }

    /// <summary>The path of <c>START.md</c> beside the application's binaries, whether or not it exists.</summary>
    public string StartPath => Path.Combine(this.baseDirectory, "onboarding", "START.md");

    /// <summary>The prompt text, or <see langword="null"/> when <c>START.md</c> is not there, in which case the page offers nothing.</summary>
    public string? Text() => File.Exists(this.StartPath) ? this.Build(this.Values()) : null;

    /// <summary>Fills the Prompt in. Pure over its argument apart from reading the Prompt's wording.</summary>
    /// <param name="values">What the prompt names.</param>
    public string Build(OnboardingValues values)
    {
        ArgumentNullException.ThrowIfNull(values);

        string running = values.Address is { } address
            ? $"Huddle is running at {address}. Its data folder is"
            : "Huddle's data folder is";
        string installLine = values.InstallDir is { } install ? $"\nIts install folder is \"{install}\"." : string.Empty;
        return SkillPromptBuilder.Tidy(this.prompts.Render(PromptKey, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["{{start}}"] = values.StartPath,
            ["{{running}}"] = running,
            ["{{data}}"] = values.DataDir,
            ["{{installLine}}"] = installLine,
        }));
    }

    /// <summary>The values for this running instance.</summary>
    public OnboardingValues Values()
    {
        string? install = Directory.GetParent(this.baseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))?.FullName;
        bool installed = install is not null && File.Exists(Path.Combine(install, ReleaseInfoFile));
        return new OnboardingValues(
            Path.GetFullPath(this.StartPath),
            this.Address(),
            Path.GetFullPath(this.team.Value.DataDir),
            installed ? install : null);
    }

    /// <summary>The app's own listening address, worked out as the desktop instance record does; never the browser's address, which may be a remote one.</summary>
    private string? Address()
    {
        string? url = this.gateway?.AppUrl ?? this.FirstUnmanagedAddress();
        return string.IsNullOrWhiteSpace(url) ? null : BootstrapLinks.NormalizeListenAddress(url);
    }

    private string? FirstUnmanagedAddress()
    {
        int? managedPort = this.gateway?.ManagedEndpoint?.Port;
        return BoundServerAddresses.Of(this.server).FirstOrDefault(
            address => managedPort is null || !Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) || uri.Port != managedPort);
    }
}
