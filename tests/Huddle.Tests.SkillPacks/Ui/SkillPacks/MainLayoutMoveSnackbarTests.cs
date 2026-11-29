using Agency.Huddle.App.Components.Layout;
using Agency.Huddle.App.SkillSources.Move;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Agency.Huddle.Tests.Ui.SkillPacks;

/// <summary>Pins <see cref="MoveReportAnnouncer"/> (Skill Packs spec §6.13): the move's report shows once, with its severity,
/// and not again after a restart.</summary>
public sealed class MainLayoutMoveSnackbarTests : IDisposable
{
    private readonly SkillsUiFixture fixture = new();

    /// <summary>Disposes the fixture.</summary>
    public void Dispose()
    {
        this.fixture.Dispose();
    }

    /// <summary>An unshown report shows once as a snackbar; a second render, like a restart, shows nothing.</summary>
    [Fact]
    public async Task UnshownReport_ShownOnce()
    {
        MoveReportStore store = new(this.fixture.Host.Settings);
        store.Save(new MoveReport(DateTimeOffset.UnixEpoch, false, 6, 263, 0, 1, 0, [], [new MoveProblem("a", "b")]), shown: false);
        await using MudBunitContext first = this.fixture.NewContext();
        first.Services.AddSingleton(store);

        _ = first.Render<MoveReportAnnouncer>();

        Snackbar shown = Assert.Single(first.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
        Assert.Equal("Skills moved to SKILLS.md · 1 could not be moved", shown.Message);
        Assert.Equal(Severity.Warning, shown.Severity);

        await using MudBunitContext second = this.fixture.NewContext();
        second.Services.AddSingleton(new MoveReportStore(this.fixture.Host.Settings));
        _ = second.Render<MoveReportAnnouncer>();
        Assert.Empty(second.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
    }

    /// <summary>A failed move is an error; a clean one a success.</summary>
    [Fact]
    public void SeverityOf_FailureAndClean()
    {
        MoveReport clean = new(DateTimeOffset.UnixEpoch, false, 6, 263, 0, 1, 0, [], []);

        Assert.Equal(Severity.Error, MoveReportAnnouncer.SeverityOf(MoveReport.Failure(DateTimeOffset.UnixEpoch, [])));
        Assert.Equal(Severity.Success, MoveReportAnnouncer.SeverityOf(clean));
        Assert.Equal(Severity.Warning, MoveReportAnnouncer.SeverityOf(clean with { SkillsWithIgnoredTools = ["x"] }));
    }
}
