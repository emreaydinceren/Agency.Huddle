using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Avatars;
using Agency.Huddle.App.HiringPool;
using Agency.Huddle.App.SkillSources;
using Agency.Huddle.App.TeamTypes;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Agents;
using Agency.Huddle.Tests.Factories;
using Agency.Huddle.Tests.SkillPacks.RegistryService;
using Agency.Huddle.Tests.Teams;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agency.Huddle.Tests.SkillPacks.Copier;

/// <summary>Takes a role mapping the whole way: a downloaded catalog Skill, mapped to a role, reaches an Agent hired into it (ADR-0113).</summary>
public sealed class RoleMappingHireTests
{
    private const string Manifest = """
        { "schemaVersion": 1, "id": "web", "version": "1.2.0", "order": 1,
          "workspace": { "kind": "none", "label": "None", "required": false },
          "processes": [ { "id": "flow", "file": "processes/flow.md", "default": true } ],
          "roles": [ { "id": "lead", "job": "lead", "manager": true, "required": true } ] }
        """;

    /// <summary>A mapping written after the pool loaded is on the role at the next hire: the Skill is copied into Skills/ and written on the Agent.</summary>
    [Fact]
    public async Task Hire_RoleWithMappedCatalogSkill_AgentGetsTheSkill()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        host.Source();
        host.SkillsMd(host.Catalog("documents", ["docx"], _ => host.CloneSkill("docx")));
        await host.ReadAsync();
        Tutor tutor = RoleMappingHireTests.Map(host, "docx");

        CardState card = tutor.Resolve();
        IReadOnlyList<SkillSetupItem> problems = await tutor.Service.EnsureSkillsAsync(card.Skills, ct);
        HireResult result = tutor.Service.Hire(new HireRequest("Web Team", "web", "tutor", card));

        Assert.Equal(CardReadiness.Ready, card.Readiness);
        Assert.Empty(problems);
        Assert.True(result.Ok, result.Error);
        Assert.Equal(["docx"], RoleMappingHireTests.SkillsOfTess(host));
        Assert.True(File.Exists(Path.Combine(host.Settings.SkillsDir, "docx", "SKILL.md")));
    }

    /// <summary>A hand-written Skill with a <c>tools:</c> line grants those App Tools, so a mapping naming it hands nothing
    /// to the Agent.</summary>
    [Fact]
    public async Task Hire_MappedSkillThatGrantsTools_AgentDoesNotGetIt()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        await RoleMappingHireTests.WriteSkillAsync(host, "handmade", "tools: [propose_agents]\n");
        await host.ReadAsync();
        Tutor tutor = RoleMappingHireTests.Map(host, "handmade");

        CardState card = tutor.Resolve();
        _ = await tutor.Service.EnsureSkillsAsync(card.Skills, ct);
        HireResult result = tutor.Service.Hire(new HireRequest("Web Team", "web", "tutor", card));

        Assert.Equal(CardReadiness.Ready, card.Readiness);
        Assert.Empty(card.Skills);
        Assert.True(result.Ok, result.Error);
        Assert.Empty(RoleMappingHireTests.SkillsOfTess(host));
    }

    /// <summary>The rule holds at the hire itself: a mapped Skill that gains a <c>tools:</c> line after the card was resolved
    /// is still not given.</summary>
    [Fact]
    public async Task Hire_MappedSkillGainsToolsAfterTheCard_AgentDoesNotGetIt()
    {
        using RegistryHost host = new();
        await RoleMappingHireTests.WriteSkillAsync(host, "handmade", string.Empty);
        await host.ReadAsync();
        Tutor tutor = RoleMappingHireTests.Map(host, "handmade");
        CardState card = tutor.Resolve();
        await RoleMappingHireTests.WriteSkillAsync(host, "handmade", "tools: [propose_agents]\n");

        HireResult result = tutor.Service.Hire(new HireRequest("Web Team", "web", "tutor", card));

        Assert.Equal(["handmade"], card.Skills.Select(static skill => skill.Name).ToArray());
        Assert.True(result.Ok, result.Error);
        Assert.Empty(RoleMappingHireTests.SkillsOfTess(host));
    }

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

    /// <summary>The Skills written on the hired Agent.</summary>
    private static IReadOnlyList<string> SkillsOfTess(RegistryHost host)
    {
        Assert.True(PersonaFrontmatter.TryReadIdentity(Assert.IsType<Persona>(host.Personas.Get("Tess")).Text, out PersonaIdentity? identity, out _));
        return identity.Skills ?? [];
    }

    /// <summary>A hiring pool with a tutor role that a role mapping, written after the pool loaded, gives
    /// <paramref name="skill"/>.</summary>
    private static Tutor Map(RegistryHost host, string skill)
    {
        Dictionary<string, string> poolFiles = new(StringComparer.Ordinal)
        {
            ["hiringpool.json"] = """
                { "schemaVersion": 1, "teamTypes": [ { "id": "web", "name": "Web", "description": "Builds the web." } ],
                  "jobs": [ { "id": "lead", "title": "Lead" }, { "id": "tutor", "title": "Tutor", "suggestedNames": [ "Tess" ] } ] }
                """,
            ["personas/lead.md"] = "---\ntitle: 'Lead'\n---\nYou lead.",
            ["personas/tutor.md"] = "---\ntitle: 'Tutor'\n---\nYou teach.",
        };
        HiringPoolCatalog pool = new(host.Options, NullLogger<HiringPoolCatalog>.Instance, poolFiles);
        Dictionary<string, string> typeFiles = new(StringComparer.Ordinal)
        {
            ["web/team-type.json"] = Manifest,
            ["web/processes/flow.md"] = "# Flow",
        };
        TeamTypeCatalog types = new(host.Options, NullLogger<TeamTypeCatalog>.Instance, typeFiles, pool);
        SkillCopier copier = new(host.Registry, host.Settings, host.Log, NullLogger<SkillCopier>.Instance, host.Clock);
        HireService service = new(host.Personas, types, new AvatarStore(host.Options, NullLogger<AvatarStore>.Instance), new HireLimitHarness(TestOptions.Create()).Guard, copier, host.Registry, new FakeStartGate(), NullLogger<HireService>.Instance);
        RegistryHost.Write(host.DataDir, "HiringPool/rolemapping.json", $$"""
            { "schemaVersion": 1, "roles": [ { "id": "tutor", "skillRefs": [ { "name": "{{skill}}", "source": "local/test" } ] } ] }
            """);
        pool.Reload();
        return new Tutor(host, types, service);
    }

    /// <summary>The mapped role and the service that hires into it.</summary>
    private sealed class Tutor(RegistryHost host, TeamTypeCatalog types, HireService service)
    {
        /// <summary>The hire service.</summary>
        public HireService Service { get; } = service;

        /// <summary>The tutor role's card as it stands now.</summary>
        public CardState Resolve()
        {
            RoleSpec role = Assert.IsType<TeamTypeManifest>(types.Find("web")).Roles.Single(static candidate => candidate.Id == "tutor");
            RoleFixtures.Context context = new();
            return CardResolver.Resolve(role, [], context.Answered, context.TierMap, context.AvoidAdapters, host.Registry, context.Connectors);
        }
    }
}
