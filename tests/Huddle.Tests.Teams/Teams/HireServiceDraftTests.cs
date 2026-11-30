using Agency.Huddle.App;
using Agency.Huddle.Tests.Factories;
using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Avatars;
using Agency.Huddle.App.TeamTypes;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Agents;

namespace Agency.Huddle.Tests.Teams;

/// <summary>Tests for hiring the drafts Build a team collects: <see cref="HireService.CheckDrafts"/> and <see cref="HireService.HireDrafts"/>.</summary>
public sealed class HireServiceDraftTests : IDisposable
{
    private readonly TempDataDir dir = new();
    private readonly PersonaStore personas;
    private readonly AvatarStore avatars;
    private readonly HireService service;
    private readonly FakeSkillCopier installer = new();
    private readonly FakeSkillAvailability availability = new();

    /// <summary>Builds a hire service over real stores in a temporary data folder.</summary>
    public HireServiceDraftTests()
    {
        this.personas = this.dir.CreatePersonaStore();
        TeamTypeCatalog types = new(this.dir.Options(), NullLogger<TeamTypeCatalog>.Instance, new Dictionary<string, string>(StringComparer.Ordinal));
        this.avatars = new AvatarStore(this.dir.Options(), NullLogger<AvatarStore>.Instance);
        HireLimitHarness harness = new(this.dir.Options());
        this.service = new HireService(this.personas, types, this.avatars, harness.Guard, this.installer, this.availability, new FakeStartGate(), NullLogger<HireService>.Instance);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        this.personas.Dispose();
        this.dir.Dispose();
    }

    private static DraftHire Draft(string name, RoleRef? role = null, byte[]? image = null) =>
        new(name, "Developer", "You build things.", role, Avatar.None with { Background = "#3e9fe0" }, image, image is null ? null : ".png");

    /// <summary>A written draft is an Agent of the Team with its title, text, role and avatar colour.</summary>
    [Fact]
    public void HireDrafts_WritesTheAgent_WithItsRoleAndAvatar()
    {
        DraftHireResult result = this.service.HireDrafts("Garden", [Draft("Ada", new RoleRef("web", "dev", "1.0.0"))]);

        Assert.Null(result.Error);
        Assert.Equal(["Ada"], result.Hired);
        PersonaEntry entry = Assert.Single(this.personas.Entries);
        Assert.Equal("Developer", entry.Title);
        Assert.Equal(["Garden"], entry.Teams);
        Assert.True(PersonaFrontmatter.TryReadIdentity(entry.Text, out PersonaIdentity? identity, out _));
        Assert.Equal(new RoleRef("web", "dev", "1.0.0"), identity.Role);
        Assert.Equal("#3e9fe0", this.avatars.Get("Ada").Background);
    }

    /// <summary>A draft's adapter, model, effort and Skills are written to the Agent.</summary>
    [Fact]
    public void HireDrafts_CarriesAdapterModelEffortAndSkills()
    {
        DraftHire draft = Draft("Ada") with
        {
            Adapter = "claude-agent-acp",
            Model = "sonnet",
            Skills = ["a-skill"],
        };

        _ = this.service.HireDrafts("Garden", [draft]);

        PersonaEntry entry = Assert.Single(this.personas.Entries);
        Assert.True(PersonaFrontmatter.TryReadIdentity(entry.Text, out PersonaIdentity? identity, out _));
        Assert.Equal("claude-agent-acp", identity.Adapter);
        Assert.Equal(["a-skill"], identity.Skills);
        Assert.Equal("sonnet", this.personas.Get("Ada")?.Model);
    }

    /// <summary>A mapped built-in Skill that grants App Tools is written to the drafted Agent, as team-management is for a
    /// manager; a mapped third-party Skill that grants them is left off (ADR-0114).</summary>
    [Fact]
    public void HireDrafts_MappedBuiltInGrantingTools_IsGivenAndThirdPartyIsNot()
    {
        _ = this.availability.Granting.Add("team-management");
        _ = this.availability.Granting.Add("grants");
        DraftHire draft = Draft("Ada") with
        {
            Skills = ["team-management", "grants"],
            MappedSkills = ["team-management", "grants"],
        };

        DraftHireResult result = this.service.HireDrafts("Garden", [draft]);

        Assert.Null(result.Error);
        Assert.True(PersonaFrontmatter.TryReadIdentity(Assert.Single(this.personas.Entries).Text, out PersonaIdentity? identity, out _));
        Assert.Equal(["team-management"], identity.Skills);
    }

    /// <summary>A Skill that is not ready on this computer is left off a drafted Agent, whether the role mapping added it or the
    /// Human picked it, and a copyable one is kept (ADR-0114).</summary>
    [Fact]
    public void HireDrafts_SkillThatCannotBeGiven_IsLeftOff()
    {
        _ = this.availability.Granting.Add("grants");
        _ = this.availability.WithSkill("gone", SkillAvailability.Unknown).WithSkill("own", SkillAvailability.Unknown);
        DraftHire draft = Draft("Ada") with
        {
            Skills = ["own", "grants", "gone", "copying"],
            MappedSkills = ["grants", "gone", "copying"],
        };
        _ = this.availability.WithSkill("copying", SkillAvailability.Copyable);

        DraftHireResult result = this.service.HireDrafts("Garden", [draft]);

        Assert.Null(result.Error);
        Assert.True(PersonaFrontmatter.TryReadIdentity(Assert.Single(this.personas.Entries).Text, out PersonaIdentity? identity, out _));
        Assert.Equal(["copying"], identity.Skills);
    }

    /// <summary>Ensuring the Skills copies a mapped Skill that can be given and does not ask for one that cannot.</summary>
    [Fact]
    public async Task EnsureSkillsAsync_MappedSkillThatCannotBeGiven_IsNotAskedFor()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        _ = this.availability.Granting.Add("grants");
        _ = this.availability.WithSkill("gone", SkillAvailability.Unknown).WithSkill("copying", SkillAvailability.Copyable);

        _ = await this.service.EnsureSkillsAsync(
            [
                new SkillRef("grants", "registry", null) { Mapped = true },
                new SkillRef("gone", "registry", null) { Mapped = true },
                new SkillRef("copying", "registry", null) { Mapped = true },
            ],
            ct);

        Assert.Equal(["copying"], Assert.Single(this.installer.Calls));
    }

    /// <summary>Ensuring the Skills of a batch asks the copier once for the distinct names, ignoring each ref's source and
    /// path, and returns what is not ready.</summary>
    [Fact]
    public async Task EnsureSkillsAsync_ReturnsWhatTheCopierReportsNotReady()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SkillSetupItem notReady = FakeSkillCopier.NotDownloaded("a-skill");
        this.installer.Missing = [notReady];

        IReadOnlyList<SkillSetupItem> missing = await this.service.EnsureSkillsAsync([new SkillRef("a-skill", "acme/skills", "skills/a-skill"), new SkillRef("a-skill", "builtin", null)], ct);

        Assert.Equal([notReady], missing);
        Assert.Equal(["a-skill"], Assert.Single(this.installer.Calls));
    }

    /// <summary>A drafted library image is saved with the Agent's avatar.</summary>
    [Fact]
    public void HireDrafts_WithAnImage_SavesItWithTheAvatar()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];

        _ = this.service.HireDrafts("Garden", [Draft("Ada", image: png)]);

        Assert.NotNull(this.avatars.Get("Ada").Image);
    }

    /// <summary>A draft with no text is refused before anything is written, because the Agent's own write would refuse it only after a new Team exists.</summary>
    [Fact]
    public void CheckDrafts_BlankText_IsRefused()
    {
        string? refusal = this.service.CheckDrafts("Garden", [Draft("Ada") with { Text = "  " }]);

        Assert.Equal("Ada has no instructions. Edit the draft and write what it should do.", refusal);
        Assert.Empty(this.personas.Entries);
    }

    /// <summary>A repeated name, or one an existing Agent has, is refused before anything is written.</summary>
    [Fact]
    public void CheckDrafts_RepeatedOrUsedName_IsRefused()
    {
        _ = this.personas.Add(new PersonaIdentity("Bea", "Other", "bea", Teams: []), "You are Bea.");

        string? repeated = this.service.CheckDrafts("Garden", [Draft("Ada"), Draft("ada")]);
        string? used = this.service.CheckDrafts("Garden", [Draft("BEA")]);
        string? fine = this.service.CheckDrafts("Garden", [Draft("Ada"), Draft("Cy")]);

        Assert.Equal("The name 'ada' is already in use.", repeated);
        Assert.Equal("The name 'BEA' is already in use.", used);
        Assert.Null(fine);
    }

    /// <summary>The per-Team hire limit is checked for the whole batch at once, so drafts that together exceed it are refused and nothing is written.</summary>
    [Fact]
    public void CheckDrafts_BatchExceedsTeamLimit_IsRefused()
    {
        TeamOptions options = new();
        options.Acp.MaxAgentsPerTeam = 2;
        TeamTypeCatalog types = new(this.dir.Options(), NullLogger<TeamTypeCatalog>.Instance, new Dictionary<string, string>(StringComparer.Ordinal));
        HireLimitHarness harness = new(Microsoft.Extensions.Options.Options.Create(options));
        HireService limited = new(this.personas, types, this.avatars, harness.Guard, this.installer, this.availability, new FakeStartGate(), NullLogger<HireService>.Instance);

        string? tooMany = limited.CheckDrafts("Garden", [Draft("Ada"), Draft("Cy"), Draft("Di")]);
        string? two = limited.CheckDrafts("Garden", [Draft("Ada"), Draft("Cy")]);
        string? one = limited.CheckDrafts("Garden", [Draft("Ada")]);

        Assert.Equal("Team 'Garden' holds at most 2 Agents; hiring 3 would make 3.", tooMany);
        Assert.Null(two);
        Assert.Null(one);
        Assert.Empty(this.personas.Entries);
    }
}
