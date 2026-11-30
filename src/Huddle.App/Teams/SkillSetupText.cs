using Agency.Huddle.SkillPacks.Resolving;

namespace Agency.Huddle.App.Teams;

/// <summary>The one-line reasons a card shows for a Skill that is not ready (Skill Packs spec §6.10.2).</summary>
internal static class SkillSetupText
{
    /// <summary>The reason line for a setup item.</summary>
    public static string Reason(SkillSetupItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Problem switch
        {
            SkillAvailability.NotDownloaded => $"Skill \"{item.Name}\" not downloaded",
            SkillAvailability.Broken => $"Skill \"{item.Name}\" is broken: {item.Detail}",
            SkillAvailability.Withdrawn => $"Skill \"{item.Name}\" was withdrawn by its Source: {item.Detail}",
            SkillAvailability.Unknown => $"Skill \"{item.Name}\" is not in any catalog",
            _ => $"Skill \"{item.Name}\" is not ready",
        };
    }

    /// <summary>The reason a Skill in <paramref name="state"/> is not ready.</summary>
    public static string SkillReason(string name, ItemState state, string firstError, string sourceReason)
    {
        return state switch
        {
            ItemState.Broken => $"Skill \"{name}\" is broken: {firstError}",
            ItemState.Withdrawn => $"Skill \"{name}\" was withdrawn by its Source: {sourceReason}",
            _ => $"Skill \"{name}\" not downloaded",
        };
    }
}
