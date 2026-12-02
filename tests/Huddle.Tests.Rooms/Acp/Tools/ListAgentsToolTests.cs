namespace Agency.Huddle.Tests.Acp.Tools;

using System.Text.Json.Nodes;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Acp.Tools;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Acp;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Factories;
using Agency.Huddle.Tests.Teams;

public sealed class ListAgentsToolTests
{
    [Fact]
    public async Task ListAgents_IncludesRegisteredAgentsAndPersonas()
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        var directory = await dir.CreateDirectoryAsync(ct);
        var echo = await directory.UpsertAgentUserAsync("echo", null, ct);
        Assert.NotNull(echo);
        using var personaStore = dir.CreatePersonaStore();
        personaStore.Add(new PersonaIdentity("coo", "coo", "coo", []), "You are the Chief of Staff.");
        var tool = new ListAgentsTool(directory, personaStore, new FakeTeamCatalog(), new FakePromptSource());

        var result = await tool.InvokeAsync(new JsonObject(), ct);

        Assert.Contains("- echo", result, StringComparison.Ordinal);
        Assert.Contains("coo", result, StringComparison.Ordinal);
    }

    /// <summary>A Persona with frontmatter has its job description shown under both the Agents and Personas sections.</summary>
    [Fact]
    public async Task ListAgents_IncludesJobDescriptionComposedFromPersonaFrontmatter()
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        var directory = await dir.CreateDirectoryAsync(ct);
        Assert.NotNull(await directory.UpsertAgentUserAsync("coo", null, ct));

        // "role" is not one of the four structural identity fields PersonaStore.Add composes, so
        // this file - proving ListAgentsTool surfaces an OTHER frontmatter field through
        // PersonaFrontmatter.ComposeJobDescription - is written directly, as a hand-authored file
        // would be, rather than through Add.
        var paths = new AgentPaths(dir.Options());
        TestPersonaFiles.Write(
            paths,
            "coo",
            "---\nName: coo\nTitle: coo\nAlias: coo\nrole: 'Router, triage, and cross-workstation continuity'\n---\nYou are the Chief of Staff.");

        using var personaStore = dir.CreatePersonaStore();
        var tool = new ListAgentsTool(directory, personaStore, new FakeTeamCatalog(), new FakePromptSource());

        var result = await tool.InvokeAsync(new JsonObject(), ct);

        Assert.Contains("Role: Router, triage, and cross-workstation continuity", result, StringComparison.Ordinal);
    }

    /// <summary>A Persona with no frontmatter (or an Agent with no matching Persona) shows no description lines.</summary>
    [Fact]
    public async Task ListAgents_PersonaWithNoFrontmatter_ShowsNoDescriptionLines()
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        var directory = await dir.CreateDirectoryAsync(ct);
        Assert.NotNull(await directory.UpsertAgentUserAsync("echo", null, ct));
        using var personaStore = dir.CreatePersonaStore();
        var tool = new ListAgentsTool(directory, personaStore, new FakeTeamCatalog(), new FakePromptSource());

        var result = await tool.InvokeAsync(new JsonObject(), ct);

        Assert.Equal("Agents:\n- echo", result);
    }

    /// <summary>A Persona is listed once whether or not an Agent is registered under its name, and no online state is shown.</summary>
    [Fact]
    public async Task ListAgents_PersonaWithAndWithoutAgent_IsListedOnceWithNoStatus()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        var directory = await dir.CreateDirectoryAsync(ct);
        Assert.NotNull(await directory.UpsertAgentUserAsync("nova", null, ct));
        using var personaStore = dir.CreatePersonaStore();
        personaStore.Add(new PersonaIdentity("nova", "Lead", "nova", []), "You lead.");
        personaStore.Add(new PersonaIdentity("kai", "Scout", "kai", []), "You scout.");
        ListAgentsTool tool = new(directory, personaStore, new FakeTeamCatalog(), new FakePromptSource());

        string result = await tool.InvokeAsync([], ct);

        Assert.Contains("- nova\n", result, StringComparison.Ordinal);
        Assert.Contains("- kai\n", result, StringComparison.Ordinal);
        Assert.DoesNotContain("online", result, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("not started", result, StringComparison.Ordinal);
        Assert.Single(result.Split("- nova", StringSplitOptions.None)[1..]);
    }

    /// <summary>Each entry shows its job title (its role) and the Teams it is enlisted in.</summary>
    [Fact]
    public async Task ListAgents_PersonaInTeams_ShowsTitleAndTeams()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        var directory = await dir.CreateDirectoryAsync(ct);
        using var personaStore = dir.CreatePersonaStore();
        personaStore.Add(new PersonaIdentity("nova", "Lead", "nova", ["Home", "Garden"]), "You lead.");
        ListAgentsTool tool = ToolFor(directory, personaStore, TwoTeams());

        string result = await tool.InvokeAsync([], ct);

        Assert.Contains("Title: Lead", result, StringComparison.Ordinal);
        Assert.Contains("Teams: Home", result, StringComparison.Ordinal);
        Assert.Contains("Garden", result, StringComparison.Ordinal);
    }

    /// <summary>With a team argument both lists keep only that Team's members, and a Persona outside it is left out.</summary>
    [Fact]
    public async Task ListAgents_TeamGiven_ListsOnlyThatTeamsMembers()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        var directory = await dir.CreateDirectoryAsync(ct);
        Assert.NotNull(await directory.UpsertAgentUserAsync("nova", null, ct));
        Assert.NotNull(await directory.UpsertAgentUserAsync("echo", null, ct));
        using var personaStore = dir.CreatePersonaStore();
        personaStore.Add(new PersonaIdentity("nova", "Lead", "nova", ["Home"]), "You lead.");
        personaStore.Add(new PersonaIdentity("echo", "Gardener", "echo", ["Garden"]), "You garden.");
        ListAgentsTool tool = ToolFor(directory, personaStore, TwoTeams());

        string result = await tool.InvokeAsync(new JsonObject { ["team"] = "home" }, ct);

        Assert.Contains("- nova", result, StringComparison.Ordinal);
        Assert.DoesNotContain("echo", result, StringComparison.Ordinal);
    }

    /// <summary>A team argument that names no Team is refused with a pointer to the unfiltered list, not answered with an empty list.</summary>
    [Fact]
    public async Task ListAgents_UnknownTeam_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        var directory = await dir.CreateDirectoryAsync(ct);
        using var personaStore = dir.CreatePersonaStore();
        ListAgentsTool tool = ToolFor(directory, personaStore, TwoTeams());

        string result = await tool.InvokeAsync(new JsonObject { ["team"] = "Nowhere" }, ct);

        Assert.StartsWith("No Team called 'Nowhere'.", result, StringComparison.Ordinal);
    }

    /// <summary>Two Teams: Home, managed by nova, and Garden, which has no manager.</summary>
    /// <returns>The catalog.</returns>
    private static FakeTeamCatalog TwoTeams() => new()
    {
        Teams =
        [
            new TeamSummary("Garden", [], ["nova", "echo"], true),
            new TeamSummary("Home", [], ["nova"], true) { Manager = "nova" },
        ],
    };

    /// <summary>Builds the tool over the given stores.</summary>
    /// <param name="directory">The Team Directory.</param>
    /// <param name="personaStore">The Persona store.</param>
    /// <param name="catalog">The Team catalog.</param>
    /// <returns>The tool under test.</returns>
    private static ListAgentsTool ToolFor(ITeamDirectory directory, PersonaStore personaStore, ITeamCatalog catalog) =>
        new(directory, personaStore, catalog, new FakePromptSource());
}