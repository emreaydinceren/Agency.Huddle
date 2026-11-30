using System.Text.Json;
using Agency.Huddle.App.Skills;
using Agency.Huddle.App.SkillSources;

namespace Agency.Huddle.Tests.Skills;

/// <summary>Pins the shipped <c>SkillRepositories.json</c> against the recommended catalog, and which words a repository's row shows.</summary>
public sealed class RepositoryDescriptionsTests
{
    /// <summary>Every repository the shipped catalog lists has a description, and no description is left over for a
    /// repository the catalog no longer lists.</summary>
    [Fact]
    public void All_CoversExactlyTheRepositoriesTheCatalogLists()
    {
        using Stream? stream = typeof(SkillCatalog).Assembly.GetManifestResourceStream("Skills/SkillsCatalog.json");
        Assert.NotNull(stream);
        using JsonDocument document = JsonDocument.Parse(stream);
        List<string> listed = [.. document.RootElement.EnumerateArray()
            .Select(static entry => (entry.GetProperty("repo").GetString() ?? string.Empty).Replace("https://", string.Empty, StringComparison.Ordinal).ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

        Assert.NotEmpty(listed);
        Assert.Equal(listed, RepositoryDescriptions.All.Keys.Order(StringComparer.Ordinal));
    }

    /// <summary>Each shipped description is one short line, so it fits beside the repository's name.</summary>
    [Fact]
    public void All_EachDescription_IsOneShortLine()
    {
        Assert.NotEmpty(RepositoryDescriptions.All);
        Assert.All(RepositoryDescriptions.All.Values, static description =>
        {
            Assert.InRange(description.Length, 1, 120);
            Assert.DoesNotContain('\n', description);
        });
    }

    /// <summary>The Source's own words win over the shipped ones; without them the shipped ones show, matched ignoring
    /// case; a repository with neither shows nothing.</summary>
    [Fact]
    public void For_PrefersTheSourcesOwnWords_ThenTheShippedOnes()
    {
        string shipped = RepositoryDescriptions.All["github.com/obra/superpowers"];

        Assert.Equal("Mine.", RepositoryDescriptions.For("github.com/obra/superpowers", " Mine. "));
        Assert.Equal(shipped, RepositoryDescriptions.For("github.com/obra/superpowers", null));
        Assert.Equal(shipped, RepositoryDescriptions.For("github.com/Obra/Superpowers", "  "));
        Assert.Null(RepositoryDescriptions.For("local/test", null));
    }
}
