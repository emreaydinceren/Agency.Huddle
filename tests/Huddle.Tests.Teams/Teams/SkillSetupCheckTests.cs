using Agency.Huddle.App.Teams;

namespace Agency.Huddle.Tests.Teams;

/// <summary>Pins <see cref="SkillSetupCheck.For"/> (Skill Packs spec §6.10.2): one item per Skill that is not ready.</summary>
public sealed class SkillSetupCheckTests
{
    /// <summary>Each Skill that is not ready gives one item, once, in the order the names were given; a ready one gives none.</summary>
    [Fact]
    public void For_NotReadySkills_OneItemEachInOrder()
    {
        FakeSkillAvailability skills = new FakeSkillAvailability()
            .WithSkill("draft", SkillAvailability.Broken, "S002")
            .WithSkill("review", SkillAvailability.Unknown)
            .WithSkill("ok", SkillAvailability.Copyable);

        IReadOnlyList<SkillSetupItem> items = SkillSetupCheck.For(["review", "ok", "draft", "review"], skills);

        Assert.Equal(
            [new SkillSetupItem("review", SkillAvailability.Unknown, string.Empty), new SkillSetupItem("draft", SkillAvailability.Broken, "S002")],
            items);
    }

    /// <summary>When every Skill is ready there is nothing to set up.</summary>
    [Fact]
    public void For_AllReady_Empty()
    {
        Assert.Empty(SkillSetupCheck.For(["a", "b"], new FakeSkillAvailability()));
    }
}
