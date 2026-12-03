using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace Agency.Huddle.App.Data;

/// <summary>
/// Stores which Personas the Human let use the account connectors (the claude.ai sign-in's mail, files
/// and calendar), keyed by Persona name, in its own <c>team.db</c> table. A row present means on, and its
/// value is the moment the Human switched it on; no row means off, so there is no stored "off"
/// (docs/Huddle.AgentConnectors-Specifications.md section 6.1). A new table rather than a column, for the
/// reason <see cref="PersonaWorkModeStore"/> records.
/// </summary>
/// <remarks>
/// <see cref="Agency.Huddle.App.Acp.PersonaStore.SetConnectors"/> is the only caller of
/// <see cref="Set"/> and <see cref="Remove"/>, and the Human's always-allow of a tool (<see cref="AddGrant"/>, <see cref="RemoveGrant"/>) goes
/// through <see cref="Agency.Huddle.App.Acp.PersonaStore"/> alone: an Agent must never be able to grant itself access. A second table,
/// <c>persona_connector_grants</c>, holds those tools per Persona; <see cref="Set"/> with <see langword="false"/> and <see cref="Remove"/>
/// delete them with the row, and <see cref="AddGrant"/> writes only while the row exists.
/// </remarks>
public sealed class PersonaConnectorsStore
{
    private static readonly PersonaOverrideSql Sql = new(
        Create: """
            CREATE TABLE IF NOT EXISTS persona_connectors (
                persona_name TEXT PRIMARY KEY COLLATE NOCASE,
                enabled_at   TEXT NOT NULL
            );
            """,
        Select: "SELECT enabled_at FROM persona_connectors WHERE persona_name = $name;",
        Upsert: """
            INSERT INTO persona_connectors(persona_name, enabled_at) VALUES($name, $value)
            ON CONFLICT(persona_name) DO UPDATE SET enabled_at = excluded.enabled_at;
            """,
        Delete: "DELETE FROM persona_connectors WHERE persona_name = $name;");

    private const string GrantsCreate = """
        CREATE TABLE IF NOT EXISTS persona_connector_grants (
            persona_name TEXT NOT NULL COLLATE NOCASE,
            server       TEXT NOT NULL,
            tool         TEXT NOT NULL,
            granted_at   TEXT NOT NULL,
            PRIMARY KEY (persona_name, server, tool)
        );
        """;

    private readonly PersonaOverrideTable table;
    private readonly string grantsConnection;
    private readonly TimeProvider timeProvider;

    /// <summary>Opens the store and creates its table when the database does not have it yet.</summary>
    /// <param name="options">The Team options, which name the data directory.</param>
    /// <param name="timeProvider">The clock that stamps <c>enabled_at</c>; defaults to the system clock.</param>
    public PersonaConnectorsStore(IOptions<TeamOptions> options, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        this.table = new PersonaOverrideTable(options.Value, Sql);
        this.grantsConnection = SqliteTable.Open(options.Value, GrantsCreate);
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Whether a Persona has a row, that is, whether the Human switched connectors on for it.</summary>
    /// <param name="personaName">The Persona's name, matched case-insensitively.</param>
    /// <returns><see langword="true"/> when on.</returns>
    public bool IsOn(string personaName) => this.table.Get(personaName) is not null;

    /// <summary>When the Human switched connectors on for a Persona, or <see langword="null"/> when they are off.</summary>
    /// <param name="personaName">The Persona's name, matched case-insensitively.</param>
    /// <returns>The moment, in UTC, or <see langword="null"/>.</returns>
    public DateTimeOffset? EnabledAt(string personaName)
    {
        string? stored = this.table.Get(personaName);
        return stored is not null && DateTimeOffset.TryParse(stored, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset at)
            ? at
            : null;
    }

    /// <summary>Switches connectors on, writing now as <c>enabled_at</c>, or off, deleting the row and the Persona's always-allowed tools.</summary>
    /// <param name="personaName">The Persona's name.</param>
    /// <param name="enabled"><see langword="true"/> to write the row, <see langword="false"/> to delete it.</param>
    public void Set(string personaName, bool enabled)
    {
        // Off: the switch row goes first, so a grant written meanwhile finds no row (AddGrant needs it) and is swept just after.
        // On: any stray grant goes before the row exists, so switching on always starts with none.
        if (enabled)
        {
            this.DeleteGrants(personaName);
            this.table.Set(personaName, this.timeProvider.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
            return;
        }

        this.table.Set(personaName, null);
        this.DeleteGrants(personaName);
    }

    /// <summary>Removes any row for a Persona, and its always-allowed tools, leaving the Persona off.</summary>
    /// <param name="personaName">The Persona's name.</param>
    public void Remove(string personaName)
    {
        this.table.Remove(personaName);
        this.DeleteGrants(personaName);
    }

    private void DeleteGrants(string personaName)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.grantsConnection);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM persona_connector_grants WHERE persona_name = $name;";
        command.Parameters.AddWithValue("$name", personaName);
        command.ExecuteNonQuery();
    }

    /// <summary>Records an always-allow for one tool. Written only while connectors are on for the Persona.</summary>
    /// <param name="personaName">The Persona's name.</param>
    /// <param name="server">The MCP server's name; empty when none was reported.</param>
    /// <param name="tool">The tool's name.</param>
    /// <returns><see langword="true"/> when a new grant was written.</returns>
    public bool AddGrant(string personaName, string server, string tool)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.grantsConnection);
        using SqliteCommand command = connection.CreateCommand();

        // One statement, so the switch cannot be turned off between the check and the write.
        command.CommandText = """
            INSERT OR IGNORE INTO persona_connector_grants(persona_name, server, tool, granted_at)
            SELECT $name, $server, $tool, $at
            WHERE EXISTS (SELECT 1 FROM persona_connectors WHERE persona_name = $name);
            """;
        command.Parameters.AddWithValue("$name", personaName);
        command.Parameters.AddWithValue("$server", server);
        command.Parameters.AddWithValue("$tool", tool);
        command.Parameters.AddWithValue("$at", this.timeProvider.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
        return command.ExecuteNonQuery() > 0;
    }

    /// <summary>Whether the Persona has an always-allow for exactly this tool.</summary>
    /// <param name="personaName">The Persona's name, matched case-insensitively.</param>
    /// <param name="server">The MCP server's name, matched exactly.</param>
    /// <param name="tool">The tool's name, matched exactly.</param>
    /// <returns><see langword="true"/> when granted.</returns>
    public bool IsGranted(string personaName, string server, string tool)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.grantsConnection);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT 1 FROM persona_connector_grants
            WHERE persona_name = $name AND server = $server AND tool = $tool
              AND EXISTS (SELECT 1 FROM persona_connectors WHERE persona_name = $name);
            """;
        command.Parameters.AddWithValue("$name", personaName);
        command.Parameters.AddWithValue("$server", server);
        command.Parameters.AddWithValue("$tool", tool);
        return command.ExecuteScalar() is not null;
    }

    /// <summary>Lists a Persona's always-allowed tools, oldest first.</summary>
    /// <param name="personaName">The Persona's name, matched case-insensitively.</param>
    /// <returns>The grants; empty when none.</returns>
    public IReadOnlyList<ConnectorToolGrant> Grants(string personaName)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.grantsConnection);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT server, tool, granted_at FROM persona_connector_grants
            WHERE persona_name = $name AND EXISTS (SELECT 1 FROM persona_connectors WHERE persona_name = $name)
            ORDER BY granted_at, tool;
            """;
        command.Parameters.AddWithValue("$name", personaName);
        using SqliteDataReader reader = command.ExecuteReader();
        List<ConnectorToolGrant> grants = [];
        while (reader.Read())
        {
            // A date that cannot be read still lists the grant (without one): it covers calls, so it must stay visible and removable.
            DateTimeOffset? at = DateTimeOffset.TryParse(reader.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset parsed) ? parsed : null;
            grants.Add(new ConnectorToolGrant(reader.GetString(0), reader.GetString(1), at));
        }

        return grants;
    }

    /// <summary>Removes one always-allow.</summary>
    /// <param name="personaName">The Persona's name.</param>
    /// <param name="server">The MCP server's name, matched exactly.</param>
    /// <param name="tool">The tool's name, matched exactly.</param>
    /// <returns><see langword="true"/> when a grant was removed.</returns>
    public bool RemoveGrant(string personaName, string server, string tool)
    {
        using SqliteConnection connection = SqliteTable.Connect(this.grantsConnection);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM persona_connector_grants WHERE persona_name = $name AND server = $server AND tool = $tool;";
        command.Parameters.AddWithValue("$name", personaName);
        command.Parameters.AddWithValue("$server", server);
        command.Parameters.AddWithValue("$tool", tool);
        return command.ExecuteNonQuery() > 0;
    }
}
