using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Agents;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Feed;
using Agency.Huddle.Tests.Factories;
using Agency.Huddle.Tests.Feed;

namespace Agency.Huddle.Tests.Acp;

/// <summary>
/// Pins the account-connectors store and its one writer, <c>PersonaStore.SetConnectors</c>
/// (docs/Huddle.AgentConnectors-Specifications.md T-1, T-7, T-11, T-16): off by default, a row means on, only <c>SetConnectors</c> writes
/// it, and it goes when the Agent is removed or renamed.
/// </summary>
public sealed class PersonaConnectorsTests
{
    private static readonly DateTimeOffset Noon = new(2026, 11, 6, 12, 0, 0, TimeSpan.Zero);

    /// <summary>With no row, a Persona reads as off and has no date.</summary>
    [Fact]
    public void Store_NoRow_ReadsOff()
    {
        using TempDataDir dir = new();
        PersonaConnectorsStore store = new(dir.Options());

        Assert.False(store.IsOn("nova"));
        Assert.Null(store.EnabledAt("nova"));
    }

    /// <summary>Switching on writes the moment from the clock, and switching off deletes the row.</summary>
    [Fact]
    public void Store_SetOnThenOff_WritesEnabledAtThenDeletes()
    {
        using TempDataDir dir = new();
        FakeTimeProvider clock = new(Noon);
        PersonaConnectorsStore store = new(dir.Options(), clock);

        store.Set("nova", true);

        Assert.True(store.IsOn("nova"));
        Assert.Equal(Noon, store.EnabledAt("nova"));

        store.Set("nova", false);

        Assert.False(store.IsOn("nova"));
        Assert.Null(store.EnabledAt("nova"));
    }

    /// <summary>Names match without regard to case, so a renamed-by-case Agent keeps one row.</summary>
    [Fact]
    public void Store_KeysAreCaseInsensitive()
    {
        using TempDataDir dir = new();
        PersonaConnectorsStore store = new(dir.Options());

        store.Set("Nova", true);

        Assert.True(store.IsOn("NOVA"));
    }

    /// <summary>A database from before this feature has no table; opening the store creates it.</summary>
    [Fact]
    public void Store_DatabaseWithoutTheTable_GetsOne()
    {
        using TempDataDir dir = new();
        _ = dir.CreateDirectory();

        PersonaConnectorsStore store = new(dir.Options());
        store.Set("nova", true);

        using SqliteConnection connection = new($"Data Source={Path.Combine(dir.Options().Value.DataDir, "team.db")};Pooling=False");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM persona_connectors;";
        Assert.Equal(1L, command.ExecuteScalar());
    }

    /// <summary>A new Agent is off, and <c>SetConnectors</c> raises <c>PersonasChanged</c> once so the host restarts.</summary>
    [Fact]
    public void SetConnectors_Flip_RaisesPersonasChangedOnceAndReadsOn()
    {
        using TempDataDir dir = new();
        using PersonaStore store = dir.CreatePersonaStore();
        _ = store.Add(TestPersonas.Identity("nova"), "You are Nova.");
        Assert.False(store.Get("nova")?.Connectors);
        int raised = 0;
        store.PersonasChanged += () => raised++;

        store.SetConnectors("nova", true);

        Assert.Equal(1, raised);
        Assert.True(store.Get("nova")?.Connectors);
        Assert.NotNull(store.ConnectorsEnabledAt("nova"));
    }

    /// <summary><c>Update</c>, which every caller except the card passes the Agent's own values to, neither reads nor clears the row.</summary>
    [Fact]
    public void Update_LeavesTheConnectorsRowAlone()
    {
        using TempDataDir dir = new();
        using PersonaStore store = dir.CreatePersonaStore();
        Persona added = store.Add(TestPersonas.Identity("nova"), "You are Nova.");
        store.SetConnectors("nova", true);

        _ = store.Update("nova", added.Text, model: null, effort: null, workMode: null);

        Assert.True(store.Get("nova")?.Connectors);
    }

    /// <summary>Removing an Agent deletes its row, so an Agent created later with the same name starts off.</summary>
    [Fact]
    public void Remove_DeletesTheRow_AndARecreatedAgentIsOff()
    {
        using TempDataDir dir = new();
        using PersonaStore store = dir.CreatePersonaStore();
        _ = store.Add(TestPersonas.Identity("nova"), "You are Nova.");
        store.SetConnectors("nova", true);

        store.Remove("nova");
        _ = store.Add(TestPersonas.Identity("nova"), "You are Nova.");

        Assert.False(store.Get("nova")?.Connectors);
    }

    /// <summary>F5: a stale row under a name (left by a file deleted outside Remove) does not make a new Agent of that name start on.</summary>
    [Fact]
    public void Add_ClearsAStaleRow()
    {
        using TempDataDir dir = new();
        using PersonaStore store = dir.CreatePersonaStore();
        new PersonaConnectorsStore(dir.Options()).Set("nova", true);

        _ = store.Add(TestPersonas.Identity("nova"), "You are Nova.");

        Assert.False(store.Get("nova")?.Connectors);
        Assert.False(new PersonaConnectorsStore(dir.Options()).IsOn("nova"));
    }

    /// <summary>F5: a stale row under the name an Agent is renamed to is cleared, so the renamed Agent starts off.</summary>
    [Fact]
    public void Update_RenameTarget_ClearsAStaleRow()
    {
        using TempDataDir dir = new();
        using PersonaStore store = dir.CreatePersonaStore();
        Persona added = store.Add(TestPersonas.Identity("nova"), "You are Nova.");
        new PersonaConnectorsStore(dir.Options()).Set("nova2", true);
        string renamed = added.Text.Replace("name: 'nova'", "name: 'nova2'", StringComparison.Ordinal);

        _ = store.Update("nova", renamed, model: null, effort: null, workMode: null);

        Assert.False(store.Get("nova2")?.Connectors);
        Assert.False(new PersonaConnectorsStore(dir.Options()).IsOn("nova2"));
    }

    /// <summary>F5: a Persona file that disappears and is seen by a rescan takes its row with it, so a re-created Agent starts off.</summary>
    [Fact]
    public void Rescan_FileGone_DropsTheRow()
    {
        using TempDataDir dir = new();
        using PersonaStore store = dir.CreatePersonaStore();
        _ = store.Add(TestPersonas.Identity("nova"), "You are Nova.");
        store.SetConnectors("nova", true);
        string path = Assert.Single(store.Entries).Path;

        File.Delete(path);
        store.RescanNow();

        Assert.False(new PersonaConnectorsStore(dir.Options()).IsOn("nova"));
    }

    /// <summary>A rename drops access: the old row goes and nothing is written for the new name (OQ-4).</summary>
    [Fact]
    public void Update_Rename_DropsTheRow()
    {
        using TempDataDir dir = new();
        using PersonaStore store = dir.CreatePersonaStore();
        Persona added = store.Add(TestPersonas.Identity("nova"), "You are Nova.");
        store.SetConnectors("nova", true);
        string renamed = added.Text.Replace("name: 'nova'", "name: 'nova2'", StringComparison.Ordinal);
        Assert.NotEqual(added.Text, renamed);

        _ = store.Update("nova", renamed, model: null, effort: null, workMode: null);

        Assert.False(store.Get("nova2")?.Connectors);
        Assert.False(new PersonaConnectorsStore(dir.Options()).IsOn("nova"));
    }

    /// <summary>Resetting the Chief of Staff to its default clears the connectors row, so it returns to off (spec section 5).</summary>
    [Fact]
    public void BuiltinAgentReset_ClearsTheConnectorsRow()
    {
        using TempDataDir dir = new();
        using PersonaStore store = dir.CreatePersonaStore();
        _ = store.Add(TestPersonas.Identity("Chief"), "You are the Chief.");
        store.SetConnectors("Chief", true);

        _ = new BuiltinAgentReset(store).ResetToDefault("Chief");

        Assert.False(store.Get("Chief")?.Connectors);
    }

    /// <summary>A frontmatter key <c>connectors: true</c> in an Agent's file grants nothing (T-11).</summary>
    [Fact]
    public void Frontmatter_ConnectorsKey_IsIgnored()
    {
        using TempDataDir dir = new();
        using PersonaStore store = dir.CreatePersonaStore();
        Persona added = store.Add(TestPersonas.Identity("nova"), "You are Nova.");
        int firstBreak = added.Text.IndexOf('\n', StringComparison.Ordinal);
        string forged = added.Text[..(firstBreak + 1)] + "connectors: true\n" + added.Text[(firstBreak + 1)..];
        File.WriteAllText(store.PathFor("nova"), forged);

        store.RescanNow();

        Assert.NotNull(store.Get("nova"));
        Assert.False(store.Get("nova")?.Connectors);
    }

    /// <summary>Turning on records one Feed item; the same value again records none (T-16).</summary>
    [Fact]
    public void SetConnectors_PublishesOneFeedItem_AndTheSameValueAgainNone()
    {
        using TempDataDir dir = new();
        RecordingFeedPublisher feed = new();
        using PersonaStore store = dir.Options().CreatePersonaStore(feed);
        _ = store.Add(TestPersonas.Identity("nova"), "You are Nova.");

        store.SetConnectors("nova", true);
        store.SetConnectors("nova", true);

        FeedMessage message = Assert.Single(feed.Posts);
        Assert.Equal(FeedSourceType.AgentConnectorsChanged, message.SourceType);
        Assert.Equal(new AgentConnectorsPayload("nova", true), message.Payload);
        Assert.False(message.Notify);
    }

    /// <summary>Turning off records a second item, with <c>On</c> false, because a deleted row has no date to show it.</summary>
    [Fact]
    public void SetConnectors_TurnOff_PublishesAnOffItem()
    {
        using TempDataDir dir = new();
        RecordingFeedPublisher feed = new();
        using PersonaStore store = dir.Options().CreatePersonaStore(feed);
        _ = store.Add(TestPersonas.Identity("nova"), "You are Nova.");

        store.SetConnectors("nova", true);
        store.SetConnectors("nova", false);

        Assert.Equal(2, feed.Posts.Count);
        Assert.Equal(new AgentConnectorsPayload("nova", false), feed.Posts[1].Payload);
    }

    private const string Server = "claude_ai_Mail";

    private const string Tool = "mcp__claude_ai_Mail__read_message";

    /// <summary>An always-allow is kept: a second store over the same database still reads it, with the moment from the clock.</summary>
    [Fact]
    public void Grants_PersistAcrossStoreInstances()
    {
        using TempDataDir dir = new();
        FakeTimeProvider clock = new(Noon);
        PersonaConnectorsStore first = new(dir.Options(), clock);
        first.Set("nova", true);

        Assert.True(first.AddGrant("nova", Server, Tool));

        PersonaConnectorsStore second = new(dir.Options());
        Assert.True(second.IsGranted("nova", Server, Tool));
        Assert.Equal(new ConnectorToolGrant(Server, Tool, Noon), Assert.Single(second.Grants("nova")));
    }

    /// <summary>With connectors off, an always-allow is not written, so a grant never outlives the switch.</summary>
    [Fact]
    public void Grants_ConnectorsOff_AreNotWritten()
    {
        using TempDataDir dir = new();
        PersonaConnectorsStore store = new(dir.Options());

        Assert.False(store.AddGrant("nova", Server, Tool));

        Assert.False(store.IsGranted("nova", Server, Tool));
        Assert.Empty(store.Grants("nova"));
    }

    /// <summary>A grant covers one Agent and one exact tool: another tool, another server, another case and another Agent are not covered; the Agent's name ignores case.</summary>
    [Fact]
    public void Grants_AreExactToToolServerAndAgent()
    {
        using TempDataDir dir = new();
        PersonaConnectorsStore store = new(dir.Options());
        store.Set("Nova", true);
        store.Set("Ivy", true);
        _ = store.AddGrant("Nova", Server, Tool);

        Assert.True(store.IsGranted("NOVA", Server, Tool));
        Assert.False(store.IsGranted("Nova", Server, "mcp__claude_ai_Mail__send_message"));
        Assert.False(store.IsGranted("Nova", "claude_ai_Other", Tool));
        Assert.False(store.IsGranted("Nova", Server, Tool.ToUpperInvariant()));
        Assert.False(store.IsGranted("Ivy", Server, Tool));
    }

    /// <summary>Granting the same tool again keeps one row and says nothing new was written.</summary>
    [Fact]
    public void Grants_AddTwice_KeepsOneRow()
    {
        using TempDataDir dir = new();
        PersonaConnectorsStore store = new(dir.Options());
        store.Set("nova", true);

        Assert.True(store.AddGrant("nova", Server, Tool));
        Assert.False(store.AddGrant("nova", Server, Tool));

        _ = Assert.Single(store.Grants("nova"));
    }

    /// <summary>Removing one grant leaves the Agent's others.</summary>
    [Fact]
    public void Grants_RemoveOne_LeavesTheOthers()
    {
        using TempDataDir dir = new();
        PersonaConnectorsStore store = new(dir.Options());
        store.Set("nova", true);
        _ = store.AddGrant("nova", Server, Tool);
        _ = store.AddGrant("nova", Server, "mcp__claude_ai_Mail__send_message");

        Assert.True(store.RemoveGrant("nova", Server, Tool));
        Assert.False(store.RemoveGrant("nova", Server, Tool));

        Assert.Equal("mcp__claude_ai_Mail__send_message", Assert.Single(store.Grants("nova")).Tool);
    }

    /// <summary>Switching connectors off clears the Agent's grants, so switching them on again starts with none.</summary>
    [Fact]
    public void Grants_SetOff_ClearsThem()
    {
        using TempDataDir dir = new();
        PersonaConnectorsStore store = new(dir.Options());
        store.Set("nova", true);
        _ = store.AddGrant("nova", Server, Tool);

        store.Set("nova", false);
        store.Set("nova", true);

        Assert.Empty(store.Grants("nova"));
    }

    /// <summary><c>Remove</c> clears the Agent's grants and no one else's.</summary>
    [Fact]
    public void Grants_Remove_ClearsThemForThatAgentOnly()
    {
        using TempDataDir dir = new();
        PersonaConnectorsStore store = new(dir.Options());
        store.Set("nova", true);
        store.Set("ivy", true);
        _ = store.AddGrant("nova", Server, Tool);
        _ = store.AddGrant("ivy", Server, Tool);

        store.Remove("NOVA");

        Assert.Empty(store.Grants("nova"));
        _ = Assert.Single(store.Grants("ivy"));
    }

    private static void InsertGrantRow(TempDataDir dir, string persona, string grantedAt)
    {
        using SqliteConnection connection = new($"Data Source={Path.Combine(dir.Options().Value.DataDir, "team.db")};Pooling=False");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT INTO persona_connector_grants(persona_name, server, tool, granted_at) VALUES($n, $s, $t, $a);";
        command.Parameters.AddWithValue("$n", persona);
        command.Parameters.AddWithValue("$s", Server);
        command.Parameters.AddWithValue("$t", Tool);
        command.Parameters.AddWithValue("$a", grantedAt);
        command.ExecuteNonQuery();
    }

    /// <summary>A grant row with no switch row (left by a race) is inert: not granted and not listed.</summary>
    [Fact]
    public void Grants_StrayRowWithoutSwitch_IsInert()
    {
        using TempDataDir dir = new();
        PersonaConnectorsStore store = new(dir.Options());
        InsertGrantRow(dir, "nova", Noon.ToString("O", System.Globalization.CultureInfo.InvariantCulture));

        Assert.False(store.IsGranted("nova", Server, Tool));
        Assert.Empty(store.Grants("nova"));
    }

    /// <summary>Switching connectors on starts with no grants, even when a stray row was left.</summary>
    [Fact]
    public void Grants_SetOn_DropsAStrayRow()
    {
        using TempDataDir dir = new();
        PersonaConnectorsStore store = new(dir.Options());
        InsertGrantRow(dir, "nova", Noon.ToString("O", System.Globalization.CultureInfo.InvariantCulture));

        store.Set("nova", true);

        Assert.False(store.IsGranted("nova", Server, Tool));
        Assert.Empty(store.Grants("nova"));
    }

    /// <summary>A grant whose date cannot be read is still listed, without a date, and can be removed, so what covers calls is always visible.</summary>
    [Fact]
    public void Grants_BadDate_IsListedWithNoDate_AndCanBeRemoved()
    {
        using TempDataDir dir = new();
        PersonaConnectorsStore store = new(dir.Options());
        store.Set("nova", true);
        InsertGrantRow(dir, "nova", "not a date");

        ConnectorToolGrant listed = Assert.Single(store.Grants("nova"));

        Assert.True(store.IsGranted("nova", Server, Tool));
        Assert.Null(listed.GrantedAt);
        Assert.True(store.RemoveGrant("nova", listed.Server, listed.Tool));
        Assert.Empty(store.Grants("nova"));
    }

    /// <summary>The Human's always-allow through <c>PersonaStore</c> is kept, posts one Feed item and does not raise <c>PersonasChanged</c>, so no host restarts.</summary>
    [Fact]
    public void AlwaysAllowConnectorTool_PostsOneFeedItem_AndDoesNotRaisePersonasChanged()
    {
        using TempDataDir dir = new();
        RecordingFeedPublisher feed = new();
        using PersonaStore store = dir.Options().CreatePersonaStore(feed);
        _ = store.Add(TestPersonas.Identity("nova"), "You are Nova.");
        store.SetConnectors("nova", true);
        int raised = 0;
        store.PersonasChanged += () => raised++;

        Assert.True(store.AlwaysAllowConnectorTool("nova", Server, Tool));
        Assert.True(store.AlwaysAllowConnectorTool("nova", Server, Tool));

        Assert.Equal(0, raised);
        Assert.Equal(Tool, Assert.Single(store.ConnectorToolGrants("nova")).Tool);
        FeedMessage message = feed.Posts[^1];
        Assert.Equal(2, feed.Posts.Count);
        Assert.Equal(FeedSourceType.AgentConnectorToolGrantChanged, message.SourceType);
        Assert.Equal(new AgentConnectorToolGrantPayload("nova", Server, Tool, true), message.Payload);
        Assert.False(message.Notify);
    }

    /// <summary>Removing an always-allow posts a Feed item with <c>Granted</c> false, raises nothing, and removing it again posts none.</summary>
    [Fact]
    public void RemoveConnectorToolGrant_PostsOneFeedItem_AndDoesNotRaisePersonasChanged()
    {
        using TempDataDir dir = new();
        RecordingFeedPublisher feed = new();
        using PersonaStore store = dir.Options().CreatePersonaStore(feed);
        _ = store.Add(TestPersonas.Identity("nova"), "You are Nova.");
        store.SetConnectors("nova", true);
        _ = store.AlwaysAllowConnectorTool("nova", Server, Tool);
        int raised = 0;
        store.PersonasChanged += () => raised++;

        Assert.True(store.RemoveConnectorToolGrant("nova", Server, Tool));
        Assert.False(store.RemoveConnectorToolGrant("nova", Server, Tool));

        Assert.Equal(0, raised);
        Assert.Empty(store.ConnectorToolGrants("nova"));
        Assert.Equal(3, feed.Posts.Count);
        Assert.Equal(new AgentConnectorToolGrantPayload("nova", Server, Tool, false), feed.Posts[^1].Payload);
    }

    /// <summary>With the connectors switch off, <c>PersonaStore</c> writes no grant and posts nothing; an unknown Agent gets none either.</summary>
    [Fact]
    public void AlwaysAllowConnectorTool_ConnectorsOffOrNoSuchAgent_WritesNothing()
    {
        using TempDataDir dir = new();
        RecordingFeedPublisher feed = new();
        using PersonaStore store = dir.Options().CreatePersonaStore(feed);
        _ = store.Add(TestPersonas.Identity("nova"), "You are Nova.");

        Assert.False(store.AlwaysAllowConnectorTool("nova", Server, Tool));
        Assert.False(((IConnectorToolGrants)store).AlwaysAllow("ghost", Server, Tool));

        Assert.Empty(store.ConnectorToolGrants("nova"));
        Assert.Empty(feed.Posts);
    }

    /// <summary>A Feed that fails does not undo the grant.</summary>
    [Fact]
    public void AlwaysAllowConnectorTool_FeedThrows_StillKeepsTheGrant()
    {
        using TempDataDir dir = new();
        using PersonaStore store = dir.Options().CreatePersonaStore(new RecordingFeedPublisher { Throws = true });
        _ = store.Add(TestPersonas.Identity("nova"), "You are Nova.");
        store.SetConnectors("nova", true);

        Assert.True(store.AlwaysAllowConnectorTool("nova", Server, Tool));

        _ = Assert.Single(store.ConnectorToolGrants("nova"));
    }

    /// <summary>A rename clears the grants under both the old and the new name, so the renamed Agent starts with none.</summary>
    [Fact]
    public void Update_Rename_ClearsGrantsUnderBothNames()
    {
        using TempDataDir dir = new();
        using PersonaStore store = dir.CreatePersonaStore();
        Persona added = store.Add(TestPersonas.Identity("nova"), "You are Nova.");
        store.SetConnectors("nova", true);
        _ = store.AlwaysAllowConnectorTool("nova", Server, Tool);
        PersonaConnectorsStore raw = new(dir.Options());
        raw.Set("nova2", true);
        _ = raw.AddGrant("nova2", Server, Tool);
        string renamed = added.Text.Replace("name: 'nova'", "name: 'nova2'", StringComparison.Ordinal);

        _ = store.Update("nova", renamed, model: null, effort: null, workMode: null);

        Assert.Empty(raw.Grants("nova"));
        Assert.Empty(raw.Grants("nova2"));
    }

    /// <summary>Deleting an Agent, and resetting the Chief of Staff, clear its grants.</summary>
    [Fact]
    public void RemoveAndReset_ClearGrants()
    {
        using TempDataDir dir = new();
        using PersonaStore store = dir.CreatePersonaStore();
        _ = store.Add(TestPersonas.Identity("nova"), "You are Nova.");
        _ = store.Add(TestPersonas.Identity("Chief"), "You are the Chief.");
        foreach (string name in new[] { "nova", "Chief" })
        {
            store.SetConnectors(name, true);
            _ = store.AlwaysAllowConnectorTool(name, Server, Tool);
        }

        store.Remove("nova");
        _ = new BuiltinAgentReset(store).ResetToDefault("Chief");

        PersonaConnectorsStore raw = new(dir.Options());
        Assert.Empty(raw.Grants("nova"));
        Assert.Empty(raw.Grants("Chief"));
    }

    /// <summary>A Persona file that disappears and is seen by a rescan takes its grants with it.</summary>
    [Fact]
    public void Rescan_FileGone_DropsTheGrants()
    {
        using TempDataDir dir = new();
        using PersonaStore store = dir.CreatePersonaStore();
        _ = store.Add(TestPersonas.Identity("nova"), "You are Nova.");
        store.SetConnectors("nova", true);
        _ = store.AlwaysAllowConnectorTool("nova", Server, Tool);

        File.Delete(Assert.Single(store.Entries).Path);
        store.RescanNow();

        Assert.Empty(new PersonaConnectorsStore(dir.Options()).Grants("nova"));
    }
}
