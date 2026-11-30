using Agency.Huddle.App.Skills;

namespace Agency.Huddle.App.Teams;

/// <summary>A Skill an Agent's role recommends and the Agent does not hold.</summary>
/// <param name="Name">The Skill's name.</param>
/// <param name="Kind">Whether it can be given now, has to be installed first, or is not available.</param>
/// <param name="Restart">Whether giving it now restarts the Agent, and why (the rule of ADR-0114).</param>
public sealed record MissingSkill(string Name, MissingSkillKind Kind, SkillRestart Restart = SkillRestart.None);
