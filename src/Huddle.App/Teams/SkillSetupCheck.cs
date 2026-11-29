namespace Agency.Huddle.App.Teams;

/// <summary>The one function that decides what a card or draft needs before it can be hired (Skill Packs spec §6.10.2):
/// used by <see cref="CardResolver"/> for a role's defaults and by Build a team again after a draft is edited.</summary>
internal static class SkillSetupCheck
{
    /// <summary>One item per Skill that is not ready, in the order given.</summary>
    /// <param name="skillNames">The Skill names the card carries.</param>
    /// <param name="skills">The registry.</param>
    /// <returns>Empty when everything is ready.</returns>
    public static IReadOnlyList<SkillSetupItem> For(IReadOnlyList<string> skillNames, ISkillAvailability skills)
    {
        ArgumentNullException.ThrowIfNull(skillNames);
        ArgumentNullException.ThrowIfNull(skills);

        return [.. skillNames.Distinct(StringComparer.Ordinal).Select(skills.SetupItem).OfType<SkillSetupItem>()];
    }
}
