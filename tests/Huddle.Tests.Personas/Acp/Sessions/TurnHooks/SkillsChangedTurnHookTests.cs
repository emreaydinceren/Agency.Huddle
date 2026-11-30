using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Acp.Sessions.TurnHooks;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Skills;
using Agency.Huddle.App.TeamTypes;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Teams;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agency.Huddle.Tests.Acp.Sessions.TurnHooks;

/// <summary>
/// Pins <see cref="SkillsChangedTurnHook"/> (ADR-0114): a session hears once which Skills its Agent gained or lost since it was told,
/// read from the Agent's file whoever changed it, including while Huddle was off. Real Persona and Skill stores stand behind it,
/// with the built-in Skills as the ones held.
/// </summary>
public sealed class SkillsChangedTurnHookTests : IDisposable
{
    private const string RoomId = "room-1";

    private readonly TempDataDir dir = new();
    private readonly PersonaStore personas;
    private readonly SkillStore skills;
    private readonly ITurnHook hook;

    /// <summary>Opens the stores in a temp folder and a hook over them.</summary>
    public SkillsChangedTurnHookTests()
    {
        this.personas = new(new AgentPaths(this.dir.Options()), new PersonaModelStore(this.dir.Options()), new PersonaEffortStore(this.dir.Options()), new PersonaWorkModeStore(this.dir.Options()), NullLogger<PersonaStore>.Instance);
        this.skills = new(this.dir.Options(), NullLogger<SkillStore>.Instance);
        this.hook = new SkillsChangedTurnHook(this.personas, this.skills, new FakePromptSource());
    }

    /// <inheritdoc />
    public void Dispose()
    {
        this.skills.Dispose();
        this.personas.Dispose();
        this.dir.Dispose();
    }

    /// <summary>A Skill added after the session opened is told on the next Turn, with its description, and only once.</summary>
    [Fact]
    public async Task SkillAddedAfterOpening_IsToldOnce()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        this.Hire(["team-building"]);
        string? state = await this.OpenAsync(SessionOpenReason.Fresh, null, ["team-building"], ct);
        this.SetSkills(["team-building", "huddle-guide"]);

        (string? first, state) = await this.TurnAsync(["team-building"], state, ct);
        (string? second, _) = await this.TurnAsync(["team-building"], state, ct);

        Assert.Equal(
            "You now hold these Skills too, beside the ones you started with:\n" +
            $"- huddle-guide: {this.Description("huddle-guide")}\n" +
            "Read a Skill before you act on it, the same way as your others, whenever your work calls for it.",
            first);
        Assert.Null(second);
    }

    /// <summary>A Skill taken away is named once.</summary>
    [Fact]
    public async Task SkillRemoved_IsToldOnce()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        this.Hire(["team-building", "huddle-guide"]);
        string? state = await this.OpenAsync(SessionOpenReason.Fresh, null, ["team-building", "huddle-guide"], ct);
        this.SetSkills(["team-building"]);

        (string? first, state) = await this.TurnAsync(["team-building", "huddle-guide"], state, ct);
        (string? second, _) = await this.TurnAsync(["team-building", "huddle-guide"], state, ct);

        Assert.Equal("You no longer hold these Skills: huddle-guide. Do not follow them any more.", first);
        Assert.Null(second);
    }

    /// <summary>A Skill added while Huddle was off is told on the first Turn of the resumed session: its stored state is older than
    /// the file, though the restarted host already started with the Skill.</summary>
    [Fact]
    public async Task SkillAddedWhileHuddleWasOff_IsToldAfterTheResume()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        this.Hire(["team-building"]);
        string? stored = await this.OpenAsync(SessionOpenReason.Fresh, null, ["team-building"], ct);
        (_, stored) = await this.TurnAsync(["team-building"], stored, ct);
        this.SetSkills(["team-building", "huddle-guide"]);

        string? resumed = await this.OpenAsync(SessionOpenReason.Resumed, stored, ["team-building", "huddle-guide"], ct);
        (string? first, _) = await this.TurnAsync(["team-building", "huddle-guide"], resumed, ct);

        Assert.Contains("- huddle-guide: ", first, StringComparison.Ordinal); // contains-ok: the description is the Skill's own text
    }

    /// <summary>A fresh session's system prompt already lists what the host started with, so those are not told again.</summary>
    [Fact]
    public async Task FreshSession_DoesNotRetellTheStartingSkills()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        this.Hire(["team-building", "huddle-guide"]);
        string? state = await this.OpenAsync(SessionOpenReason.Fresh, null, ["team-building", "huddle-guide"], ct);

        (string? first, _) = await this.TurnAsync(["team-building", "huddle-guide"], state, ct);

        Assert.Null(first);
    }

    /// <summary>A session stored before this hook existed starts from the host's list and says nothing about it.</summary>
    [Fact]
    public async Task ResumedWithNoState_StartsFromTheHostsSkillsSilently()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        this.Hire(["team-building"]);
        string? state = await this.OpenAsync(SessionOpenReason.Resumed, null, ["team-building"], ct);

        (string? first, _) = await this.TurnAsync(["team-building"], state, ct);

        Assert.Null(first);
    }

    /// <summary>A Skill named in the file but not in <c>Skills/</c> is not told: the Agent could not read it yet.</summary>
    [Fact]
    public async Task SkillNotOnThisComputer_IsNotTold()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        this.Hire(["team-building"]);
        string? state = await this.OpenAsync(SessionOpenReason.Fresh, null, ["team-building"], ct);
        this.SetSkills(["team-building", "not-installed"]);

        (string? first, _) = await this.TurnAsync(["team-building"], state, ct);

        Assert.Null(first);
    }

    /// <summary>
    /// A built-in Skill of the Agent's role is in the session's starting Skills without being in its file, so it is never told as removed
    /// (ADR-0115).
    /// </summary>
    [Fact]
    public async Task BuiltInSkillOfTheRole_IsNotToldAsRemoved()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Dictionary<string, string> builtins = new(StringComparer.Ordinal)
        {
            ["dev/team-type.json"] = Factories.TeamTypeJson.Manifest("dev", "Dev", order: 1, rolesJson: """
                [
                    { "id": "lead", "title": "Lead", "candidate": "candidates/c.md", "manager": true, "required": true },
                    { "id": "qa", "title": "QA", "candidate": "candidates/c.md", "skills": [{ "name": "huddle-guide", "source": "builtin" }] }
                ]
                """),
            ["dev/candidates/c.md"] = "---\ntitle: Tester\nconsult_when: checks\n---\nYou test.",
            ["dev/processes/flow.md"] = "# Flow",
        };
        FakeTeamCatalog catalog = new() { Teams = [new TeamSummary("Alpha", [], [], true) { TeamType = new VersionedRef("dev", "1.0.0") }] };
        BuiltinRoleSkills roleSkills = new(catalog, new TeamTypeCatalog(this.dir.Options(), NullLogger<TeamTypeCatalog>.Instance, builtins));
        SkillsChangedTurnHook withRole = new(this.personas, this.skills, new FakePromptSource(), roleSkills);
        this.personas.Add(new PersonaIdentity("Nova", "QA", "nova", ["Alpha"], Skills: ["team-building"], Role: new RoleRef("dev", "qa", "1.0.0")), "You test.");
        IReadOnlyList<string> started = ["team-building", "huddle-guide"];

        string? state = await withRole.OnSessionOpeningAsync(new SessionOpening(Scope(started), SessionOpenReason.Fresh, null), ct);
        TurnAddition? addition = await withRole.BeforeTurnAsync(new TurnStarting(Scope(started), RoomId, state), ct);

        Assert.Null(addition?.Text);
    }

    /// <summary>A notice whose Turn never sent is given again, because only After marks it heard.</summary>
    [Fact]
    public async Task TurnThatNeverSent_TellsAgain()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        this.Hire(["team-building"]);
        string? state = await this.OpenAsync(SessionOpenReason.Fresh, null, ["team-building"], ct);
        this.SetSkills(["team-building", "huddle-guide"]);

        TurnAddition? unsent = await this.hook.BeforeTurnAsync(new TurnStarting(Scope(["team-building"]), RoomId, state), ct);
        TurnAddition? next = await this.hook.BeforeTurnAsync(new TurnStarting(Scope(["team-building"]), RoomId, state), ct);

        Assert.NotNull(unsent?.Text);
        Assert.Equal(unsent.Text, next?.Text);
    }

    /// <summary>A goldfish possession gets no notice.</summary>
    [Fact]
    public void CleanScope_DoesNotApply()
    {
        Assert.False(this.hook.AppliesTo(Scope([]) with { Clean = true }));
        Assert.True(this.hook.AppliesTo(Scope([])));
    }

    private static TurnHookScope Scope(IReadOnlyList<string> started) =>
        new("Nova", ReadsFiles: true, FileChangesOn: false, DeclaredWatches: [], StartedSkills: started);

    private void Hire(IReadOnlyList<string> held) =>
        this.personas.Add(new PersonaIdentity("Nova", "Meal Planner", "nova", [], Skills: held), "You plan meals.");

    private void SetSkills(IReadOnlyList<string> held)
    {
        Persona nova = Assert.IsType<Persona>(this.personas.Get("Nova"));
        Assert.True(this.personas.TryReplaceText("Nova", nova.Text, PersonaFrontmatter.WriteListField(nova.Text, "skills", held)));
    }

    private string Description(string name) => Assert.IsType<Skill>(this.skills.Get(name)).Description;

    private Task<string?> OpenAsync(SessionOpenReason reason, string? state, IReadOnlyList<string> started, CancellationToken ct) =>
        this.hook.OnSessionOpeningAsync(new SessionOpening(Scope(started), reason, state), ct);

    private async Task<(string? Text, string? State)> TurnAsync(IReadOnlyList<string> started, string? state, CancellationToken ct)
    {
        TurnAddition? addition = await this.hook.BeforeTurnAsync(new TurnStarting(Scope(started), RoomId, state), ct);
        string? after = await this.hook.AfterTurnAsync(new TurnEnded(Scope(started), RoomId, state, []), addition, ct);
        return (addition?.Text, after);
    }
}
