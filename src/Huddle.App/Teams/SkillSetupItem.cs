namespace Agency.Huddle.App.Teams;

/// <summary>One thing a card or draft needs before it can be hired.</summary>
/// <param name="Name">The Skill name.</param>
/// <param name="Problem">What is wrong.</param>
/// <param name="Detail">The first error message, or the Source's reason.</param>
internal sealed record SkillSetupItem(string Name, SkillAvailability Problem, string Detail);
