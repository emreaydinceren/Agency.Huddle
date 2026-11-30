using Agency.Huddle.SkillPacks.Reading;

namespace Agency.Huddle.SkillPacks.Resolving;

/// <summary>One catalog that lists a Skill.</summary>
/// <param name="Provider"><c>catalog:&lt;id&gt;</c>.</param>
/// <param name="RowIndex">The index of the catalog's row in the table.</param>
/// <param name="ProviderFile">The catalog file that lists the Skill.</param>
/// <param name="Origin">The origin this provider gives.</param>
/// <param name="License">The licence this provider's catalog entry declares, or null.</param>
/// <param name="Path">The path this provider gives, or null when it gives none.</param>
/// <param name="BaseDirectory">The folder relative paths resolve against: the folder of the file the path is written in.</param>
public sealed record SkillClaim(
    string Provider,
    int RowIndex,
    string ProviderFile,
    string Origin,
    string? License,
    PathEntries? Path,
    string BaseDirectory)
{
    private const string CatalogPrefix = "catalog:";

    /// <summary>The id of the catalog that lists the Skill.</summary>
    public string CatalogId => this.Provider[CatalogPrefix.Length..];
}