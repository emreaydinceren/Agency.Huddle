using Agency.Huddle.App;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Search;
using Microsoft.Extensions.Options;

namespace Agency.Huddle.Tests.Library;

/// <summary>
/// Pins the User guide root (docs/Huddle.Welcome-Specifications.md): the guide the build copies beside the application is a
/// built-in, read-only Library root, its page resolves, no write reaches it, and neither Global Search nor an Agent's
/// <c>search</c> tool returns anything from it.
/// </summary>
public sealed class UserGuideRootTests
{
    /// <summary>The root is built in, read only, of its own kind, and points at the <c>UserGuide</c> folder beside the application.</summary>
    [Fact]
    public void Roots_HoldTheReadOnlyUserGuideRoot_BesideTheApplication()
    {
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();

        LibraryRoot root = Assert.Single(fixture.RootStore.Roots, static root => root.Kind == LibraryRootKind.UserGuide);

        Assert.Equal("user-guide", root.Id);
        Assert.Equal("User guide", root.DisplayName);
        Assert.True(root.ReadOnly);
        Assert.Equal(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "UserGuide")), root.FullPath);
        Assert.Contains(fixture.RootStore.VisibleRoots, static visible => visible.Kind == LibraryRootKind.UserGuide);
    }

    /// <summary>The guide's front page and a page under <c>UserGuide/</c> both resolve through the root, and the root can be hidden like any built-in one.</summary>
    [Fact]
    public void Resolver_ResolvesTheGuidePages_AndTheRootCanBeHidden()
    {
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();

        bool front = fixture.Resolver.TryResolve("user-guide", "Huddle.UserGuide.md", out LibraryPath? frontPath, out _);
        bool page = fixture.Resolver.TryResolve("user-guide", "UserGuide/library.md", out LibraryPath? libraryPath, out _);
        fixture.RootStore.SetHidden("user-guide", true);

        Assert.True(front);
        Assert.True(page);
        Assert.True(frontPath?.ReadOnly);
        Assert.True(libraryPath?.ReadOnly);
        Assert.DoesNotContain(fixture.RootStore.VisibleRoots, static visible => visible.Kind == LibraryRootKind.UserGuide);
    }

    /// <summary>A write to the guide is refused with the read-only reason, and a rename, move or delete is not offered.</summary>
    [Fact]
    public async Task Write_IsRefused_AndTheTreeOffersNoWriteVerb()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        Assert.True(fixture.Resolver.TryResolve("user-guide", "Huddle.UserGuide.md", out LibraryPath? path, out _));
        string before = File.ReadAllText(path.FullPath);
        LibraryFileService service = fixture.CreateService();
        LibraryDocumentContent content = await service.ReadAsync(path, ct);
        Assert.NotNull(content.Format);

        LibraryResult<LibraryEntry> result = await service.WriteTextAsync(path, "changed", content.Format, ct);
        LibraryProtection protection = LibraryProtection.For(path);

        Assert.Null(result.Value);
        Assert.Equal(LibraryPath.UserGuideReadOnlyReason, result.Error);
        Assert.Equal(before, File.ReadAllText(path.FullPath));
        Assert.False(protection.CanRename);
        Assert.False(protection.CanMove);
        Assert.False(protection.CanDelete);
        Assert.Equal(LibraryPath.UserGuideReadOnlyReason, protection.Reason);
    }

    /// <summary>A phrase in the guide is not found by the search provider, which serves Global Search and the Agent's <c>search</c> tool.</summary>
    [Fact]
    public async Task Search_NeverReturnsAHitFromTheGuide()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        Assert.True(fixture.Resolver.TryResolve("user-guide", "Huddle.UserGuide.md", out LibraryPath? path, out _));
        string phrase = File.ReadLines(path.FullPath).First(static line => line.Length > 40 && !line.StartsWith('#') && !line.Contains('|', StringComparison.Ordinal))[..30];
        LibrarySearchProvider provider = new(fixture.RootStore, fixture.Resolver, fixture.CreateService(), Options.Create(new TeamOptions { DataDir = fixture.DataDir }));

        SearchResult result = await provider.SearchAsync(new SearchQuery(phrase, SearchFilter.Library, null, SearchScope.Active, 50), ct);

        Assert.DoesNotContain(result.Hits.OfType<LibraryHit>(), static hit => string.Equals(hit.RootId, "user-guide", StringComparison.Ordinal));
    }

    /// <summary>Every image the guide's front page names is shipped, at the place its relative link resolves.</summary>
    [Fact]
    public void Bundle_HoldsEveryImageTheGuideLinks()
    {
        string root = Path.Combine(AppContext.BaseDirectory, "UserGuide");
        string[] pages = AllShippedPages(root);

        List<string> missing = [];
        foreach (string page in pages)
        {
            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(page), @"!\[[^\]]*\]\(([^)#\s]+\.(?:png|svg))\)", System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5)))
            {
                string target = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(page) ?? root, match.Groups[1].Value));
                if (!File.Exists(target))
                {
                    missing.Add(match.Groups[1].Value);
                }
            }
        }

        Assert.Empty(missing);
    }

    /// <summary>Every page a feature page links by a relative path is shipped, at the place the link resolves.</summary>
    [Fact]
    public void Bundle_HoldsEveryPageTheFeatureDocsLink()
    {
        string root = Path.Combine(AppContext.BaseDirectory, "UserGuide");
        string[] pages = Directory.GetFiles(Path.Combine(root, "FeaturesSummary"), "*.md", SearchOption.AllDirectories);

        List<string> missing = [];
        foreach (string page in pages)
        {
            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(page), @"(?<!!)\[[^\]]*\]\(([^)#\s:]+\.md)(?:#[^)\s]*)?\)", System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5)))
            {
                string target = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(page) ?? root, match.Groups[1].Value));
                if (!File.Exists(target))
                {
                    missing.Add(match.Groups[1].Value);
                }
            }
        }

        Assert.NotEmpty(pages);
        Assert.Empty(missing);
    }

    /// <summary>The guide's pages and the feature pages, as laid out beside the application.</summary>
    /// <param name="root">The <c>UserGuide</c> folder.</param>
    private static string[] AllShippedPages(string root) =>
    [
        Path.Combine(root, "Huddle.UserGuide.md"),
        .. Directory.GetFiles(Path.Combine(root, "UserGuide"), "*.md"),
        .. Directory.GetFiles(Path.Combine(root, "FeaturesSummary"), "*.md", SearchOption.AllDirectories),
    ];
}
