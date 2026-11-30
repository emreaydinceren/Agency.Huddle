using System.Text.Json.Nodes;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Acp.Tools;
using Agency.Huddle.App.Avatars;
using Agency.Huddle.App.HiringPool;
using Agency.Huddle.App.SkillSources;
using Agency.Huddle.App.TeamTypes;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Agents;
using Agency.Huddle.Tests.Factories;
using Agency.Huddle.Tests.SkillPacks.RegistryService;
using Agency.Huddle.Tests.Teams;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agency.Huddle.Tests.SkillPacks.Copier;

/// <summary>
/// Takes <see cref="GiveSkillsTool"/> the whole way (ADR-0114): a Skill installed and mapped to a role after an Agent was hired into
/// it reaches that Agent, and only a Skill of its own role that is ready does. Tess is hired as a Tutor holding the built-in
/// <c>huddle-guide</c>. After the hire a catalog lists <c>docx</c> (downloaded), <c>xlsx</c> (not downloaded) and <c>handy</c>
/// (downloaded, with a <c>tools:</c> line), and a role mapping adds the Skills a test names to the Tutor role.
/// </summary>
public sealed class GiveSkillsToolTests
{
    private const string Manifest = """
        { "schemaVersion": 1, "id": "web", "version": "1.2.0", "order": 1,
          "workspace": { "kind": "none", "label": "None", "required": false },
          "processes": [ { "id": "flow", "file": "processes/flow.md", "default": true } ],
          "roles": [ { "id": "lead", "job": "lead", "manager": true, "required": true } ] }
        """;

    /// <summary>Without an Agent the tool only says who could get each Skill, and changes nothing.</summary>
    [Fact]
    public async Task NoAgent_ListsWhoFits_AndChangesNothing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        Tutor tutor = await HireTessThenMapAsync(host, "docx");
        string before = TextOf(host, "Tess");

        string result = await tutor.Tool.InvokeAsync(new JsonObject { ["skills"] = new JsonArray("docx", "huddle-guide", "pdf") }, ct);

        Assert.Equal(
            "docx: could be given to Tess (Tutor).\n" +
            "huddle-guide: every Agent whose role names it has it already (Tess).\n" +
            "pdf: no hired Agent's role names it.\n" +
            "Nothing was changed. Name an Agent to give it Skills.",
            result);
        Assert.Equal(before, TextOf(host, "Tess"));
    }

    /// <summary>With one Agent of the role holding the Skill and one without, the list names both.</summary>
    [Fact]
    public async Task NoAgent_OneHasItAndOneCould_NamesBoth()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        Tutor tutor = await HireTessThenMapAsync(host, "docx");
        AddTutor(host, "Ida", ["huddle-guide", "docx"]);

        string result = await tutor.Tool.InvokeAsync(new JsonObject { ["skills"] = new JsonArray("docx") }, ct);

        Assert.Equal("docx: could be given to Tess (Tutor); already held by Ida.\nNothing was changed. Name an Agent to give it Skills.", result);
    }

    /// <summary>A downloaded Skill the role names is copied into Skills/ and written on the Agent, which keeps running.</summary>
    [Fact]
    public async Task RoleSkill_IsGiven_AndTheAgentKeepsWorking()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        Tutor tutor = await HireTessThenMapAsync(host, "docx");

        string result = await tutor.Tool.InvokeAsync(Give("Tess", "docx"), ct);

        Assert.Equal("Gave Tess docx. Tess keeps working and remembers its conversations; it is told about the new Skills on its next Turn in each Room.", result);
        Assert.Equal(["huddle-guide", "docx"], SkillsOf(host, "Tess"));
        Assert.True(File.Exists(Path.Combine(host.Settings.SkillsDir, "docx", "SKILL.md")));
    }

    /// <summary>An Agent that held no Skill restarts, because only then is it offered the tool that reads one.</summary>
    [Fact]
    public async Task FirstSkill_IsGiven_AndTheAgentRestarts()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        Tutor tutor = await HireTessThenMapAsync(host, "docx");
        AddTutor(host, "Ned", []);

        string result = await tutor.Tool.InvokeAsync(Give("Ned", "docx"), ct);

        Assert.Equal("Gave Ned docx. Ned restarts now with a fresh memory, because it needs a new set of tools.", result);
        Assert.Equal(["docx"], SkillsOf(host, "Ned"));
    }

    /// <summary>A Skill the Agent's role does not name is refused, and nothing is written.</summary>
    [Fact]
    public async Task SkillOutsideTheRole_IsRefused_AndNothingChanges()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        Tutor tutor = await HireTessThenMapAsync(host, "docx");
        string before = TextOf(host, "Tess");

        string result = await tutor.Tool.InvokeAsync(Give("Tess", "docx", "brain-check"), ct);

        Assert.Equal(
            "'brain-check' is not one of the Skills of Tess's role, Tutor. Only those can be given here; the Human can give any other on Tess's Edit card.\n" +
            "Nothing was changed.",
            result);
        Assert.Equal(before, TextOf(host, "Tess"));
    }

    /// <summary>A mapped Skill a catalog lists but nobody downloaded is refused with what to do.</summary>
    [Fact]
    public async Task NotDownloaded_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        Tutor tutor = await HireTessThenMapAsync(host, "xlsx");

        string result = await tutor.Tool.InvokeAsync(Give("Tess", "xlsx"), ct);

        Assert.Equal("'xlsx' is listed in a catalog but has not been downloaded. Install it first.\nNothing was changed.", result);
        Assert.Equal(["huddle-guide"], SkillsOf(host, "Tess"));
    }

    /// <summary>A mapped name no catalog and no folder knows is refused.</summary>
    [Fact]
    public async Task UnknownSkill_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        Tutor tutor = await HireTessThenMapAsync(host, "ghost");

        string result = await tutor.Tool.InvokeAsync(Give("Tess", "ghost"), ct);

        Assert.Equal("There is no Skill called 'ghost' on this computer.\nNothing was changed.", result);
    }

    /// <summary>A mapped Skill already in Skills/ with a <c>tools:</c> line would hand out App Tools, so it is refused.</summary>
    [Fact]
    public async Task MappedSkillThatGrantsTools_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        await WriteSkillAsync(host, "handmade", "tools: [propose_agents]\n");
        Tutor tutor = await HireTessThenMapAsync(host, "handmade");

        string result = await tutor.Tool.InvokeAsync(Give("Tess", "handmade"), ct);

        Assert.Equal("'handmade' would give Tess extra abilities inside Huddle, which a role mapping may not do.\nNothing was changed.", result);
        Assert.Equal(["huddle-guide"], SkillsOf(host, "Tess"));
    }

    /// <summary>A downloaded Skill that fails a check, as one asking for App Tools does, is refused as broken before any copy.</summary>
    [Fact]
    public async Task BrokenSkill_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        Tutor tutor = await HireTessThenMapAsync(host, "handy");

        string result = await tutor.Tool.InvokeAsync(Give("Tess", "handy"), ct);

        Assert.Equal("'handy' is broken, as Settings › Skills shows.\nNothing was changed.", result);
        Assert.Equal(["huddle-guide"], SkillsOf(host, "Tess"));
        Assert.False(Directory.Exists(Path.Combine(host.Settings.SkillsDir, "handy")));
    }

    /// <summary>A name no Agent has, as Name or Alias, is refused.</summary>
    [Fact]
    public async Task UnknownAgent_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        Tutor tutor = await HireTessThenMapAsync(host, "docx");

        string result = await tutor.Tool.InvokeAsync(Give("Nobody", "docx"), ct);

        Assert.Equal("There is no Agent called 'Nobody'. Nothing was changed.", result);
    }

    /// <summary>An Agent hired by hand has no role to check against, so the Human gives its Skills on the Edit card.</summary>
    [Fact]
    public async Task AgentWithNoRole_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        Tutor tutor = await HireTessThenMapAsync(host, "docx");
        host.Agent("Zed", ["huddle-guide"]);

        string result = await tutor.Tool.InvokeAsync(Give("Zed", "docx"), ct);

        Assert.Equal("Zed was not hired into a role, so only the Human can give it Skills, on its Edit card. Nothing was changed.", result);
    }

    /// <summary>An Agent whose role its type no longer defines is refused.</summary>
    [Fact]
    public async Task RoleNoLongerInTheType_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        Tutor tutor = await HireTessThenMapAsync(host, "docx");
        host.Personas.Add(new PersonaIdentity("Ida", "Tutor", "ida", ["Web Team"], Skills: ["huddle-guide"], Role: new RoleRef("web", "ghost-role", "1.2.0")), "You teach.");

        string result = await tutor.Tool.InvokeAsync(Give("Ida", "docx"), ct);

        Assert.Equal("Ida's role, ghost-role, is no longer part of team type web. Nothing was changed.", result);
    }

    /// <summary>A Skill the Agent already holds is not written again.</summary>
    [Fact]
    public async Task AlreadyHeld_ChangesNothing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        Tutor tutor = await HireTessThenMapAsync(host, "docx");

        string result = await tutor.Tool.InvokeAsync(Give("Tess", "huddle-guide"), ct);

        Assert.Equal("Tess already has huddle-guide. Nothing was changed.", result);
    }

    /// <summary>A file changed while the Skills were being copied is not overwritten.</summary>
    [Fact]
    public async Task FileChangedDuringTheCopy_IsNotOverwritten()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        Tutor tutor = await HireTessThenMapAsync(host, "docx");
        string path = host.Personas.PathFor("Tess");
        FakeSkillCopier copier = new() { OnEnsure = _ => File.AppendAllText(path, "\nA line someone added.") };
        GiveSkillsTool tool = new(host.Personas, tutor.Types, copier, host.Registry, new FakePromptSource());

        string result = await tool.InvokeAsync(Give("Tess", "docx"), ct);

        Assert.Equal("Tess's file changed while this ran. Nothing was changed. Read it again and retry.", result);
        Assert.EndsWith("A line someone added.", File.ReadAllText(path), StringComparison.Ordinal); // contains-ok: the line is the end of the file
    }

    /// <summary>The <c>skills</c> argument must list at least one name, and each entry must be a name.</summary>
    [Fact]
    public async Task BadSkillsArgument_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        Tutor tutor = await HireTessThenMapAsync(host, "docx");

        string empty = await tutor.Tool.InvokeAsync(new JsonObject { ["agent"] = "Tess", ["skills"] = new JsonArray() }, ct);
        string number = await tutor.Tool.InvokeAsync(new JsonObject { ["agent"] = "Tess", ["skills"] = new JsonArray(1) }, ct);

        Assert.Equal("The 'skills' argument must list one to 20 Skill names.", empty);
        Assert.Equal("Every entry of 'skills' must be a Skill's name.", number);
    }

    /// <summary>The file text of an Agent.</summary>
    private static string TextOf(RegistryHost host, string name) => Assert.IsType<Persona>(host.Personas.Get(name)).Text;

    /// <summary>The Skills written on an Agent.</summary>
    private static IReadOnlyList<string> SkillsOf(RegistryHost host, string name)
    {
        Assert.True(PersonaFrontmatter.TryReadIdentity(TextOf(host, name), out PersonaIdentity? identity, out _));
        return identity.Skills ?? [];
    }

    /// <summary>Adds an Agent hired as a Tutor of the <c>web</c> type, holding <paramref name="skills"/>.</summary>
    private static void AddTutor(RegistryHost host, string name, IReadOnlyList<string> skills) =>
        host.Personas.Add(new PersonaIdentity(name, "Tutor", name.ToLowerInvariant(), ["Web Team"], Skills: skills, Role: new RoleRef("web", "tutor", "1.2.0")), "You teach.");

    /// <summary>The arguments that give <paramref name="agent"/> <paramref name="skills"/>.</summary>
    private static JsonObject Give(string agent, params string[] skills) =>
        new() { ["agent"] = agent, ["skills"] = new JsonArray([.. skills.Select(static skill => (JsonNode?)skill)]) };

    /// <summary>Writes a Skill by hand into <c>Skills/</c> and waits for the Skill store to publish it.</summary>
    private static async Task WriteSkillAsync(RegistryHost host, string name, string extra)
    {
        TaskCompletionSource published = new(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnChanged()
        {
            published.TrySetResult();
        }

        host.Skills.SkillsChanged += OnChanged;
        RegistryHost.Write(host.Settings.SkillsDir, $"{name}/SKILL.md", $"---\nname: {name}\ndescription: Does {name} things.\n{extra}---\nBody.\n");
        await published.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        host.Skills.SkillsChanged -= OnChanged;
    }

    /// <summary>
    /// Hires Tess as a Tutor holding <c>huddle-guide</c>, then writes the catalog and maps <paramref name="mapped"/> to the Tutor
    /// role, as an install after the hire would.
    /// </summary>
    private static async Task<Tutor> HireTessThenMapAsync(RegistryHost host, string mapped)
    {
        Dictionary<string, string> poolFiles = new(StringComparer.Ordinal)
        {
            ["hiringpool.json"] = """
                { "schemaVersion": 1, "teamTypes": [ { "id": "web", "name": "Web", "description": "Builds the web." } ],
                  "jobs": [ { "id": "lead", "title": "Lead" },
                            { "id": "tutor", "title": "Tutor", "suggestedNames": [ "Tess" ] } ] }
                """,
            ["personas/lead.md"] = "---\ntitle: 'Lead'\n---\nYou lead.",
            ["personas/tutor.md"] = "---\ntitle: 'Tutor'\n---\nYou teach.",
        };
        RegistryHost.Write(host.DataDir, "HiringPool/rolemapping.json", """
            { "schemaVersion": 1, "roles": [ { "id": "tutor", "skillRefs": [ { "name": "huddle-guide", "source": "builtin" } ] } ] }
            """);
        HiringPoolCatalog pool = new(host.Options, NullLogger<HiringPoolCatalog>.Instance, poolFiles);
        Dictionary<string, string> typeFiles = new(StringComparer.Ordinal)
        {
            ["web/team-type.json"] = Manifest,
            ["web/processes/flow.md"] = "# Flow",
        };
        TeamTypeCatalog types = new(host.Options, NullLogger<TeamTypeCatalog>.Instance, typeFiles, pool);
        SkillCopier copier = new(host.Registry, host.Settings, host.Log, NullLogger<SkillCopier>.Instance, host.Clock);
        HireService hiring = new(host.Personas, types, new AvatarStore(host.Options, NullLogger<AvatarStore>.Instance), new HireLimitHarness(TestOptions.Create()).Guard, copier, host.Registry, new FakeStartGate(), NullLogger<HireService>.Instance);

        RoleSpec role = Assert.IsType<TeamTypeManifest>(types.Find("web")).Roles.Single(static candidate => candidate.Id == "tutor");
        RoleFixtures.Context context = new();
        CardState card = CardResolver.Resolve(role, [], context.Answered, context.TierMap, context.AvoidAdapters, host.Registry, context.Connectors);
        HireResult hired = hiring.Hire(new HireRequest("Web Team", "web", "tutor", card));
        Assert.True(hired.Ok, hired.Error);

        host.Source();
        host.SkillsMd(host.Catalog("documents", ["docx", "xlsx", "handy"], name => name switch
        {
            "docx" => host.CloneSkill("docx"),
            "handy" => host.CloneSkill("handy", "tools: [propose_agents]\n"),
            _ => null,
        }));
        await host.ReadAsync();
        RegistryHost.Write(host.DataDir, "HiringPool/rolemapping.json", $$"""
            { "schemaVersion": 1, "roles": [ { "id": "tutor", "skillRefs": [ { "name": "huddle-guide", "source": "builtin" }, { "name": "{{mapped}}", "source": "local/test" } ] } ] }
            """);
        pool.Reload();

        return new Tutor(types, new GiveSkillsTool(host.Personas, types, copier, host.Registry, new FakePromptSource()));
    }

    /// <summary>The team types the hire used and the tool under test.</summary>
    /// <param name="Types">The team types, with the Tutor role mapped.</param>
    /// <param name="Tool">The tool, over the real registry and copier.</param>
    private sealed record Tutor(TeamTypeCatalog Types, GiveSkillsTool Tool);
}
