using Agency.Huddle.App.TeamTypes;

namespace Agency.Huddle.App.Teams;

/// <summary>A hire card with every default resolved (HR-6, HR-7).</summary>
/// <param name="RoleId">The role the card hires.</param>
/// <param name="Name">The resolved Agent name.</param>
/// <param name="Pick">The adapter and model, or <see langword="null"/> when no adapter qualified.</param>
/// <param name="Skills">The role's skills, without duplicates.</param>
/// <param name="Readiness">Ready, or Needs setup when a name or adapter default is missing.</param>
/// <param name="Reasons">Why the card needs setup (name or adapter); empty when Ready.</param>
/// <param name="Unconnected">The role's connector ids that are not connected; empty when all are. Informational: never a reason and never blocks a hire.</param>
internal sealed record CardState(string RoleId, string Name, ModelPick? Pick, IReadOnlyList<SkillRef> Skills,
    CardReadiness Readiness, IReadOnlyList<string> Reasons, IReadOnlyList<string> Unconnected);
