using Agency.Huddle.App.TeamTypes;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Elicitation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agency.Huddle.Tests.Teams;

/// <summary>Tests for <see cref="CardResolver"/>: every default on a hire card resolves, or the card is Needs setup (HR-6, HR-7).</summary>
public sealed class CardResolverTests
{
    private static readonly string[] NoNames = [];

    private static readonly string[] NoAvoid = [];

    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<ModelTier, string>> NoTiers =
        new Dictionary<string, IReadOnlyDictionary<ModelTier, string>>(StringComparer.Ordinal);

    private static readonly IReadOnlyList<AdapterAvailability> OneAdapter = [new("claude", ["sonnet"])];

    /// <summary>A connector status that reports exactly the listed connectors as connected.</summary>
    /// <param name="connected">The connector ids that are connected.</param>
    private sealed class FakeConnectors(params string[] connected) : IConnectorStatus
    {
        /// <inheritdoc />
        public bool IsConnected(string connector) => connected.Contains(connector, StringComparer.Ordinal);
    }

    private static RoleSpec Role(IReadOnlyList<string>? requires = null, IReadOnlyList<SkillRef>? skills = null)
    {
        return new RoleSpec("developer", "Developer", "candidates/developer.md", Skills: skills, Requires: requires, SuggestedNames: ["Jane", "Priya"]);
    }

    private static CardState Resolve(RoleSpec role, IReadOnlyCollection<string>? namesInUse = null, IReadOnlyList<AdapterAvailability>? answered = null,
        ISkillAvailability? skills = null, IConnectorStatus? connectors = null, string? chosenName = null)
    {
        return CardResolver.Resolve(role, namesInUse ?? CardResolverTests.NoNames, answered ?? CardResolverTests.OneAdapter, CardResolverTests.NoTiers,
            CardResolverTests.NoAvoid, skills ?? new FakeSkillAvailability(), connectors ?? new FakeConnectors(), chosenName);
    }

    /// <summary>A role with defaults for everything is Ready with the first suggested name and a pick.</summary>
    [Fact]
    public void Resolve_AllDefaultsExist_IsReady()
    {
        CardState state = CardResolverTests.Resolve(CardResolverTests.Role());

        Assert.Equal(CardReadiness.Ready, state.Readiness);
        Assert.Empty(state.Reasons);
        Assert.Equal("Jane", state.Name);
        Assert.Equal("developer", state.RoleId);
        Assert.Equal(new ModelPick("claude", null), state.Pick);
    }

    /// <summary>A suggested name already in use (compared without case) is skipped for the next one.</summary>
    [Fact]
    public void Resolve_FirstNameInUse_UsesNextSuggestion()
    {
        CardState state = CardResolverTests.Resolve(CardResolverTests.Role(), namesInUse: ["jane"]);

        Assert.Equal("Priya", state.Name);
        Assert.Equal(CardReadiness.Ready, state.Readiness);
    }

    /// <summary>When every suggested name is used the card is Needs setup with a name conflict.</summary>
    [Fact]
    public void Resolve_AllNamesInUse_NeedsSetupNameConflict()
    {
        CardState state = CardResolverTests.Resolve(CardResolverTests.Role(), namesInUse: ["Jane", "PRIYA"]);

        Assert.Equal(CardReadiness.NeedsSetup, state.Readiness);
        Assert.Equal(["name conflict"], state.Reasons);
    }

    /// <summary>With no adapter that answered, the card is Needs setup naming the tier.</summary>
    [Fact]
    public void Resolve_NoAdapter_NeedsSetupWithTier()
    {
        CardState state = CardResolverTests.Resolve(CardResolverTests.Role(), answered: []);

        Assert.Null(state.Pick);
        Assert.Equal(CardReadiness.NeedsSetup, state.Readiness);
        Assert.Equal(["no logged-in adapter for tier Balanced"], state.Reasons);
    }

    /// <summary>Only the connector that is not connected is listed, and a connector alone never blocks: the card is Ready with no reasons.</summary>
    [Fact]
    public void Resolve_OneConnectorUnmet_IsReadyAndListsOnlyThatConnector()
    {
        CardState state = CardResolverTests.Resolve(CardResolverTests.Role(requires: ["email:read", "calendar:read"]), connectors: new FakeConnectors("email:read"));

        Assert.Equal(CardReadiness.Ready, state.Readiness);
        Assert.Empty(state.Reasons);
        Assert.Equal(["calendar:read"], state.Unconnected);
    }

    /// <summary>A missing Skill never blocks, even beside an unconnected connector: the card is Ready, the Skill is left off and the
    /// connector is only listed, never a reason.</summary>
    [Fact]
    public void Resolve_SkillMissingAndConnectorUnmet_IsReadyWithoutTheSkill()
    {
        FakeSkillAvailability skills = new FakeSkillAvailability().WithSkill("tdd", SkillAvailability.NotDownloaded);

        CardState state = CardResolverTests.Resolve(CardResolverTests.Role(requires: ["email:read"], skills: [new SkillRef("tdd", "builtin", null)]), skills: skills);

        Assert.Equal(CardReadiness.Ready, state.Readiness);
        Assert.Empty(state.Reasons);
        Assert.Empty(state.Skills);
        Assert.Equal(["email:read"], state.Unconnected);
    }

    /// <summary>A Skill named twice on the role is on the card once.</summary>
    [Fact]
    public void Resolve_SkillNamedTwice_IsOnTheCardOnce()
    {
        CardState state = CardResolverTests.Resolve(CardResolverTests.Role(skills: [new SkillRef("tdd", "builtin", null), new SkillRef("msbuild", "builtin", null), new SkillRef("tdd", "acme/skills", null)]));

        Assert.Equal(["tdd", "msbuild"], state.Skills.Select(static s => s.Name).ToArray());
    }

    /// <summary>A Skill that is not there is left off the card, mapped or not, and a mapped third-party one that grants App Tools
    /// is too; neither holds the card back. One that can be given stays on it, a mapped one still marked as mapped (ADR-0115).</summary>
    [Fact]
    public void Resolve_MappedSkillThatCannotBeGiven_IsLeftOffAndTheCardIsReady()
    {
        FakeSkillAvailability skills = new FakeSkillAvailability().WithSkill("gone", SkillAvailability.Unknown).WithSkill("waiting", SkillAvailability.NotDownloaded);
        _ = skills.Granting.Add("grants");
        RoleSpec role = CardResolverTests.Role(skills:
        [
            new SkillRef("own", "builtin", null),
            new SkillRef("gone", "acme/skills", null) { Mapped = true },
            new SkillRef("waiting", "acme/skills", null) { Mapped = true },
            new SkillRef("grants", "acme/skills", null) { Mapped = true },
            new SkillRef("fine", "acme/skills", null) { Mapped = true },
        ]);

        CardState state = CardResolverTests.Resolve(role, skills: skills);

        Assert.Equal(CardReadiness.Ready, state.Readiness);
        Assert.Equal(["own", "fine"], state.Skills.Select(static s => s.Name).ToArray());
        Assert.Equal([false, true], state.Skills.Select(static s => s.Mapped).ToArray());
    }

    /// <summary>A mapped built-in Skill that grants App Tools (team-management on the Development Manager) is given, while a mapped
    /// Skill of a Source that grants App Tools is left off: only the second is outside what the mapping may do (ADR-0115).</summary>
    [Fact]
    public void Resolve_MappedSkillGrantingTools_IsGivenOnlyWhenBuiltIn()
    {
        FakeSkillAvailability skills = new();
        _ = skills.Granting.Add("team-management");
        _ = skills.Granting.Add("third-party");
        RoleSpec role = CardResolverTests.Role(skills:
        [
            new SkillRef("team-management", "builtin", null) { Mapped = true },
            new SkillRef("third-party", "acme/skills", null) { Mapped = true },
        ]);

        CardState state = CardResolverTests.Resolve(role, skills: skills);

        Assert.Equal(CardReadiness.Ready, state.Readiness);
        Assert.Equal(["team-management"], state.Skills.Select(static s => s.Name).ToArray());
    }

    /// <summary>Each Skill a card leaves off is logged once, naming the role and the Skill; one that is given is not (ADR-0115).</summary>
    [Fact]
    public void Resolve_MappedSkillLeftOff_IsLoggedOnceWithTheRoleAndSkill()
    {
        FakeSkillAvailability skills = new FakeSkillAvailability().WithSkill("gone", SkillAvailability.Unknown);
        RecordingLogger logger = new();
        RoleSpec role = CardResolverTests.Role(skills:
        [
            new SkillRef("gone", "acme/skills", null) { Mapped = true },
            new SkillRef("gone", "acme/other", null) { Mapped = true },
            new SkillRef("fine", "acme/skills", null) { Mapped = true },
        ]);

        _ = CardResolver.Resolve(role, CardResolverTests.NoNames, CardResolverTests.OneAdapter, CardResolverTests.NoTiers,
            CardResolverTests.NoAvoid, skills, new FakeConnectors(), logger: logger);

        LogEntry entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(
            "A card for role developer leaves off a Skill: There is no Skill called 'gone' here or in any catalog. Check the spelling, or add its Source. New hires don't get it.",
            entry.Message);
    }

    /// <summary>A role Skill in each state is left off the card unless it is Present or Copyable, and the card is Ready in every
    /// state: a Skill never blocks a hire (ADR-0115).</summary>
    [Theory]
    [InlineData("Present", true)]
    [InlineData("Copyable", true)]
    [InlineData("NotDownloaded", false)]
    [InlineData("Unknown", false)]
    [InlineData("Broken", false)]
    [InlineData("Withdrawn", false)]
    public void Resolve_RoleSkillState_IsLeftOffUnlessUsable(string stateName, bool given)
    {
        SkillAvailability state = Enum.Parse<SkillAvailability>(stateName);
        FakeSkillAvailability skills = new FakeSkillAvailability().WithSkill("review", state, "detail");

        CardState card = CardResolverTests.Resolve(CardResolverTests.Role(skills: [new SkillRef("review", "builtin", null)]), skills: skills);

        Assert.Equal(CardReadiness.Ready, card.Readiness);
        Assert.Empty(card.Reasons);
        Assert.Equal(given ? ["review"] : [], card.Skills.Select(static s => s.Name).ToArray());
    }

    /// <summary>A Skill ref's source and path are ignored: two refs with the same name and a different source and path resolve
    /// the same, by name, to a registry ref.</summary>
    [Fact]
    public void Resolve_SkillRefSourceAndPath_AreIgnored()
    {
        CardState github = CardResolverTests.Resolve(CardResolverTests.Role(skills: [new SkillRef("review", "acme/skills", "skills/review")]));
        CardState local = CardResolverTests.Resolve(CardResolverTests.Role(skills: [new SkillRef("review", "builtin", null)]));

        Assert.Equal(github.Skills, local.Skills);
        Assert.Equal(new SkillRef("review", CardResolver.RegistrySource, null), Assert.Single(github.Skills));
    }

    /// <summary>An explicit chosen name that is already in use is Needs setup, not silently replaced.</summary>
    [Fact]
    public void Resolve_ChosenNameInUse_NeedsSetup()
    {
        CardState state = CardResolverTests.Resolve(CardResolverTests.Role(), namesInUse: ["Ravi"], chosenName: "ravi");

        Assert.Equal("ravi", state.Name);
        Assert.Equal(CardReadiness.NeedsSetup, state.Readiness);
        Assert.Equal(["name conflict"], state.Reasons);
    }

    /// <summary>An explicit chosen name that is free is used as given.</summary>
    [Fact]
    public void Resolve_ChosenNameFree_IsUsed()
    {
        CardState state = CardResolverTests.Resolve(CardResolverTests.Role(), chosenName: "Zed");

        Assert.Equal("Zed", state.Name);
        Assert.Equal(CardReadiness.Ready, state.Readiness);
    }

    /// <summary>Several problems are all reported, in name, adapter order; the unconnected connector is listed apart, not as a reason.</summary>
    [Fact]
    public void Resolve_SeveralProblems_ReportsAll()
    {
        CardState state = CardResolverTests.Resolve(CardResolverTests.Role(requires: ["email:read"]), namesInUse: ["Jane", "Priya"], answered: []);

        Assert.Equal(CardReadiness.NeedsSetup, state.Readiness);
        Assert.Equal(["name conflict", "no logged-in adapter for tier Balanced"], state.Reasons);
        Assert.Equal(["email:read"], state.Unconnected);
    }

    /// <summary>On a stock install (no catalog, every name unknown) the built-in developer's card is Ready and carries none of its
    /// mapped Skills: a Skill that is not there is left off, never a reason to wait.</summary>
    [Fact]
    public void Resolve_RealDevelopmentDeveloper_StockInstall_IsReadyWithoutItsSkills()
    {
        RoleSpec role = RealDeveloper(out TempDataDir dir);
        using TempDataDir owned = dir;

        CardState state = CardResolverTests.Resolve(role, skills: new FakeSkillAvailability { Default = SkillAvailability.Unknown });

        Assert.NotEmpty(role.Skills);
        Assert.Equal(CardReadiness.Ready, state.Readiness);
        Assert.Empty(state.Skills);
    }

    /// <summary>With its Skills in Skills/ the built-in developer's card is Ready, with the first suggested name, and carries
    /// the Skills the role mapping gives the Development Team's developer.</summary>
    [Fact]
    public void Resolve_RealDevelopmentDeveloper_SkillsPresent_CarriesItsMappedSkills()
    {
        RoleSpec role = RealDeveloper(out TempDataDir dir);
        using TempDataDir owned = dir;

        CardState state = CardResolverTests.Resolve(role, skills: new FakeSkillAvailability());

        Assert.Equal(CardReadiness.Ready, state.Readiness);
        Assert.Equal("Jane", state.Name);
        Assert.Equal(
            ["test-driven-development", "incremental-implementation", "systematic-debugging", "verification-before-completion", "git-workflow-and-versioning"],
            state.Skills.Select(static skill => skill.Name).ToArray());
    }

    /// <summary>The Development Manager carries its built-in team-management Skill, which grants App Tools, together with the
    /// third-party ones the mapping gives it, so a mapped built-in is not dropped for granting tools.</summary>
    [Fact]
    public void Resolve_RealDevelopmentManager_TeamManagementGrantsTools_IsStillGiven()
    {
        using TempDataDir dir = new();
        TeamTypeCatalog catalog = new(dir.Options(), NullLogger<TeamTypeCatalog>.Instance);
        RoleSpec role = Assert.IsType<TeamTypeManifest>(catalog.Find("development")).Roles.Single(static r => r.Id == "development-manager");
        FakeSkillAvailability skills = new();
        _ = skills.Granting.Add("team-management");
        _ = skills.Granting.Add("planning-and-task-breakdown");

        CardState state = CardResolverTests.Resolve(role, skills: skills);

        Assert.Contains("team-management", state.Skills.Select(static skill => skill.Name));
        Assert.DoesNotContain("planning-and-task-breakdown", state.Skills.Select(static skill => skill.Name));
    }

    /// <summary>On a stock install, where a catalog Skill is listed and not downloaded, the built-in release engineer leaves it
    /// off, so it can be hired.</summary>
    [Fact]
    public void Resolve_RealDevelopmentReleaseEngineer_StockInstall_IsReady()
    {
        using TempDataDir dir = new();
        TeamTypeCatalog catalog = new(dir.Options(), NullLogger<TeamTypeCatalog>.Instance);
        RoleSpec role = Assert.IsType<TeamTypeManifest>(catalog.Find("development")).Roles.Single(static r => r.Id == "release-engineer");

        CardState state = CardResolverTests.Resolve(role, skills: new FakeSkillAvailability { Default = SkillAvailability.NotDownloaded });

        Assert.Empty(state.Skills);
        Assert.Equal(CardReadiness.Ready, state.Readiness);
    }

    /// <summary>The built-in development type's developer role, from the real catalog over a fresh data folder.</summary>
    private static RoleSpec RealDeveloper(out TempDataDir dir)
    {
        dir = new TempDataDir();
        TeamTypeCatalog catalog = new(dir.Options(), NullLogger<TeamTypeCatalog>.Instance);
        return Assert.IsType<TeamTypeManifest>(catalog.Find("development")).Roles.Single(static r => r.Id == "developer");
    }

    /// <summary>The empty connector status reports nothing connected.</summary>
    [Fact]
    public void EmptyConnectorStatus_IsConnected_AlwaysFalse()
    {
        EmptyConnectorStatus status = new();

        Assert.False(status.IsConnected("email:read"));
    }
}
