using Agency.Huddle.App.Acp.Sessions.TurnHooks;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Services;
using Agency.Huddle.Tests.Acp.Fakes;

namespace Agency.Huddle.Tests.Acp.Sessions.TurnHooks;

/// <summary>
/// Pins <see cref="NameChangedTurnHook"/>: which Name and Alias changes a session hears, once each, and the exact notice text. A real
/// Team Directory stands behind the hook, so a rename keeps the user's id as it does in the app.
/// </summary>
public sealed class NameChangedTurnHookTests : IDisposable
{
    private readonly TempDataDir dir = new();
    private readonly SqliteTeamDirectory directory;
    private readonly MutableAliasSource aliases = new();
    private readonly ITurnHook hook;

    /// <summary>Opens a Team Directory in a temp folder and a hook over it.</summary>
    public NameChangedTurnHookTests()
    {
        this.directory = new SqliteTeamDirectory(this.dir.Options());
        this.hook = new NameChangedTurnHook(this.directory, this.aliases, new FakePromptSource());
    }

    /// <inheritdoc />
    public void Dispose() => this.dir.Dispose();

    /// <summary>A session opened under the old Name hears its own rename on its next Turn, even with no Turn in between, and only once.</summary>
    [Fact]
    public async Task SelfRenamedAfterOpening_IsToldOnce()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (string roomId, string selfId) = await this.RoomAsync(ct, "Chief of Staff");
        string? state = await this.hook.OnSessionOpeningAsync(new SessionOpening(Scope("Chief of Staff"), SessionOpenReason.Fresh, null), ct);
        _ = this.directory.RenameUser(selfId, "Deniz");
        state = await this.hook.OnSessionOpeningAsync(new SessionOpening(Scope("Deniz"), SessionOpenReason.Resumed, state), ct);

        (string? first, state) = await this.TurnAsync("Deniz", roomId, state, ct);
        (string? second, _) = await this.TurnAsync("Deniz", roomId, state, ct);

        Assert.Equal(
            "Your name is now \"Deniz\"; it was \"Chief of Staff\". You are the same Agent with the same role, so Messages signed " +
            "\"Chief of Staff\" are yours. Answer to \"Deniz\" from now on, and use it wherever you would have written the old name.",
            first);
        Assert.Null(second);
    }

    /// <summary>Another Agent in the Room who is renamed is named in one notice.</summary>
    [Fact]
    public async Task OtherMemberRenamed_IsToldOnce()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (string roomId, string otherId) = await this.RoomAsync(ct, "Ben", "Vera");
        (string? baseline, string? state) = await this.TurnAsync("Vera", roomId, await this.OpenedAsync("Vera", ct), ct);
        _ = this.directory.RenameUser(otherId, "Benjamin");

        (string? first, state) = await this.TurnAsync("Vera", roomId, state, ct);
        (string? second, _) = await this.TurnAsync("Vera", roomId, state, ct);

        Assert.Null(baseline);
        Assert.Equal("\"Ben\" is now called \"Benjamin\": the same Agent under a new name. Write @Benjamin to mention them.", first);
        Assert.Null(second);
    }

    /// <summary>A notice whose Turn never sent is given again, because only After marks it heard.</summary>
    [Fact]
    public async Task TurnThatNeverSent_TellsAgain()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (string roomId, string otherId) = await this.RoomAsync(ct, "Ben", "Vera");
        (_, string? state) = await this.TurnAsync("Vera", roomId, await this.OpenedAsync("Vera", ct), ct);
        _ = this.directory.RenameUser(otherId, "Benjamin");

        TurnAddition? unsent = await this.hook.BeforeTurnAsync(new TurnStarting(Scope("Vera"), roomId, state), ct);
        TurnAddition? next = await this.hook.BeforeTurnAsync(new TurnStarting(Scope("Vera"), roomId, state), ct);

        Assert.NotNull(unsent?.Text);
        Assert.Equal(unsent.Text, next?.Text);
    }

    /// <summary>A session stored before this hook existed has nothing to compare with, so it records what it sees and says nothing.</summary>
    [Fact]
    public async Task ResumedWithNoState_RecordsSilently()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (string roomId, _) = await this.RoomAsync(ct, "Ben", "Vera");
        string? state = await this.hook.OnSessionOpeningAsync(new SessionOpening(Scope("Vera"), SessionOpenReason.Resumed, null), ct);

        (string? first, _) = await this.TurnAsync("Vera", roomId, state, ct);

        Assert.Null(first);
    }

    /// <summary>The Agent is told its Alias on its first Turn, not again while it stands, and again when it changes.</summary>
    [Fact]
    public async Task Alias_IsToldOnceAndAgainWhenItChanges()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (string roomId, _) = await this.RoomAsync(ct, "Deniz");
        this.aliases.Aliases = [new MentionAlias("cos", "Deniz")];

        (string? first, string? state) = await this.TurnAsync("Deniz", roomId, await this.OpenedAsync("Deniz", ct), ct);
        (string? second, state) = await this.TurnAsync("Deniz", roomId, state, ct);
        this.aliases.Aliases = [new MentionAlias("chief", "Deniz")];
        (string? third, _) = await this.TurnAsync("Deniz", roomId, state, ct);

        Assert.Equal("People may also write @cos to mention you. That is you.", first);
        Assert.Null(second);
        Assert.Equal("People may also write @chief to mention you. That is you.", third);
    }

    /// <summary>A goldfish possession gets no notice.</summary>
    [Fact]
    public void CleanScope_DoesNotApply()
    {
        Assert.False(this.hook.AppliesTo(Scope("Vera") with { Clean = true }));
        Assert.True(this.hook.AppliesTo(Scope("Vera")));
    }

    private static TurnHookScope Scope(string name) => new(name, ReadsFiles: true, FileChangesOn: false, DeclaredWatches: []);

    private Task<string?> OpenedAsync(string name, CancellationToken ct) =>
        this.hook.OnSessionOpeningAsync(new SessionOpening(Scope(name), SessionOpenReason.Fresh, null), ct);

    private async Task<(string? Text, string? State)> TurnAsync(string name, string roomId, string? state, CancellationToken ct)
    {
        TurnAddition? addition = await this.hook.BeforeTurnAsync(new TurnStarting(Scope(name), roomId, state), ct);
        string? after = await this.hook.AfterTurnAsync(new TurnEnded(Scope(name), roomId, state, []), addition, ct);
        return (addition?.Text, after);
    }

    /// <summary>Creates a Room holding the Human and the named Agents; returns its id and the first Agent's user id.</summary>
    private async Task<(string RoomId, string FirstId)> RoomAsync(CancellationToken ct, params string[] names)
    {
        await this.directory.InitializeAsync("You", ct);
        List<string> ids = [];
        foreach (string name in names)
        {
            User? user = await this.directory.UpsertAgentUserAsync(name, null, ct);
            Assert.NotNull(user);
            ids.Add(user.Id);
        }

        Room room = await this.directory.CreateRoomAsync("Room", [KnownIds.Human, .. ids], ct);
        return (room.Id, ids[0]);
    }

    /// <summary>An Alias source whose Aliases a test can change between Turns.</summary>
    private sealed class MutableAliasSource : IMentionAliasSource
    {
        public IReadOnlyList<MentionAlias> Aliases { get; set; } = [];
    }
}
