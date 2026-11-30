namespace Agency.Huddle.App.Teams;

/// <summary>A Skill an Agent's role recommends and the Agent does not hold.</summary>
/// <param name="Name">The Skill's name.</param>
/// <param name="Kind">Whether it is on this computer, has to be installed first, or is not available.</param>
/// <param name="Source">Where the Skill comes from, such as <c>owner/repo</c>; empty when the role names none.</param>
public sealed record MissingSkill(string Name, MissingSkillKind Kind, string Source = "");
