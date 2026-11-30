using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Factories;

namespace Agency.Huddle.Tests.Teams;

/// <summary>Pins <see cref="AgentSkillAdder"/>: the Skill goes into the Agent's file after it is copied, and a refusal says why and writes nothing.</summary>
public sealed class AgentSkillAdderTests
{
    /// <summary>A Skill the copier cannot make ready is not added, and the message names the Skill and the Agent.</summary>
    [Fact]
    public async Task AddAsync_SkillNotReady_RefusesAndLeavesTheFileAlone()
    {
        using TempDataDir dir = new();
        using PersonaStore personas = dir.CreatePersonaStore();
        _ = personas.Add(new PersonaIdentity("Ada", "Bookkeeper", "ada", Teams: []),"You keep books.");
        FakeSkillCopier copier = new() { Missing = [FakeSkillCopier.NotDownloaded("ext-skill")] };

        string? problem = await new AgentSkillAdder(personas, copier).AddAsync("Ada", "ext-skill", TestContext.Current.CancellationToken);

        Assert.Equal("ext-skill is not ready, so Ada was not given it. Install it from Settings › Skills › Get more.", problem);
        Assert.True(PersonaFrontmatter.TryReadIdentity(personas.Get("Ada")?.Text ?? string.Empty, out PersonaIdentity? identity, out _));
        Assert.Empty(identity.Skills ?? []);
    }

    /// <summary>An Agent that no longer exists is refused with its Name in the message.</summary>
    [Fact]
    public async Task AddAsync_UnknownAgent_SaysSo()
    {
        using TempDataDir dir = new();
        using PersonaStore personas = dir.CreatePersonaStore();

        string? problem = await new AgentSkillAdder(personas, new FakeSkillCopier()).AddAsync("Nobody", "ext-skill", TestContext.Current.CancellationToken);

        Assert.Equal("Nobody could not be found.", problem);
    }

    /// <summary>A change the Human makes to the Agent's file while the Skill is being copied is not overwritten: nothing is written and the Human is told to try again (the rule <c>give_skills</c> follows).</summary>
    [Fact]
    public async Task AddAsync_FileChangesDuringTheCopy_IsNotOverwritten()
    {
        using TempDataDir dir = new();
        using PersonaStore personas = dir.CreatePersonaStore();
        _ = personas.Add(new PersonaIdentity("Ada", "Bookkeeper", "ada", Teams: [], Skills: ["first"]), "You keep books.");
        FakeSkillCopier copier = new();
        string edited = string.Empty;
        copier.OnEnsure = names =>
        {
            Assert.Equal(["ext-skill"], names);
            edited = (personas.Get("Ada")?.Text ?? string.Empty) + "\nA late edit by the Human.\n";
            _ = personas.Update("Ada", edited, null, null, null);
        };

        string? problem = await new AgentSkillAdder(personas, copier).AddAsync("Ada", "ext-skill", TestContext.Current.CancellationToken);

        Assert.Equal("Ada's file changed while this ran, so ext-skill was not added. Try again.", problem);
        string text = personas.Get("Ada")?.Text ?? string.Empty;
        Assert.Equal(edited, text);
        Assert.True(PersonaFrontmatter.TryReadIdentity(text, out PersonaIdentity? identity, out _));
        Assert.Equal(["first"], identity.Skills);
    }

    /// <summary>A ready Skill is copied first and then written after the Skills the Agent already holds.</summary>
    [Fact]
    public async Task AddAsync_ReadySkill_IsCopiedAndAppended()
    {
        using TempDataDir dir = new();
        using PersonaStore personas = dir.CreatePersonaStore();
        _ = personas.Add(new PersonaIdentity("Ada", "Bookkeeper", "ada", Teams: [], Skills: ["first"]),"You keep books.");
        FakeSkillCopier copier = new();

        string? problem = await new AgentSkillAdder(personas, copier).AddAsync("Ada", "ext-skill", TestContext.Current.CancellationToken);

        Assert.Null(problem);
        Assert.Equal(["ext-skill"], Assert.Single(copier.Calls));
        Assert.True(PersonaFrontmatter.TryReadIdentity(personas.Get("Ada")?.Text ?? string.Empty, out PersonaIdentity? identity, out _));
        Assert.Equal(["first", "ext-skill"], identity.Skills);
    }
}
