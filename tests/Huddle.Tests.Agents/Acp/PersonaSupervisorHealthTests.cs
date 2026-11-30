using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.App;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.FileChanges;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Skills;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Fakes;
using Agency.Huddle.Tests.Pipes;
using Agency.Huddle.Tests.Waiting;
using static Agency.Huddle.Tests.Acp.PersonaSupervisorTestSupport;

namespace Agency.Huddle.Tests.Acp;

/// <summary>
/// What <see cref="PersonaSupervisor"/> records in <see cref="PersonaHealth"/> when a host starts,
/// fails to start or is stopped. Split from the former single <c>PersonaSupervisorTests</c> class;
/// the shared builders live in <see cref="PersonaSupervisorTestSupport"/>.
/// </summary>
public sealed class PersonaSupervisorHealthTests
{
    /// <summary>
    /// Pins Spec §8.2 and Spec §4 (P4 - "degrade, never reject"): a Persona whose <see cref="Persona.Adapter"/>
    /// names an id no <see cref="AdapterProfile"/> is configured for is not rejected. <see cref="PersonaSupervisor"/>
    /// must report <see cref="PersonaState.Degraded"/> naming the unknown id, and it must still create and start a
    /// runner on the default profile - asserted here via <see cref="FakeAgentHostFactory.Calls"/>, because a test
    /// that only checked for Degraded would pass even if the Persona had failed to start at all, which is exactly
    /// the defect P4 rules out.
    /// </summary>
    [Fact]
    public async Task UnknownAdapter_IsRecordedAsDegradedAndStillStartsAHost()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = new FakeAgentHostFactory();
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        personaStore.Add(Identity("nova") with { Adapter = "bogus-adapter" }, "You are Nova.");

        await supervisor.StartAsync(ct);

        // Waiting on Degraded alone races StopAsync against the still-in-flight start: the
        // resolver's warning is reported before host.StartAsync is even awaited (see the comment
        // in PersonaSupervisor.StartHostIfMissingAsync), so health can already read Degraded before
        // the runner has registered with the factory. Waiting for both is what actually proves the
        // runner started, which is the point of this test.
        await WaitUntilAsync(
            () => health.Get("nova") is { State: PersonaState.Degraded } && factory.Calls.Any(call => call.Persona.Name == "nova"),
            ct);
        await supervisor.StopAsync(ct);

        var status = health.Get("nova");
        Assert.NotNull(status);
        Assert.Equal(PersonaState.Degraded, status.State);
        Assert.Contains("bogus-adapter", status.Reason, StringComparison.Ordinal);
        Assert.Single(factory.Calls, call => call.Persona.Name == "nova");
    }

    /// <summary>
    /// Pins Spec §12 F-1 and use case U14, the Skills-side twin of
    /// <see cref="UnknownAdapter_IsRecordedAsDegradedAndStillStartsAHost"/>: a Persona whose frontmatter
    /// names a Skill <see cref="Agency.Huddle.App.Skills.SkillStore"/> does not resolve is not rejected
    /// either. <see cref="PersonaSupervisor"/> must report <see cref="PersonaState.Degraded"/> with the
    /// Skill's own warning text and must still create and start a runner - asserted via
    /// <see cref="FakeAgentHostFactory.Calls"/>, for the same reason the Adapter test asserts it: a test
    /// that only checked for Degraded would pass even if the Persona had failed to start at all. As of
    /// this task, <see cref="PersonaSupervisor"/>'s constructor does not yet take a
    /// <see cref="Agency.Huddle.App.Skills.SkillStore"/> (Task 5.2.i wires it in), so nothing here yet
    /// resolves the unknown Skill name into this Degraded report - the Persona starts and stays Online,
    /// which is what fails <see cref="Assert.Equal{T}(T, T)"/> below.
    /// </summary>
    [Fact]
    public async Task Start_UnknownSkill_ReportsDegradedWithReason()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = new FakeAgentHostFactory();
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        personaStore.Add(Identity("nova") with { Skills = ["nonexistent"] }, "You are Nova.");

        await supervisor.StartAsync(ct);

        // Waiting for the factory call alone (rather than for Degraded too, as the Adapter test does)
        // is deliberate here: nothing in this constructor can report Degraded for a Skill yet, so
        // waiting on that condition as well would hang until the outer CancellationTokenSource fires
        // and fail with a cancellation, not the clean assertion failure this task calls for.
        await WaitUntilAsync(() => factory.Calls.Any(call => call.Persona.Name == "nova"), ct);
        await supervisor.StopAsync(ct);

        var status = health.Get("nova");
        Assert.NotNull(status);
        Assert.Equal(PersonaState.Degraded, status.State);
        Assert.Equal("Skill 'nonexistent' does not exist.", status.Reason);
        Assert.Single(factory.Calls, call => call.Persona.Name == "nova");
    }

    /// <summary>A Skill that was missing at the start stays reported after Turns complete: the session still runs without it.</summary>
    [Fact]
    public async Task Start_UnknownSkill_StaysDegradedAfterACompletedTurn()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(15));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = new FakeAgentHostFactory();
        factory.Session.EnqueueReply("one");
        factory.Session.EnqueueReply("two");
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        personaStore.Add(Identity("nova") with { Skills = ["nonexistent"] }, "You are Nova.");
        await supervisor.StartAsync(ct);

        var (_, roomId) = await Eventually.DirectRoomAsync(fixture.Services, "nova", ct);
        var chat = fixture.Services.GetRequiredService<ChatService>();
        var store = fixture.Services.GetRequiredService<IChatStore>();
        await chat.PostAsync(roomId, KnownIds.Human, "first", ct: ct);
        await Eventually.HistoryCountAsync(store, roomId, 2, ct);

        // The second Turn reaching the session proves the first one's completion has been reported.
        await chat.PostAsync(roomId, KnownIds.Human, "second", ct: ct);
        await WaitUntilAsync(() => factory.Session.Prompts.Count >= 2, ct);

        var status = health.Get("nova");
        await supervisor.StopAsync(ct);

        Assert.NotNull(status);
        Assert.Equal(PersonaState.Degraded, status.State);
        Assert.Equal("Skill 'nonexistent' does not exist.", status.Reason);
    }

    /// <summary>A Model the Adapter does not offer is reported beside the start warnings, not in their place.</summary>
    [Fact]
    public async Task Start_UnknownSkillAndUnknownModel_ReportsBoth()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(15));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = new FakeAgentHostFactory();
        factory.Session.Models = [new AgentModelOption("claude-3", "Claude 3", null)];
        factory.Session.EnqueueReply("one");
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        personaStore.Add(Identity("nova") with { Skills = ["nonexistent"] }, "You are Nova.", model: "claude-9");
        await supervisor.StartAsync(ct);

        var (_, roomId) = await Eventually.DirectRoomAsync(fixture.Services, "nova", ct);
        var chat = fixture.Services.GetRequiredService<ChatService>();
        var store = fixture.Services.GetRequiredService<IChatStore>();
        await chat.PostAsync(roomId, KnownIds.Human, "first", ct: ct);
        await Eventually.HistoryCountAsync(store, roomId, 2, ct);

        var status = health.Get("nova");
        await supervisor.StopAsync(ct);

        Assert.NotNull(status);
        Assert.Equal(PersonaState.Degraded, status.State);
        Assert.Equal("Skill 'nonexistent' does not exist. The Model 'claude-9' is not in the Adapter's catalog; running on its default.", status.Reason);
    }

    /// <summary>
    /// A Skill that was missing at the start and exists now says to Restart, the Agent stays Degraded and nothing restarts it;
    /// if it disappears again before the Restart, the original text returns.
    /// </summary>
    [Fact]
    public async Task MissingSkill_ThatAppearsThenDisappears_SaysRestartThenDoesNotExist()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(15));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = new FakeAgentHostFactory();
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        personaStore.Add(Identity("nova") with { Skills = ["later"] }, "You are Nova.");
        await supervisor.StartAsync(ct);
        await WaitUntilAsync(() => supervisor.RunningHostCount == 1, ct);

        WriteSkill(skillStore, "later");
        await WaitUntilAsync(() => health.Get("nova")?.Reason == NowExists("later"), ct);
        Assert.Equal(PersonaState.Degraded, health.Get("nova")?.State);

        Directory.Delete(Path.Combine(skillStore.SkillsDirectory, "later"), recursive: true);
        skillStore.Refresh();
        await WaitUntilAsync(() => health.Get("nova")?.Reason == "Skill 'later' does not exist.", ct);
        Assert.Equal(PersonaState.Degraded, health.Get("nova")?.State);

        await supervisor.StopAsync(ct);
        Assert.Single(factory.Calls);
    }

    /// <summary>Only the Skill that appeared changes its text: the other start warnings and the Model warning stay, also after a completed Turn.</summary>
    [Fact]
    public async Task MissingSkill_ThatAppears_KeepsEveryOtherWarning()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(15));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = new FakeAgentHostFactory();
        factory.Session.Models = [new AgentModelOption("claude-3", "Claude 3", null)];
        factory.Session.EnqueueReply("one");
        factory.Session.EnqueueReply("two");
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        var tracker = fixture.Services.GetRequiredService<FileChangeTracker>();
        using var supervisor = new PersonaSupervisor(
            options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore, tracker);

        personaStore.Add(Identity("nova") with { Adapter = "bogus-adapter", Skills = ["nonexistent", "later"], Watches = ["Nope"] }, "You are Nova.", model: "claude-9");
        await supervisor.StartAsync(ct);
        await WaitUntilAsync(() => supervisor.RunningHostCount == 1, ct);
        string before = health.Get("nova")?.Reason ?? string.Empty;
        string expected = before.Replace("Skill 'later' does not exist.", NowExists("later"), StringComparison.Ordinal);
        // contains-ok: precondition that the Adapter warning is in the reason; the whole reason is compared with Equal below.
        Assert.Contains("bogus-adapter", before, StringComparison.Ordinal);
        // contains-ok: precondition that the Model warning is in the reason.
        Assert.Contains("claude-9", before, StringComparison.Ordinal);
        // contains-ok: precondition that the watched-folder warning is in the reason.
        Assert.Contains("Watched folder 'Nope'", before, StringComparison.Ordinal);
        Assert.NotEqual(before, expected);

        WriteSkill(skillStore, "later");
        await WaitUntilAsync(() => health.Get("nova")?.Reason == expected, ct);

        var (_, roomId) = await Eventually.DirectRoomAsync(fixture.Services, "nova", ct);
        var chat = fixture.Services.GetRequiredService<ChatService>();
        var store = fixture.Services.GetRequiredService<IChatStore>();
        await chat.PostAsync(roomId, KnownIds.Human, "first", ct: ct);
        await Eventually.HistoryCountAsync(store, roomId, 2, ct);
        await chat.PostAsync(roomId, KnownIds.Human, "second", ct: ct);
        await WaitUntilAsync(() => factory.Session.Prompts.Count >= 2, ct);

        PersonaStatus? status = health.Get("nova");
        await supervisor.StopAsync(ct);

        Assert.NotNull(status);
        Assert.Equal(PersonaState.Degraded, status.State);
        Assert.Equal(expected, status.Reason);
    }

    /// <summary>A Skill appearing does not overwrite a failed Turn's reason; the next completed Turn shows the Restart text.</summary>
    [Fact]
    public async Task MissingSkill_ThatAppearsAfterAFailedTurn_LeavesTheFailureReason()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(15));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = new FakeAgentHostFactory();
        factory.Session.EnqueueFailure(new AgentException("the provider refused."));
        factory.Session.EnqueueReply("two");
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        personaStore.Add(Identity("nova") with { Skills = ["later"] }, "You are Nova.");
        await supervisor.StartAsync(ct);

        var (_, roomId) = await Eventually.DirectRoomAsync(fixture.Services, "nova", ct);
        var chat = fixture.Services.GetRequiredService<ChatService>();
        await chat.PostAsync(roomId, KnownIds.Human, "first", ct: ct);
        await WaitUntilAsync(() => health.Get("nova")?.Reason?.Contains("the provider refused.", StringComparison.Ordinal) == true, ct);
        string failure = health.Get("nova")?.Reason ?? string.Empty;

        WriteSkill(skillStore, "later");
        Assert.Equal(failure, health.Get("nova")?.Reason);

        await chat.PostAsync(roomId, KnownIds.Human, "second", ct: ct);
        await WaitUntilAsync(() => health.Get("nova")?.Reason == NowExists("later"), ct);

        await supervisor.StopAsync(ct);
    }

    /// <summary>A Skill that appears while the Adapter is still starting is not lost: the started Agent says to Restart.</summary>
    [Fact]
    public async Task MissingSkill_ThatAppearsDuringTheStart_SaysRestart()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(15));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var factory = new FakeAgentHostFactory { StartGate = release.Task };
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        personaStore.Add(Identity("nova") with { Skills = ["later"] }, "You are Nova.");
        await supervisor.StartAsync(ct);
        await WaitUntilAsync(() => factory.Calls.Count == 1, ct);

        WriteSkill(skillStore, "later");
        release.SetResult();
        await WaitUntilAsync(() => supervisor.RunningHostCount == 1, ct);

        PersonaStatus? status = health.Get("nova");
        await supervisor.StopAsync(ct);

        Assert.NotNull(status);
        Assert.Equal(PersonaState.Degraded, status.State);
        Assert.Equal(NowExists("later"), status.Reason);
    }

    /// <summary>A start that failed stays Offline with its own reason when the missing Skill appears afterwards.</summary>
    [Fact]
    public async Task MissingSkill_ThatAppearsAfterAFailedStart_StaysOffline()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(15));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = new FakeAgentHostFactory();
        factory.FailNextCreateWith(new AgentException("session/new failed."));
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        personaStore.Add(Identity("nova") with { Skills = ["later"] }, "You are Nova.");
        await supervisor.StartAsync(ct);
        await WaitUntilAsync(() => health.Get("nova") is { State: PersonaState.Offline }, ct);

        WriteSkill(skillStore, "later");
        PersonaStatus? status = health.Get("nova");
        await supervisor.StopAsync(ct);

        Assert.NotNull(status);
        Assert.Equal(PersonaState.Offline, status.State);
        Assert.Equal("session/new failed.", status.Reason);
    }

    /// <summary>The warning for a Skill that was missing at the start and exists now.</summary>
    /// <param name="name">The Skill's name.</param>
    private static string NowExists(string name) => $"Skill '{name}' now exists. Click Restart on the Agent's card to use it.";

    /// <summary>Writes a valid Skill into the store's folder and publishes it at once, as a copy into the folder does.</summary>
    /// <param name="skills">The store.</param>
    /// <param name="name">The Skill's name.</param>
    private static void WriteSkill(SkillStore skills, string name)
    {
        string folder = Directory.CreateDirectory(Path.Combine(skills.SkillsDirectory, name)).FullName;
        File.WriteAllText(Path.Combine(folder, "SKILL.md"), $"---\nname: {name}\ndescription: Test text.\n---\nBody.");
        skills.Refresh();
    }

    /// <summary>
    /// Pins FC §6.10: a Persona whose frontmatter declares a <c>watches</c> entry
    /// <see cref="Agency.Huddle.App.FileChanges.FileChangeTracker.CheckDeclared"/> flags is not
    /// rejected either. <see cref="PersonaSupervisor"/> must report <see cref="PersonaState.Degraded"/>
    /// with the tracker's own warning text and must still create and start a runner - the same
    /// "degrade, never reject" shape as the Adapter and Skill tests above.
    /// </summary>
    [Fact]
    public async Task Start_UnresolvableWatchesEntry_ReportsDegradedWithWarning()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = new FakeAgentHostFactory();
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        var tracker = fixture.Services.GetRequiredService<FileChangeTracker>();
        using var supervisor = new PersonaSupervisor(
            options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore, tracker);

        personaStore.Add(Identity("nova") with { Watches = ["Nope"] }, "You are Nova.");

        await supervisor.StartAsync(ct);

        await WaitUntilAsync(() => factory.Calls.Any(call => call.Persona.Name == "nova"), ct);
        await supervisor.StopAsync(ct);

        var status = health.Get("nova");
        Assert.NotNull(status);
        Assert.Equal(PersonaState.Degraded, status.State);
        var dataDirName = Path.GetFileName(options.Value.DataDir);
        Assert.Equal($"Watched folder 'Nope' is not an Agent or a folder inside {dataDirName}.", status.Reason);
        Assert.Single(factory.Calls, call => call.Persona.Name == "nova");
    }

    /// <summary>The Adapter, Skill and Watches warnings are all independent sources of one Degraded report (FC §6.10) and join in that order: Adapter first, then Skills, then Watches.</summary>
    [Fact]
    public async Task Start_WarningsJoinAdapterSkillAndWatches()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = new FakeAgentHostFactory();
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        var tracker = fixture.Services.GetRequiredService<FileChangeTracker>();
        using var supervisor = new PersonaSupervisor(
            options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore, tracker);

        personaStore.Add(Identity("nova") with { Adapter = "bogus-adapter", Skills = ["nonexistent"], Watches = ["Nope"] }, "You are Nova.");

        await supervisor.StartAsync(ct);

        await WaitUntilAsync(
            () => health.Get("nova") is { State: PersonaState.Degraded } && factory.Calls.Any(call => call.Persona.Name == "nova"),
            ct);
        await supervisor.StopAsync(ct);

        var status = health.Get("nova");
        Assert.NotNull(status);
        Assert.Equal(PersonaState.Degraded, status.State);
        var reason = status.Reason!;
        var dataDirName = Path.GetFileName(options.Value.DataDir);
        var adapterIndex = reason.IndexOf("bogus-adapter", StringComparison.Ordinal);
        var skillIndex = reason.IndexOf("Skill 'nonexistent' does not exist.", StringComparison.Ordinal);
        var watchIndex = reason.IndexOf($"Watched folder 'Nope' is not an Agent or a folder inside {dataDirName}.", StringComparison.Ordinal);
        Assert.True(adapterIndex >= 0, reason);
        Assert.True(skillIndex > adapterIndex, reason);
        Assert.True(watchIndex > skillIndex, reason);
    }

    /// <summary>
    /// FC §6.11: with the resolved Adapter Profile's <c>ReadsFiles</c> false and the Persona's
    /// frontmatter declaring a non-empty <c>watches</c> list, the supervisor reports the "ignored"
    /// warning instead of <see cref="Agency.Huddle.App.FileChanges.FileChangeTracker.CheckDeclared"/>'s
    /// - and does so independent of whether a <see cref="Agency.Huddle.App.FileChanges.FileChangeTracker"/>
    /// was even injected, which this test's construction call deliberately omits.
    /// </summary>
    [Fact]
    public async Task Start_ProfileReadsFilesFalse_WarnsWatchesIgnored()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?>
            {
                ["Team:Acp:Enabled"] = "true",
                ["Team:Acp:Adapters:0:Id"] = "agency",
                ["Team:Acp:Adapters:0:Command"] = "agency-acp",
                ["Team:Acp:Adapters:0:ReadsFiles"] = "false",
            },
            cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = new FakeAgentHostFactory();
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        personaStore.Add(Identity("nova") with { Adapter = "agency", Watches = ["Shared"] }, "You are Nova.");

        await supervisor.StartAsync(ct);

        await WaitUntilAsync(() => factory.Calls.Any(call => call.Persona.Name == "nova"), ct);
        await supervisor.StopAsync(ct);

        var status = health.Get("nova");
        Assert.NotNull(status);
        Assert.Equal(PersonaState.Degraded, status.State);
        Assert.Equal("Watched folders are ignored: the Adapter 'agency' cannot read files.", status.Reason);
    }

    /// <summary>An adapter-not-installed <see cref="InvalidOperationException"/> - the same shape <c>DotAcpAgentHostFactory</c> throws - is recorded as Offline, carrying the exception's own actionable message.</summary>
    [Fact]
    public async Task MissingAdapter_IsRecordedAsOfflineWithItsReason()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        WritePersonaFile(options, "nova");

        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var exception = new InvalidOperationException(
            "No ACP adapter is installed for Persona 'nova'. Run tools/acp/install.ps1 "
            + "(or set Team:Acp:AdapterPath / Team:Acp:Args) before enabling this Persona.");
        var factory = ScriptedAgentHostFactory.FailFor(new FakeAgentHostFactory(), "nova", exception);
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        await supervisor.StartAsync(ct);
        await WaitUntilAsync(() => health.Get("nova") is { State: PersonaState.Offline }, ct);
        await supervisor.StopAsync(ct);

        var status = health.Get("nova");
        Assert.NotNull(status);
        Assert.Equal(PersonaState.Offline, status.State);
        Assert.Contains("tools/acp/install.ps1", status.Reason, StringComparison.Ordinal);
    }

    /// <summary>Spec §4: a start failure for authentication with no offered methods is recorded as Offline with the sign-in-again instruction, the same copy a failed Turn shows.</summary>
    [Fact]
    public async Task Start_AuthenticationRequiredWithoutMethods_ReasonSaysSignInAgain()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        WritePersonaFile(options, "nova");

        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = ScriptedAgentHostFactory.FailFor(new FakeAgentHostFactory(), "nova", new AgentAuthenticationRequiredException([]));
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        await supervisor.StartAsync(ct);
        await WaitUntilAsync(() => health.Get("nova") is { State: PersonaState.Offline }, ct);
        await supervisor.StopAsync(ct);

        PersonaStatus? status = health.Get("nova");
        Assert.NotNull(status);
        Assert.Equal(
            "Claude needs you to sign in again. Run claude in a terminal and sign in, then send the Message again.",
            status.Reason);
    }

    /// <summary>Spec §4: a start-up failure whose own message names the fix reaches the Human unchanged, without a generic prefix or a replacement reason.</summary>
    [Fact]
    public async Task StartFails_AdapterNamesTheFix_MessagePassesThrough()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        var ct = cts.Token;
        const string adapterMessage = "session/new failed: Invalid proxy URL in HTTPS_PROXY: x. Fix or unset HTTPS_PROXY and restart Claude Code.";

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        WritePersonaFile(options, "nova");

        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = ScriptedAgentHostFactory.FailFor(new FakeAgentHostFactory(), "nova", new AgentException(adapterMessage));
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        await supervisor.StartAsync(ct);
        await WaitUntilAsync(() => health.Get("nova") is { State: PersonaState.Offline }, ct);
        await supervisor.StopAsync(ct);

        PersonaStatus? status = health.Get("nova");
        Assert.NotNull(status);
        Assert.Equal(adapterMessage, status.Reason);
    }

    /// <summary>A host that failed to start reports not-running to the start gate at once, instead of the gate waiting out its whole timeout.</summary>
    [Fact]
    public async Task WaitUntilRunningAsync_HostFailedToStart_ReturnsFalseBeforeTheTimeout()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(20));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        WritePersonaFile(options, "nova");

        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = ScriptedAgentHostFactory.FailFor(new FakeAgentHostFactory(), "nova", new InvalidOperationException("No ACP adapter is installed."));
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);
        await supervisor.StartAsync(ct);
        var started = System.Diagnostics.Stopwatch.StartNew();

        bool running = await ((Agency.Huddle.App.Teams.IPersonaStartGate)supervisor).WaitUntilRunningAsync("nova", TimeSpan.FromSeconds(15), ct);
        started.Stop();
        await supervisor.StopAsync(ct);

        Assert.False(running);
        Assert.True(started.Elapsed < TimeSpan.FromSeconds(10));
    }

    /// <summary>An <see cref="AgentAuthenticationRequiredException"/> is recorded as Offline, and when it carries auth methods their names are the actionable text in the reason.</summary>
    [Fact]
    public async Task AuthenticationRequired_IsRecordedAsOfflineAndNamesTheAuthMethods()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        WritePersonaFile(options, "nova");

        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var exception = new AgentAuthenticationRequiredException([new AuthMethodInfo("oauth", "OAuth", null)]);
        var factory = ScriptedAgentHostFactory.FailFor(new FakeAgentHostFactory(), "nova", exception);
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        await supervisor.StartAsync(ct);
        await WaitUntilAsync(() => health.Get("nova") is { State: PersonaState.Offline }, ct);
        await supervisor.StopAsync(ct);

        var status = health.Get("nova");
        Assert.NotNull(status);
        Assert.Equal(PersonaState.Offline, status.State);
        Assert.Contains("OAuth", status.Reason, StringComparison.Ordinal);
    }

    /// <summary>An <see cref="AgentProcessStartException"/> is recorded as Offline, carrying the exception's own message verbatim - it already names the path and the OS error.</summary>
    [Fact]
    public async Task AdapterProcessFailingToStart_IsRecordedAsOfflineWithItsReason()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        WritePersonaFile(options, "nova");

        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var exception = new AgentProcessStartException("Failed to start 'node'.", new IOException("No such file or directory"));
        var factory = ScriptedAgentHostFactory.FailFor(new FakeAgentHostFactory(), "nova", exception);
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        await supervisor.StartAsync(ct);
        await WaitUntilAsync(() => health.Get("nova") is { State: PersonaState.Offline }, ct);
        await supervisor.StopAsync(ct);

        var status = health.Get("nova");
        Assert.NotNull(status);
        Assert.Equal(PersonaState.Offline, status.State);
        Assert.Equal("Failed to start 'node'.", status.Reason);
    }

    /// <summary>A bare <see cref="AgentException"/> - the shape a failed <c>session/new</c> call throws - is recorded as Offline, carrying its own message verbatim.</summary>
    [Fact]
    public async Task SessionNewFailing_IsRecordedAsOfflineWithItsReason()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        WritePersonaFile(options, "nova");

        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var exception = new AgentException("session/new failed: the adapter rejected the request.");
        var factory = ScriptedAgentHostFactory.FailFor(new FakeAgentHostFactory(), "nova", exception);
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        await supervisor.StartAsync(ct);
        await WaitUntilAsync(() => health.Get("nova") is { State: PersonaState.Offline }, ct);
        await supervisor.StopAsync(ct);

        var status = health.Get("nova");
        Assert.NotNull(status);
        Assert.Equal(PersonaState.Offline, status.State);
        Assert.Equal("session/new failed: the adapter rejected the request.", status.Reason);
    }

    /// <summary>An exception type nothing here anticipated still produces a reason - never a blank badge - naming the exception's own type and message.</summary>
    [Fact]
    public async Task AnUnanticipatedException_StillProducesAReason()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        WritePersonaFile(options, "nova");

        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var exception = new FormatException("weird format.");
        var factory = ScriptedAgentHostFactory.FailFor(new FakeAgentHostFactory(), "nova", exception);
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        await supervisor.StartAsync(ct);
        await WaitUntilAsync(() => health.Get("nova") is { State: PersonaState.Offline }, ct);
        await supervisor.StopAsync(ct);

        var status = health.Get("nova");
        Assert.NotNull(status);
        Assert.Equal(PersonaState.Offline, status.State);
        Assert.Equal("FormatException: weird format.", status.Reason);
    }

    /// <summary>Removing a Persona - which stops and disposes its host - also drops its now-stale health entry, rather than leaving an Online badge for an Agent that no longer exists.</summary>
    [Fact]
    public async Task StoppingAHost_RemovesItsHealthEntry()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        var ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        var options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        var personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        var factory = new FakeAgentHostFactory();
        var health = NewHealth();
        var resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using var supervisor = new PersonaSupervisor(options, personaStore, factory, resolver, health, new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        personaStore.Add(Identity("nova"), "You are Nova.");
        await supervisor.StartAsync(ct);
        await WaitUntilAsync(() => supervisor.RunningHostCount >= 1, ct);
        Assert.NotNull(health.Get("nova"));

        personaStore.Remove("nova");

        await WaitUntilAsync(() => health.Get("nova") is null, ct);
        await supervisor.StopAsync(ct);

        Assert.Null(health.Get("nova"));
    }
}