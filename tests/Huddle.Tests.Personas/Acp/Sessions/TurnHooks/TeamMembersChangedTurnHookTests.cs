using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Acp.Sessions.TurnHooks;
using Agency.Huddle.App.Data;
using Agency.Huddle.Tests.Acp.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agency.Huddle.Tests.Acp.Sessions.TurnHooks;

/// <summary>
/// Pins <see cref="TeamMembersChangedTurnHook"/>: a session hears once, on its next Turn, that another Agent joined or left one of
/// its Teams, with the exact notice text; a rename is neither, and the Agent that joined or left hears nothing from this hook. A
/// real Persona store and Team Directory stand behind it, so a rename keeps the user's id as it does in the app.
/// </summary>
public sealed class TeamMembersChangedTurnHookTests : IDisposable
{
    private const string RoomId = "room-1";

    private const string Household = "Household";

    private readonly TempDataDir dir = new();
    private readonly PersonaStore personas;
    private readonly SqliteTeamDirectory directory;
    private readonly ITurnHook hook;

    /// <summary>Opens the stores in a temp folder and a hook over them.</summary>
    public TeamMembersChangedTurnHookTests()
    {
        this.personas = new(new AgentPaths(this.dir.Options()), new PersonaModelStore(this.dir.Options()), new PersonaEffortStore(this.dir.Options()), new PersonaWorkModeStore(this.dir.Options()), NullLogger<PersonaStore>.Instance);
        this.directory = new SqliteTeamDirectory(this.dir.Options());
        this.hook = new TeamMembersChangedTurnHook(this.personas, this.directory, new FakePromptSource());
    }

    /// <inheritdoc />
    public void Dispose()
    {
        this.personas.Dispose();
        this.dir.Dispose();
    }

    /// <summary>An Agent who joins the Team after the session opened is named on the next Turn, with the tool to call, and only once.</summary>
    [Fact]
    public async Task MemberJoined_IsToldOnce()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await this.HireAsync(ct, ("Vera", [Household]), ("Ben", [Household]), ("Mia", []));
        string? state = await this.OpenAsync("Vera", ct);
        this.SetTeams("Mia", [Household]);

        (string? first, state) = await this.TurnAsync("Vera", state, ct);
        (string? second, _) = await this.TurnAsync("Vera", state, ct);

        Assert.Equal("Mia joined Team 'Household'. You do not know what they do yet: call mcp__team__list_agents with the Team's name now, before you sort anything else you learn.", first);
        Assert.Null(second);
    }

    /// <summary>An Agent who leaves the Team is named on the next Turn, and only once.</summary>
    [Fact]
    public async Task MemberLeft_IsToldOnce()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await this.HireAsync(ct, ("Vera", [Household]), ("Ben", [Household]));
        string? state = await this.OpenAsync("Vera", ct);
        this.SetTeams("Ben", []);

        (string? first, state) = await this.TurnAsync("Vera", state, ct);
        (string? second, _) = await this.TurnAsync("Vera", state, ct);

        Assert.Equal("Ben left Team 'Household'. Call mcp__team__list_agents with the Team's name now to see who is in it, before you sort anything else you learn.", first);
        Assert.Null(second);
    }

    /// <summary>Each session of the Agent hears the change once: telling one Room's session does not use up another's.</summary>
    [Fact]
    public async Task EachSession_IsToldOnce()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await this.HireAsync(ct, ("Vera", [Household]), ("Mia", []));
        string? kitchen = await this.OpenAsync("Vera", ct);
        string? garden = await this.OpenAsync("Vera", ct);
        this.SetTeams("Mia", [Household]);

        (string? kitchenFirst, kitchen) = await this.TurnAsync("Vera", kitchen, ct);
        (string? kitchenSecond, _) = await this.TurnAsync("Vera", kitchen, ct);
        (string? gardenFirst, _) = await this.TurnAsync("Vera", garden, ct);

        Assert.NotNull(kitchenFirst);
        Assert.Null(kitchenSecond);
        Assert.Equal(kitchenFirst, gardenFirst);
    }

    /// <summary>A teammate renamed in place keeps its user id, so it is neither a join nor a leave: the rename notice is the only one.</summary>
    [Fact]
    public async Task TeammateRenamed_IsNeitherJoinNorLeave()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        IReadOnlyList<string> ids = await this.HireAsync(ct, ("Vera", [Household]), ("Ben", [Household]));
        string? state = await this.OpenAsync("Vera", ct);
        this.personas.Remove("Ben");
        this.personas.Add(new PersonaIdentity("Benjamin", "Gardener", "benjamin", [Household]), "You garden.");
        Assert.True(this.directory.RenameUser(ids[1], "Benjamin"));

        (string? first, _) = await this.TurnAsync("Vera", state, ct);

        Assert.Null(first);
    }

    /// <summary>The Agent that joins a Team gets no notice from this hook: it was not told about that Team's members before.</summary>
    [Fact]
    public async Task JoiningAgent_IsNotToldOfItsOwnJoin()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await this.HireAsync(ct, ("Vera", [Household]), ("Mia", ["School"]));
        string? state = await this.OpenAsync("Mia", ct);
        this.SetTeams("Mia", ["School", Household]);

        (string? first, _) = await this.TurnAsync("Mia", state, ct);

        Assert.Null(first);
    }

    /// <summary>The Agent that leaves a Team gets no notice from this hook about that Team.</summary>
    [Fact]
    public async Task LeavingAgent_IsNotToldOfItsOwnLeave()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await this.HireAsync(ct, ("Vera", [Household]), ("Ben", [Household]));
        string? state = await this.OpenAsync("Ben", ct);
        this.SetTeams("Ben", []);

        (string? first, _) = await this.TurnAsync("Ben", state, ct);

        Assert.Null(first);
    }

    /// <summary>A Team renamed under its members is not told as everyone leaving one Team and joining another.</summary>
    [Fact]
    public async Task TeamRenamed_TellsNoJoinOrLeave()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await this.HireAsync(ct, ("Vera", [Household]), ("Ben", [Household]));
        string? state = await this.OpenAsync("Vera", ct);
        this.SetTeams("Vera", ["Home"]);
        this.SetTeams("Ben", ["Home"]);

        (string? first, _) = await this.TurnAsync("Vera", state, ct);

        Assert.Null(first);
    }

    /// <summary>An Adapter that names tools without the prefix is pointed at the bare tool name.</summary>
    [Fact]
    public async Task UnprefixedAdapter_IsGivenTheBareToolName()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await this.HireAsync(ct, ("Vera", [Household]), ("Mia", []));
        TurnHookScope bare = Scope("Vera") with { UsesToolNamePrefix = false };
        string? state = await this.hook.OnSessionOpeningAsync(new SessionOpening(bare, SessionOpenReason.Fresh, null), ct);
        this.SetTeams("Mia", [Household]);

        TurnAddition? addition = await this.hook.BeforeTurnAsync(new TurnStarting(bare, RoomId, state), ct);

        Assert.Equal("Mia joined Team 'Household'. You do not know what they do yet: call list_agents with the Team's name now, before you sort anything else you learn.", addition?.Text);
    }

    /// <summary>A session stored before this hook existed has nothing to compare with, so it records what it sees and says nothing.</summary>
    [Fact]
    public async Task ResumedWithNoState_RecordsSilently()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await this.HireAsync(ct, ("Vera", [Household]), ("Ben", [Household]));
        string? state = await this.hook.OnSessionOpeningAsync(new SessionOpening(Scope("Vera"), SessionOpenReason.Resumed, null), ct);

        (string? first, state) = await this.TurnAsync("Vera", state, ct);
        this.SetTeams("Ben", []);
        (string? second, _) = await this.TurnAsync("Vera", state, ct);

        Assert.Null(first);
        Assert.Equal("Ben left Team 'Household'. Call mcp__team__list_agents with the Team's name now to see who is in it, before you sort anything else you learn.", second);
    }

    /// <summary>A notice whose Turn never sent is given again, because only After marks it heard.</summary>
    [Fact]
    public async Task TurnThatNeverSent_TellsAgain()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await this.HireAsync(ct, ("Vera", [Household]), ("Mia", []));
        string? state = await this.OpenAsync("Vera", ct);
        this.SetTeams("Mia", [Household]);

        TurnAddition? unsent = await this.hook.BeforeTurnAsync(new TurnStarting(Scope("Vera"), RoomId, state), ct);
        TurnAddition? next = await this.hook.BeforeTurnAsync(new TurnStarting(Scope("Vera"), RoomId, state), ct);

        Assert.NotNull(unsent?.Text);
        Assert.Equal(unsent.Text, next?.Text);
    }

    /// <summary>A goldfish possession gets no notice.</summary>
    [Fact]
    public void CleanScope_DoesNotApply()
    {
        Assert.False(this.hook.AppliesTo(Scope("Vera") with { Clean = true }));
        Assert.True(this.hook.AppliesTo(Scope("Vera")));
    }

    private static TurnHookScope Scope(string name) => new(name, ReadsFiles: true, FileChangesOn: false, DeclaredWatches: []);

    /// <summary>Hires each Agent into its Teams and gives it a user row, as its first start does; returns the user ids in order.</summary>
    private async Task<IReadOnlyList<string>> HireAsync(CancellationToken ct, params (string Name, string[] Teams)[] agents)
    {
        await this.directory.InitializeAsync("You", ct);
        List<string> ids = [];
        foreach ((string name, string[] teams) in agents)
        {
            this.personas.Add(new PersonaIdentity(name, "Helper", name.ToLowerInvariant(), teams), "You help.");
            User? user = await this.directory.UpsertAgentUserAsync(name, null, ct);
            Assert.NotNull(user);
            ids.Add(user.Id);
        }

        return ids;
    }

    private void SetTeams(string name, IReadOnlyList<string> teams)
    {
        Persona persona = Assert.IsType<Persona>(this.personas.Get(name));
        Assert.True(this.personas.TryReplaceText(name, persona.Text, PersonaFrontmatter.WriteListField(persona.Text, "teams", teams)));
    }

    private Task<string?> OpenAsync(string name, CancellationToken ct) =>
        this.hook.OnSessionOpeningAsync(new SessionOpening(Scope(name), SessionOpenReason.Fresh, null), ct);

    private async Task<(string? Text, string? State)> TurnAsync(string name, string? state, CancellationToken ct)
    {
        TurnAddition? addition = await this.hook.BeforeTurnAsync(new TurnStarting(Scope(name), RoomId, state), ct);
        string? after = await this.hook.AfterTurnAsync(new TurnEnded(Scope(name), RoomId, state, []), addition, ct);
        return (addition?.Text, after);
    }
}
