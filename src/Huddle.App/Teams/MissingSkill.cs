namespace Agency.Huddle.App.Teams;

/// <summary>A Skill an Agent's role recommends and the Agent does not hold.</summary>
/// <param name="Name">The Skill's name.</param>
/// <param name="Kind">Whether it can be given now, has to be installed first, or is not available.</param>
public sealed record MissingSkill(string Name, MissingSkillKind Kind);
