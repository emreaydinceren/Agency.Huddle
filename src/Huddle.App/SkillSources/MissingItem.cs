using Agency.Huddle.SkillPacks.Resolving;

namespace Agency.Huddle.App.SkillSources;

/// <summary>A Skill that is not ready.</summary>
/// <param name="Name">The Skill name.</param>
/// <param name="State">The state that makes it not ready.</param>
/// <param name="Reason">A one-line reason for a card.</param>
/// <param name="CatalogId">The catalog that lists a missing Skill, or null.</param>
internal sealed record MissingItem(string Name, ItemState State, string Reason, string? CatalogId);
