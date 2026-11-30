using Agency.Huddle.App.Teams;
using Agency.Huddle.App.TeamTypes;

namespace Agency.Huddle.Tests.Teams;

/// <summary>Pins which Skills <see cref="RecommendedSkills"/> reports as missing, in the role's order, and the kind of each.</summary>
public sealed class RecommendedSkillsTests
{
    /// <summary>A Skill on this computer is Installed, one that is not is NotInstalled and a broken one is Unavailable, all in the role's order.</summary>
    [Fact]
    public void Missing_EachSkill_HasItsKindInTheRolesOrder()
    {
        FakeSkillAvailability availability = new FakeSkillAvailability()
            .WithSkill("b", SkillAvailability.NotDownloaded)
            .WithSkill("c", SkillAvailability.Broken);

        IReadOnlyList<MissingSkill> missing = RecommendedSkills.Missing([new SkillRef("a", "builtin", null), new SkillRef("b", "builtin", null), new SkillRef("c", "builtin", null)], ["held"], availability);

        Assert.Equal(
            [new MissingSkill("a", MissingSkillKind.Installed, "builtin"), new MissingSkill("b", MissingSkillKind.NotInstalled, "builtin"), new MissingSkill("c", MissingSkillKind.Unavailable, "builtin")],
            missing);
    }

    /// <summary>A missing Skill carries the Source its role names it from, so the Agents tab can print source:name.</summary>
    [Fact]
    public void Missing_ThirdPartySkill_CarriesItsSource()
    {
        FakeSkillAvailability availability = new();

        IReadOnlyList<MissingSkill> missing = RecommendedSkills.Missing([new SkillRef("ext", "acme/skills", "skills/ext")], [], availability);

        Assert.Equal("acme/skills", Assert.Single(missing).Source);
    }

    /// <summary>A Skill the Agent already holds is not listed.</summary>
    [Fact]
    public void Missing_SkillTheAgentHolds_IsNotListed()
    {
        FakeSkillAvailability availability = new();

        IReadOnlyList<MissingSkill> missing = RecommendedSkills.Missing([new SkillRef("a", "builtin", null), new SkillRef("b", "builtin", null)], ["a"], availability);

        Assert.Equal("b", Assert.Single(missing).Name);
    }

    /// <summary>A built-in Skill of the role is always on, so it is never listed as missing, whether or not the file holds it.</summary>
    [Fact]
    public void Missing_BuiltInSkill_IsNeverListed()
    {
        FakeSkillAvailability availability = new();

        IReadOnlyList<MissingSkill> missing = RecommendedSkills.Missing(
            [new SkillRef("request-confirmation", "builtin", null), new SkillRef("team-management", "builtin", null), new SkillRef("ext", "acme/skills", "skills/ext")],
            [],
            availability);

        Assert.Equal("ext", Assert.Single(missing).Name);
    }
}
