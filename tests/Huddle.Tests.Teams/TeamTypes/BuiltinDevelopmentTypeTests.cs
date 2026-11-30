using Agency.Huddle.App.TeamTypes;

namespace Agency.Huddle.Tests.TeamTypes;

/// <summary>Tests for the built-in Development team type manifest (TT-7, TT-3, PR-1): it parses, validates, has one manager, and its presets and suggested names are sound.</summary>
public sealed class BuiltinDevelopmentTypeTests
{
    private static readonly string[] ExpectedRoles =
    [
        "development-manager",
        "tech-lead",
        "developer",
        "reviewer",
        "security-engineer",
        "qa-engineer",
        "release-engineer",
        "retro-agent",
    ];

    /// <summary>Loads the shipped Development type through the catalog, so its roles are composed from their hiring-pool jobs.</summary>
    /// <returns>The type with the roles it lists itself.</returns>
    private static TeamTypeManifest LoadManifest() => BuiltinManifests.Load("development");

    /// <summary>The manifest's identity, workspace and order match the plan: Development Team, repository workspace, dropdown position 10.</summary>
    [Fact]
    public void Manifest_Identity_MatchesPlan()
    {
        TeamTypeManifest manifest = LoadManifest();

        Assert.Equal(1, manifest.SchemaVersion);
        Assert.Equal("development", manifest.Id);
        Assert.Equal("1.0.0", manifest.Version);
        Assert.Equal("Development Team", manifest.DisplayName);
        Assert.Equal(10, manifest.Order);
        Assert.Equal(WorkspaceKind.Repo, manifest.Workspace.Kind);
        Assert.True(manifest.Workspace.Required);
        Assert.Equal(["generate", "challenge", "verify"], manifest.Coverage);
    }

    /// <summary>The manifest declares the seven TT-7 roles in the plan's order, then the optional Retro agent (RT-1).</summary>
    [Fact]
    public void Manifest_Roles_AreTheSevenTT7RolesThenRetroAgent()
    {
        TeamTypeManifest manifest = LoadManifest();

        Assert.Equal(ExpectedRoles, manifest.Roles.Select(static r => r.Id).ToList());
    }

    /// <summary>The manager role holds the built-in team-management skill (Task 62), so it is offered propose_sprint.</summary>
    [Fact]
    public void Manifest_Manager_HoldsTheBuiltinTeamManagementSkill()
    {
        TeamTypeManifest manifest = LoadManifest();

        RoleSpec manager = Assert.Single(manifest.Roles, static r => r.Manager);

        // The manager also holds the three Second Brain Skills (Task 105), so pick team-management out of the list.
        SkillRef skill = Assert.Single(manager.Skills, static s => s.Name == "team-management");
        Assert.Equal("team-management", skill.Name);
        Assert.Equal("builtin", skill.Source);
    }

    /// <summary>The QA role covers verify and holds the built-in browser-check skill (#536), the Skills the role mapping gives it and, because it covers verify, the built-in request-confirmation skill (#539), in that order: no manager's team-management.</summary>
    [Fact]
    public void Manifest_QaEngineer_HoldsRequestConfirmationNotTeamManagement()
    {
        TeamTypeManifest manifest = LoadManifest();

        RoleSpec qa = Assert.Single(manifest.Roles, static r => r.Id == "qa-engineer");

        Assert.Equal(["verify"], qa.Covers);
        Assert.Equal(
            ["browser-check", "testing-strategy", "webapp-testing", "browser-testing-with-devtools", "request-confirmation"],
            qa.Skills.Select(static skill => skill.Name).ToArray());
    }

    /// <summary>#536: the manager role holds the built-in browser-check and team-management skills, from the role mapping, so it
    /// can drive a UI when no QA Engineer is hired.</summary>
    [Fact]
    public void Manifest_Manager_HoldsTheBuiltinBrowserCheckSkill()
    {
        TeamTypeManifest manifest = LoadManifest();

        RoleSpec manager = Assert.Single(manifest.Roles, static r => r.Manager);

        Assert.Contains(manager.Skills, static skill => skill is { Name: "browser-check", Source: "builtin" });
        Assert.Contains(manager.Skills, static skill => skill is { Name: "team-management", Source: "builtin" });
    }

    /// <summary>Exactly one role is the manager, and it is the Development Manager.</summary>
    [Fact]
    public void Manifest_Managers_ExactlyOneDevelopmentManager()
    {
        TeamTypeManifest manifest = LoadManifest();

        RoleSpec manager = Assert.Single(manifest.Roles, static r => r.Manager);
        Assert.Equal("development-manager", manager.Id);
        Assert.Equal(ModelTier.Strongest, manager.Model.Tier);
    }

    /// <summary>The catalog loads the shipped type with no problems: every role names a pool job that holds a persona, and the four process templates are present.</summary>
    [Fact]
    public void Validate_ShippedFiles_ReportsNoProblems()
    {
        Assert.DoesNotContain(BuiltinManifests.Problems(), static problem => string.Equals(problem.TypeId, "development", StringComparison.Ordinal));
    }

    /// <summary>The default process is lightweight-flow, and the four processes are declared in the plan's order.</summary>
    [Fact]
    public void Manifest_Processes_LightweightFlowIsDefault()
    {
        TeamTypeManifest manifest = LoadManifest();

        Assert.Equal(["lightweight-flow", "spec-driven", "sprints", "maintenance"], manifest.Processes.Select(static p => p.Id).ToList());
        ProcessRef defaultProcess = Assert.Single(manifest.Processes, static p => p.Default);
        Assert.Equal("lightweight-flow", defaultProcess.Id);
    }

    /// <summary>Every role has at least four suggested names, and no name is used by more than one role.</summary>
    [Fact]
    public void Manifest_SuggestedNames_AreUniqueAcrossRoles()
    {
        TeamTypeManifest manifest = LoadManifest();

        List<string> names = manifest.Roles.SelectMany(static r => r.SuggestedNames).ToList();

        Assert.All(manifest.Roles, static role => Assert.True(role.SuggestedNames.Count >= 4, $"Role '{role.Id}' has fewer than four suggested names."));
        Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>Every Development Team role the role mapping covers carries the Skills it names, each marked as mapped, so a hire
    /// gets the ones installed and leaves off the rest (HR-9, ADR-0115).</summary>
    /// <param name="roleId">The role's id.</param>
    /// <param name="expected">The Skill names the shipped role mapping gives it, in order.</param>
    [Theory]
    [InlineData("development-manager", "team-management,browser-check,planning-and-task-breakdown,standup")]
    [InlineData("tech-lead", "incremental-implementation,code-review-and-quality,spec-driven-development,api-and-interface-design,architecture,system-design,tech-debt")]
    [InlineData("developer", "test-driven-development,incremental-implementation,systematic-debugging,verification-before-completion,git-workflow-and-versioning")]
    [InlineData("reviewer", "code-review-and-quality,code-simplification,performance-optimization")]
    [InlineData("security-engineer", "security-and-hardening")]
    [InlineData("release-engineer", "deploy-checklist,shipping-and-launch,ci-cd-and-automation")]
    [InlineData("retro-agent", "retrospective")]
    public void Manifest_MappedSkills_OnTheDevelopmentRoles(string roleId, string expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        TeamTypeManifest manifest = LoadManifest();

        RoleSpec role = manifest.Roles.Single(r => string.Equals(r.Id, roleId, StringComparison.Ordinal));

        Assert.Equal(expected.Split(','), role.Skills.Where(static skill => skill.Mapped).Select(static skill => skill.Name).ToArray());
    }

    /// <summary>The reviewer's Skill from the role mapping names its Source and path, as the Get more catalog does.</summary>
    [Fact]
    public void Manifest_ReviewerSkill_NamesItsSourceAndPath()
    {
        TeamTypeManifest manifest = LoadManifest();

        RoleSpec reviewer = manifest.Roles.Single(static r => string.Equals(r.Id, "reviewer", StringComparison.Ordinal));

        SkillRef skill = reviewer.Skills.First(static s => string.Equals(s.Name, "code-review-and-quality", StringComparison.Ordinal));
        Assert.Equal("addyosmani/agent-skills", skill.Source);
        Assert.Equal("skills/code-review-and-quality", skill.Path);
    }
}
