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

    /// <summary>A setup item with no reason of its own is still named as not ready.</summary>
    [Fact]
    public void SetupReason_NoSpecificProblem_SaysNotReady()
    {
        Assert.Equal("Skill \"review\" is not ready", SkillSetupText.Reason(new SkillSetupItem("review", SkillAvailability.Present, string.Empty)));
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

    /// <summary>A missing Skill still blocks when a connector is also unconnected; the connector is only listed, never a reason.</summary>
    [Fact]
    public void Resolve_SkillMissingAndConnectorUnmet_NeedsSetupForTheSkillOnly()
    {
        FakeSkillAvailability skills = new FakeSkillAvailability().WithSkill("tdd", SkillAvailability.NotDownloaded);

        CardState state = CardResolverTests.Resolve(CardResolverTests.Role(requires: ["email:read"], skills: [new SkillRef("tdd", "builtin", null)]), skills: skills);

        Assert.Equal(CardReadiness.NeedsSetup, state.Readiness);
        Assert.NotEmpty(state.SkillSetup);
        Assert.DoesNotContain(state.Reasons, reason => reason.Contains("email:read", StringComparison.Ordinal));
        Assert.Equal(["email:read"], state.Unconnected);
    }

    /// <summary>A Skill named twice on the role is on the card once.</summary>
    [Fact]
    public void Resolve_SkillNamedTwice_IsOnTheCardOnce()
    {
        CardState state = CardResolverTests.Resolve(CardResolverTests.Role(skills: [new SkillRef("tdd", "builtin", null), new SkillRef("msbuild", "builtin", null), new SkillRef("tdd", "acme/skills", null)]));

        Assert.Equal(["tdd", "msbuild"], state.Skills.Select(static s => s.Name).ToArray());
    }

    /// <summary>A Skill the role mapping added that is not there, or that grants App Tools, is left off the card and does
    /// not hold it back; one that can be given stays on it, still marked as mapped (ADR-0113).</summary>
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
        Assert.Empty(state.SkillSetup);
        Assert.Empty(CardResolver.SkillSetupOf(role, skills));
        Assert.Equal(["own", "fine"], state.Skills.Select(static s => s.Name).ToArray());
        Assert.Equal([false, true], state.Skills.Select(static s => s.Mapped).ToArray());
    }

    /// <summary>Each mapped Skill a card leaves off is logged once, naming the role and the Skill; one that is given is not,
    /// and <see cref="CardResolver.SkillSetupOf"/>, which a recheck asks again and again, logs nothing (ADR-0113).</summary>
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
        _ = CardResolver.SkillSetupOf(role, skills);

        LogEntry entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(
            "A card for role developer leaves off a mapped Skill: There is no Skill called 'gone' here or in any catalog. Check the spelling, or add its Source. New hires don't get it.",
            entry.Message);
    }

    /// <summary><see cref="CardResolver.SkillSetupOf"/> gives the same items a resolved card carries, so the Candidate check and a hire card agree.</summary>
    [Fact]
    public void SkillSetupOf_RoleSkillMissing_MatchesResolvedCard()
    {
        FakeSkillAvailability skills = new FakeSkillAvailability().WithSkill("tdd", SkillAvailability.Unknown);
        RoleSpec role = CardResolverTests.Role(skills: [new SkillRef("tdd", "builtin", null)]);

        IReadOnlyList<SkillSetupItem> setup = CardResolver.SkillSetupOf(role, skills);

        Assert.Equal(CardResolverTests.Resolve(role, skills: skills).SkillSetup, setup);
        Assert.Single(setup);
    }

    /// <summary>A role Skill in each not-ready state gives the matching item and reason; Present and Copyable give none.</summary>
    [Theory]
    [InlineData("Present", null)]
    [InlineData("Copyable", null)]
    [InlineData("NotDownloaded", "Skill \"review\" not downloaded")]
    [InlineData("Unknown", "Skill \"review\" is not in any catalog")]
    [InlineData("Broken", "Skill \"review\" is broken: S002 no SKILL.md")]
    [InlineData("Withdrawn", "Skill \"review\" was withdrawn by its Source: licence changed")]
    public void Resolve_RoleSkillState_GivesTheMatchingItem(string stateName, string? reason)
    {
        SkillAvailability state = Enum.Parse<SkillAvailability>(stateName);
        string detail = state switch
        {
            SkillAvailability.Broken => "S002 no SKILL.md",
            SkillAvailability.Withdrawn => "licence changed",
            _ => string.Empty,
        };
        FakeSkillAvailability skills = new FakeSkillAvailability().WithSkill("review", state, detail);

        CardState card = CardResolverTests.Resolve(CardResolverTests.Role(skills: [new SkillRef("review", "builtin", null)]), skills: skills);

        if (reason is null)
        {
            Assert.Equal(CardReadiness.Ready, card.Readiness);
            Assert.Empty(card.SkillSetup);
        }
        else
        {
            Assert.Equal(CardReadiness.NeedsSetup, card.Readiness);
            Assert.Equal([reason], card.Reasons);
            Assert.Equal(new SkillSetupItem("review", state, detail), Assert.Single(card.SkillSetup));
        }
    }

    /// <summary>A withdrawn role Skill blocks a new hire: the card is Needs setup (Skill Packs spec §6.10.8).</summary>
    [Fact]
    public void CardResolver_WithdrawnSkill_NeedsSetup()
    {
        FakeSkillAvailability skills = new FakeSkillAvailability().WithSkill("review", SkillAvailability.Withdrawn, "pulled");

        CardState card = CardResolverTests.Resolve(CardResolverTests.Role(skills: [new SkillRef("review", "builtin", null)]), skills: skills);

        Assert.Equal(CardReadiness.NeedsSetup, card.Readiness);
        Assert.Equal(SkillAvailability.Withdrawn, Assert.Single(card.SkillSetup).Problem);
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

    /// <summary>On a stock install (no catalog, every name unknown) the built-in developer's card is Needs setup, with one
    /// item for each of its Skills.</summary>
    [Fact]
    public void Resolve_RealDevelopmentDeveloper_StockInstall_SkillsNeedSetup()
    {
        RoleSpec role = RealDeveloper(out TempDataDir dir);
        using TempDataDir owned = dir;

        CardState state = CardResolverTests.Resolve(role, skills: new FakeSkillAvailability { Default = SkillAvailability.Unknown });

        Assert.Equal(CardReadiness.NeedsSetup, state.Readiness);
        Assert.Equal(role.Skills.Select(static skill => skill.Name), state.SkillSetup.Select(static item => item.Name));
    }

    /// <summary>With its Skills in Skills/ the built-in developer's card is Ready, with the first suggested name.</summary>
    [Fact]
    public void Resolve_RealDevelopmentDeveloper_SkillsPresent_IsReady()
    {
        RoleSpec role = RealDeveloper(out TempDataDir dir);
        using TempDataDir owned = dir;

        CardState state = CardResolverTests.Resolve(role, skills: new FakeSkillAvailability());

        Assert.Equal(CardReadiness.Ready, state.Readiness);
        Assert.Equal("Jane", state.Name);
    }

    /// <summary>On a stock install, where a catalog Skill is listed and not downloaded, the built-in release engineer asks for
    /// nothing to be fetched, so it can be hired.</summary>
    [Fact]
    public void Resolve_RealDevelopmentReleaseEngineer_StockInstall_IsReady()
    {
        using TempDataDir dir = new();
        TeamTypeCatalog catalog = new(dir.Options(), NullLogger<TeamTypeCatalog>.Instance);
        RoleSpec role = Assert.IsType<TeamTypeManifest>(catalog.Find("development")).Roles.Single(static r => r.Id == "release-engineer");

        CardState state = CardResolverTests.Resolve(role, skills: new FakeSkillAvailability { Default = SkillAvailability.NotDownloaded });

        Assert.Empty(state.SkillSetup);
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
