using System.Text.Json.Nodes;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Radar;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Teams;
using Microsoft.Extensions.Time.Testing;

namespace Agency.Huddle.Tests.Radar;

/// <summary>Pins the <c>radar</c> tool (Feed spec §6.15): each command, its refusals, and the scope an item is stored under.</summary>
public sealed class RadarToolTests : IDisposable
{
    private readonly TempDataDir dir = new();
    private readonly RadarStore store;
    private readonly FeedScopes scopes;
    private readonly RadarTool tool;

    /// <summary>Builds a tool for the Agent Keeper over a real store, with today 27 November 2026 and the Teams Growth (Project Launch) and Platform.</summary>
    public RadarToolTests()
    {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 11, 27, 9, 0, 0, TimeSpan.Zero));
        clock.SetLocalTimeZone(TimeZoneInfo.Utc);
        this.store = new RadarStore(this.dir.Options(), new RadarEvents(), clock);
        this.scopes = new FeedScopes(new ScopeIdStore(this.dir.Options()));
        FakeTeamCatalog catalog = new() { Teams = [new TeamSummary("Growth", ["Launch"], [], true), new TeamSummary("Platform", [], [], true)] };
        this.tool = new RadarTool(this.store, this.scopes, catalog, new FakePromptSource(), "Keeper");
    }

    /// <summary>Deletes the data folder.</summary>
    public void Dispose() => this.dir.Dispose();

    private Task<string> Call(JsonObject arguments) => this.tool.InvokeAsync(arguments, TestContext.Current.CancellationToken);

    /// <summary>add stores a dated item under the Project's key, in the catalog's spelling, as the calling Agent, and answers with its id.</summary>
    [Fact]
    public async Task Add_DatedInProject_StoresUnderTheProjectKey()
    {
        string result = await this.Call(new JsonObject { ["command"] = "add", ["title"] = "Launch review", ["date"] = "2026-12-03", ["team"] = "growth", ["project"] = "launch" });

        RadarItem item = Assert.Single(this.store.Open(null));
        Assert.Equal($"Added radar item {item.Id}: [2026-12-03] [Growth / Launch] Launch review", result);
        Assert.Equal((this.scopes.KeyOf("Growth", "Launch"), "Growth", "Launch", "Keeper"), (item.Scope, item.Team, item.Project, item.CreatedBy));
    }

    /// <summary>add with no Team stores a heads-up under the global scope.</summary>
    [Fact]
    public async Task Add_NoTeamNoDate_IsAGlobalHeadsUp()
    {
        string result = await this.Call(new JsonObject { ["command"] = "add", ["title"] = "Tardy slip", ["detail"] = "From the teacher." });

        RadarItem item = Assert.Single(this.store.Open(null));
        Assert.Equal($"Added radar item {item.Id}: [heads-up] [global] Tardy slip", result);
        Assert.Equal(("global", (DateOnly?)null, "From the teacher."), (item.Scope, item.On, item.Detail));
    }

    /// <summary>add refuses an unknown Team, an unknown Project, a Project without a Team, a bad or past date, a missing or long title, and stores nothing.</summary>
    [Theory]
    [InlineData("""{"command":"add","title":"x","team":"Nowhere"}""", "There is no Team named 'Nowhere'.")]
    [InlineData("""{"command":"add","title":"x","team":"Growth","project":"Nope"}""", "Team 'Growth' has no Project named 'Nope'.")]
    [InlineData("""{"command":"add","title":"x","project":"Launch"}""", "'project' needs 'team'.")]
    [InlineData("""{"command":"add","title":"x","date":"3 Dec"}""", "'date' must be YYYY-MM-DD, or empty for a heads-up with no day.")]
    [InlineData("""{"command":"add","title":"x","date":"2026-11-26"}""", "'date' is in the past. A dated item shows until its day has passed.")]
    [InlineData("""{"command":"add"}""", "'title' is a required argument.")]
    [InlineData("""{"command":"fly"}""", "'command' must be add, list, update or close.")]
    public async Task Add_Refusals_StoreNothing(string json, string expected)
    {
        string result = await this.Call(Assert.IsType<JsonObject>(JsonNode.Parse(json)));

        Assert.Equal(expected, result);
        Assert.Empty(this.store.Open(null));
    }

    /// <summary>A title over 120 characters is refused.</summary>
    [Fact]
    public async Task Add_LongTitle_IsRefused()
    {
        string result = await this.Call(new JsonObject { ["command"] = "add", ["title"] = new string('a', RadarTool.MaxTitleLength + 1) });

        Assert.Equal("'title' is longer than 120 characters.", result);
    }

    /// <summary>list names each open item with its id, day and place, its detail under it, and narrows to a Team.</summary>
    [Fact]
    public async Task List_NamesOpenItems_AndNarrowsToATeam()
    {
        RadarItem growth = this.store.Add(this.scopes.KeyOf("Growth", null), "Growth", null, "Growth review", "Bring numbers", new DateOnly(2026, 12, 1), "Keeper");
        RadarItem platform = this.store.Add(this.scopes.KeyOf("Platform", null), "Platform", null, "Outage note", null, null, "Keeper");

        string all = await this.Call(new JsonObject { ["command"] = "list" });
        string narrowed = await this.Call(new JsonObject { ["command"] = "list", ["team"] = "Growth" });

        Assert.Equal($"{growth.Id}: [2026-12-01] [Growth] Growth review\n   Bring numbers\n{platform.Id}: [heads-up] [Platform] Outage note", all);
        Assert.Equal($"{growth.Id}: [2026-12-01] [Growth] Growth review\n   Bring numbers", narrowed);
    }

    /// <summary>list on an empty radar says so, update refuses a past day, and a closed item cannot be updated or closed again.</summary>
    [Fact]
    public async Task EmptyList_PastUpdate_ClosedItem_AreAnswered()
    {
        RadarItem item = this.store.Add("global", null, null, "Exam", null, new DateOnly(2026, 12, 3), "Scout");
        int id = checked((int)item.Id);

        string past = await this.Call(new JsonObject { ["command"] = "update", ["id"] = id, ["date"] = "2026-11-20" });
        _ = this.store.Close(item.Id, "Scout");
        string closedUpdate = await this.Call(new JsonObject { ["command"] = "update", ["id"] = id, ["title"] = "Again" });
        string closedAgain = await this.Call(new JsonObject { ["command"] = "close", ["id"] = id });
        string empty = await this.Call(new JsonObject { ["command"] = "list" });

        Assert.Equal("'date' is in the past. Close the item instead, or give a day from today on.", past);
        Assert.Equal($"Radar item {id} is closed.", closedUpdate);
        Assert.Equal($"Radar item {id} was already closed.", closedAgain);
        Assert.Equal("Nothing is on the radar.", empty);
        Assert.Equal("Exam", this.store.Find(item.Id)?.Title);
    }

    /// <summary>update changes only the fields given, an empty date makes a heads-up, and close takes the item off; an unknown id is refused.</summary>
    [Fact]
    public async Task UpdateAndClose_ChangeTheItem()
    {
        RadarItem item = this.store.Add("global", null, null, "Exam", "Room 4", new DateOnly(2026, 12, 3), "Scout");

        int id = checked((int)item.Id);

        string updated = await this.Call(new JsonObject { ["command"] = "update", ["id"] = id, ["date"] = "" });
        RadarItem changed = Assert.Single(this.store.Open(null));
        string closed = await this.Call(new JsonObject { ["command"] = "close", ["id"] = id });
        string unknown = await this.Call(new JsonObject { ["command"] = "close", ["id"] = 999 });

        Assert.Equal($"Updated radar item {item.Id}: [heads-up] [global] Exam", updated);
        Assert.Equal(("Exam", "Room 4", (DateOnly?)null, "Keeper"), (changed.Title, changed.Detail, changed.On, changed.UpdatedBy));
        Assert.Equal($"Closed radar item {item.Id}.", closed);
        Assert.Empty(this.store.Open(null));
        Assert.Equal("There is no radar item 999.", unknown);
    }
}
