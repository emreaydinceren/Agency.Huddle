using System.Globalization;
using Agency.Huddle.App.Feed;
using Microsoft.Data.Sqlite;

namespace Agency.Huddle.Tests.Feed;

/// <summary>Pins the scope stored beside every Feed item and the reads that filter by it (Feed scopes WP-1).</summary>
public sealed class FeedStoreScopeTests
{
    private static readonly DateTimeOffset T0 = FeedTestSupport.T0;

    /// <summary>An item posted with a scope comes back from a page carrying that scope, and so does the item returned by the insert.</summary>
    [Fact]
    public void Post_WithScope_PageReturnsItsScope()
    {
        using TempDataDir dir = new();
        FeedStore store = new(dir.Options());

        FeedItem inserted = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("GRO-1") with { Scope = "team:abc" });

        Assert.Equal("team:abc", inserted.Scope);
        Assert.Equal("team:abc", Assert.Single(store.Page(new FeedQuery(null, 10, null, null))).Scope);
    }

    /// <summary>A message with no scope stored is posted as global.</summary>
    [Fact]
    public void Post_DefaultScope_IsGlobal()
    {
        using TempDataDir dir = new();
        FeedStore store = new(dir.Options());

        _ = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("GRO-1"));

        Assert.Equal("global", Assert.Single(store.Page(new FeedQuery(null, 10, null, null))).Scope);
    }

    /// <summary>A query with no scope list reads every scope, as the global Feed does.</summary>
    [Fact]
    public void Page_NoScopes_ReturnsEveryScope()
    {
        using TempDataDir dir = new();
        FeedStore store = ThreeScopes(dir);

        IReadOnlyList<FeedItem> page = store.Page(new FeedQuery(null, 10, null, null));

        Assert.Equal(3, page.Count);
    }

    /// <summary>A query with a scope list reads only the items stored under those scopes.</summary>
    [Fact]
    public void Page_Scopes_ReturnsOnlyThoseScopes()
    {
        using TempDataDir dir = new();
        FeedStore store = ThreeScopes(dir);

        IReadOnlyList<FeedItem> page = store.Page(new FeedQuery(null, 10, null, null, Scopes: ["team:a", "project:p"]));

        Assert.Equal(["P-1", "A-1"], page.Select(static item => item.TargetKey));
    }

    /// <summary>An empty scope list reads nothing, and the statement stays valid SQL.</summary>
    [Fact]
    public void Page_EmptyScopes_ReturnsNothing()
    {
        using TempDataDir dir = new();
        FeedStore store = ThreeScopes(dir);

        IReadOnlyList<FeedItem> page = store.Page(new FeedQuery(null, 10, null, null, Scopes: []));

        Assert.Empty(page);
    }

    /// <summary>The Category counts cover only the scopes given.</summary>
    [Fact]
    public void Counts_Scopes_CountOnlyThoseScopes()
    {
        using TempDataDir dir = new();
        FeedStore store = ThreeScopes(dir);

        Assert.Equal(3, store.Counts(null, null).All);
        Assert.Equal(1, store.Counts(null, null, ["team:a"]).All);
        Assert.Equal(0, store.Counts(null, null, []).All);
    }

    /// <summary>
    /// With a Team and a scope list, a row written before scopes (no scope row) of that Team stays in the list, while a scoped row outside the list,
    /// and an unscoped row of another Team, do not.
    /// </summary>
    [Fact]
    public void Page_ScopesAndTeam_KeepsUnscopedRowOfThatTeam()
    {
        using TempDataDir dir = new();
        FeedStore store = new(dir.Options());
        _ = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("IN-1", "Growth") with { Scope = "team:g" });
        _ = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("OUT-1", "Growth") with { Scope = "team:other" });
        FeedItem oldGrowth = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("OLD-1", "Growth"));
        FeedItem oldSales = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("OLD-2", "Sales"));
        FeedTestSupport.Exec(dir.Path, string.Create(CultureInfo.InvariantCulture, $"DELETE FROM feed_event_scopes WHERE event_id IN ({oldGrowth.Id}, {oldSales.Id});"));

        IReadOnlyList<FeedItem> page = store.Page(new FeedQuery(null, 10, null, "Growth", Scopes: ["team:g"]));

        Assert.Equal(["OLD-1", "IN-1"], page.Select(static item => item.TargetKey));
    }

    /// <summary>A scoped item is found by its scope even when its payload Team differs from the Team filter: the Team test applies only to unscoped rows.</summary>
    [Fact]
    public void Page_ScopesAndTeam_ScopedRowOfOtherPayloadTeam_IsReturned()
    {
        using TempDataDir dir = new();
        FeedStore store = new(dir.Options());
        _ = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("X-1", "Sales") with { Scope = "team:g" });

        IReadOnlyList<FeedItem> page = store.Page(new FeedQuery(null, 10, null, "Growth", Scopes: ["team:g"]));

        Assert.Equal("X-1", Assert.Single(page).TargetKey);
    }

    /// <summary>Deleting expired items also deletes their scope rows and keeps the scope rows of the items that stay.</summary>
    [Fact]
    public void DeleteExpired_RemovesScopeRowsOfDeletedItems()
    {
        using TempDataDir dir = new();
        FeedStore store = new(dir.Options());
        _ = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("OLD-1") with { Scope = "team:a" }, T0);
        _ = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("NEW-1") with { Scope = "team:a" }, T0.AddDays(40));

        int deleted = store.DeleteExpired(null, T0.AddDays(30));

        Assert.Equal(1, deleted);
        Assert.Equal(1, ScopeRowCount(dir.Path));
    }

    /// <summary>A team.db made before scopes existed opens, gains the new table and reads its old rows as global.</summary>
    [Fact]
    public void PreExistingDatabase_WithoutScopesTable_ReadsOldRowsAsGlobal()
    {
        using TempDataDir dir = new();
        FeedTestSupport.Exec(dir.Path, """
            CREATE TABLE feed_events (
                id            INTEGER PRIMARY KEY AUTOINCREMENT,
                created_at    TEXT    NOT NULL,
                source_type   TEXT    NOT NULL,
                target_key    TEXT    NOT NULL,
                actor         TEXT    NOT NULL,
                notify        INTEGER NOT NULL DEFAULT 0,
                seen_at       TEXT,
                dismissed_at  TEXT,
                resolved_at   TEXT,
                payload       TEXT    NOT NULL
            );
            """);
        FeedTestSupport.InsertRaw(dir.Path, "task_created", "{}");

        string[] columnsBefore = ColumnNames(dir.Path);
        FeedStore store = new(dir.Options());

        Assert.Equal(columnsBefore, ColumnNames(dir.Path));
        FeedItem old = Assert.Single(store.Page(new FeedQuery(null, 10, null, null)));
        Assert.Equal("global", old.Scope);
        FeedItem fresh = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("NEW-1") with { Scope = "team:a" });
        Assert.Equal("team:a", fresh.Scope);
        Assert.Equal(1, ScopeRowCount(dir.Path));
    }

    private static string[] ColumnNames(string dataDir)
    {
        using SqliteConnection connection = new($"Data Source={Path.Combine(dataDir, "team.db")}");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM pragma_table_info('feed_events');";
        using SqliteDataReader reader = command.ExecuteReader();
        List<string> names = [];
        while (reader.Read())
        {
            names.Add(reader.GetString(0));
        }

        return [.. names];
    }

    private static int ScopeRowCount(string dataDir)
    {
        using SqliteConnection connection = new($"Data Source={Path.Combine(dataDir, "team.db")}");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM feed_event_scopes;";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static FeedStore ThreeScopes(TempDataDir dir)
    {
        FeedStore store = new(dir.Options());
        _ = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("G-1") with { Scope = "global" });
        _ = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("A-1") with { Scope = "team:a" });
        _ = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("P-1") with { Scope = "project:p" });
        return store;
    }
}
