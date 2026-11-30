using Agency.Huddle.SkillPacks.Resolving;

namespace Agency.Huddle.App.Teams;

/// <summary>The one-line reason the registry gives for a Skill that is not ready (Skill Packs spec §6.10.2).</summary>
internal static class SkillSetupText
{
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
