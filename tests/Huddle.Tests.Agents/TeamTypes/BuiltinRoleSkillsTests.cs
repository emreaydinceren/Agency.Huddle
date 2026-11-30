using Agency.Huddle.App.Acp;
using Agency.Huddle.App.TeamTypes;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Teams;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agency.Huddle.Tests.TeamTypes;

/// <summary>Tests for <see cref="BuiltinRoleSkills"/>: the built-in Skills a role carries are found through the Agent's Teams and added after its own Skills.</summary>
public sealed class BuiltinRoleSkillsTests
{
    private const string Candidate = "---\ntitle: Tester\nconsult_when: checks\n---\nYou test.";

    private static readonly string DevManifest = Factories.TeamTypeJson.Manifest("dev", "Dev", order: 1, rolesJson: """
        [
            { "id": "lead", "title": "Lead", "candidate": "candidates/c.md", "manager": true, "required": true },
            { "id": "qa", "title": "QA", "candidate": "candidates/c.md",
              "skills": [{ "name": "ext-skill", "source": "acme/skills", "path": "skills/ext-skill" }, { "name": "request-confirmation", "source": "builtin" }] },
            { "id": "plain", "title": "Plain", "candidate": "candidates/c.md",
              "skills": [{ "name": "ext-skill", "source": "acme/skills", "path": "skills/ext-skill" }] }
        ]
        """);

    private static readonly string OpsManifest = Factories.TeamTypeJson.Manifest("ops", "Ops", order: 2, rolesJson: """
        [
            { "id": "lead", "title": "Lead", "candidate": "candidates/c.md", "manager": true, "required": true },
            { "id": "qa", "title": "QA", "candidate": "candidates/c.md", "skills": [{ "name": "wrap-up", "source": "builtin" }] }
        ]
        """);

    private static TeamTypeCatalog Types(TempDataDir dir)
    {
        Dictionary<string, string> builtins = new(StringComparer.Ordinal)
        {
            ["dev/team-type.json"] = DevManifest,
            ["dev/candidates/c.md"] = Candidate,
            ["dev/processes/flow.md"] = "# Flow",
            ["ops/team-type.json"] = OpsManifest,
            ["ops/candidates/c.md"] = Candidate,
            ["ops/processes/flow.md"] = "# Flow",
        };
        return new TeamTypeCatalog(dir.Options(), NullLogger<TeamTypeCatalog>.Instance, builtins);
    }

    private static FakeTeamCatalog Teams(params (string Name, string? TypeId)[] teams) => new()
    {
        Teams = [.. teams.Select(team => new TeamSummary(team.Name, [], [], true) { TeamType = team.TypeId is null ? null : new VersionedRef(team.TypeId, "1.0.0") })],
    };

    /// <summary>A role that carries a built-in Skill gets exactly the built-in ones, not the third-party Skill beside it.</summary>
    [Fact]
    public void For_RoleWithBuiltInSkill_ReturnsOnlyTheBuiltInOnes()
    {
        using TempDataDir dir = new();
        BuiltinRoleSkills skills = new(Teams(("Alpha", "dev")), Types(dir));

        IReadOnlyList<string> found = skills.For(new RoleRef("dev", "qa", "1.0.0"), ["Alpha"]);

        Assert.Equal(["request-confirmation"], found);
    }

    /// <summary>An Agent with no role gets none, and a role whose Skills are all third-party gets none.</summary>
    [Fact]
    public void For_NoRoleOrNoBuiltIns_ReturnsNone()
    {
        using TempDataDir dir = new();
        BuiltinRoleSkills skills = new(Teams(("Alpha", "dev")), Types(dir));

        Assert.Empty(skills.For(null, ["Alpha"]));
        Assert.Empty(skills.For(new RoleRef("dev", "plain", "1.0.0"), ["Alpha"]));
    }

    /// <summary>A Team with no Team type, a Team that does not exist and an Agent on no Team give none.</summary>
    [Fact]
    public void For_UntypedOrUnknownTeam_ReturnsNone()
    {
        using TempDataDir dir = new();
        BuiltinRoleSkills skills = new(Teams(("Alpha", null)), Types(dir));
        RoleRef role = new("dev", "qa", "1.0.0");

        Assert.Empty(skills.For(role, ["Alpha"]));
        Assert.Empty(skills.For(role, ["Nowhere"]));
        Assert.Empty(skills.For(role, []));
    }

    /// <summary>A role is looked up in the Team type it names, so a Team of another type that has a role of the same id adds nothing.</summary>
    [Fact]
    public void For_TwoTeams_UsesTheTeamOfTheRolesType()
    {
        using TempDataDir dir = new();
        BuiltinRoleSkills skills = new(Teams(("Alpha", "ops"), ("Beta", "dev"), ("Gamma", "dev")), Types(dir));

        Assert.Equal(["request-confirmation"], skills.For(new RoleRef("dev", "qa", "1.0.0"), ["Alpha", "Beta", "Gamma"]));
        Assert.Equal(["wrap-up"], skills.For(new RoleRef("ops", "qa", "1.0.0"), ["Alpha", "Beta", "Gamma"]));
    }

    /// <summary>The effective Skills are the file's own, then the role's built-in Skills the file does not hold.</summary>
    [Fact]
    public void Effective_AddsBuiltInSkillsAfterTheFilesOwn()
    {
        using TempDataDir dir = new();
        BuiltinRoleSkills skills = new(Teams(("Alpha", "dev")), Types(dir));
        PersonaIdentity identity = new("Ada", "QA", "ada", ["Alpha"], Skills: ["ext-skill"], Role: new RoleRef("dev", "qa", "1.0.0"));

        Assert.Equal(["ext-skill", "request-confirmation"], skills.Effective(identity));
    }

    /// <summary>An Agent whose file already holds the built-in Skill has it once.</summary>
    [Fact]
    public void Effective_AlreadyHolding_IsNotDuplicated()
    {
        using TempDataDir dir = new();
        BuiltinRoleSkills skills = new(Teams(("Alpha", "dev")), Types(dir));
        PersonaIdentity identity = new("Ada", "QA", "ada", ["Alpha"], Skills: ["request-confirmation", "ext-skill"], Role: new RoleRef("dev", "qa", "1.0.0"));

        Assert.Equal(["request-confirmation", "ext-skill"], skills.Effective(identity));
    }

    /// <summary>An Agent with no role has only the Skills its file lists.</summary>
    [Fact]
    public void Effective_NoRole_IsTheFilesSkills()
    {
        using TempDataDir dir = new();
        BuiltinRoleSkills skills = new(Teams(("Alpha", "dev")), Types(dir));
        PersonaIdentity identity = new("Ada", "QA", "ada", ["Alpha"], Skills: ["ext-skill"]);

        Assert.Equal(["ext-skill"], skills.Effective(identity));
    }
}
