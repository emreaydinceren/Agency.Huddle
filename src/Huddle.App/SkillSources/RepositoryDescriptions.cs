using System.Collections.Frozen;
using System.Text.Json;

namespace Agency.Huddle.App.SkillSources;

/// <summary>
/// The one-line description of each recommended repository, shipped as <c>Skills/SkillRepositories.json</c>. It is read
/// when a repository's row is drawn rather than written by the move, so a data folder that was moved before a
/// description was shipped shows it too.
/// </summary>
internal static class RepositoryDescriptions
{
    private const string ResourceName = "Skills/SkillRepositories.json";

    /// <summary>Source id (<c>host/owner/repo</c>) → description; ids compare ignoring case, as a host does.</summary>
    internal static IReadOnlyDictionary<string, string> All { get; } = Load();

    /// <summary>What a repository's row says about it: its own <c>source.json</c> words, else the shipped ones.</summary>
    /// <param name="sourceId">The Source id.</param>
    /// <param name="ownDescription">The <c>description</c> of the Source's <c>source.json</c>, or null.</param>
    /// <returns>The description, or null when neither has one.</returns>
    internal static string? For(string sourceId, string? ownDescription)
    {
        return string.IsNullOrWhiteSpace(ownDescription) ? All.GetValueOrDefault(sourceId) : ownDescription.Trim();
    }

    /// <summary>Reads the embedded table.</summary>
    private static FrozenDictionary<string, string> Load()
    {
        string json = EmbeddedResources.ReadText(typeof(RepositoryDescriptions).Assembly, ResourceName);
        Dictionary<string, string> descriptions = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];
        return descriptions.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }
}
