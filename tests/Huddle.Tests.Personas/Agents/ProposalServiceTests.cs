namespace Agency.Huddle.Tests.Agents;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Agency.Huddle.App;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Questions;
using Agency.Huddle.App.Avatars;
using Agency.Huddle.App.TeamTypes;
using Agency.Huddle.App.Agents;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Teams;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Acp.Tools;
using Agency.Huddle.Tests.Factories;

/// <summary>
/// Pins <see cref="ProposalService"/> against Spec §6.10's happy path and non-happy paths, Spec
/// §8.5's invariants (exactly once, serial, honest, wakes), Spec §14 D-7 (no rollback) and use
/// cases U2 and U5 - using real collaborators throughout (<see cref="SqliteTeamDirectory"/>,
/// <see cref="PersonaStore"/>, <see cref="FileChatStore"/>, <see cref="ChatService"/>,
/// <see cref="ProposalStore"/>) in one <see cref="TempDataDir"/> per test, the same style
/// <c>ProposeAgentsToolTests</c> already uses for this layer.
/// </summary>
public sealed class ProposalServiceTests
{
    /// <summary>
    /// Spec §6.10's happy path: approving a Proposal of three valid Candidates creates all three
    /// Persona files, reports <see cref="ProposalOutcomeKind.Created"/>, posts the outcome as a
    /// Message from the Human that Mentions the proposer by its current Name, and leaves the
    /// Proposal store holding nothing for that Room.
    /// </summary>
    [Fact]
    public async Task Approve_ThreeValid_CreatesAllAndPostsHumanMessageMentioningProposer()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Fixture fixture = await Fixture.CreateAsync(ct);
        var proposer = await fixture.Directory.UpsertAgentUserAsync("Chief of Staff", null, ct);
        Assert.NotNull(proposer);
        var room = await fixture.Directory.CreateRoomAsync("Launch", [KnownIds.Human, proposer.Id], ct);

        IReadOnlyList<Candidate> candidates =
        [
            new Candidate("Vera", "vera", "Researcher", "You research things.", [], null),
            new Candidate("Quill", "quill", "Writer", "You write things.", [], null),
            new Candidate("Iris", "iris", "Reviewer", "You review things.", [], null),
        ];
        var proposal = ProposalServiceTests.MakeProposal(room.Id, proposer.Id, proposer.Name, candidates);
        _ = fixture.Proposals.TryPut(proposal);

        var outcome = await fixture.Service.ApproveAsync(room.Id, proposal.Id, ct);

        Assert.Equal(ProposalOutcomeKind.Created, outcome.Kind);
        Assert.True(File.Exists(fixture.Personas.Paths.DefinitionFile("Vera")));
        Assert.True(File.Exists(fixture.Personas.Paths.DefinitionFile("Quill")));
        Assert.True(File.Exists(fixture.Personas.Paths.DefinitionFile("Iris")));

        var human = await fixture.Directory.GetHumanAsync(ct);
        var history = await fixture.Store.ReadAllAsync(room.Id, ct);
        var last = history[^1];
        Assert.Equal(human.Id, last.SenderId);
        Assert.Equal("Approved. Created Vera (default model), Quill (default model) and Iris (default model). @Chief of Staff go ahead.", last.Text);

        Assert.Null(fixture.Proposals.Get(room.Id));
    }

    /// <summary>
    /// Spec §12 F-10: the library grows between propose and Approve - here, a Persona sharing
    /// Iris's Alias is added after the Proposal was made. Vera and Quill still become Agents,
    /// Iris does not, and the outcome is honest (Spec §8.5): every Candidate ends up in
    /// <see cref="ProposalOutcome.Created"/> or <see cref="ProposalOutcome.Failed"/>, with the
    /// failure's reason model-facing text (Spec §6.8) rather than a filesystem path.
    /// </summary>
    [Fact]
    public async Task Approve_OneCollidesSinceProposing_PartlyCreatedWithReason()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Fixture fixture = await Fixture.CreateAsync(ct);
        var proposer = await fixture.Directory.UpsertAgentUserAsync("Chief of Staff", null, ct);
        Assert.NotNull(proposer);
        var room = await fixture.Directory.CreateRoomAsync("Launch", [KnownIds.Human, proposer.Id], ct);

        IReadOnlyList<Candidate> candidates =
        [
            new Candidate("Vera", "vera", "Researcher", "You research things.", [], null),
            new Candidate("Quill", "quill", "Writer", "You write things.", [], null),
            new Candidate("Iris", "scout", "Reviewer", "You review things.", [], null),
        ];
        var proposal = ProposalServiceTests.MakeProposal(room.Id, proposer.Id, proposer.Name, candidates);
        _ = fixture.Proposals.TryPut(proposal);

        // Written AFTER proposing, sharing Iris's Alias "scout" with an unrelated Persona - the
        // library moved since propose_agents ran, and Approve must catch it (Spec §12 F-10).
        fixture.Personas.Add(new PersonaIdentity("Rowan", "Existing Role", "scout", []), "Existing Rowan body.");

        var outcome = await fixture.Service.ApproveAsync(room.Id, proposal.Id, ct);

        Assert.Equal(ProposalOutcomeKind.PartlyCreated, outcome.Kind);
        Assert.Equal(["Vera", "Quill"], outcome.Created);
        var failure = Assert.Single(outcome.Failed);
        Assert.Equal("Iris", failure.Name);
        CandidateCheckerTests.AssertProblemsAreModelFacing([failure.Reason]);
        Assert.Equal(
            "Approved. Created Vera (default model) and Quill (default model). Could not create Iris: Persona Alias 'scout' is also used by 'Agents/Rowan/Rowan.md'. @Chief of Staff",
            outcome.PostedText);

        Assert.True(File.Exists(fixture.Personas.Paths.DefinitionFile("Vera")));
        Assert.True(File.Exists(fixture.Personas.Paths.DefinitionFile("Quill")));
        Assert.False(File.Exists(fixture.Personas.Paths.DefinitionFile("Iris")));
    }

    /// <summary>
    /// The live-process limit refuses an Approve whose Candidates carry no Team: 7 processes run, the
    /// limit is 8 and the Proposal adds 3 - nothing is attempted, so no Candidate file is written, and
    /// the text names "live processes".
    /// </summary>
    [Fact]
    public async Task Approve_LiveProcessesExceeded_CreatesNoneAndNamesLiveProcesses()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Fixture fixture = await Fixture.CreateAsync(ct, maxLive: 8);
        fixture.Limits.LiveProcesses = 7;
        (string RoomId, string ProposerId, string ProposerName) arranged = await ArrangeRoomAsync(fixture, ct);
        IReadOnlyList<Candidate> candidates =
        [
            new Candidate("Vera", "vera", "Researcher", "You research things.", [], null),
            new Candidate("Quill", "quill", "Writer", "You write things.", [], null),
            new Candidate("Iris", "iris", "Reviewer", "You review things.", [], null),
        ];
        Proposal proposal = ProposalServiceTests.MakeProposal(arranged.RoomId, arranged.ProposerId, arranged.ProposerName, candidates);
        _ = fixture.Proposals.TryPut(proposal);

        ProposalOutcome outcome = await fixture.Service.ApproveAsync(arranged.RoomId, proposal.Id, ct);

        Assert.Equal(ProposalOutcomeKind.OverLimit, outcome.Kind);
        Assert.Empty(outcome.Created);
        Assert.Empty(outcome.Failed);
        Assert.Equal(
            "Approved, but nothing was created: 7 of 8 agent processes are running; hiring 3 would make 10. @Chief of Staff",
            outcome.PostedText);
        Assert.False(File.Exists(fixture.Personas.Paths.DefinitionFile("Vera")));
        Assert.False(File.Exists(fixture.Personas.Paths.DefinitionFile("Quill")));
        Assert.False(File.Exists(fixture.Personas.Paths.DefinitionFile("Iris")));
    }

    /// <summary>
    /// A full Team refuses an Approve naming "per Team" while another Team with room still accepts
    /// the same hire: Alpha holds 8 of 8, Beta holds 1.
    /// </summary>
    [Fact]
    public async Task Approve_TeamFullWhileAnotherHasRoom_RefusesOnlyTheFullTeam()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Fixture fixture = await Fixture.CreateAsync(ct);
        fixture.Limits.SetTeam("Alpha", 8);
        fixture.Limits.SetTeam("Beta", 1);
        (string RoomId, string ProposerId, string ProposerName) arranged = await ArrangeRoomAsync(fixture, ct);
        Proposal full = ProposalServiceTests.MakeProposal(
            arranged.RoomId, arranged.ProposerId, arranged.ProposerName, [new Candidate("Vera", "vera", "Researcher", "You research things.", ["Alpha"], null)]);
        _ = fixture.Proposals.TryPut(full);

        ProposalOutcome refused = await fixture.Service.ApproveAsync(arranged.RoomId, full.Id, ct);

        Assert.Equal(ProposalOutcomeKind.OverLimit, refused.Kind);
        Assert.Equal(
            "Approved, but nothing was created: Team 'Alpha' has 8 of 8 Agents; hiring 1 would make 9. @Chief of Staff",
            refused.PostedText);
        Assert.False(File.Exists(fixture.Personas.Paths.DefinitionFile("Vera")));

        Proposal roomy = ProposalServiceTests.MakeProposal(
            arranged.RoomId, arranged.ProposerId, arranged.ProposerName, [new Candidate("Quill", "quill", "Writer", "You write things.", ["Beta"], null)]);
        _ = fixture.Proposals.TryPut(roomy);

        ProposalOutcome accepted = await fixture.Service.ApproveAsync(arranged.RoomId, roomy.Id, ct);

        Assert.Equal(ProposalOutcomeKind.Created, accepted.Kind);
    }

    /// <summary>
    /// A Candidate with no Team counts only against the live-process limit: the per-Team limit is 1 and
    /// a Team is full, yet the Team-less hire is created.
    /// </summary>
    [Fact]
    public async Task Approve_CandidateWithoutTeam_IgnoresPerTeamLimit()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Fixture fixture = await Fixture.CreateAsync(ct, maxPerTeam: 1);
        fixture.Limits.SetTeam("Alpha", 1);
        (string RoomId, string ProposerId, string ProposerName) arranged = await ArrangeRoomAsync(fixture, ct);
        Proposal proposal = ProposalServiceTests.MakeProposal(
            arranged.RoomId, arranged.ProposerId, arranged.ProposerName, [new Candidate("Vera", "vera", "Researcher", "You research things.", [], null)]);
        _ = fixture.Proposals.TryPut(proposal);

        ProposalOutcome outcome = await fixture.Service.ApproveAsync(arranged.RoomId, proposal.Id, ct);

        Assert.Equal(ProposalOutcomeKind.Created, outcome.Kind);
    }

    /// <summary>Creates the proposer "Chief of Staff" and a Room with the Human, for the hire-limit tests.</summary>
    /// <param name="fixture">The fixture whose directory the Room is created in.</param>
    /// <param name="ct">Cancels the directory calls.</param>
    private static async Task<(string RoomId, string ProposerId, string ProposerName)> ArrangeRoomAsync(Fixture fixture, CancellationToken ct)
    {
        var proposer = await fixture.Directory.UpsertAgentUserAsync("Chief of Staff", null, ct);
        Assert.NotNull(proposer);
        var room = await fixture.Directory.CreateRoomAsync("Launch", [KnownIds.Human, proposer.Id], ct);
        return (room.Id, proposer.Id, proposer.Name);
    }

    /// <summary>
    /// Spec §8.5's "exactly once" invariant and Spec §12 F-11: a second Approve of the same
    /// Proposal id - the loser of two tabs racing the same click - finds nothing, reports
    /// <see cref="ProposalOutcomeKind.Gone"/>, and posts no second Message.
    /// </summary>
    [Fact]
    public async Task Approve_SecondCall_GoneAndPostsNothing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Fixture fixture = await Fixture.CreateAsync(ct);
        var proposer = await fixture.Directory.UpsertAgentUserAsync("Chief of Staff", null, ct);
        Assert.NotNull(proposer);
        var room = await fixture.Directory.CreateRoomAsync("Launch", [KnownIds.Human, proposer.Id], ct);

        IReadOnlyList<Candidate> candidates = [new Candidate("Vera", "vera", "Researcher", "You research things.", [], null)];
        var proposal = ProposalServiceTests.MakeProposal(room.Id, proposer.Id, proposer.Name, candidates);
        _ = fixture.Proposals.TryPut(proposal);

        var first = await fixture.Service.ApproveAsync(room.Id, proposal.Id, ct);
        Assert.Equal(ProposalOutcomeKind.Created, first.Kind);
        var countAfterFirst = (await fixture.Store.ReadAllAsync(room.Id, ct)).Count;

        var second = await fixture.Service.ApproveAsync(room.Id, proposal.Id, ct);

        Assert.Equal(ProposalOutcomeKind.Gone, second.Kind);
        Assert.Empty(second.Created);
        Assert.Empty(second.Failed);
        Assert.Equal(string.Empty, second.PostedText);
        var countAfterSecond = (await fixture.Store.ReadAllAsync(room.Id, ct)).Count;
        Assert.Equal(countAfterFirst, countAfterSecond);
    }

    /// <summary>
    /// Spec §6.10's implementation notes: the Mention is resolved from
    /// <see cref="Proposal.ProposerAgentId"/> at post time, not the <see cref="Proposal.ProposerName"/>
    /// captured when the Proposal was made - a proposer renamed while its Proposal waited is still
    /// woken, under its new Name.
    /// </summary>
    [Fact]
    public async Task Approve_ProposerRenamed_MentionsNewName()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Fixture fixture = await Fixture.CreateAsync(ct);
        var proposer = await fixture.Directory.UpsertAgentUserAsync("Chief of Staff", null, ct);
        Assert.NotNull(proposer);
        var room = await fixture.Directory.CreateRoomAsync("Launch", [KnownIds.Human, proposer.Id], ct);

        IReadOnlyList<Candidate> candidates = [new Candidate("Vera", "vera", "Researcher", "You research things.", [], null)];
        var proposal = ProposalServiceTests.MakeProposal(room.Id, proposer.Id, proposer.Name, candidates);
        _ = fixture.Proposals.TryPut(proposal);

        var renamed = fixture.Directory.RenameUser(proposer.Id, "Ops Lead");
        Assert.True(renamed);

        var outcome = await fixture.Service.ApproveAsync(room.Id, proposal.Id, ct);

        Assert.Equal(ProposalOutcomeKind.Created, outcome.Kind);
        Assert.Equal("Approved. Created Vera (default model). @Ops Lead go ahead.", outcome.PostedText);
    }

    /// <summary>
    /// Spec §12 F-17: the proposer no longer exists when Approve runs - Approve still creates the
    /// valid Candidates, and the text omits the Mention entirely rather than send a dangling '@'.
    /// </summary>
    [Fact]
    public async Task Approve_ProposerDeleted_NoMention()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Fixture fixture = await Fixture.CreateAsync(ct);
        var room = await fixture.Directory.CreateRoomAsync("Launch", [KnownIds.Human], ct);

        IReadOnlyList<Candidate> candidates = [new Candidate("Vera", "vera", "Researcher", "You research things.", [], null)];

        // No User is ever registered for this id - standing in for a proposer whose Persona (and
        // whose Team Directory row, in spirit) is gone by the time the Human clicks Approve.
        var proposal = ProposalServiceTests.MakeProposal(room.Id, "ghost-agent-id", "Chief of Staff", candidates);
        _ = fixture.Proposals.TryPut(proposal);

        var outcome = await fixture.Service.ApproveAsync(room.Id, proposal.Id, ct);

        Assert.Equal(ProposalOutcomeKind.Created, outcome.Kind);

        // "Go ahead" is an instruction to the proposer; addressed to nobody, it is as much a
        // dangling reference as the '@' itself, so a missing proposer drops the whole trailing
        // clause, not just the Mention.
        Assert.Equal("Approved. Created Vera (default model).", outcome.PostedText);
        Assert.DoesNotContain('@', outcome.PostedText);
    }

    /// <summary>
    /// Spec §6.10's Constraints: when <c>PostAsync</c> fails after Agents were already created -
    /// here, because the Room was deleted mid-Approve - the failure is logged, never thrown, and
    /// <see cref="ProposalOutcome.PostedText"/> still carries the text that would have been said, so
    /// a caller can show it. No rollback (Spec §14 D-7): the Agent created before the failure
    /// stays. The Room is deleted directly through <see cref="Fixture.Directory"/>, not through
    /// <see cref="ChatService.DeleteRoomAsync"/>, because that higher-level door also drops the
    /// pending Proposal (Spec §12 F-16) - this test needs the Proposal to still be there when
    /// Approve runs, and only the Room gone underneath it.
    /// </summary>
    [Fact]
    public async Task Approve_RoomDeletedMidApprove_LogsAndStillReturnsPostedText()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Fixture fixture = await Fixture.CreateAsync(ct);
        var proposer = await fixture.Directory.UpsertAgentUserAsync("Chief of Staff", null, ct);
        Assert.NotNull(proposer);
        var room = await fixture.Directory.CreateRoomAsync("Launch", [KnownIds.Human, proposer.Id], ct);

        IReadOnlyList<Candidate> candidates = [new Candidate("Vera", "vera", "Researcher", "You research things.", [], null)];
        var proposal = ProposalServiceTests.MakeProposal(room.Id, proposer.Id, proposer.Name, candidates);
        _ = fixture.Proposals.TryPut(proposal);

        await fixture.Directory.DeleteRoomAsync(room.Id, ct);

        var outcome = await fixture.Service.ApproveAsync(room.Id, proposal.Id, ct);

        Assert.Equal(ProposalOutcomeKind.Created, outcome.Kind);
        Assert.Equal("Approved. Created Vera (default model). @Chief of Staff go ahead.", outcome.PostedText);
        Assert.True(File.Exists(fixture.Personas.Paths.DefinitionFile("Vera")));
    }

    /// <summary>
    /// Spec §6.10's Declined template and use case U4: declining a Proposal creates nothing, posts
    /// the outcome as a Message from the Human that names every declined Candidate and Mentions the
    /// proposer, and leaves the Proposal store holding nothing for that Room. Unlike the Created,
    /// PartlyCreated and NoneCreated templates, the Declined template's own worked example joins
    /// Names with plain commas, not "and" - <c>"Declined the proposed Agents: Vera, Quill."</c> -
    /// so this deliberately does not reuse the "A, B and C" Name-list helper the other outcomes do.
    /// </summary>
    [Fact]
    public async Task Decline_PostsDeclinedNamesAndMentionsProposer_CreatesNothing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Fixture fixture = await Fixture.CreateAsync(ct);
        var proposer = await fixture.Directory.UpsertAgentUserAsync("Chief of Staff", null, ct);
        Assert.NotNull(proposer);
        var room = await fixture.Directory.CreateRoomAsync("Launch", [KnownIds.Human, proposer.Id], ct);

        IReadOnlyList<Candidate> candidates =
        [
            new Candidate("Vera", "vera", "Researcher", "You research things.", [], null),
            new Candidate("Quill", "quill", "Writer", "You write things.", [], null),
        ];
        var proposal = ProposalServiceTests.MakeProposal(room.Id, proposer.Id, proposer.Name, candidates);
        _ = fixture.Proposals.TryPut(proposal);

        var outcome = await fixture.Service.DeclineAsync(room.Id, proposal.Id, ct);

        Assert.Equal(ProposalOutcomeKind.Declined, outcome.Kind);
        Assert.Empty(outcome.Created);
        Assert.Empty(outcome.Failed);
        Assert.Equal("Declined the proposed Agents: Vera, Quill. @Chief of Staff", outcome.PostedText);

        Assert.False(File.Exists(fixture.Personas.Paths.DefinitionFile("Vera")));
        Assert.False(File.Exists(fixture.Personas.Paths.DefinitionFile("Quill")));
        Assert.Empty(fixture.Personas.Entries);

        Assert.Null(fixture.Proposals.Get(room.Id));
    }

    /// <summary>
    /// Spec §8.5's "exactly once" invariant, now proven for Decline too: a second Decline of the
    /// same Proposal id finds nothing, reports <see cref="ProposalOutcomeKind.Gone"/>, and posts no
    /// second Message.
    /// </summary>
    [Fact]
    public async Task Decline_SecondCall_Gone()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Fixture fixture = await Fixture.CreateAsync(ct);
        var proposer = await fixture.Directory.UpsertAgentUserAsync("Chief of Staff", null, ct);
        Assert.NotNull(proposer);
        var room = await fixture.Directory.CreateRoomAsync("Launch", [KnownIds.Human, proposer.Id], ct);

        IReadOnlyList<Candidate> candidates = [new Candidate("Vera", "vera", "Researcher", "You research things.", [], null)];
        var proposal = ProposalServiceTests.MakeProposal(room.Id, proposer.Id, proposer.Name, candidates);
        _ = fixture.Proposals.TryPut(proposal);

        var first = await fixture.Service.DeclineAsync(room.Id, proposal.Id, ct);
        Assert.Equal(ProposalOutcomeKind.Declined, first.Kind);
        var countAfterFirst = (await fixture.Store.ReadAllAsync(room.Id, ct)).Count;

        var second = await fixture.Service.DeclineAsync(room.Id, proposal.Id, ct);

        Assert.Equal(ProposalOutcomeKind.Gone, second.Kind);
        Assert.Empty(second.Created);
        Assert.Empty(second.Failed);
        Assert.Equal(string.Empty, second.PostedText);
        var countAfterSecond = (await fixture.Store.ReadAllAsync(room.Id, ct)).Count;
        Assert.Equal(countAfterFirst, countAfterSecond);
    }

    /// <summary>Builds a Proposal ready to store via <see cref="ProposalStore.TryPut"/>, timestamped from the real clock.</summary>
    /// <param name="roomId">The Room the Proposal is pending in.</param>
    /// <param name="proposerAgentId">The proposer's stable user id.</param>
    /// <param name="proposerName">The proposer's Name at the moment of proposing.</param>
    /// <param name="candidates">The Candidates the Proposal carries.</param>
    private static Proposal MakeProposal(string roomId, string proposerAgentId, string proposerName, IReadOnlyList<Candidate> candidates)
    {
        return new Proposal(Guid.CreateVersion7().ToString("N"), roomId, proposerAgentId, proposerName, candidates, TimeProvider.System.GetUtcNow());
    }

    /// <summary>
    /// A Candidate with a role is hired through <see cref="App.Teams.HireService"/>: its file carries
    /// the role's skills, the pack's skills, the <c>_role</c> reference and the pack's consult-when
    /// text, while a plain Candidate in the same Proposal is written as before, with none of them.
    /// </summary>
    [Fact]
    public async Task Approve_RoleCandidate_ArrivesWithRoleSkillsAndPackText()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using Fixture fixture = await Fixture.CreateAsync(ct, withRoles: true);
        var proposer = await fixture.Directory.UpsertAgentUserAsync("Chief of Staff", null, ct);
        Assert.NotNull(proposer);
        var room = await fixture.Directory.CreateRoomAsync("Launch", [KnownIds.Human, proposer.Id], ct);
        IReadOnlyList<Candidate> candidates =
        [
            new Candidate("Jane", "jane", "Whatever", "Ignored body.", [RoleFixtures.TeamName], null, "web/dev"),
            new Candidate("Quill", "quill", "Writer", "You write things.", [], null),
        ];
        var proposal = ProposalServiceTests.MakeProposal(room.Id, proposer.Id, proposer.Name, candidates);
        _ = fixture.Proposals.TryPut(proposal);

        var outcome = await fixture.Service.ApproveAsync(room.Id, proposal.Id, ct);

        Assert.Equal(ProposalOutcomeKind.Created, outcome.Kind);
        Persona? jane = fixture.Personas.Get("Jane");
        Assert.NotNull(jane);
        Assert.True(PersonaFrontmatter.TryReadIdentity(jane.Text, out PersonaIdentity? identity, out _));
        Assert.Equal("web/dev@1.2.0", identity.Role?.ToString());
        Assert.Equal(["test-driven-development", "target-authoring"], identity.Skills);
        Assert.Equal("Developer", identity.Title);
        Assert.Equal("sonnet", jane.Model);
        (IReadOnlyList<PersonaFrontmatterField> fields, _) = PersonaFrontmatter.Parse(jane.Text);
        Assert.Equal("code changes; .csproj changes", fields.Single(f => string.Equals(f.Key, "consult_when", StringComparison.Ordinal)).Value);
        Persona? quill = fixture.Personas.Get("Quill");
        Assert.NotNull(quill);
        Assert.True(PersonaFrontmatter.TryReadIdentity(quill.Text, out PersonaIdentity? plain, out _));
        Assert.Null(plain.Role);
        Assert.Empty(plain.Skills ?? []);
    }

    /// <summary>A role Candidate approved where no tier names a model stores the Adapter's cached default model.</summary>
    [Fact]
    public async Task Approve_RoleCandidateNoTierModel_StoresCachedDefaultModel()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeModelCatalog catalog = new() { DefaultModel = "sonnet" };
        using Fixture fixture = await Fixture.CreateAsync(ct, withRoles: true, emptyTierMap: true, catalog: catalog);

        await ProposalServiceTests.ApproveAsync(fixture, [new Candidate("Jane", "jane", "Whatever", "Body.", [RoleFixtures.TeamName], null, "web/dev")], ct);

        Assert.Equal("sonnet", fixture.Personas.Get("Jane")?.Model);
        Assert.Equal(0, catalog.ProbeCount);
    }

    /// <summary>A default learned only by probing is stored too: the hire probes once, then peeks.</summary>
    [Fact]
    public async Task Approve_RoleCandidateNoTierModel_ProbesWhenDefaultNotCached()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeModelCatalog catalog = new() { DefaultModelAfterProbe = "sonnet" };
        using Fixture fixture = await Fixture.CreateAsync(ct, withRoles: true, emptyTierMap: true, catalog: catalog);

        await ProposalServiceTests.ApproveAsync(fixture, [new Candidate("Jane", "jane", "Whatever", "Body.", [RoleFixtures.TeamName], null, "web/dev")], ct);

        Assert.Equal("sonnet", fixture.Personas.Get("Jane")?.Model);
        Assert.Equal(1, catalog.ProbeCount);
    }

    /// <summary>A probe that fails stores no Model and the hire still succeeds.</summary>
    [Fact]
    public async Task Approve_RoleCandidateProbeFails_HiresWithoutModel()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeModelCatalog catalog = new() { ThrowOnProbe = true };
        using Fixture fixture = await Fixture.CreateAsync(ct, withRoles: true, emptyTierMap: true, catalog: catalog);

        ProposalOutcome outcome = await ProposalServiceTests.ApproveAsync(fixture, [new Candidate("Jane", "jane", "Whatever", "Body.", [RoleFixtures.TeamName], null, "web/dev")], ct);

        Assert.Equal(ProposalOutcomeKind.Created, outcome.Kind);
        Persona? jane = fixture.Personas.Get("Jane");
        Assert.NotNull(jane);
        Assert.Null(jane.Model);
    }

    /// <summary>A plain Candidate stores the default Adapter's default model.</summary>
    [Fact]
    public async Task Approve_PlainCandidate_StoresDefaultModel()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeModelCatalog catalog = new() { DefaultModel = "sonnet" };
        using Fixture fixture = await Fixture.CreateAsync(ct, catalog: catalog);

        await ProposalServiceTests.ApproveAsync(fixture, [new Candidate("Quill", "quill", "Writer", "You write things.", [], null)], ct);

        Assert.Equal("sonnet", fixture.Personas.Get("Quill")?.Model);
    }

    /// <summary>A plain Candidate whose probe fails is still created and stores no Model.</summary>
    [Fact]
    public async Task Approve_PlainCandidateProbeFails_CreatesWithoutModel()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeModelCatalog catalog = new() { ThrowOnProbe = true };
        using Fixture fixture = await Fixture.CreateAsync(ct, catalog: catalog);

        ProposalOutcome outcome = await ProposalServiceTests.ApproveAsync(fixture, [new Candidate("Quill", "quill", "Writer", "You write things.", [], null)], ct);

        Assert.Equal(ProposalOutcomeKind.Created, outcome.Kind);
        Persona? quill = fixture.Personas.Get("Quill");
        Assert.NotNull(quill);
        Assert.Null(quill.Model);
    }

    /// <summary>A failed probe is not repeated for every Candidate of one Approve: the Adapter is read once.</summary>
    [Fact]
    public async Task Approve_ProbeFailsForSeveralCandidates_ProbesTheAdapterOnce()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeModelCatalog catalog = new() { ThrowOnProbe = true };
        using Fixture fixture = await Fixture.CreateAsync(ct, catalog: catalog);

        ProposalOutcome outcome = await ProposalServiceTests.ApproveAsync(
            fixture,
            [new Candidate("Quill", "quill", "Writer", "You write things.", [], null), new Candidate("Vera", "vera", "Editor", "You edit things.", [], null)],
            ct);

        Assert.Equal(ProposalOutcomeKind.Created, outcome.Kind);
        Assert.Equal(1, catalog.ProbeCount);
    }

    /// <summary>A tier-mapped role keeps the tier's model and never probes.</summary>
    [Fact]
    public async Task Approve_RoleCandidateWithTierModel_StoresTierModelWithoutProbing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeModelCatalog catalog = new() { DefaultModelAfterProbe = "opus" };
        using Fixture fixture = await Fixture.CreateAsync(ct, withRoles: true, catalog: catalog);

        await ProposalServiceTests.ApproveAsync(fixture, [new Candidate("Jane", "jane", "Whatever", "Body.", [RoleFixtures.TeamName], null, "web/dev")], ct);

        Assert.Equal("sonnet", fixture.Personas.Get("Jane")?.Model);
        Assert.Equal(0, catalog.ProbeCount);
    }

    /// <summary>Approve names the model stored for each created Agent, a plain Candidate and a role Candidate alike.</summary>
    [Fact]
    public async Task Approve_StoredModels_NamedInTheOutcome()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeModelCatalog catalog = new() { DefaultModel = "sonnet" };
        using Fixture fixture = await Fixture.CreateAsync(ct, withRoles: true, emptyTierMap: true, catalog: catalog);

        ProposalOutcome outcome = await ProposalServiceTests.ApproveAsync(
            fixture,
            [
                new Candidate("Quill", "quill", "Writer", "You write things.", [], null),
                new Candidate("Jane", "jane", "Whatever", "Body.", [RoleFixtures.TeamName], null, "web/dev"),
            ],
            ct);

        Assert.Equal("Approved. Created Quill (sonnet) and Jane (sonnet). @Chief of Staff go ahead.", outcome.PostedText);
    }

    /// <summary>An Agent that had no model stored is worded as "default model", not left unnamed.</summary>
    [Fact]
    public async Task Approve_NothingStored_SaysDefaultModel()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeModelCatalog catalog = new() { ThrowOnProbe = true };
        using Fixture fixture = await Fixture.CreateAsync(ct, catalog: catalog);

        ProposalOutcome outcome = await ProposalServiceTests.ApproveAsync(fixture, [new Candidate("Quill", "quill", "Writer", "You write things.", [], null)], ct);

        Assert.Equal("Approved. Created Quill (default model). @Chief of Staff go ahead.", outcome.PostedText);
    }

    /// <summary>An Approve that opens the new Team's Team Room names it in the outcome.</summary>
    [Fact]
    public async Task Approve_CreatesTeamRoom_NamesIt()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeModelCatalog catalog = new() { DefaultModel = "sonnet" };
        using Fixture fixture = await Fixture.CreateAsync(ct, catalog: catalog);
        _ = await fixture.Directory.UpsertAgentUserAsync("Quill", null, ct);
        fixture.TeamCatalog.Teams = [new TeamSummary("Launch Crew", [], ["Quill"], true)];

        ProposalOutcome outcome = await ProposalServiceTests.ApproveAsync(fixture, [new Candidate("Quill", "quill", "Writer", "You write things.", ["Launch Crew"], null)], ct);

        Assert.Equal("Approved. Created Quill (sonnet). Team Room: Launch Crew. @Chief of Staff go ahead.", outcome.PostedText);
        Assert.NotNull(await fixture.Directory.FindTeamRoomAsync("Launch Crew", ct));
    }

    /// <summary>A Team that already had its Team Room before the Approve gets no Team Room line: the Approve created none.</summary>
    [Fact]
    public async Task Approve_TeamRoomAlreadyExisted_DoesNotNameIt()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeModelCatalog catalog = new() { DefaultModel = "sonnet" };
        using Fixture fixture = await Fixture.CreateAsync(ct, catalog: catalog);
        User? existing = await fixture.Directory.UpsertAgentUserAsync("Vera", null, ct);
        Assert.NotNull(existing);
        _ = await fixture.Directory.CreateRoomAsync("Launch Crew", [KnownIds.Human, existing.Id], "Launch Crew", true, ct: ct);
        _ = await fixture.Directory.UpsertAgentUserAsync("Quill", null, ct);
        fixture.TeamCatalog.Teams = [new TeamSummary("Launch Crew", [], ["Vera", "Quill"], true)];

        ProposalOutcome outcome = await ProposalServiceTests.ApproveAsync(fixture, [new Candidate("Quill", "quill", "Writer", "You write things.", ["Launch Crew"], null)], ct);

        Assert.Equal("Approved. Created Quill (sonnet). @Chief of Staff go ahead.", outcome.PostedText);
    }

    /// <summary>Proposes <paramref name="candidates"/> in a fresh Room and approves them.</summary>
    /// <param name="fixture">The fixture holding the service.</param>
    /// <param name="candidates">The Candidates to propose.</param>
    /// <param name="ct">Cancels the calls.</param>
    private static async Task<ProposalOutcome> ApproveAsync(Fixture fixture, IReadOnlyList<Candidate> candidates, CancellationToken ct)
    {
        var proposer = await fixture.Directory.UpsertAgentUserAsync("Chief of Staff", null, ct);
        Assert.NotNull(proposer);
        var room = await fixture.Directory.CreateRoomAsync("Launch", [KnownIds.Human, proposer.Id], ct);
        var proposal = ProposalServiceTests.MakeProposal(room.Id, proposer.Id, proposer.Name, candidates);
        _ = fixture.Proposals.TryPut(proposal);
        return await fixture.Service.ApproveAsync(room.Id, proposal.Id, ct);
    }

    /// <summary>
    /// Bundles the real collaborators one <see cref="ProposalService"/> under test needs - a
    /// <see cref="SqliteTeamDirectory"/>, a <see cref="PersonaStore"/>, a <see cref="CandidateChecker"/>,
    /// a <see cref="ProposalStore"/>, a <see cref="FileChatStore"/> and a <see cref="ChatService"/> -
    /// all sharing one <see cref="TempDataDir"/>, torn down together.
    /// </summary>
    private sealed class Fixture : IDisposable
    {
        private Fixture(
            TempDataDir dataDir,
            SqliteTeamDirectory directory,
            PersonaStore personas,
            ProposalStore proposals,
            FileChatStore store,
            ChatService chat,
            ProposalService service,
            HireLimitHarness limits,
            FakeTeamCatalog teamCatalog,
            TeamRoomReconciler reconciler)
        {
            this.TeamCatalog = teamCatalog;
            this.Reconciler = reconciler;
            this.DataDir = dataDir;
            this.Directory = directory;
            this.Personas = personas;
            this.Proposals = proposals;
            this.Store = store;
            this.Chat = chat;
            this.Service = service;
            this.Limits = limits;
        }

        /// <summary>The Teams the <see cref="Reconciler"/> sees; a test sets what the live catalog would report after the hire.</summary>
        public FakeTeamCatalog TeamCatalog { get; }

        /// <summary>The real <see cref="TeamRoomReconciler"/> the service brings the Team Rooms in line with.</summary>
        public TeamRoomReconciler Reconciler { get; }

        /// <summary>The Team catalog and live-process count the hire-limit guard reads.</summary>
        public HireLimitHarness Limits { get; }

        /// <summary>The temp directory backing this fixture's <see cref="TeamOptions.DataDir"/>.</summary>
        public TempDataDir DataDir { get; }

        /// <summary>The real <see cref="SqliteTeamDirectory"/> a test arranges Rooms and Members through.</summary>
        public SqliteTeamDirectory Directory { get; }

        /// <summary>The real <see cref="PersonaStore"/> a test seeds existing Agents into and reads created files back from.</summary>
        public PersonaStore Personas { get; }

        /// <summary>The real <see cref="ProposalStore"/> a test stores a Proposal into before approving it.</summary>
        public ProposalStore Proposals { get; }

        /// <summary>The real <see cref="FileChatStore"/> a test reads the posted outcome Message back from.</summary>
        public FileChatStore Store { get; }

        /// <summary>The real <see cref="ChatService"/> the <see cref="ProposalService"/> under test posts through.</summary>
        public ChatService Chat { get; }

        /// <summary>The <see cref="ProposalService"/> under test.</summary>
        public ProposalService Service { get; }

        /// <summary>
        /// Builds a fresh <see cref="Fixture"/> with an initialised Team Directory (Human Name
        /// <c>"You"</c>) and no Personas yet loaded.
        /// </summary>
        /// <param name="ct">Cancels Team Directory initialisation.</param>
        /// <param name="maxPerTeam"><see cref="AcpOptions.MaxAgentsPerTeam"/> for this fixture.</param>
        /// <param name="maxLive"><see cref="AcpOptions.MaxLiveProcesses"/> for this fixture.</param>
        /// <param name="withRoles">When <see langword="true"/>, the service can hire Candidates that carry a role, from the fake <c>web</c> team type.</param>
        /// <param name="emptyTierMap">When <see langword="true"/>, no tier names a model, as on a default install.</param>
        /// <param name="catalog">The model catalog both hire paths read the default model from; <see langword="null"/> passes none.</param>
        public static async Task<Fixture> CreateAsync(CancellationToken ct, int maxPerTeam = 8, int maxLive = 16, bool withRoles = false, bool emptyTierMap = false, FakeModelCatalog? catalog = null)
        {
            var dataDir = new TempDataDir();

            // Fully qualified, not a bare "Options.Create(...)": this type's own Options property
            // would otherwise bind first and fail with CS0120, since a static method cannot reach an
            // instance member through a simple name - ProposeAgentsToolTests' Fixture sidesteps
            // the same hazard the same way.
            IOptions<TeamOptions> options = Microsoft.Extensions.Options.Options.Create(new TeamOptions
            {
                DataDir = dataDir.Path,
                Acp = new AcpOptions { MaxAgentsPerTeam = maxPerTeam, MaxLiveProcesses = maxLive },
            });

            var directory = options.CreateDirectory();
            await directory.InitializeAsync("You", ct);

            var personas = options.CreatePersonaStore();
            var gateway = new FakeAgentGateway();
            TeamTypeCatalog? types = withRoles ? RoleFixtures.Types(dataDir) : null;
            var checker = new CandidateChecker(personas, directory, gateway, types, new FakeTeamCatalog());
            var events = new RoomEvents(NullLogger<RoomEvents>.Instance);
            var proposals = new ProposalStore(events);
            var store = options.CreateChatStore();
            var chat = new ChatService(directory, store, events, personas, options, proposals, new QuestionStore(events), NullLogger<ChatService>.Instance);
            var limits = new HireLimitHarness(options);
            RoleHirer? roleHirer = null;
            if (types is not null)
            {
                FakeSkillAvailability packs = RoleFixtures.Packs(dataDir);
                AvatarStore avatars = new(options, NullLogger<AvatarStore>.Instance);
                HireService hires = new(personas, types, packs, avatars, limits.Guard, new FakeSkillCopier(), new FakeStartGate(), NullLogger<HireService>.Instance);
                roleHirer = new RoleHirer(hires, types, packs, new RoleFixtures.Context(emptyTierMap));
            }

            FakeTeamCatalog teamCatalog = new();
            var reconciler = new TeamRoomReconciler(directory, chat, teamCatalog, events, NullLogger<TeamRoomReconciler>.Instance);
            var service = new ProposalService(proposals, checker, personas, chat, directory, limits.Guard, NullLogger<ProposalService>.Instance, roleHirer, catalog, reconciler);

            return new Fixture(dataDir, directory, personas, proposals, store, chat, service, limits, teamCatalog, reconciler);
        }

        /// <summary>Disposes the reconciler, the real <see cref="PersonaStore"/> and the underlying temp directory.</summary>
        public void Dispose()
        {
            this.Reconciler.Dispose();
            this.Personas.Dispose();
            this.DataDir.Dispose();
        }
    }
}
