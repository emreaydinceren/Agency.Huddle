using System.Globalization;
using System.Text;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Goldfish;
using Agency.Huddle.App.Teams;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace Agency.Huddle.App.Feed;

/// <summary>
/// The Feed's table in <c>team.db</c> (spec 6.1) and its reads (spec 6.7). A singleton, synchronous like
/// <c>CadenceStateStore</c>, on plain <c>Microsoft.Data.Sqlite</c>. The write methods are internal and called
/// only by <see cref="FeedWriter"/>.
/// </summary>
internal sealed class FeedStore
{
    private const string DdlCreate = """
        CREATE TABLE IF NOT EXISTS feed_events (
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
        CREATE INDEX IF NOT EXISTS ix_feed_events_created_at ON feed_events(created_at);
        CREATE INDEX IF NOT EXISTS ix_feed_events_target     ON feed_events(target_key, source_type);
        CREATE INDEX IF NOT EXISTS ix_feed_events_open       ON feed_events(resolved_at, seen_at) WHERE notify = 1;
        CREATE TABLE IF NOT EXISTS feed_state (
            key    TEXT PRIMARY KEY,
            value  TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS feed_event_scopes (
            event_id  INTEGER PRIMARY KEY,
            scope     TEXT    NOT NULL
        );
        CREATE INDEX IF NOT EXISTS ix_feed_event_scopes_scope ON feed_event_scopes(scope, event_id);
        """;

    private const string Columns = "id, created_at, source_type, target_key, actor, notify, seen_at, dismissed_at, resolved_at, payload, "
        + "COALESCE((SELECT scope FROM feed_event_scopes s WHERE s.event_id = feed_events.id), 'global')";
    private const string TabSeenKey = "tab_seen_up_to";
    private const string TeamExpression = "(CASE WHEN json_valid(payload) THEN json_extract(payload, '$.data.team') END)";

    private readonly string connectionString;
    private readonly ITeamRenames? renames;

    /// <summary>Opens the database and creates the tables when they are missing.</summary>
    /// <param name="options">Supplies the data folder holding <c>team.db</c>.</param>
    /// <param name="renames">The rename journal, so a Team filter also finds rows recorded under an earlier name.</param>
    public FeedStore(IOptions<TeamOptions> options, ITeamRenames? renames = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        this.renames = renames;
        this.connectionString = SqliteTable.Open(options.Value, DdlCreate);
    }

    /// <summary>One page of the Feed, newest first. Keyset by id, so live inserts never shift a page.</summary>
    /// <param name="query">Which page and which filters.</param>
    /// <returns>The items, newest first.</returns>
    public IReadOnlyList<FeedItem> Page(FeedQuery query)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.connectionString);
        using SqliteCommand command = connection.CreateCommand();
        StringBuilder sql = new($"SELECT {Columns} FROM feed_events WHERE 1 = 1");
        if (query.BeforeId is { } before)
        {
            _ = sql.Append(" AND id < CAST($before AS INTEGER)");
            _ = command.Parameters.AddWithValue("$before", Text(before));
        }

        this.AppendActorAndTeam(sql, command, query.Agent, query.Team, query.Scopes);
        _ = sql.Append(" AND ").Append(CategoryCondition(query.Category, command));
        if (query.ExcludeDismissed)
        {
            _ = sql.Append(" AND dismissed_at IS NULL");
        }

        _ = sql.Append(" ORDER BY id DESC LIMIT CAST($limit AS INTEGER)");
        _ = command.Parameters.AddWithValue("$limit", Text(query.Limit));
        command.CommandText = sql.ToString();
        return ReadItems(command);
    }

    /// <summary>The Notifications for the panel: notify, not dismissed, newest first.</summary>
    /// <param name="limit">The most to return.</param>
    /// <returns>The Notifications.</returns>
    public IReadOnlyList<FeedItem> Notifications(int limit)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.connectionString);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM feed_events WHERE notify = 1 AND dismissed_at IS NULL ORDER BY id DESC LIMIT CAST($limit AS INTEGER);";
        _ = command.Parameters.AddWithValue("$limit", Text(limit));
        return ReadItems(command);
    }

    /// <summary>Notify, unseen, undismissed, unresolved: the number on the Notifications button.</summary>
    /// <returns>The count.</returns>
    public int UnseenCount()
    {
        using SqliteConnection connection = SqliteTable.Connect(this.connectionString);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM feed_events WHERE notify = 1 AND seen_at IS NULL AND dismissed_at IS NULL AND resolved_at IS NULL;";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    /// <summary>Unresolved Notifications of one type, for the startup reconcilers (spec 6.10).</summary>
    /// <param name="type">The source type.</param>
    /// <returns>The unresolved Notifications, newest first.</returns>
    public IReadOnlyList<FeedItem> Unresolved(FeedSourceType type)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.connectionString);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM feed_events WHERE notify = 1 AND resolved_at IS NULL AND source_type = $type ORDER BY id DESC;";
        _ = command.Parameters.AddWithValue("$type", FeedSourceTypes.ToWire(type));
        return ReadItems(command);
    }

    /// <summary>Up to <paramref name="limit"/> items about the item's target or the extra targets, newest first, the item itself included (spec 6.13).</summary>
    /// <param name="item">The item whose neighbours are wanted.</param>
    /// <param name="extraTargets">More target keys to include (its origin Room, the files it links).</param>
    /// <param name="limit">The most to return.</param>
    /// <returns>The related items.</returns>
    public IReadOnlyList<FeedItem> Related(FeedItem item, IReadOnlyList<string> extraTargets, int limit)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.connectionString);
        using SqliteCommand command = connection.CreateCommand();
        List<string> targets = [item.TargetKey, .. extraTargets];
        string[] names = [.. targets.Select(static (_, index) => "$t" + index.ToString(CultureInfo.InvariantCulture))];
        for (int i = 0; i < targets.Count; i++)
        {
            _ = command.Parameters.AddWithValue(names[i], targets[i]);
        }

        _ = command.Parameters.AddWithValue("$limit", Text(limit));
        StringBuilder sql = new("SELECT ");
        _ = sql.Append(Columns).Append(" FROM feed_events WHERE target_key IN (").AppendJoin(", ", names).Append(") ORDER BY id DESC LIMIT CAST($limit AS INTEGER);");
        command.CommandText = sql.ToString();
        return ReadItems(command);
    }

    /// <summary>The seen mark of one Feed view (<c>feed_state</c>), or 0 before the first view.</summary>
    /// <param name="scope">The view's scope key, or <see langword="null"/> for the global Feed.</param>
    /// <returns>The highest Feed item id that view has shown.</returns>
    public long TabSeenUpTo(string? scope = null)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.connectionString);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM feed_state WHERE key = $key;";
        _ = command.Parameters.AddWithValue("$key", TabTableKey(scope));
        return command.ExecuteScalar() is string text && long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) ? id : 0;
    }

    /// <summary>The number on each Category segment under the Agent and Team filters, in one query.</summary>
    /// <param name="agent">Only items by this actor, or <see langword="null"/>.</param>
    /// <param name="team">Only items about this Team, or <see langword="null"/>.</param>
    /// <param name="scopes">Only items stored under one of these scope keys, or <see langword="null"/> for every scope.</param>
    /// <returns>The seven counts.</returns>
    public FeedCounts Counts(string? agent, string? team, IReadOnlyList<string>? scopes = null)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.connectionString);
        using SqliteCommand command = connection.CreateCommand();
        StringBuilder sql = new("SELECT ");
        for (int i = 0; i < FeedCategories.Order.Count; i++)
        {
            // A dismissed item counts only in Needs you, where an ask the Human dismissed keeps waiting until it is settled.
            FeedCategory category = FeedCategories.Order[i];
            string dismissed = category == FeedCategory.NeedsYou ? string.Empty : " AND dismissed_at IS NULL";
            _ = sql.Append(i == 0 ? string.Empty : ", ")
                .Append("COALESCE(SUM(CASE WHEN ").Append(CategoryCondition(category, command)).Append(dismissed).Append(" THEN 1 ELSE 0 END), 0)");
        }

        _ = sql.Append(" FROM feed_events WHERE 1 = 1");
        this.AppendActorAndTeam(sql, command, agent, team, scopes);
        command.CommandText = sql.ToString();

        using SqliteDataReader reader = command.ExecuteReader();
        _ = reader.Read();
        return new FeedCounts(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5), reader.GetInt32(6), reader.GetInt32(7), reader.GetInt32(8), reader.GetInt32(9));
    }

    /// <summary>Applies a batch of commands in order, in one transaction. Called only by <see cref="FeedWriter"/>.</summary>
    /// <param name="commands">The commands, in queue order.</param>
    /// <returns>The inserted rows, and whether an update touched a row.</returns>
    internal FeedApplyResult Apply(IReadOnlyList<FeedCommand> commands)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.connectionString);
        using SqliteTransaction transaction = connection.BeginTransaction();
        List<FeedItem> added = [];
        bool changed = false;
        foreach (FeedCommand command in commands)
        {
            if (command is PostCommand post)
            {
                added.Add(Insert(connection, transaction, post));
            }
            else
            {
                changed |= Update(connection, transaction, command) > 0;
            }
        }

        transaction.Commit();
        return new FeedApplyResult(added, changed);
    }

    /// <summary>Deletes what the retention windows have expired, in its own transaction. Called only by <see cref="FeedWriter"/>.</summary>
    /// <param name="dismissedCutoff">Dismissed Notifications dismissed before this go; <see langword="null"/> keeps them all.</param>
    /// <param name="activityCutoff">Activity items created before this go; <see langword="null"/> keeps them all.</param>
    /// <returns>How many rows were deleted.</returns>
    internal int DeleteExpired(DateTimeOffset? dismissedCutoff, DateTimeOffset? activityCutoff)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.connectionString);
        using SqliteTransaction transaction = connection.BeginTransaction();
        int deleted = 0;
        if (dismissedCutoff is { } dismissed)
        {
            deleted += Run(connection, transaction, "DELETE FROM feed_events WHERE notify = 1 AND resolved_at IS NOT NULL AND dismissed_at IS NOT NULL AND dismissed_at < $cutoff;", ("$cutoff", FormatTime(dismissed)));
        }

        if (activityCutoff is { } activity)
        {
            deleted += Run(connection, transaction, "DELETE FROM feed_events WHERE notify = 0 AND created_at < $cutoff;", ("$cutoff", FormatTime(activity)));
        }

        _ = Run(connection, transaction, "DELETE FROM feed_event_scopes WHERE event_id NOT IN (SELECT id FROM feed_events);");
        transaction.Commit();
        return deleted;
    }

    private static FeedItem Insert(SqliteConnection connection, SqliteTransaction transaction, PostCommand post)
    {
        FeedMessage message = post.Message;
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO feed_events(created_at, source_type, target_key, actor, notify, payload)
            VALUES($at, $type, $target, $actor, CAST($notify AS INTEGER), $payload)
            RETURNING id;
            """;
        _ = command.Parameters.AddWithValue("$at", FormatTime(post.At));
        _ = command.Parameters.AddWithValue("$type", FeedSourceTypes.ToWire(message.SourceType));
        _ = command.Parameters.AddWithValue("$target", message.TargetKey);
        _ = command.Parameters.AddWithValue("$actor", message.Actor.Name);
        _ = command.Parameters.AddWithValue("$notify", message.Notify ? "1" : "0");
        _ = command.Parameters.AddWithValue("$payload", FeedPayloads.Serialize(message.Actor.Kind, message.Payload));
        long id = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        _ = Run(connection, transaction, "INSERT INTO feed_event_scopes(event_id, scope) VALUES(CAST($id AS INTEGER), $scope);", ("$id", Text(id)), ("$scope", message.Scope));
        return new FeedItem(id, post.At.ToUniversalTime(), message.SourceType, message.TargetKey, message.Actor, message.Notify, null, null, null, message.Payload, message.Scope);
    }

    private static int Update(SqliteConnection connection, SqliteTransaction transaction, FeedCommand command) => command switch
    {
        ResolveCommand resolve => Run(
            connection,
            transaction,
            "UPDATE feed_events SET resolved_at = $at WHERE target_key = $key AND source_type = $type AND notify = 1 AND resolved_at IS NULL;",
            ("$at", FormatTime(resolve.At)),
            ("$key", resolve.TargetKey),
            ("$type", FeedSourceTypes.ToWire(resolve.Type))),
        MarkSeenCommand seen => Run(
            connection,
            transaction,
            "UPDATE feed_events SET seen_at = $at WHERE id <= CAST($upTo AS INTEGER) AND notify = 1 AND seen_at IS NULL;",
            ("$at", FormatTime(seen.At)),
            ("$upTo", Text(seen.UpToId))),
        DismissCommand dismiss => Dismiss(connection, transaction, dismiss),
        MarkTabSeenCommand tab => MarkTabSeen(connection, transaction, tab),
        _ => 0,
    };

    /// <summary>
    /// Dismisses one item, which takes it out of every list but Needs you. A notice ends with the dismissal, so its <c>resolved_at</c> is
    /// set too (an earlier one stays); an ask stays unresolved and keeps waiting in Needs you; an Activity item only gets its <c>dismissed_at</c>.
    /// </summary>
    private static int Dismiss(SqliteConnection connection, SqliteTransaction transaction, DismissCommand dismiss)
    {
        IReadOnlyList<FeedSourceType> notices = FeedSourceTypes.Notices();
        List<(string Name, object Value)> parameters = [("$at", FormatTime(dismiss.At)), ("$id", Text(dismiss.Id))];
        List<string> names = [];
        for (int index = 0; index < notices.Count; index++)
        {
            string name = "$notice" + index.ToString(CultureInfo.InvariantCulture);
            names.Add(name);
            parameters.Add((name, FeedSourceTypes.ToWire(notices[index])));
        }

        string sql = "UPDATE feed_events SET dismissed_at = $at, "
            + "resolved_at = CASE WHEN source_type IN (" + string.Join(", ", names) + ") THEN COALESCE(resolved_at, $at) ELSE resolved_at END "
            + "WHERE id = CAST($id AS INTEGER) AND dismissed_at IS NULL;";
        return Run(connection, transaction, sql, [.. parameters]);
    }

    private static int MarkTabSeen(SqliteConnection connection, SqliteTransaction transaction, MarkTabSeenCommand tab)
    {
        _ = Run(
            connection,
            transaction,
            """
            INSERT INTO feed_state(key, value) VALUES($key, $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value
            WHERE CAST(excluded.value AS INTEGER) > CAST(feed_state.value AS INTEGER);
            """,
            ("$key", TabTableKey(tab.Scope)),
            ("$value", Text(tab.UpToId)));

        // The Tab's own mark is not a change to any item, so it raises no ItemsChanged.
        return 0;
    }

    /// <summary>The <c>feed_state</c> key of a view's seen mark: the old global key for no scope or <c>global</c>, otherwise the key with the scope appended.</summary>
    /// <param name="scope">The view's scope key, or <see langword="null"/> for the global Feed.</param>
    /// <returns>The key the mark is stored under.</returns>
    private static string TabTableKey(string? scope) =>
        scope is null || string.Equals(scope, NeedsYouCaps.GlobalKey, StringComparison.OrdinalIgnoreCase) ? TabSeenKey : TabSeenKey + ":" + scope;

    private static int Run(SqliteConnection connection, SqliteTransaction transaction, string sql, params (string Name, object Value)[] parameters)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach ((string name, object value) in parameters)
        {
            _ = command.Parameters.AddWithValue(name, value);
        }

        return command.ExecuteNonQuery();
    }

    private void AppendActorAndTeam(StringBuilder sql, SqliteCommand command, string? agent, string? team, IReadOnlyList<string>? scopes)
    {
        if (agent is not null)
        {
            // A goldfish's rows carry the stamped name; both are the one Agent's.
            _ = sql.Append(" AND (actor = $agent COLLATE NOCASE OR actor = $stamped COLLATE NOCASE)");
            _ = command.Parameters.AddWithValue("$agent", agent);
            _ = command.Parameters.AddWithValue("$stamped", GoldfishStamp.Apply(agent));
        }

        if (scopes is null)
        {
            if (team is not null)
            {
                _ = sql.Append(" AND ").Append(this.TeamCondition(command, team));
            }

            return;
        }

        // With scopes the payload Team test only rescues rows written before scopes existed (no scope row), for the rest of their 30 days.
        _ = sql.Append(" AND (").Append(ScopeCondition(command, scopes));
        if (team is not null)
        {
            _ = sql.Append(" OR (id NOT IN (SELECT event_id FROM feed_event_scopes) AND ").Append(this.TeamCondition(command, team)).Append(')');
        }

        _ = sql.Append(')');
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

        return $"id IN (SELECT event_id FROM feed_event_scopes WHERE scope IN ({string.Join(", ", names)}))";
    }

    private string TeamCondition(SqliteCommand command, string team)
    {
        List<string> names = [team];
        if (this.renames is not null)
        {
            string current = this.renames.Resolve(team);
            names.Add(current);
            names.AddRange(this.renames.EarlierNames(current));
        }

        string[] distinct = [.. names.Distinct(StringComparer.OrdinalIgnoreCase)];
        StringBuilder condition = new("(");
        for (int i = 0; i < distinct.Length; i++)
        {
            string parameter = string.Create(CultureInfo.InvariantCulture, $"$team{i}");
            _ = condition.Append(i == 0 ? string.Empty : " OR ").Append(TeamExpression).Append(" = ").Append(parameter).Append(" COLLATE NOCASE");
            _ = command.Parameters.AddWithValue(parameter, distinct[i]);
        }

        return condition.Append(')').ToString();
    }

    private static string CategoryCondition(FeedCategory category, SqliteCommand command)
    {
        if (category == FeedCategory.All)
        {
            return "1 = 1";
        }

        if (category == FeedCategory.NeedsYou)
        {
            return "(notify = 1 AND resolved_at IS NULL)";
        }

        IReadOnlyList<FeedSourceType> types = FeedCategories.SourceTypes(category);
        if (types.Count == 0)
        {
            // A segment no type maps to yet (Worth knowing): "IN ()" is a SQL error, and nothing belongs in it.
            return "0 = 1";
        }

        string[] names = new string[types.Count];
        for (int i = 0; i < types.Count; i++)
        {
            names[i] = string.Create(CultureInfo.InvariantCulture, $"$c{(int)category}_{i}");
            _ = command.Parameters.AddWithValue(names[i], FeedSourceTypes.ToWire(types[i]));
        }

        return $"source_type IN ({string.Join(", ", names)})";
    }

    private static List<FeedItem> ReadItems(SqliteCommand command)
    {
        List<FeedItem> items = [];
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            items.Add(ReadItem(reader));
        }

        return items;
    }

    private static FeedItem ReadItem(SqliteDataReader reader)
    {
        FeedSourceType? sourceType = FeedSourceTypes.TryParse(reader.GetString(2), out FeedSourceType parsed) ? parsed : null;
        string actorName = reader.GetString(4);
        FeedEnvelope envelope = FeedPayloads.Read(reader.GetString(9), sourceType);
        FeedActorKind kind = envelope.ActorKind ?? (string.Equals(actorName, FeedActor.Huddle.Name, StringComparison.Ordinal) ? FeedActorKind.Huddle : FeedActorKind.Agent);
        return new FeedItem(
            reader.GetInt64(0),
            ParseTime(reader.GetString(1)),
            sourceType,
            reader.GetString(3),
            new FeedActor(kind, actorName),
            reader.GetInt32(5) != 0,
            reader.IsDBNull(6) ? null : ParseTime(reader.GetString(6)),
            reader.IsDBNull(7) ? null : ParseTime(reader.GetString(7)),
            reader.IsDBNull(8) ? null : ParseTime(reader.GetString(8)),
            envelope.Payload,
            reader.GetString(10));
    }

    /// <summary>A number as text. Bound as text and read back with <c>CAST(... AS INTEGER)</c>, which boxes nothing.</summary>
    private static string Text(long number) => number.ToString(CultureInfo.InvariantCulture);

    private static string FormatTime(DateTimeOffset time) => time.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseTime(string text) =>
        DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
