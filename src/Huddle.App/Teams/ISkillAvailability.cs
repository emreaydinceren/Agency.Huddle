namespace Agency.Huddle.App.Teams;

/// <summary>The registry seam <c>CardResolver</c> takes, so it stays a pure static class tested without the registry.</summary>
internal interface ISkillAvailability
{
    /// <summary>What the registry knows about <paramref name="skillName"/>.</summary>
    SkillAvailability Of(string skillName);

    /// <summary>The sub-category of the first catalog entry of that name; null when none or empty.</summary>
    string? SubCategoryOf(string skillName);

    /// <summary>What stops a Skill from being handed to a new hire, with its detail filled in (the first error or the
    /// Source's reason); null when it is ready.</summary>
    SkillSetupItem? SetupItem(string name);

    /// <summary>Whether the Skill of that name in <c>Skills/</c> grants an App Tool right now.</summary>
    bool GrantsTools(string skillName);
}
