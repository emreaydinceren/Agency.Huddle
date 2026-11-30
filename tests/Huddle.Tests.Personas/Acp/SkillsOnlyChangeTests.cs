using Agency.Huddle.App.Acp;

namespace Agency.Huddle.Tests.Acp;

/// <summary>
/// Pins <see cref="SkillsOnlyChange"/> (ADR-0114): which edits to a running Persona skip the restart. Only a change to <c>skills:</c>
/// alone does, and only while <c>read_skill</c> stays offered and the granted App Tools stay the same.
/// </summary>
public sealed class SkillsOnlyChangeTests
{
    private static readonly Dictionary<string, IReadOnlyCollection<string>> Grants = new(StringComparer.Ordinal)
    {
        ["team-building"] = ["validate_agent", "propose_agents"],
    };

    /// <summary>Adding a Skill that grants nothing to a Persona that already holds one needs no restart.</summary>
    [Fact]
    public void SkillAdded_ToAPersonaWithSkills_Applies()
    {
        Persona started = Nova("[pantry]");

        Assert.True(SkillsOnlyChange.Applies(Nova("[pantry, shopping-list]"), started, GrantsOf));
    }

    /// <summary>Removing a Skill, while one is still held, needs no restart either.</summary>
    [Fact]
    public void SkillRemoved_WhileOneStaysHeld_Applies()
    {
        Assert.True(SkillsOnlyChange.Applies(Nova("[pantry]"), Nova("[pantry, shopping-list]"), GrantsOf));
    }

    /// <summary>A Persona that started with no Skill was not offered <c>read_skill</c>, so its first Skill restarts it.</summary>
    [Fact]
    public void FirstSkill_DoesNotApply()
    {
        Assert.False(SkillsOnlyChange.Applies(Nova("[pantry]"), Nova(null), GrantsOf));
    }

    /// <summary>
    /// An Agent whose file lists no Skill but whose role carries a built-in one started with that Skill, so it was offered <c>read_skill</c>:
    /// adding a plain Skill does not restart it (ADR-0115). Without the built-in it would.
    /// </summary>
    [Fact]
    public void FirstFileSkill_WhenTheRoleCarriesABuiltIn_Applies()
    {
        static IReadOnlyList<string> WithBuiltIn(PersonaIdentity identity) => [.. identity.Skills ?? [], "request-confirmation"];

        Assert.True(SkillsOnlyChange.Applies(Nova("[pantry]"), Nova(null), GrantsOf, WithBuiltIn));
        Assert.False(SkillsOnlyChange.Applies(Nova("[pantry]"), Nova(null), GrantsOf));
    }

    /// <summary>A Skill that grants an App Tool changes the tool set, which is fixed at start, so it restarts.</summary>
    [Fact]
    public void SkillThatGrantsTools_DoesNotApply()
    {
        Assert.False(SkillsOnlyChange.Applies(Nova("[pantry, team-building]"), Nova("[pantry]"), GrantsOf));
    }

    /// <summary>A body edit that comes with a Skill change still restarts: the system prompt changed.</summary>
    [Fact]
    public void BodyChangedToo_DoesNotApply()
    {
        Persona changed = Nova("[pantry, shopping-list]") with { Text = Nova("[pantry, shopping-list]").Text + " Be brief." };

        Assert.False(SkillsOnlyChange.Applies(changed, Nova("[pantry]"), GrantsOf));
    }

    /// <summary>A Model change with a Skill change still restarts: a Model is fixed when a session opens.</summary>
    [Fact]
    public void ModelChangedToo_DoesNotApply()
    {
        Assert.False(SkillsOnlyChange.Applies(Nova("[pantry, shopping-list]") with { Model = "opus" }, Nova("[pantry]"), GrantsOf));
    }

    /// <summary>No change at all is not a Skills-only change; the caller does nothing either way.</summary>
    [Fact]
    public void NothingChanged_DoesNotApply()
    {
        Assert.False(SkillsOnlyChange.Applies(Nova("[pantry]"), Nova("[pantry]"), GrantsOf));
    }

    /// <summary>A Persona whose Skills line is written in another place or form still compares by its other lines only.</summary>
    [Fact]
    public void SkillsLineMovedAndAdded_Applies()
    {
        Persona started = new("nova", "---\nname: nova\nskills: [pantry]\ntitle: Nova\nalias: nova\n---\nYou are Nova.");
        Persona now = new("nova", "---\nname: nova\ntitle: Nova\nalias: nova\nskills: [pantry, shopping-list]\n---\nYou are Nova.");

        Assert.True(SkillsOnlyChange.Applies(now, started, GrantsOf));
    }

    private static IReadOnlyCollection<string> GrantsOf(string skill) => Grants.GetValueOrDefault(skill) ?? [];

    private static Persona Nova(string? skills) =>
        new("nova", "---\nname: nova\ntitle: Nova\nalias: nova\n" + (skills is null ? string.Empty : $"skills: {skills}\n") + "---\nYou are Nova.");
}
