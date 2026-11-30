using Agency.Huddle.App.Components.Layout;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Agency.Huddle.Tests.Ui.SkillPacks;

/// <summary>Pins <see cref="SkillArrivalWatcher"/> (Skill Packs spec §6.9.9): the "ready" snackbars for Skills that become
/// usable.</summary>
public sealed class SkillArrivalWatcherTests : IDisposable
{
    private readonly SkillsUiFixture fixture = new();

    /// <summary>Disposes the fixture.</summary>
    public void Dispose()
    {
        this.fixture.Dispose();
    }

    /// <summary>A Skill becoming usable raises one success snackbar naming it; the first snapshot raises none.</summary>
    [Fact]
    public async Task SkillBecomesReady_OneSnackbarNamingIt()
    {
        this.fixture.Host.Source();
        this.fixture.Host.SkillsMd();
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        ISnackbar snackbar = ctx.Services.GetRequiredService<ISnackbar>();
        _ = ctx.Render<SkillArrivalWatcher>();
        Assert.Empty(snackbar.ShownSnackbars);

        this.fixture.Host.SkillsMd(this.fixture.Host.Catalog("one", ["docx"], name => this.fixture.Host.CloneSkill(name)));
        await this.fixture.Host.ReadAsync();

        Snackbar shown = Assert.Single(snackbar.ShownSnackbars);
        Assert.Equal("docx is ready", shown.Message);
        Assert.Equal(Severity.Success, shown.Severity);
    }

    /// <summary>Four arrivals in one snapshot raise one "ready" snackbar with the count.</summary>
    [Fact]
    public async Task FourArrivals_OneSnackbar()
    {
        this.fixture.Host.Source();
        this.fixture.Host.SkillsMd();
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        ISnackbar snackbar = ctx.Services.GetRequiredService<ISnackbar>();
        _ = ctx.Render<SkillArrivalWatcher>();

        this.fixture.Host.SkillsMd(this.fixture.Host.Catalog("four", ["a1", "a2", "a3", "a4"], name => this.fixture.Host.CloneSkill(name)));
        await this.fixture.Host.ReadAsync();

        Assert.Equal("4 Skills are ready", Assert.Single(snackbar.ShownSnackbars).Message);
    }
}
