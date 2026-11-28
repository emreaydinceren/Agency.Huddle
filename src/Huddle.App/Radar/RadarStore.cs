using System.Globalization;
using System.Text;
using Agency.Huddle.App.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace Agency.Huddle.App.Radar;

/// <summary>
/// The radar's table in <c>team.db</c> (Feed spec §6.15). A singleton, synchronous like <c>FeedStore</c>, on plain
/// <c>Microsoft.Data.Sqlite</c>. Every write raises <see cref="RadarEvents.Changed"/> once it has committed.
/// </summary>
internal sealed class RadarStore
{
    private const string DdlCreate = """
        CREATE TABLE IF NOT EXISTS radar_items (
            id            INTEGER PRIMARY KEY AUTOINCREMENT,
            scope         TEXT    NOT NULL,
            team          TEXT,
            project       TEXT,
            title         TEXT    NOT NULL,
            detail        TEXT,
            due_on        TEXT,
            created_by    TEXT    NOT NULL,
            created_at    TEXT    NOT NULL,
            updated_by    TEXT,
            updated_at    TEXT,
            closed_at     TEXT,
            dismissed_at  TEXT
        );
        CREATE INDEX IF NOT EXISTS ix_radar_items_open ON radar_items(closed_at, dismissed_at, due_on);
        """;

    private const string Columns = "id, scope, team, project, title, detail, due_on, created_by, created_at, updated_by, updated_at, closed_at, dismissed_at";
    private const string DateFormat = "yyyy-MM-dd";

    private readonly string connectionString;
    private readonly RadarEvents events;
    private readonly TimeProvider clock;

    /// <summary>Opens the database and creates the table when it is missing.</summary>
    /// <param name="options">Supplies the data folder holding <c>team.db</c>.</param>
    /// <param name="events">Told after every write.</param>
    /// <param name="timeProvider">The clock that stamps writes and says what today is; defaults to <see cref="TimeProvider.System"/>.</param>
    public RadarStore(IOptions<TeamOptions> options, RadarEvents events, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(events);
        this.events = events;
        this.clock = timeProvider ?? TimeProvider.System;
        this.connectionString = SqliteTable.Open(options.Value, DdlCreate);
    }

    /// <summary>The Human's today, in local time: a dated item is on the radar until this day has passed.</summary>
    public DateOnly Today => DateOnly.FromDateTime(this.clock.GetLocalNow().DateTime);

    /// <summary>Puts a new item on the radar.</summary>
    /// <param name="scope">The Feed scope key.</param>
    /// <param name="team">The Team's name, or <see langword="null"/>.</param>
    /// <param name="project">The Project's name, or <see langword="null"/>.</param>
    /// <param name="title">The one line.</param>
    /// <param name="detail">More words, or <see langword="null"/>.</param>
    /// <param name="on">The day, or <see langword="null"/> for a heads-up.</param>
    /// <param name="actor">The Agent adding it.</param>
    /// <returns>The stored item.</returns>
    public RadarItem Add(string scope, string? team, string? project, string title, string? detail, DateOnly? on, string actor)
    {
        DateTimeOffset now = this.clock.GetUtcNow();
        using SqliteConnection connection = SqliteTable.Connect(this.connectionString);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO radar_items (scope, team, project, title, detail, due_on, created_by, created_at)
            VALUES ($scope, $team, $project, $title, $detail, $on, $actor, $at);
            SELECT last_insert_rowid();
            """;
        _ = command.Parameters.AddWithValue("$scope", scope);
        _ = command.Parameters.AddWithValue("$team", (object?)team ?? DBNull.Value);
        _ = command.Parameters.AddWithValue("$project", (object?)project ?? DBNull.Value);
        _ = command.Parameters.AddWithValue("$title", title);
        _ = command.Parameters.AddWithValue("$detail", (object?)detail ?? DBNull.Value);
        _ = command.Parameters.AddWithValue("$on", on is { } day ? FormatDate(day) : DBNull.Value);
        _ = command.Parameters.AddWithValue("$actor", actor);
        _ = command.Parameters.AddWithValue("$at", FormatTime(now));
        long id = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        this.events.RaiseChanged();
        return new RadarItem(id, scope, team, project, title, detail, on, actor, now, null, null, null, null);
    }

    /// <summary>Finds an item by id, closed and dismissed ones included.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The item, or <see langword="null"/> when there is none.</returns>
    public RadarItem? Find(long id)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.connectionString);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM radar_items WHERE id = CAST($id AS INTEGER);";
        _ = command.Parameters.AddWithValue("$id", Text(id));
        return ReadItems(command) is [var item] ? item : null;
    }

    /// <summary>
    /// Replaces an open item's title, detail and day. An update puts an item the Human dismissed back on the radar: something about it
    /// changed, so they should see it again.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <param name="title">The new title.</param>
    /// <param name="detail">The new detail, or <see langword="null"/> for none.</param>
    /// <param name="on">The new day, or <see langword="null"/> to make it a heads-up.</param>
    /// <param name="actor">The Agent changing it.</param>
    /// <returns>Whether an open item had that id.</returns>
    public bool Update(long id, string title, string? detail, DateOnly? on, string actor)
    {
        int changed = this.Execute(
            "UPDATE radar_items SET title = $title, detail = $detail, due_on = $on, updated_by = $actor, updated_at = $at, dismissed_at = NULL "
            + "WHERE id = CAST($id AS INTEGER) AND closed_at IS NULL;",
            ("$id", Text(id)),
            ("$title", title),
            ("$detail", (object?)detail ?? DBNull.Value),
            ("$on", on is { } day ? FormatDate(day) : DBNull.Value),
            ("$actor", actor),
            ("$at", FormatTime(this.clock.GetUtcNow())));
        return changed > 0;
    }

    /// <summary>Takes an open item off the radar for good: it is no longer true or no longer matters.</summary>
    /// <param name="id">The id.</param>
    /// <param name="actor">The Agent closing it.</param>
    /// <returns>Whether an open item had that id.</returns>
    public bool Close(long id, string actor) =>
        this.Execute(
            "UPDATE radar_items SET closed_at = $at, updated_by = $actor, updated_at = $at WHERE id = CAST($id AS INTEGER) AND closed_at IS NULL;",
            ("$id", Text(id)),
            ("$actor", actor),
            ("$at", FormatTime(this.clock.GetUtcNow()))) > 0;

    /// <summary>The Human's Dismiss: the item leaves the radar until an Agent changes it.</summary>
    /// <param name="id">The id.</param>
    /// <returns>Whether an undismissed item had that id.</returns>
    public bool Dismiss(long id) =>
        this.Execute(
            "UPDATE radar_items SET dismissed_at = $at WHERE id = CAST($id AS INTEGER) AND dismissed_at IS NULL;",
            ("$id", Text(id)),
            ("$at", FormatTime(this.clock.GetUtcNow()))) > 0;

    /// <summary>
    /// What is on the radar now: not closed, not dismissed, and either undated or dated today or later. Dated items come first, soonest
    /// first; heads-ups follow, newest first.
    /// </summary>
    /// <param name="scopes">The scope keys to read, or <see langword="null"/> for every scope; an empty list reads none.</param>
    /// <returns>The items.</returns>
    public IReadOnlyList<RadarItem> Open(IReadOnlyList<string>? scopes)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.connectionString);
        using SqliteCommand command = connection.CreateCommand();
        StringBuilder sql = new($"SELECT {Columns} FROM radar_items WHERE closed_at IS NULL AND dismissed_at IS NULL AND (due_on IS NULL OR due_on >= $today)");
        _ = command.Parameters.AddWithValue("$today", FormatDate(this.Today));
        if (scopes is not null)
        {
            _ = sql.Append(" AND ").Append(ScopeCondition(command, scopes));
        }

        _ = sql.Append(" ORDER BY due_on IS NULL, due_on, id DESC;");
        command.CommandText = sql.ToString();
        return ReadItems(command);
    }

    private static string ScopeCondition(SqliteCommand command, IReadOnlyList<string> scopes)
    {
        if (scopes.Count == 0)
        {
            return "0 = 1";
        }

        string[] names = new string[scopes.Count];
        for (int i = 0; i < scopes.Count; i++)
        {
            names[i] = string.Create(CultureInfo.InvariantCulture, $"$s{i}");
            _ = command.Parameters.AddWithValue(names[i], scopes[i]);
        }

        return $"scope IN ({string.Join(", ", names)})";
    }

    private int Execute(string sql, params (string Name, object Value)[] parameters)
    {
        int changed;
        using (SqliteConnection connection = SqliteTable.Connect(this.connectionString))
        {
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = sql;
            foreach ((string name, object value) in parameters)
            {
                _ = command.Parameters.AddWithValue(name, value);
            }

            changed = command.ExecuteNonQuery();
        }

        if (changed > 0)
        {
            this.events.RaiseChanged();
        }

        return changed;
    }

    private static List<RadarItem> ReadItems(SqliteCommand command)
    {
        List<RadarItem> items = [];
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            items.Add(new RadarItem(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : DateOnly.ParseExact(reader.GetString(6), DateFormat, CultureInfo.InvariantCulture),
                reader.GetString(7),
                ParseTime(reader.GetString(8)),
                reader.IsDBNull(9) ? null : reader.GetString(9),
                reader.IsDBNull(10) ? null : ParseTime(reader.GetString(10)),
                reader.IsDBNull(11) ? null : ParseTime(reader.GetString(11)),
                reader.IsDBNull(12) ? null : ParseTime(reader.GetString(12))));
        }

        return items;
    }

    private static string Text(long number) => number.ToString(CultureInfo.InvariantCulture);

    private static string FormatDate(DateOnly day) => day.ToString(DateFormat, CultureInfo.InvariantCulture);

    private static string FormatTime(DateTimeOffset time) => time.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseTime(string text) =>
        DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
