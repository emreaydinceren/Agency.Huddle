using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Acp.Tools;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Memory;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Acp.Fakes;

namespace Agency.Huddle.Tests.Acp.Tools;

/// <summary>Tests for <see cref="CreateProjectTool"/> (ADR-0106): a Team's manager and the Chief of Staff create a Project, nobody else does.</summary>
public sealed class CreateProjectToolTests
{
    private const string ChiefOfStaff = "Cass";

    /// <summary>A manager creates a Project in the Team they manage, and the folder is on disk.</summary>
    [Fact]
    public async Task InvokeAsync_ManagerInOwnTeam_CreatesTheProject()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Scene scene = await Scene.CreateAsync(ct);

        string result = await scene.InvokeAsync("Nova", "Platform", "Launch", ct);

        Assert.Equal("Created the Project Launch in Platform. File its Tasks with create_task, naming project \"Launch\".", result);
        Assert.True(Directory.Exists(scene.ProjectFolder("Platform", "Launch")));
    }

    /// <summary>A manager of one Team cannot create a Project in another, and the refusal names who may.</summary>
    [Fact]
    public async Task InvokeAsync_ManagerInAnotherTeam_IsRefusedAndCreatesNothing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Scene scene = await Scene.CreateAsync(ct);

        string result = await scene.InvokeAsync("Nova", "Design", "Launch", ct);

        Assert.Equal("Only Design's manager (Dana) or the Chief of Staff can create a Project in Design.", result);
        Assert.False(Directory.Exists(scene.ProjectFolder("Design", "Launch")));
    }

    /// <summary>A member who is not the manager is refused.</summary>
    [Fact]
    public async Task InvokeAsync_Member_IsRefusedAndCreatesNothing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Scene scene = await Scene.CreateAsync(ct);

        string result = await scene.InvokeAsync("Pat", "Platform", "Launch", ct);

        Assert.Equal("Only Platform's manager (Nova) or the Chief of Staff can create a Project in Platform.", result);
        Assert.False(Directory.Exists(scene.ProjectFolder("Platform", "Launch")));
    }

    /// <summary>A Team with no manager says so, leaving the Chief of Staff as the one who may.</summary>
    [Fact]
    public async Task InvokeAsync_TeamWithNoManager_NamesOnlyTheChiefOfStaff()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Scene scene = await Scene.CreateAsync(ct);

        string result = await scene.InvokeAsync("Pat", "Ops", "Launch", ct);

        Assert.Equal("Only the Chief of Staff can create a Project in Ops: it has no manager.", result);
    }

    /// <summary>The Chief of Staff, in no Team, creates a Project in any Team, including one with no manager.</summary>
    /// <param name="team">The Team.</param>
    [Theory]
    [InlineData("Platform")]
    [InlineData("Design")]
    [InlineData("Ops")]
    public async Task InvokeAsync_ChiefOfStaff_CreatesInAnyTeam(string team)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Scene scene = await Scene.CreateAsync(ct);

        string result = await scene.InvokeAsync(ChiefOfStaff, team, "Launch", ct);

        Assert.Equal($"Created the Project Launch in {team}. File its Tasks with create_task, naming project \"Launch\".", result);
        Assert.True(Directory.Exists(scene.ProjectFolder(team, "Launch")));
    }

    /// <summary>An unknown Team is refused with who may create a Project in a real one.</summary>
    [Fact]
    public async Task InvokeAsync_UnknownTeam_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Scene scene = await Scene.CreateAsync(ct);

        string result = await scene.InvokeAsync(ChiefOfStaff, "Nowhere", "Launch", ct);

        Assert.Equal("There is no Team named \"Nowhere\". Only a Team's manager or the Chief of Staff can create a Project.", result);
        Assert.False(Directory.Exists(Path.GetDirectoryName(scene.ProjectFolder("Nowhere", "Launch"))));
    }

    /// <summary>A Project that already exists is refused with the folder service's own reason, never reported as created.</summary>
    [Fact]
    public async Task InvokeAsync_ExistingProject_ReturnsTheRefusalVerbatim()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Scene scene = await Scene.CreateAsync(ct);
        _ = await scene.InvokeAsync("Nova", "Platform", "Launch", ct);

        string result = await scene.InvokeAsync("Nova", "Platform", "launch", ct);

        Assert.Equal("A Project named \"launch\" already exists in Platform.", result);
    }

    /// <summary>A Project folder made a moment ago, before the Task store's watcher has caught up, is still reported as existing.</summary>
    [Fact]
    public async Task InvokeAsync_FolderTheCatalogHasNotSeenYet_IsNotReportedAsCreated()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Scene scene = await Scene.CreateAsync(ct);
        _ = Directory.CreateDirectory(scene.ProjectFolder("Platform", "Fresh"));

        string result = await scene.InvokeAsync("Nova", "Platform", "Fresh", ct);

        Assert.Equal("A Project named \"Fresh\" already exists in Platform.", result);
    }

    /// <summary>An archived Project's name is refused with the folder service's reason, and no folder comes back.</summary>
    [Fact]
    public async Task InvokeAsync_ArchivedProjectName_ReturnsTheRefusalVerbatim()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Scene scene = await Scene.CreateAsync(ct);
        _ = Directory.CreateDirectory(Path.Combine(scene.ArchiveRoot, "Platform", "Old"));

        string result = await scene.InvokeAsync("Nova", "Platform", "Old", ct);

        Assert.Equal("A Project named Old is archived in Platform. Unarchive it or pick another name.", result);
        Assert.False(Directory.Exists(scene.ProjectFolder("Platform", "Old")));
    }

    /// <summary>A reserved or invalid name is refused and creates nothing in the Team folder.</summary>
    /// <param name="project">The refused name.</param>
    [Theory]
    [InlineData("memory")]
    [InlineData("raw")]
    [InlineData("outputs")]
    [InlineData("_hidden")]
    [InlineData(".hidden")]
    [InlineData("a/b")]
    [InlineData("..")]
    public async Task InvokeAsync_ReservedOrInvalidName_IsRefused(string project)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Scene scene = await Scene.CreateAsync(ct);
        string[] before = scene.TeamEntries("Platform");

        string result = await scene.InvokeAsync("Nova", "Platform", project, ct);

        Assert.DoesNotContain("Created", result, StringComparison.Ordinal);
        Assert.NotEmpty(result);
        Assert.Equal(before, scene.TeamEntries("Platform"));
    }

    /// <summary>A missing argument is named, and nothing is created.</summary>
    /// <param name="team">The Team argument.</param>
    /// <param name="project">The Project argument.</param>
    /// <param name="expected">The refusal.</param>
    [Theory]
    [InlineData(null, "Launch", "'team' is a required argument.")]
    [InlineData("Platform", null, "'project' is a required argument.")]
    [InlineData("Platform", "  ", "'project' is a required argument.")]
    public async Task InvokeAsync_MissingArgument_IsRefused(string? team, string? project, string expected)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Scene scene = await Scene.CreateAsync(ct);

        string result = await scene.InvokeAsync("Nova", team, project, ct);

        Assert.Equal(expected, result);
    }

    /// <summary>The catalog knows the Project as soon as the call returns, so a <c>create_task</c> straight afterwards files into it.</summary>
    [Fact]
    public async Task InvokeAsync_Success_CreateTaskNamingTheProjectWorksAtOnce()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Scene scene = await Scene.CreateAsync(ct);
        CreateTaskTool createTask = new(scene.Harness.Service, scene.Harness.Triggers, scene.Harness.Directory, scene.Harness.Sprints, new FakePromptSource(), scene.Ids["Nova"]);

        _ = await scene.InvokeAsync("Nova", "Platform", "Launch", ct);
        bool known = scene.Catalog.ProjectExists("Platform", "Launch");
        _ = await createTask.InvokeAsync(new JsonObject { ["team"] = "Platform", ["project"] = "launch", ["title"] = "Ship it" }, ct);

        Assert.True(known);
        TaskItem filed = Assert.Single(scene.Harness.Store.All);
        Assert.Equal("Launch", filed.Location.Project);
    }

    /// <summary>The tool names itself <c>create_project</c> and requires both arguments.</summary>
    [Fact]
    public async Task Schema_NamesTheToolAndRequiresBothArguments()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Scene scene = await Scene.CreateAsync(ct);

        CreateProjectTool tool = scene.Tool("Nova");

        Assert.Equal("create_project", tool.Name);
        Assert.Equal("""["team","project"]""", tool.InputSchema["required"]?.ToJsonString());
    }

    /// <summary>Platform (manager Nova, member Pat), Design (manager Dana) and Ops (no manager) on disk, with the real folder service.</summary>
    private sealed class Scene : IDisposable
    {
        private readonly LibraryRootStore roots;
        private readonly TeamFolderProvisioner folders;

        private Scene(TaskToolHarness harness)
        {
            this.Harness = harness;
            AgentPaths paths = new(harness.Options);
            this.roots = new LibraryRootStore(harness.Options, paths, NullLogger<LibraryRootStore>.Instance);
            LibraryPathResolver resolver = new(this.roots, harness.Options, NullLogger<LibraryPathResolver>.Instance);
            this.Catalog = new TeamCatalog(harness.Personas, harness.Store);
            this.folders = new TeamFolderProvisioner(harness.Personas, this.roots, resolver, NullLogger<TeamFolderProvisioner>.Instance, this.Catalog, harness.Store);
        }

        /// <summary>The Task tool harness.</summary>
        public TaskToolHarness Harness { get; }

        /// <summary>The live catalog.</summary>
        public TeamCatalog Catalog { get; }

        /// <summary>The caller ids by name.</summary>
        public Dictionary<string, string> Ids { get; } = new(StringComparer.Ordinal);

        /// <summary>The Archive root's folder.</summary>
        public string ArchiveRoot => this.roots.Roots.Single(root => root.Kind == LibraryRootKind.Archive).FullPath;

        /// <summary>Builds the scene.</summary>
        /// <param name="ct">Cancels the seeding.</param>
        public static async Task<Scene> CreateAsync(CancellationToken ct)
        {
            TaskToolHarness harness = await TaskToolHarness.CreateAsync(ct);
            harness.Personas.Add(new PersonaIdentity("Dana", "Dana", "Dana", ["Design"]), "You are Dana.");
            harness.Personas.Add(new PersonaIdentity("Pat", "Pat", "Pat", ["Platform", "Ops"]), "You are Pat.");
            Scene scene = new(harness);
            scene.Ids["Nova"] = harness.NovaId ?? throw new InvalidOperationException("Nova was not seeded.");
            foreach (string name in (string[])["Dana", "Pat", ChiefOfStaff])
            {
                Agency.Huddle.App.Data.User user = await harness.Directory.UpsertAgentUserAsync(name, null, ct)
                    ?? throw new InvalidOperationException("Failed to seed a user.");
                scene.Ids[name] = user.Id;
            }

            scene.AddTeam("Platform", "Nova");
            scene.AddTeam("Design", "Dana");
            scene.AddTeam("Ops", null);
            scene.Catalog.Refresh();
            return scene;
        }

        /// <summary>Builds the tool for a caller.</summary>
        /// <param name="caller">The caller's name.</param>
        public CreateProjectTool Tool(string caller) => new(
            new TeamMemoryAccess(this.Catalog, static name => string.Equals(name, ChiefOfStaff, StringComparison.Ordinal)),
            this.folders,
            this.Harness.Store,
            this.Harness.Directory,
            this.Ids[caller],
            new FakePromptSource());

        /// <summary>Calls the tool.</summary>
        /// <param name="caller">The caller's name.</param>
        /// <param name="team">The <c>team</c> argument, or <see langword="null"/> to leave it out.</param>
        /// <param name="project">The <c>project</c> argument, or <see langword="null"/> to leave it out.</param>
        /// <param name="ct">Cancels the call.</param>
        public Task<string> InvokeAsync(string caller, string? team, string? project, CancellationToken ct)
        {
            JsonObject arguments = [];
            if (team is not null)
            {
                arguments["team"] = team;
            }

            if (project is not null)
            {
                arguments["project"] = project;
            }

            return this.Tool(caller).InvokeAsync(arguments, ct);
        }

        /// <summary>The folder a Project would have.</summary>
        /// <param name="team">The Team.</param>
        /// <param name="project">The Project.</param>
        public string ProjectFolder(string team, string project) => Path.Combine(this.Harness.TasksDirPath, team, project);

        /// <summary>Every file and folder inside a Team folder, sorted.</summary>
        /// <param name="team">The Team.</param>
        public string[] TeamEntries(string team) =>
            [.. Directory.GetFileSystemEntries(Path.Combine(this.Harness.TasksDirPath, team), "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

        /// <inheritdoc />
        public void Dispose()
        {
            this.folders.Dispose();
            this.Catalog.Dispose();
            this.Harness.Dispose();
        }

        private void AddTeam(string team, string? manager)
        {
            TeamCreateResult result = this.folders.CreateTeam(team, new TeamFile(new VersionedRef("development", "1"), manager, string.Empty, string.Empty, string.Empty));
            Assert.Equal(TeamCreateOutcome.Created, result.Outcome);
        }
    }
}
