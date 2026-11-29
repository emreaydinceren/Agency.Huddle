using Agency.Huddle.App.SkillSources;
using Agency.Huddle.App.Teams;
using Agency.Huddle.SkillPacks.Checking;
using Agency.Huddle.SkillPacks.Resolving;

namespace Agency.Huddle.Tests.SkillPacks.RegistryService;

/// <summary>Pins <see cref="SkillRegistry"/> (§6.5): versions, appeared keys, the New overlay, holders without a re-read,
/// readiness, availability, merged rebuilds and a throwing subscriber.</summary>
public sealed class SkillRegistryTests
{
    /// <summary>A host with one catalog whose one Skill is downloaded.</summary>
    private static RegistryHost WithCatalog()
    {
        RegistryHost host = new();
        host.Source();
        host.SkillsMd(host.Catalog("documents", ["docx"], _ => host.CloneSkill("docx")));
        return host;
    }

    /// <summary>Adds a second catalog, <c>sheets</c>, with one downloaded Skill.</summary>
    private static void AddSheets(RegistryHost host)
    {
        host.SkillsMd("catalogs/documents.skillcatalog.json", host.Catalog("sheets", ["xlsx"], _ => host.CloneSkill("xlsx")));
    }

    /// <summary>The Skill of that name in the current snapshot.</summary>
    private static SkillEntry Skill(RegistryHost host, string name)
    {
        return host.Registry.Current.Resolved.FindSkill(name) ?? throw new InvalidOperationException($"{name} is missing");
    }

    /// <summary>Reload publishes version 1 with the Skill usable.</summary>
    [Fact]
    public async Task Reload_PublishesFirstSnapshot()
    {
        using RegistryHost host = WithCatalog();

        await host.Registry.ReloadAsync(TestContext.Current.CancellationToken);

        RegistrySnapshot snapshot = host.Registry.Current;
        Assert.Equal(1, snapshot.Version);
        SkillEntry docx = Assert.Single(snapshot.Resolved.Skills);
        Assert.Equal(ItemState.Available, host.Registry.DisplayState(docx));
        Assert.DoesNotContain(snapshot.Checked.Findings, static finding => finding.Severity == Severity.Error);
    }

    /// <summary>The first complete read writes the <c>seen</c> baseline, so nothing is New.</summary>
    [Fact]
    public async Task FirstRead_WritesSeenBaseline_NothingNew()
    {
        using RegistryHost host = WithCatalog();

        await host.Registry.ReloadAsync(TestContext.Current.CancellationToken);

        Assert.Empty(host.Registry.Current.NewKeys);
        Assert.NotNull(host.Settings.Seen);
        Assert.Contains("skill:docx", host.Settings.Seen);
    }

    /// <summary>A row added after the baseline is New and is in the change's appeared keys; marking it seen clears it.</summary>
    [Fact]
    public async Task NewRow_IsNewUntilMarkedSeen()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = WithCatalog();
        await host.Registry.ReloadAsync(ct);
        List<RegistryChange> changes = [];
        host.Registry.Changed += changes.Add;
        AddSheets(host);

        await host.Registry.RebuildAsync(RebuildScope.All, ct);

        ResolvedRegistry resolved = host.Registry.Current.Resolved;
        string sheets = resolved.RowKey(resolved.Catalogs.Single(static catalog => catalog.Id == "sheets"));
        Assert.Contains(sheets, changes[^1].AppearedKeys); // contains-ok: membership; the set holds other keys
        Assert.Contains(sheets, host.Registry.Current.NewKeys); // contains-ok: membership; the set holds other keys

        await host.Registry.MarkSeenAsync([sheets], ct);

        Assert.DoesNotContain(sheets, host.Registry.Current.NewKeys);
    }

    /// <summary>A Skill's state reads both its check state and the New overlay by its <c>skill:</c> key: a Skill added after
    /// the baseline is New, Available once seen, and In use once an Agent holds it.</summary>
    [Fact]
    public async Task SkillDisplayState_NewThenAvailableThenInUse()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = WithCatalog();
        await host.Registry.ReloadAsync(ct);
        AddSheets(host);
        await host.Registry.RebuildAsync(RebuildScope.All, ct);
        SkillEntry xlsx = Skill(host, "xlsx");

        ItemState fresh = host.Registry.DisplayState(xlsx);
        await host.Registry.MarkSeenAsync(["skill:xlsx"], ct);
        ItemState seen = host.Registry.DisplayState(xlsx);
        host.Agent("Jane", ["xlsx"]);
        ItemState held = host.Registry.DisplayState(xlsx);

        Assert.Equal([ItemState.New, ItemState.Available, ItemState.InUse], [fresh, seen, held]);
    }

    /// <summary>An Agent holding the Skill makes it In use; the republish reuses the resolved registry.</summary>
    [Fact]
    public async Task Holders_RepublishedWithoutReread()
    {
        using RegistryHost host = WithCatalog();
        await host.Registry.ReloadAsync(TestContext.Current.CancellationToken);
        ResolvedRegistry resolved = host.Registry.Current.Resolved;

        host.Agent("Jane", ["docx"]);

        SkillEntry docx = Skill(host, "docx");
        Assert.Same(resolved, host.Registry.Current.Resolved);
        Assert.Equal(["Jane"], host.Registry.HolderNames(docx));
        Assert.Equal(ItemState.InUse, host.Registry.DisplayState(docx));
    }

    /// <summary>Availability: a built-in Skill is Present, a downloaded one Copyable, an empty path Not downloaded, anything else Unknown.</summary>
    [Fact]
    public async Task Of_MapsEveryCase()
    {
        using RegistryHost host = WithCatalog();
        host.SkillsMd("catalogs/documents.skillcatalog.json", host.Catalog("later", ["pdf"]));

        await host.Registry.ReloadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(SkillAvailability.Present, host.Registry.Of("team-building"));
        Assert.Equal(SkillAvailability.Copyable, host.Registry.Of("docx"));
        Assert.Equal(SkillAvailability.NotDownloaded, host.Registry.Of("pdf"));
        Assert.Equal(SkillAvailability.Unknown, host.Registry.Of("no-such-skill"));
    }

    /// <summary>CheckReady splits the Skills into the ready ones and the missing ones, each missing one naming its catalog.</summary>
    [Fact]
    public async Task CheckReady_NamesWhatIsMissing()
    {
        using RegistryHost host = WithCatalog();
        host.SkillsMd("catalogs/documents.skillcatalog.json", host.Catalog("later", ["pdf"]));
        await host.Registry.ReloadAsync(TestContext.Current.CancellationToken);

        SkillReadiness ready = host.Registry.CheckReady(["docx", "pdf", "absent", "team-building"]);

        Assert.Equal(["docx"], ready.Ready.Select(static skill => skill.Name));
        Assert.Equal([("pdf", "later"), ("absent", null)], ready.Missing.Select(static item => (item.Name, item.CatalogId)));
        Assert.False(ready.IsReady);
    }

    /// <summary>
    /// A burst of rebuild requests while one runs merges into at most one follow-up. The first publish is held open until
    /// every request is in, so the burst arrives while a rebuild runs however fast the machine is; without that, a quick
    /// first build finishes before the last request arrives and a second or third build starts (seen on a loaded CI runner).
    /// </summary>
    [Fact]
    public async Task Rebuild_BurstOfScopes_MergesIntoOneFollowUp()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = WithCatalog();
        using ManualResetEventSlim firstPublishReached = new(false);
        using ManualResetEventSlim burstIssued = new(false);
        int publishes = 0;
        host.Registry.Changed += _ =>
        {
            if (Interlocked.Increment(ref publishes) == 1)
            {
                firstPublishReached.Set();
                burstIssued.Wait(ct);
            }
        };

        Task first = host.Registry.RebuildAsync(new RebuildScope(false, ["f0"], []), ct);
        Assert.True(firstPublishReached.Wait(TimeSpan.FromSeconds(30), ct));
        List<Task> burst = [first, .. Enumerable.Range(1, 9).Select(i => host.Registry.RebuildAsync(new RebuildScope(false, [$"f{i}"], []), ct))];
        burstIssued.Set();
        await Task.WhenAll(burst);

        Assert.InRange(publishes, 1, 2);
    }

    /// <summary>Deleting SKILLS.md publishes R001 and no rows.</summary>
    [Fact]
    public async Task Rebuild_SkillsMdDeleted_PublishesR001AndNoRows()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = WithCatalog();
        await host.Registry.ReloadAsync(ct);

        File.Delete(host.Registry.RegistryPath);
        await host.Registry.RebuildAsync(RebuildScope.All, ct);

        Assert.Empty(host.Registry.Current.Resolved.Catalogs);
        Assert.Equal("R001", Assert.Single(host.Registry.Current.Checked.Findings, static finding => finding.Severity == Severity.Error).Code);
    }

    /// <summary>A subscriber that throws does not stop the others.</summary>
    [Fact]
    public async Task ThrowingSubscriber_OthersStillRun()
    {
        using RegistryHost host = WithCatalog();
        bool second = false;
        host.Registry.Changed += _ => throw new InvalidOperationException("boom");
        host.Registry.Changed += _ => second = true;

        await host.Registry.ReloadAsync(TestContext.Current.CancellationToken);

        Assert.True(second);
    }

    /// <summary>The app's context marks shipped Skills as built in and carries the configured computer name.</summary>
    [Fact]
    public void BuildCheckContext_BuiltInAndComputer()
    {
        using RegistryHost host = new("LAPTOP");

        CheckContext context = host.Registry.BuildCheckContext();

        Assert.Equal("LAPTOP", context.ComputerName);
        Assert.Contains(context.InstalledSkills, static skill => skill.Name == "team-building" && skill.BuiltIn);
        Assert.Contains("propose_sprint", context.AppToolNames);
        Assert.Contains(context.Roles, static role => role.Id == "dev");
    }

    /// <summary>A catalog file that fails to parse right after a write is not Broken; two seconds later it is read again.</summary>
    [Fact]
    public async Task HalfWrittenFile_RereadAfterGrace()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = WithCatalog();
        await host.Registry.ReloadAsync(ct);
        string path = Path.Combine(host.Dir, "catalogs", "documents.skillcatalog.json");
        File.WriteAllText(path, "{ \"schemaVersion\": 1, \"id\": \"docu");
        host.Clock.SetUtcNow(new DateTimeOffset(File.GetLastWriteTimeUtc(path)).AddMilliseconds(500));
        TaskCompletionSource reread = new(TaskCreationOptions.RunContinuationsAsynchronously);

        await host.Registry.RebuildAsync(new RebuildScope(false, [path], []), ct);
        Assert.Equal([path], host.Registry.Current.Resolved.Retry);
        Assert.Equal(ItemCheckState.NotDownloaded, host.Registry.Current.Checked.StateOf("row:catalog:0"));
        host.Registry.Changed += _ => reread.TrySetResult();
        host.Clock.Advance(TimeSpan.FromSeconds(3));
        await reread.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);

        Assert.Equal(ItemCheckState.Broken, host.Registry.Current.Checked.StateOf("row:catalog:0"));
    }
}
