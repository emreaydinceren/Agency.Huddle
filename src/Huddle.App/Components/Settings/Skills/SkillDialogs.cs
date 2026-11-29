using Agency.Huddle.App.Components.Shared.Dialogs;
using MudBlazor;

namespace Agency.Huddle.App.Components.Settings.Skills;

/// <summary>Opens the Skills dialogs the same way from every entry point (Skill Packs spec §6.9.7).</summary>
internal static class SkillDialogs
{
    /// <summary>Opens <see cref="UpdateDialog"/> for a Skill.</summary>
    /// <param name="dialogs">The dialog service.</param>
    /// <param name="skillName">The Skill, also named in the title "Update: {name}".</param>
    public static Task<IDialogReference> OpenUpdateAsync(IDialogService dialogs, string skillName)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        DialogParameters<UpdateDialog> parameters = new() { { dialog => dialog.SkillName, skillName } };
        return dialogs.ShowAsync<UpdateDialog>($"Update: {skillName}", parameters, HuddleDialogOptions.SmallForm);
    }
}
