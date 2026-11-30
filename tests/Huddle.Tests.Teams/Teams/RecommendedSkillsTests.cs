using Agency.Huddle.App.Skills;
using Agency.Huddle.App.Teams;
using Agency.Huddle.App.TeamTypes;

namespace Agency.Huddle.Tests.Teams;

/// <summary>Pins the restart rule <see cref="RecommendedSkills"/> reports for each missing Skill, which is the rule <c>give_skills</c> applies (ADR-0114).</summary>
public sealed class RecommendedSkillsTests
{
    /// <summary>An Agent holding no Skill is restarted by any Skill it is given.</summary>
    [Fact]
    public void Missing_AgentHoldsNoSkill_EverySkillRestartsIt()
    {
        FakeSkillAvailability availability = new();

        IReadOnlyList<MissingSkill> missing = RecommendedSkills.Missing([new SkillRef("a", "builtin", null)], [], availability);

        Assert.Equal(SkillRestart.NoSkillYet, Assert.Single(missing).Restart);
    }

    /// <summary>An Agent holding a Skill keeps running when it is given one that grants no App Tool.</summary>
    [Fact]
    public void Missing_AgentHoldsASkill_PlainSkillDoesNotRestartIt()
    {
        FakeSkillAvailability availability = new();

        IReadOnlyList<MissingSkill> missing = RecommendedSkills.Missing([new SkillRef("a", "builtin", null)], ["held"], availability);

        Assert.Equal(SkillRestart.None, Assert.Single(missing).Restart);
    }

    /// <summary>An Agent holding a Skill is restarted by one that grants App Tools, because a host's tools are fixed when it starts.</summary>
    [Fact]
    public void Missing_BuiltInSkillGrantingTools_RestartsIt()
    {
        FakeSkillAvailability availability = new();
        availability.Granting.Add("team-management");

        IReadOnlyList<MissingSkill> missing = RecommendedSkills.Missing([new SkillRef("team-management", "builtin", null)], ["held"], availability);

        Assert.Equal(SkillRestart.NewTools, Assert.Single(missing).Restart);
    }
}
