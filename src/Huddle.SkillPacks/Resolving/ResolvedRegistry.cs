using Agency.Huddle.SkillPacks.Checking;
using Agency.Huddle.SkillPacks.Reading;

namespace Agency.Huddle.SkillPacks.Resolving;

/// <summary>Everything one read of the registry produced.</summary>
/// <param name="Registry">What the reader produced.</param>
/// <param name="Catalogs">Each Catalogs row, in row order.</param>
/// <param name="Skills">One entry per distinct Skill name, in the order of its first provider.</param>
/// <param name="Sources">Each distinct Source id a catalog names, in first-use order.</param>
/// <param name="Findings">The loading findings, in a stable order.</param>
/// <param name="ReadAt">When the read happened, from <see cref="CheckContext.Written"/>.</param>
/// <param name="Retry">Files that failed to parse within two seconds of being written: not reported yet, read again later.</param>
public sealed record ResolvedRegistry(
    Registry Registry,
    IReadOnlyList<ResolvedCatalog> Catalogs,
    IReadOnlyList<SkillEntry> Skills,
    IReadOnlyList<ResolvedSource> Sources,
    IReadOnlyList<Finding> Findings,
    DateTimeOffset ReadAt,
    IReadOnlyList<string> Retry)
{
    /// <summary>A registry with nothing in it.</summary>
    public static ResolvedRegistry Empty { get; } = new(new Registry(string.Empty, [], []), [], [], [], [], DateTimeOffset.MinValue, []);

    /// <summary>The Skill with this name; null when none.</summary>
    public SkillEntry? FindSkill(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return this.Skills.FirstOrDefault(skill => string.Equals(skill.Name, name, StringComparison.Ordinal));
    }

    /// <summary>The first catalog with this id; null when none.</summary>
    public ResolvedCatalog? FindCatalog(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return this.Catalogs.FirstOrDefault(catalog => catalog.File is not null && !catalog.DuplicateId && string.Equals(catalog.Id, id, StringComparison.Ordinal));
    }

    /// <summary>The Source with this id; null when none.</summary>
    public ResolvedSource? FindSource(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return this.Sources.FirstOrDefault(source => string.Equals(source.Id, id, StringComparison.Ordinal));
    }

    /// <summary>The catalogs whose file names this Source.</summary>
    public IReadOnlyList<ResolvedCatalog> CatalogsOfSource(string sourceId)
    {
        ArgumentNullException.ThrowIfNull(sourceId);
        return [.. this.Catalogs.Where(catalog => string.Equals(catalog.Source, sourceId, StringComparison.Ordinal))];
    }

    /// <summary>The row key of a catalog.</summary>
    public string RowKey(ResolvedCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return RowKeyOf(catalog.Row, this.Registry.Directory);
    }

    /// <summary><c>catalogs:</c> plus the first entry's path, absolute, upper-cased, with <c>\</c> separators.</summary>
    public static string RowKeyOf(RegistryRow row, string registryDir)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(registryDir);
        string path = row.LocalPath.FirstText.Length == 0 ? string.Empty : PathEntries.MakeFull(row.LocalPath.FirstText, registryDir);
        return "catalogs:" + path.ToUpperInvariant().Replace('/', '\\');
    }
}
