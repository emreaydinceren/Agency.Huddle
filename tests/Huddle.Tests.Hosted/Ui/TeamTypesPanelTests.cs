using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.App.Components.Pages;
using Agency.Huddle.App.HiringPool;
using Agency.Huddle.App.Teams;
using Agency.Huddle.App.TeamTypes;
using Agency.Huddle.Tests.Teams;

namespace Agency.Huddle.Tests.Ui;

/// <summary>Tests for the Settings Team Types panel: the valid-type table, the Problems list, Reload and the <c>/settings/teamtypes</c> deep link (TT-4).</summary>
public sealed class TeamTypesPanelTests
{
    private const string Candidate = """
        ---
        title: Developer
        consult_when: code changes
        ---
        You build things.
        """;

    private static string Manifest(string id, string name, int order, string version = "1.0.0")
    {
        return Factories.TeamTypeJson.Manifest(id, name, order, version, rolesJson: """
            [
              { "id": "lead", "title": "Lead", "candidate": "candidates/lead.md", "manager": true, "required": true },
              { "id": "dev", "title": "Developer", "candidate": "candidates/lead.md", "maxPerTeam": 3 }]
            """);
    }

    private static Dictionary<string, string> Builtins()
    {
        return new(StringComparer.Ordinal)
        {
            ["alpha/team-type.json"] = Manifest("alpha", "Alpha Team", 10, "2.1.0"),
            ["alpha/candidates/lead.md"] = Candidate,
            ["alpha/processes/flow.md"] = "# Flow",
            ["broken/team-type.json"] = "{ not json",
        };
    }

    private static TeamTypeCatalog Create(TempDataDir dir, Dictionary<string, string> builtins)
    {
        return new TeamTypeCatalog(dir.Options(), NullLogger<TeamTypeCatalog>.Instance, builtins);
    }

    private static void WriteUser(TempDataDir dir, string relativePath, string text)
    {
        string path = Path.Combine(dir.Path, "TeamTypes", relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? dir.Path);
        File.WriteAllText(path, text);
    }

    private static IRenderedComponent<ContainerFragment> RenderPanel(MudBunitContext ctx, TeamTypeCatalog catalog, ISkillAvailability? skills = null)
    {
        ctx.Services.AddSingleton(catalog);
        ctx.Services.AddSingleton<ISkillAvailability>(skills ?? new FakeSkillAvailability());
        return ctx.RenderWithPopovers(builder =>
        {
            builder.OpenComponent<Agency.Huddle.App.Components.Settings.TeamTypesPanel>(0);
            builder.CloseComponent();
        });
    }

    /// <summary>A job the hiring pool rejected is listed with its reason beside the type problems, so a bad pool entry is not silent.</summary>
    [Fact]
    public async Task Panel_PoolProblem_IsListedWithItsReason()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> poolFiles = new(StringComparer.Ordinal)
        {
            ["hiringpool.json"] = """{ "schemaVersion": 1, "jobs": [ { "id": "ghost", "title": "Ghost", "persona": "personas/missing.md" } ] }""",
        };
        HiringPoolCatalog pool = new(dir.Options(), NullLogger<HiringPoolCatalog>.Instance, poolFiles);
        TeamTypeCatalog catalog = new(dir.Options(), NullLogger<TeamTypeCatalog>.Instance, Builtins(), pool);
        await using MudBunitContext ctx = new();

        IRenderedComponent<ContainerFragment> cut = RenderPanel(ctx, catalog);

        IElement problem = cut.Find(".teamtypes-pool-problem");
        Assert.Equal("ghost", problem.QuerySelector(".teamtypes-problem-id")?.TextContent.Trim());
        Assert.Equal("The job has no persona file at 'personas/missing.md'.", problem.QuerySelector(".teamtypes-problem-message")?.TextContent.Trim());
    }

    /// <summary>A Skill the role mapping added that a new hire will not get is listed with the reason, under its role and the
    /// mapping file, so the Human can see why (ADR-0113).</summary>
    [Fact]
    public async Task Panel_MappedSkillThatIsSkipped_IsListedWithItsReason()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> poolFiles = new(StringComparer.Ordinal)
        {
            ["hiringpool.json"] = """{ "schemaVersion": 1, "jobs": [ { "id": "tutor", "title": "Tutor" } ] }""",
            ["personas/tutor.md"] = Candidate,
        };
        Directory.CreateDirectory(Path.Combine(dir.Path, "HiringPool"));
        File.WriteAllText(
            Path.Combine(dir.Path, "HiringPool", "rolemapping.json"),
            """{ "schemaVersion": 1, "roles": [ { "id": "tutor", "skillRefs": [ { "name": "grants", "source": "local/a" }, { "name": "gone", "source": "local/a" }, { "name": "fine", "source": "local/a" } ] } ] }""");
        HiringPoolCatalog pool = new(dir.Options(), NullLogger<HiringPoolCatalog>.Instance, poolFiles);
        TeamTypeCatalog catalog = new(dir.Options(), NullLogger<TeamTypeCatalog>.Instance, new Dictionary<string, string>(StringComparer.Ordinal), pool);
        FakeSkillAvailability skills = new FakeSkillAvailability().WithSkill("gone", SkillAvailability.Unknown);
        _ = skills.Granting.Add("grants");
        await using MudBunitContext ctx = new();

        IRenderedComponent<ContainerFragment> cut = RenderPanel(ctx, catalog, skills);

        IReadOnlyList<IElement> rows = cut.FindAll(".teamtypes-pool-problem");
        Assert.Equal(["Tutor role (rolemapping.json)", "Tutor role (rolemapping.json)"], rows.Select(static row => row.QuerySelector(".teamtypes-problem-id")?.TextContent.Trim()));
        Assert.Equal(pool.RoleMappingPath, rows[0].QuerySelector(".teamtypes-problem-file")?.TextContent.Trim());
        Assert.Equal(
            [
                "'grants' would give an Agent extra abilities inside Huddle, which this file is not allowed to do. New hires don't get it.",
                "There is no Skill called 'gone' here or in any catalog. Check the spelling, or add its Source. New hires don't get it.",
            ],
            rows.Select(static row => row.QuerySelector(".teamtypes-problem-message")?.TextContent.Trim()));
    }

    /// <summary>A Skill the shipped mapping adds is not listed when it is not installed: it names a Source in Get more, so that is
    /// the normal state of a fresh install, not something wrong.</summary>
    [Fact]
    public async Task Panel_ShippedMappedSkillNotInstalled_IsNotListed()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> poolFiles = new(StringComparer.Ordinal)
        {
            ["hiringpool.json"] = """{ "schemaVersion": 1, "jobs": [ { "id": "tutor", "title": "Tutor" } ] }""",
            ["personas/tutor.md"] = Candidate,
            ["rolemapping.json"] = """{ "schemaVersion": 1, "roles": [ { "id": "tutor", "skillRefs": [ { "name": "gone", "source": "local/a" } ] } ] }""",
        };
        HiringPoolCatalog pool = new(dir.Options(), NullLogger<HiringPoolCatalog>.Instance, poolFiles);
        TeamTypeCatalog catalog = new(dir.Options(), NullLogger<TeamTypeCatalog>.Instance, new Dictionary<string, string>(StringComparer.Ordinal), pool);
        await using MudBunitContext ctx = new();

        IRenderedComponent<ContainerFragment> cut = RenderPanel(ctx, catalog, new FakeSkillAvailability().WithSkill("gone", SkillAvailability.Unknown));

        Assert.Equal([new SkillRef("gone", "local/a", null) { Mapped = true, Shipped = true }], pool.FindJob("tutor")?.SkillRefs);
        Assert.Empty(cut.FindAll(".teamtypes-pool-problem"));
    }

    /// <summary>A Skill that is there to be had but cannot be given says which of the ways it is unusable, so a Human is not
    /// told to check the spelling of a Skill that only needs downloading.</summary>
    /// <param name="state">The Skill's state, by name.</param>
    /// <param name="message">The reason shown.</param>
    [Theory]
    [InlineData("NotDownloaded", "'ledger' is listed in a catalog but has not been downloaded. New hires don't get it.")]
    [InlineData("Broken", "'ledger' is broken, as Settings › Skills shows. New hires don't get it.")]
    [InlineData("Withdrawn", "'ledger' was withdrawn by its Source. New hires don't get it.")]
    public void SkipReason_UnusableSkill_SaysWhy(string state, string message)
    {
        FakeSkillAvailability skills = new FakeSkillAvailability().WithSkill("ledger", Enum.Parse<SkillAvailability>(state));

        Assert.Equal(message, UsableSkills.SkipReason("ledger", true, skills));
    }

    /// <summary>A built-in Skill the role mapping adds is given even though it grants App Tools, whichever file named it, while a
    /// third-party Skill that grants any is left off (ADR-0115).</summary>
    [Fact]
    public void SkipReason_MappedSkillGrantingTools_IsGivenOnlyWhenBuiltIn()
    {
        FakeSkillAvailability skills = new FakeSkillAvailability().WithSkill("team-management", SkillAvailability.Present).WithSkill("ledger", SkillAvailability.Present);
        _ = skills.Granting.Add("team-management");
        _ = skills.Granting.Add("ledger");

        Assert.Null(UsableSkills.SkipReason("team-management", true, skills));
        Assert.Equal("'ledger' would give an Agent extra abilities inside Huddle, which this file is not allowed to do. New hires don't get it.", UsableSkills.SkipReason("ledger", true, skills));
    }

    /// <summary>One role's mapping problems are listed next to each other even when another role's entry comes between them in
    /// the file or is found only when the tab is drawn; each is titled as a role of rolemapping.json, and a problem with the
    /// file itself or from the pool keeps its own title.</summary>
    [Fact]
    public async Task Panel_MappingProblems_AreGroupedByRoleAndTitledAsRoles()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> poolFiles = new(StringComparer.Ordinal)
        {
            ["hiringpool.json"] = """{ "schemaVersion": 1, "jobs": [ { "id": "ghost", "title": "Ghost", "persona": "personas/missing.md" }, { "id": "tutor", "title": "Tutor" } ] }""",
            ["personas/tutor.md"] = Candidate,
        };
        Directory.CreateDirectory(Path.Combine(dir.Path, "HiringPool"));
        File.WriteAllText(
            Path.Combine(dir.Path, "HiringPool", "rolemapping.json"),
            """
            { "schemaVersion": 1, "roles": [
              { "id": "tutor", "skillRefs": [ { "name": "gone", "source": "local/a" }, { "name": "Bad Name", "source": "local/a" } ] },
              { "id": "writer", "skillRefs": [] },
              { "skillRefs": [] } ] }
            """);
        HiringPoolCatalog pool = new(dir.Options(), NullLogger<HiringPoolCatalog>.Instance, poolFiles);
        TeamTypeCatalog catalog = new(dir.Options(), NullLogger<TeamTypeCatalog>.Instance, new Dictionary<string, string>(StringComparer.Ordinal), pool);
        await using MudBunitContext ctx = new();

        IRenderedComponent<ContainerFragment> cut = RenderPanel(ctx, catalog, new FakeSkillAvailability().WithSkill("gone", SkillAvailability.Unknown));

        Assert.Equal(
            ["ghost", "Tutor role (rolemapping.json)", "Tutor role (rolemapping.json)", "writer role (rolemapping.json)", "rolemapping.json"],
            cut.FindAll(".teamtypes-pool-problem .teamtypes-problem-id").Select(static title => title.TextContent.Trim()));
    }

    /// <summary>Reload rereads the hiring pool, not only the types, so a job added to the user pool shows without a restart.</summary>
    [Fact]
    public async Task Reload_RereadsTheHiringPool()
    {
        using TempDataDir dir = new();
        HiringPoolCatalog pool = new(dir.Options(), NullLogger<HiringPoolCatalog>.Instance, new Dictionary<string, string>(StringComparer.Ordinal));
        TeamTypeCatalog catalog = new(dir.Options(), NullLogger<TeamTypeCatalog>.Instance, Builtins(), pool);
        await using MudBunitContext ctx = new();
        IRenderedComponent<ContainerFragment> cut = RenderPanel(ctx, catalog);
        string poolDir = Path.Combine(dir.Path, "HiringPool");
        Directory.CreateDirectory(Path.Combine(poolDir, "personas"));
        File.WriteAllText(Path.Combine(poolDir, "hiringpool.json"), """{ "schemaVersion": 1, "jobs": [ { "id": "tutor", "title": "Tutor" } ] }""");
        File.WriteAllText(Path.Combine(poolDir, "personas", "tutor.md"), "---\ntitle: 'Tutor'\n---\nYou teach.");
        Assert.Null(pool.FindJob("tutor"));

        await cut.InvokeAsync(() => cut.Find("button.teamtypes-reload").ClickAsync());

        Assert.Equal("Tutor", pool.FindJob("tutor")?.Title);
        Assert.Contains(catalog.Find("alpha")?.Roles ?? [], static role => role.Id == "tutor" && role.Pooled);
    }

    private static string CellText(IElement row, string cellClass)
    {
        return row.QuerySelector("td." + cellClass)?.TextContent.Trim() ?? string.Empty;
    }

    /// <summary>A valid type renders one row with display name, id, version, source and role count.</summary>
    [Fact]
    public async Task Panel_ValidBuiltinType_RendersRow()
    {
        using TempDataDir dir = new();
        await using MudBunitContext ctx = new();

        IRenderedComponent<ContainerFragment> cut = RenderPanel(ctx, Create(dir, Builtins()));

        IElement row = Assert.Single(cut.FindAll("tr.teamtypes-row"));
        Assert.Equal("Alpha Team", CellText(row, "teamtypes-name"));
        Assert.Equal("alpha", CellText(row, "teamtypes-id"));
        Assert.Equal("2.1.0", CellText(row, "teamtypes-version"));
        Assert.Equal("Built-in", CellText(row, "teamtypes-source"));
        Assert.Equal("2", CellText(row, "teamtypes-roles"));
    }

    /// <summary>A type whose manifest comes from the user's TeamTypes folder is labelled Yours.</summary>
    [Fact]
    public async Task Panel_UserManifest_RendersSourceYours()
    {
        using TempDataDir dir = new();
        WriteUser(dir, "alpha/team-type.json", Manifest("alpha", "My Alpha", 5, "3.0.0"));
        await using MudBunitContext ctx = new();

        IRenderedComponent<ContainerFragment> cut = RenderPanel(ctx, Create(dir, Builtins()));

        IElement row = Assert.Single(cut.FindAll("tr.teamtypes-row"));
        Assert.Equal("My Alpha", CellText(row, "teamtypes-name"));
        Assert.Equal("Yours", CellText(row, "teamtypes-source"));
    }

    /// <summary>A rejected type renders in the Problems list with its id, file and reason.</summary>
    [Fact]
    public async Task Panel_Problem_RendersIdFileAndMessage()
    {
        using TempDataDir dir = new();
        await using MudBunitContext ctx = new();

        IRenderedComponent<ContainerFragment> cut = RenderPanel(ctx, Create(dir, Builtins()));

        IElement problem = Assert.Single(cut.FindAll(".teamtypes-problem"));
        Assert.Equal("broken", problem.QuerySelector(".teamtypes-problem-id")?.TextContent.Trim());
        Assert.Equal("builtin:broken/team-type.json", problem.QuerySelector(".teamtypes-problem-file")?.TextContent.Trim());
        Assert.Equal("The manifest is not valid team-type JSON.", problem.QuerySelector(".teamtypes-problem-message")?.TextContent.Trim());
        Assert.Empty(cut.FindAll(".teamtypes-no-problems"));
    }

    /// <summary>With no types and no problems both empty states show.</summary>
    [Fact]
    public async Task Panel_NothingLoaded_ShowsBothEmptyStates()
    {
        using TempDataDir dir = new();
        await using MudBunitContext ctx = new();

        IRenderedComponent<ContainerFragment> cut = RenderPanel(ctx, Create(dir, new Dictionary<string, string>(StringComparer.Ordinal)));

        Assert.NotEmpty(cut.FindAll(".mud-simple-table"));
        Assert.Empty(cut.FindAll(".mud-table-head"));
        Assert.NotEmpty(cut.FindAll("tbody tr .empty-state"));
        Assert.Equal("No team types found", cut.Find(".empty-state [role=status]").TextContent.Trim());
        Assert.Equal("No problems.", cut.Find(".problem-list-empty").TextContent.Trim());
        Assert.Empty(cut.FindAll("tr.teamtypes-row"));
    }

    /// <summary>Reload rereads the folder: a type written after the first render appears once Reload is clicked.</summary>
    [Fact]
    public async Task Panel_Reload_RereadsTheTeamTypesFolder()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> builtins = Builtins();
        await using MudBunitContext ctx = new();
        IRenderedComponent<ContainerFragment> cut = RenderPanel(ctx, Create(dir, builtins));
        Assert.Single(cut.FindAll("tr.teamtypes-row"));

        WriteUser(dir, "gamma/team-type.json", Manifest("gamma", "Gamma Team", 30));
        WriteUser(dir, "gamma/candidates/lead.md", Candidate);
        WriteUser(dir, "gamma/processes/flow.md", "# Flow");
        await cut.InvokeAsync(() => cut.Find("button.teamtypes-reload").ClickAsync());

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("tr.teamtypes-row").Count));
        Assert.Equal(["Alpha Team", "Gamma Team"], cut.FindAll("tr.teamtypes-row").Select(r => CellText(r, "teamtypes-name")));
    }

    /// <summary>The Settings page opens the Team Types panel at <c>/settings/teamtypes</c>.</summary>
    [Fact]
    public async Task SettingsPage_TeamTypesTab_RendersPanel()
    {
        using TempDataDir dir = new();
        await using TeamWebApplicationFactory factory = new();
        await using MudBunitContext ctx = new();
        ctx.Services.AddSingleton(factory.Services.GetRequiredService<Agency.Huddle.App.Prompts.PromptStore>());
        ctx.Services.AddSingleton(factory.Services.GetRequiredService<Agency.Huddle.App.Appearance.AppearanceStore>());
        ctx.Services.AddSingleton(Create(dir, Builtins()));
        ctx.Services.AddSingleton(factory.Services.GetRequiredService<ISkillAvailability>());
        ctx.Services.AddSingleton(factory.Services.GetRequiredService<Agency.Huddle.App.Skills.SkillStore>());
        SkillsTestServices.AddFromFactory(ctx.Services, factory);

        IRenderedComponent<ContainerFragment> cut = ctx.RenderWithPopovers(builder =>
        {
            builder.OpenComponent<Settings>(0);
            builder.AddAttribute(1, nameof(Settings.Tab), "teamtypes");
            builder.CloseComponent();
        });

        Assert.Single(cut.FindAll("tr.teamtypes-row"));
        Assert.Equal("Team types", cut.Find(".settings-nav .settings-nav-item-active").TextContent.Trim());
    }
}
