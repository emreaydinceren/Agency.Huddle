using Agency.Huddle.App.Teams;

namespace Agency.Huddle.Tests.SkillPacks.RegistryService;

/// <summary>Pins <see cref="Agency.Huddle.App.SkillSources.SkillRegistry.SetupItem"/> against real files: the detail each
/// not-ready state carries, and null for what is ready or no row provides.</summary>
public sealed class SkillRegistrySetupItemTests
{
    /// <summary>A Skill with no path here is NotDownloaded, with no detail.</summary>
    [Fact]
    public async Task SetupItem_NotDownloaded_HasNoDetail()
    {
        using RegistryHost host = new();
        host.Source();
        host.SkillsMd(host.Catalog("documents", ["docx"]));
        await ReadAsync(host);

        Assert.Equal(new SkillSetupItem("docx", SkillAvailability.NotDownloaded, string.Empty), host.Registry.SetupItem("docx"));
    }

    /// <summary>A withdrawn Source's Skill carries the Source's reason.</summary>
    [Fact]
    public async Task SetupItem_Withdrawn_CarriesTheSourceReason()
    {
        using RegistryHost host = new();
        host.Source("withdrawn");
        host.SkillsMd(host.Catalog("documents", ["docx"], _ => host.CloneSkill("docx")));
        await ReadAsync(host);

        Assert.Equal(new SkillSetupItem("docx", SkillAvailability.Withdrawn, "Because."), host.Registry.SetupItem("docx"));
    }

    /// <summary>A downloaded Skill and a built-in Skill give null; a Skill no catalog lists does not.</summary>
    [Fact]
    public async Task SetupItem_Ready_IsNull()
    {
        using RegistryHost host = new();
        host.Source();
        host.SkillsMd(host.Catalog("documents", ["docx"], _ => host.CloneSkill("docx")));
        await ReadAsync(host);

        Assert.Null(host.Registry.SetupItem("docx"));
        Assert.Null(host.Registry.SetupItem("team-building"));
        Assert.Equal(SkillAvailability.Unknown, host.Registry.SetupItem("no-such-skill")?.Problem);
    }

    /// <summary>Reads the registry with the clock far enough ahead that every file is quiet.</summary>
    private static Task ReadAsync(RegistryHost host)
    {
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow.AddHours(1));
        return host.Registry.ReloadAsync(TestContext.Current.CancellationToken);
    }
}
