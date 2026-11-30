using Agency.Huddle.App.SkillSources;
using Agency.Huddle.SkillPacks.Resolving;
using Agency.Huddle.Tests.Waiting;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agency.Huddle.Tests.SkillPacks.RegistryService;

/// <summary>A registry file the writer still holds open cannot be read. Windows raises no event when such a file is closed
/// after it was flushed, so the registry has to read it again by itself.</summary>
public sealed class UnreadableFileTests
{
    /// <summary>A file held open during a read is read again after the grace, with no file system event at all.</summary>
    [Theory]
    [InlineData("SKILLS.md")]
    [InlineData("catalogs/tools.skillcatalog.json")]
    [InlineData("sources/local/test/source.json")]
    public async Task Rebuild_FileHeldOpenByItsWriter_IsReadAgainWithoutAnEvent(string relative)
    {
        ArgumentNullException.ThrowIfNull(relative);
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        host.Source();
        string folder = host.CloneSkill("docx");
        host.SkillsMd(host.Catalog("tools", ["docx"], _ => folder));
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow.AddHours(1));
        string path = Path.Combine(host.Dir, relative.Replace('/', Path.DirectorySeparatorChar));
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await host.Registry.ReloadAsync(ct);
        }

        Assert.False(IsComplete(host.Registry));
        TaskCompletionSource recovered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Registry.Changed += _ =>
        {
            if (IsComplete(host.Registry))
            {
                recovered.TrySetResult();
            }
        };

        host.Clock.Advance(RegistryResolver.Grace);

        await recovered.Task.WaitAsync(TestBudgets.Slow, ct);
        Assert.True(IsComplete(host.Registry));
    }

    /// <summary>A file of a Skill's own folder, which is read as bytes, is read again the same way: the Skill is shown Broken
    /// only while its writer holds the file.</summary>
    [Fact]
    public async Task Rebuild_SkillFileHeldOpenByItsWriter_IsReadAgainWithoutAnEvent()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = HostWithOneSkill(out _);
        using (new FileStream(Path.Combine(host.Clone, "skills", "docx", "SKILL.md"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await host.Registry.ReloadAsync(ct);
        }

        Assert.Equal(ItemState.Broken, StateOfDocx(host.Registry));
        TaskCompletionSource recovered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Registry.Changed += _ =>
        {
            if (StateOfDocx(host.Registry) != ItemState.Broken)
            {
                recovered.TrySetResult();
            }
        };

        host.Clock.Advance(RegistryResolver.Grace);

        await recovered.Task.WaitAsync(TestBudgets.Slow, ct);
        Assert.NotEqual(ItemState.Broken, StateOfDocx(host.Registry));
    }

    /// <summary>At start the Skill Sources folder is watched before the first read, so a write that finishes during that read
    /// is not missed.</summary>
    [Fact]
    public async Task StartAsync_WatchesTheFolderBeforeTheFirstRead()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        host.SkillsMd();
        using RegistryWatcher watcher = new(host.Registry, new NoSkillSourcesMove(), host.Settings, NullLogger<RegistryWatcher>.Instance, host.Clock);
        List<IReadOnlyList<string>> watchedAtPublish = [];
        host.Registry.Changed += _ => watchedAtPublish.Add(watcher.WatchedRoots);

        await watcher.StartAsync(ct);

        Assert.Equal([host.Dir], watchedAtPublish[0]);
    }

    /// <summary>While the writer keeps holding a file, trying again publishes nothing; once it lets go the file is read.</summary>
    [Fact]
    public async Task Rebuild_FileStaysHeld_TryingAgainPublishesNothingAndStillRecovers()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = HostWithOneSkill(out string catalog);
        TaskCompletionSource published = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using (new FileStream(catalog, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await host.Registry.ReloadAsync(ct);
            host.Registry.Changed += _ => published.TrySetResult();

            host.Clock.Advance(RegistryResolver.Grace);

            await Assert.ThrowsAsync<TimeoutException>(() => published.Task.WaitAsync(TestBudgets.Short, ct));
        }

        host.Clock.Advance(RegistryResolver.Grace);

        await published.Task.WaitAsync(TestBudgets.Slow, ct);
        Assert.True(IsComplete(host.Registry));
    }

    /// <summary>Marking items seen while a catalog cannot be read forgets nothing, so the items it lists are not New when
    /// it can be read again.</summary>
    [Fact]
    public async Task MarkSeen_WhileACatalogCannotBeRead_ForgetsNothing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = HostWithOneSkill(out string catalog);
        await host.Registry.ReloadAsync(ct);
        using (new FileStream(catalog, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await host.Registry.ReloadAsync(ct);
            await host.Registry.MarkSeenAsync([], ct);
        }

        await host.Registry.ReloadAsync(ct);

        Assert.Empty(host.Registry.Current.NewKeys);
    }

    /// <summary>A first read that could not read a catalog is not recorded as what the Human has seen, whether or not the
    /// Skills page is then opened.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FirstRead_ACatalogCannotBeRead_IsNotTakenAsTheBaseline(bool pageOpened)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = HostWithOneSkill(out string catalog);
        using (new FileStream(catalog, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await host.Registry.ReloadAsync(ct);
            if (pageOpened)
            {
                await host.Registry.MarkSeenAsync([], ct);
            }
        }

        await host.Registry.ReloadAsync(ct);

        Assert.Empty(host.Registry.Current.NewKeys);
    }

    /// <summary>A host whose registry lists one downloaded Skill through one catalog.</summary>
    private static RegistryHost HostWithOneSkill(out string catalog)
    {
        RegistryHost host = new();
        host.Source();
        string folder = host.CloneSkill("docx");
        host.SkillsMd(host.Catalog("tools", ["docx"], _ => folder));
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow.AddHours(1));
        catalog = Path.Combine(host.Dir, "catalogs", "tools.skillcatalog.json");
        return host;
    }

    /// <summary>The state <c>docx</c> is shown in.</summary>
    private static ItemState? StateOfDocx(SkillRegistry registry)
    {
        return registry.Current.Resolved.FindSkill("docx") is { } entry ? registry.DisplayState(entry) : null;
    }

    /// <summary>Whether the Skill and its Source were both read.</summary>
    private static bool IsComplete(SkillRegistry registry)
    {
        return registry.Current.Resolved.FindSkill("docx") is not null
            && registry.Current.Resolved.FindSource("local/test")?.File is not null;
    }
}
