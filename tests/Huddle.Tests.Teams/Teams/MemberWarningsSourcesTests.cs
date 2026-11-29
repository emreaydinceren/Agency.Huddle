using Agency.Huddle.App.Teams;

namespace Agency.Huddle.Tests.Teams;

/// <summary>Pins <see cref="MemberWarnings.ForSources"/> (Skill Packs spec §6.10.7): a warning for each withdrawn Skill.</summary>
public sealed class MemberWarningsSourcesTests
{
    /// <summary>Each withdrawn Skill is named with the Source's reason, without its full stop; other problems give none.</summary>
    [Fact]
    public void ForSources_ListsWithdrawnSkills()
    {
        FakeSkillAvailability skills = new FakeSkillAvailability()
            .WithSkill("gone", SkillAvailability.Withdrawn, "Unsafe.")
            .WithSkill("pulled", SkillAvailability.Withdrawn)
            .WithSkill("later", SkillAvailability.NotDownloaded);

        IReadOnlyList<string> warnings = MemberWarnings.ForSources(["gone", "fine", "later", "pulled"], skills);

        Assert.Equal(
            [
                "Skill \"gone\" was withdrawn by its Source: Unsafe.",
                "Skill \"pulled\" was withdrawn by its Source: no reason given.",
            ],
            warnings);
    }

    /// <summary>Nothing wrong gives no warning.</summary>
    [Fact]
    public void ForSources_AllFine_Empty()
    {
        Assert.Empty(MemberWarnings.ForSources(["a"], new FakeSkillAvailability()));
    }
}
