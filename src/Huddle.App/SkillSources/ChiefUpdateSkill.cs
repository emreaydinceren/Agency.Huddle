namespace Agency.Huddle.App.SkillSources;

/// <summary>One downloaded Skill as the update check sent to the Chief of Staff lists it (ADR-0110).</summary>
/// <param name="Name">The Skill name.</param>
/// <param name="CatalogPath">The catalog file that lists it.</param>
/// <param name="Origin">The pinned origin the catalog entry gives now.</param>
/// <param name="Folder">The Skill's folder on this computer.</param>
/// <param name="Sha256">The <c>sha256</c> the catalog entry gives now, which need not match the folder; null when it gives none.</param>
internal sealed record ChiefUpdateSkill(string Name, string CatalogPath, string Origin, string Folder, string? Sha256);
