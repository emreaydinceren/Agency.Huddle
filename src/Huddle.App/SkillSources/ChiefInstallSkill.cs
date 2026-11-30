namespace Agency.Huddle.App.SkillSources;

/// <summary>One recommended Skill the Human ticked, as the request to the Chief of Staff names it.</summary>
/// <param name="Name">The Skill name.</param>
/// <param name="CatalogId">The id of the catalog that lists it.</param>
/// <param name="CatalogPath">The catalog file that lists it.</param>
/// <param name="Origin">The entry's origin, a pinned web address or a folder; <see langword="null"/> when it gives none.</param>
internal sealed record ChiefInstallSkill(string Name, string CatalogId, string CatalogPath, string? Origin);
