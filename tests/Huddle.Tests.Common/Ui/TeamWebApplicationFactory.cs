using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Globalization;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Helpers;
using Agency.Huddle.App.Pipes;
using Agency.Huddle.Tests.Helpers;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Pipes;
using Agency.Huddle.Tests.Tasks;

namespace Agency.Huddle.Tests.Ui;

/// <summary>
/// Hosts the real <see cref="Agency.Huddle.App"/> composition root (via <c>Program</c> and
/// <see cref="Agency.Huddle.App.ServiceCollectionExtensions.AddTeamServices"/>) bound to a unique named pipe and an
/// isolated temp data directory, so UI host tests exercise a real, fully-composed application over HTTP.
/// </summary>
public sealed class TeamWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly TempDataDir dataDir = new();

    public string PipeName { get; } = "team-test-" + Guid.NewGuid().ToString("N");

    /// <summary>
    /// This factory's isolated data directory, i.e. what <c>Team:DataDir</c> is redirected to for
    /// the app this factory composes. Tests use this when a path needs building from scratch rather
    /// than through one of the more specific <c>*Path</c> properties below.
    /// </summary>
    public string DataDirPath => this.dataDir.Path;

    /// <summary>
    /// The Agent folders directory this factory's data dir resolves to, matching
    /// <see cref="Agency.Huddle.App.Acp.AcpOptions"/>'s default <c>AgentsDir</c> ("Agents"), which is
    /// never overridden by <see cref="ConfigureWebHost"/>. Tests use this to seed Persona/Agent
    /// definition files directly; prefer <see cref="WriteDefinitionAsync"/> for that instead of
    /// combining this path by hand.
    /// </summary>
    public string AgentsDirPath => Path.Combine(this.dataDir.Path, "Agents");

    /// <summary>
    /// The Skills directory this factory's data dir resolves to, matching
    /// <see cref="Agency.Huddle.App.Acp.AcpOptions"/>'s default <c>SkillsDir</c> ("Skills"), which is
    /// never overridden by <see cref="ConfigureWebHost"/>. Tests use this to seed Skill override
    /// folders directly, the same reasoning <see cref="AgentsDirPath"/>'s own doc records.
    /// </summary>
    public string SkillsDirPath => Path.Combine(this.dataDir.Path, "Skills");

    /// <summary>
    /// The Tasks scan root this factory's data dir resolves to, matching
    /// <see cref="Agency.Huddle.App.TeamsOptions.Dir"/>'s default ("Teams"), which is never
    /// overridden by <see cref="ConfigureWebHost"/>. Tests use this to seed Task files directly, the
    /// same reasoning <see cref="AgentsDirPath"/>'s own doc records.
    /// </summary>
    public string TasksDirPath => TestTaskStore.Root(this.dataDir);

    /// <summary>
    /// The room database path <see cref="Agency.Huddle.App.Data.SqliteTeamDirectory"/> resolves
    /// under this factory's isolated data directory. Tests use this to assert the Settings page's
    /// Personas tab shows this exact path rather than a hardcoded guess, the same reasoning
    /// <see cref="PromptsDirPath"/>'s doc records for its own file.
    /// </summary>
    public string DbPath => Path.Combine(this.dataDir.Path, "team.db");

    /// <summary>
    /// The Prompts folder <see cref="Agency.Huddle.App.Prompts.PromptStore"/> reads its override files from under
    /// this factory's isolated data directory, i.e. <see cref="Agency.Huddle.App.Prompts.PromptStore.FilePath"/>'s
    /// value for the instance this factory's app composes. Tests assert the Settings page shows this
    /// exact path rather than a hardcoded guess, since <c>Team:DataDir</c> is redirected to a fresh
    /// temp directory per factory.
    /// </summary>
    public string PromptsDirPath => Path.Combine(this.dataDir.Path, "Prompts");

    /// <summary>
    /// The path <see cref="Agency.Huddle.App.Appearance.AppearanceStore"/> resolves its override file
    /// to under this factory's isolated data directory, i.e.
    /// <see cref="Agency.Huddle.App.Appearance.AppearanceStore.FilePath"/>'s value for the instance
    /// this factory's app composes. Tests write here before <see cref="WebApplicationFactory{TEntryPoint}.CreateClient()"/>
    /// so the store's constructor reads it on first resolve.
    /// </summary>
    public string AppearanceJsonPath => Path.Combine(this.dataDir.Path, "appearance.json");

    /// <summary>The path <see cref="Agency.Huddle.App.Profile.HumanProfileStore"/> reads the Human's profile from under this factory's data directory.</summary>
    public string ProfileJsonPath => Path.Combine(this.dataDir.Path, "profile.json");

    /// <summary>
    /// Whether the host starts with a saved Human profile (<c>{"name": "You"}</c>). On by default, so a test
    /// that GETs <c>/</c> lands on the page it asked for rather than the first-run redirect to the Settings
    /// Profile tab; a test of that redirect sets this to <see langword="false"/> before the host is built.
    /// </summary>
    public bool SeedProfile { get; set; } = true;

    /// <summary>
    /// The <see cref="IModelCatalog"/> this factory wires in place of the real
    /// <see cref="ModelCatalogProbe"/>. Both fixtures must set <c>DemoAgent:Enabled=false</c>
    /// because a real demo agent spends nothing but still needs a Human to be online; this is the
    /// same idea one step further — the real catalog spawns an adapter *process*, and no test may.
    /// </summary>
    public FakeModelCatalog FakeModelCatalog { get; } = new();

    /// <summary>
    /// The <see cref="IHelperProcessRunner"/> this factory wires in place of the real one: the real runner spawns an
    /// adapter process for every Helper call, and no test may.
    /// </summary>
    internal FakeHelperProcessRunner FakeHelperProcessRunner { get; } = new();

    /// <summary>
    /// The <see cref="IAgentGateway"/> this factory wires in place of the real <c>AgentGateway</c>.
    /// Both default to every Agent offline, so a test that never touches this behaves exactly as one
    /// that never knew this fake existed; a test can call <see cref="FakeAgentGateway.SetOnline"/> to
    /// prove the member-health strip and status badges reflect a truly connected Agent.
    /// </summary>
    internal FakeAgentGateway FakeAgentGateway { get; } = new();

    /// <summary>
    /// Overrides <see cref="Agency.Huddle.App.TeamOptions.AgentMessageBudget"/> (default 40) for this
    /// factory's host, so a UI test can pause a Room without posting forty Messages first. Tests set
    /// this before <see cref="WebApplicationFactory{TEntryPoint}.CreateClient()"/> — the same
    /// constraint <see cref="AppearanceJsonPath"/>'s doc records for its file — because that is when
    /// the host is built and <see cref="ConfigureWebHost"/> runs.
    /// </summary>
    public int? AgentMessageBudget { get; set; }

    /// <summary>
    /// Whether every request this factory's clients make carries a fixed paired loopback admin session (C-2): the factory then replaces
    /// <see cref="Agency.Huddle.App.Gateway.IGatewaySessionResolver"/> with <c>LoopbackAdminSessionResolver</c>, so each client path
    /// (<c>CreateClient</c>, <c>Server.CreateClient</c>, <c>Server.CreateWebSocketClient</c>, <c>WithWebHostBuilder</c>) is connected without a handshake.
    /// Gateway tests set it to <see langword="false"/> and use the real resolver. No configuration key reaches the seam, so production cannot opt in.
    /// </summary>
    public bool ConnectedAsAdmin { get; init; } = true;

    /// <summary>
    /// The test's timeout, whose clock does not run while this factory's host boots. A test that bounds its behaviour with a timed
    /// token sets it here (<c>new() { Budget = cts }</c>): the boot happens on the first <c>Services</c>, <c>Server</c> or
    /// <c>CreateClient</c>, and under load it alone has taken 15 s, which a plain <see cref="CancellationTokenSource"/> pays for.
    /// </summary>
    public BehaviourBudget? Budget { get; init; }

    /// <inheritdoc/>
    protected override IHost CreateHost(IHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        this.Budget?.Pause();
        try
        {
            return base.CreateHost(builder);
        }
        finally
        {
            this.Budget?.Restart();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // WebApplicationFactory<Program> resolves the content root from assembly metadata, which points at
        // the test project rather than Huddle.App. Static assets are served through the build-time manifest
        // that MapStaticAssets publishes for the real project, so the content root must be the actual
        // src/Huddle.App directory rather than a copy of its wwwroot into the test project.
        builder.UseContentRoot(FindAppContentRoot());

        builder.UseSetting("Team:PipeName", this.PipeName);
        builder.UseSetting("Team:DataDir", this.dataDir.Path);
        builder.UseSetting("Team:HumanName", "You");
        builder.UseSetting("Team:DemoAgent:Enabled", "false");
        builder.UseSetting("Team:Acp:Enabled", "false");

        // Off for the same reason DemoAgent and Acp are: this factory composes the real application
        // once per fixture, and a run log is a per-run artefact of an app someone is watching, not of
        // a test host. Left on, every fixture would open a file handle under its temp data directory
        // and race that directory's own disposal when the host shuts down.
        builder.UseSetting("Team:FileLog:Enabled", "false");
        builder.UseSetting("Team:Desktop:Enabled", "false");

        if (this.SeedProfile && !File.Exists(this.ProfileJsonPath))
        {
            File.WriteAllText(this.ProfileJsonPath, "{ \"name\": \"You\" }");
        }

        if (this.AgentMessageBudget is int budget)
        {
            builder.UseSetting("Team:AgentMessageBudget", budget.ToString(CultureInfo.InvariantCulture));
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IModelCatalog>(this.FakeModelCatalog);
            services.AddSingleton<IAgentGateway>(this.FakeAgentGateway);
            services.AddSingleton<IHelperProcessRunner>(this.FakeHelperProcessRunner);
            if (this.ConnectedAsAdmin)
            {
                services.AddSingleton<Agency.Huddle.App.Gateway.IGatewaySessionResolver, Agency.Huddle.Tests.Gateway.LoopbackAdminSessionResolver>();
            }
        });
    }

    /// <summary>
    /// Writes a Persona/Agent definition file for <paramref name="stem"/> under
    /// <see cref="AgentsDirPath"/>, creating that directory first. The one seed path UI tests
    /// should use instead of combining <see cref="AgentsDirPath"/> and <see cref="Path.Combine(string, string)"/>
    /// themselves, so a later change to the on-disk layout (Spec §6.15) touches this method only.
    /// </summary>
    /// <param name="stem">The Persona/Agent's file stem (its Alias), e.g. "coo".</param>
    /// <param name="text">The definition file's full text (frontmatter and system prompt).</param>
    /// <param name="cancellationToken">Propagated to the file write.</param>
    public async Task WriteDefinitionAsync(string stem, string text, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stem);
        ArgumentNullException.ThrowIfNull(text);

        Directory.CreateDirectory(this.AgentFolder(stem));
        await File.WriteAllTextAsync(this.DefinitionFile(stem), text, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The agent's own folder under <see cref="AgentsDirPath"/>, named after <paramref name="stem"/>.</summary>
    private string AgentFolder(string stem) => Path.Combine(this.AgentsDirPath, stem);

    /// <summary>The path to <paramref name="stem"/>'s definition file inside <see cref="AgentFolder"/>.</summary>
    private string DefinitionFile(string stem) => Path.Combine(this.AgentFolder(stem), $"{stem}.md");

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            this.dataDir.Dispose();
        }
    }

    private static string FindAppContentRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Huddle.slnx")))
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            throw new InvalidOperationException(
                $"Could not locate Huddle.slnx by walking up from '{AppContext.BaseDirectory}'.");
        }

        return Path.Combine(directory.FullName, "src", "Huddle.App");
    }
}