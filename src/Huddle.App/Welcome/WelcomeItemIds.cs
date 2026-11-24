namespace Agency.Huddle.App.WelcomePrefs;

/// <summary>
/// The ids of the tickable items on the Welcome checklist (the Learn entries have none), as <see cref="WelcomeStore"/>
/// writes them into the <c>done</c> list of <c>welcome.json</c>. They are stored text, so a renamed id would silently untick the Human's items: change one only
/// with a reason. See <c>docs/Huddle.Welcome-Specifications.md</c>.
/// </summary>
internal static class WelcomeItemIds
{
    /// <summary>Set up with your AI assistant.</summary>
    public const string Assistant = "assistant";

    /// <summary>Set up your profile.</summary>
    public const string Profile = "profile";

    /// <summary>Hire your first Team.</summary>
    public const string Team = "team";

    /// <summary>Open a chat.</summary>
    public const string Chat = "chat";
}
