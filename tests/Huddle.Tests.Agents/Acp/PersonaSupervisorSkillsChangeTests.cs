using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Agency.Huddle.App;
using Agency.Huddle.App.Acp;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Pipes;
using static Agency.Huddle.Tests.Acp.PersonaSupervisorTestSupport;

namespace Agency.Huddle.Tests.Acp;

/// <summary>
/// <see cref="PersonaSupervisor"/> and a change to an Agent's Skills (ADR-0114): a Skills-only change keeps the running host, so the
/// Agent keeps what it remembers; the two changes a running session cannot take still restart it. The built-in
/// <c>huddle-guide</c> grants no App Tool and <c>team-building</c> grants two.
/// </summary>
public sealed class PersonaSupervisorSkillsChangeTests
{
    /// <summary>A Skill that grants nothing, added to an Agent that already holds one, does not restart it.</summary>
    [Fact]
    public async Task SkillAdded_ToAnAgentWithSkills_KeepsItsHost()
    {
        int starts = await StartsAfterAsync(["huddle-guide"], ["huddle-guide", "wrap-up"]);

        Assert.Equal(1, starts);
    }

    /// <summary>The first Skill of an Agent that started with none restarts it, so it is offered <c>read_skill</c>.</summary>
    [Fact]
    public async Task FirstSkill_RestartsItsHost()
    {
        int starts = await StartsAfterAsync([], ["huddle-guide"]);

        Assert.Equal(2, starts);
    }

    /// <summary>A Skill that grants App Tools restarts the Agent, so it is offered them.</summary>
    [Fact]
    public async Task SkillThatGrantsTools_RestartsItsHost()
    {
        int starts = await StartsAfterAsync(["huddle-guide"], ["huddle-guide", "team-building"]);

        Assert.Equal(2, starts);
    }

    /// <summary>Starts an Agent holding <paramref name="before"/>, rewrites its file to hold <paramref name="after"/>, and counts how
    /// many times its host was started once the change has settled.</summary>
    private static async Task<int> StartsAfterAsync(IReadOnlyList<string> before, IReadOnlyList<string> after)
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using var fixture = await PipeHostFixture.StartAsync(
            new Dictionary<string, string?> { ["Team:Acp:Enabled"] = "true" }, cts);
        IOptions<TeamOptions> options = fixture.Services.GetRequiredService<IOptions<TeamOptions>>();
        PersonaStore personaStore = fixture.Services.GetRequiredService<PersonaStore>();
        FakeAgentHostFactory factory = new();
        AdapterProfileResolver resolver = fixture.Services.GetRequiredService<AdapterProfileResolver>();
        using var skillStore = NewSkillStore(options);
        using PersonaSupervisor supervisor = new(options, personaStore, factory, resolver, NewHealth(), new FakePromptSource(), new RoomFollows(), NullLoggerFactory.Instance, NullLogger<PersonaSupervisor>.Instance, skillStore);

        personaStore.Add(new PersonaIdentity("nova", "nova", "nova", [], Skills: before), "You are Nova.");
        await supervisor.StartAsync(ct);
        await WaitUntilAsync(() => factory.Calls.Count >= 1, ct);

        Persona nova = Assert.IsType<Persona>(personaStore.Get("nova"));
        Assert.True(personaStore.TryReplaceText("nova", nova.Text, PersonaFrontmatter.WriteListField(nova.Text, "skills", after)));

        // Bounded grace period for OnPersonasChanged to decide, as the other no-restart guards in this suite wait.
        await Task.Delay(TimeSpan.FromMilliseconds(500), ct);
        await supervisor.StopAsync(ct);
        return factory.Calls.Count;
    }
}
