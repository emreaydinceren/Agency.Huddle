using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Agency.Huddle.App;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Skills;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Pipes;
using Agency.Huddle.Tests.Waiting;

namespace Agency.Huddle.Tests.Acp;

/// <summary>
/// Pins the production wiring of Let Agents join in (ADR-0116): the runner <see cref="PersonaSupervisor"/> starts reads the same
/// <see cref="RoomListeners"/> the server decides owed Turns with. A runner left to build its own would know no join-in Room, so
/// it would drop every Turn the server owes it and the switch would do nothing.
/// </summary>
public sealed class PersonaSupervisorJoinInTests
{
    /// <summary>An un-mentioned Message in a group Room that lets Agents join in reaches the supervised Agent's session as a Turn.</summary>
    [Fact]
    public async Task Supervisor_PassesTheRoomListeners()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(20));
        CancellationToken ct = cts.Token;
        await using PipeHostFixture fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        IOptions<TeamOptions> options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        PersonaStore personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        ITeamDirectory directory = fixture.Services.GetRequiredService<ITeamDirectory>();
        ChatService chat = fixture.Services.GetRequiredService<ChatService>();
        FakeAgentHostFactory factory = new();
        factory.Session.EnqueueReply("ok");
        using SkillStore skillStore = new(options, NullLogger<SkillStore>.Instance);
        using PersonaSupervisor supervisor = new(
            options,
            personaStore,
            factory,
            fixture.Services.GetRequiredService<AdapterProfileResolver>(),
            new PersonaHealth(TimeProvider.System, NullLogger<PersonaHealth>.Instance),
            new FakePromptSource(),
            new RoomFollows(),
            NullLoggerFactory.Instance,
            NullLogger<PersonaSupervisor>.Instance,
            skillStore,
            listeners: fixture.Services.GetRequiredService<RoomListeners>());
        try
        {
            personaStore.Add(new PersonaIdentity("nova", "nova", "nova", []), "You are Nova.");
            await supervisor.StartAsync(ct);
            (string agentId, _) = await Eventually.DirectRoomAsync(fixture.Services, directory, "nova", ct);
            User? kai = await directory.UpsertAgentUserAsync("kai", null, ct);
            Assert.NotNull(kai);
            Room group = await directory.CreateRoomAsync("Plan", [KnownIds.Human, agentId, kai.Id], ct);
            await chat.SetRoomJoinInAsync(group.Id, on: true, ct);

            await chat.PostAsync(group.Id, KnownIds.Human, "the flight is cheaper on Friday", ct: ct);
            await Eventually.UntilAsync(() => factory.Session.Prompts.Count == 1, ct, interval: TimeSpan.FromMilliseconds(20));

            // contains-ok: prompt text; the goldens pin the whole join-in line, this pins that the supervised runner adds it.
            Assert.Contains("This Room lets Agents join in", factory.Session.Prompts[0], StringComparison.Ordinal);
        }
        finally
        {
            await supervisor.StopAsync(TestContext.Current.CancellationToken);
        }
    }
}
