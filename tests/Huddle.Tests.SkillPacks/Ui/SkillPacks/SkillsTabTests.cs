using Agency.Huddle.App.Components.Settings.Skills;
using Agency.Huddle.App.Skills.Ui;
using Agency.Huddle.App.SkillSources;
using Agency.Huddle.Tests.Waiting;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using Agency.Huddle.App.Components.Shared;

namespace Agency.Huddle.Tests.Ui.SkillPacks;

/// <summary>Pins <see cref="SkillsTab"/>, the Your Skills section (Skill Packs spec §6.9.3): a row per Skill on this computer,
/// Copy prompt on a copy whose source folder is gone, Built in, Hide and Show hidden, the State filter, the keys it marks as
/// seen, and the virtualised grid for a very large registry.</summary>
public sealed class SkillsTabTests : IDisposable
{
    private readonly SkillsUiFixture fixture = new();

    /// <summary>Disposes the fixture.</summary>
    public void Dispose()
    {
        this.fixture.Dispose();
    }

    /// <summary>There is one row per Skill on this computer (built in, Yours and downloaded) and none for a catalog Skill
    /// that has no folder here.</summary>
    [Fact]
    public async Task Rows_OnlyTheSkillsOnThisComputer()
    {
        await this.WriteCopyAsync("mine");
        await this.SeedOneOfTwoDownloadedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IReadOnlyList<string> names = Names(cut);
        Assert.Contains("alpha", names);
        Assert.Contains("docx", names);
        Assert.Contains("mine", names); // contains-ok: membership; the list holds other rows
        Assert.Contains("team-building", names);
        Assert.DoesNotContain("beta", names);
        Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>Show hidden lists a hidden Skill that is not on this computer, with no Copy prompt, so it can be brought
    /// back.</summary>
    [Fact]
    public async Task ShowHidden_ListsAHiddenSkillThatIsNotHere_WithoutCopyPrompt()
    {
        await this.SeedOneOfTwoDownloadedAsync();
        Assert.Equal(HiddenWriteResult.Written, this.fixture.Host.Hidden.Hide("beta"));
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        Assert.DoesNotContain("beta", Names(cut));

        await cut.InvokeAsync(() => cut.Find(".skills-tab-show-hidden input").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = true }));

        cut.WaitForAssertion(() => Assert.NotNull(Row(cut, "beta").QuerySelector(".skill-state-chip-hidden")));
        await OpenMenuAsync(cut, "beta");
        Assert.NotEmpty(cut.FindAll(".skills-menu-unhide"));
        Assert.Empty(cut.FindAll(".skills-menu-copy-prompt"));
    }

    /// <summary>The keys marked as seen on leaving include a catalog Skill with no row, so its New count clears.</summary>
    [Fact]
    public async Task ListedKeys_IncludeCatalogSkillsWithNoRow()
    {
        await this.SeedOneOfTwoDownloadedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IReadOnlyList<string> keys = cut.FindComponent<SkillsTab>().Instance.ListedKeys;
        Assert.Contains("skill:alpha", keys); // contains-ok: membership; the list holds other rows
        Assert.Contains("skill:beta", keys); // contains-ok: membership; the list holds other rows
    }

    /// <summary>A copy whose source folder is not here keeps its row, shows Not downloaded, and its Copy prompt copies the
    /// fetch prompt with the keyed snackbar.</summary>
    [Fact]
    public async Task CopyWithoutSourceFolder_ShowsNotDownloaded_AndCopyPromptCopies()
    {
        await this.WriteCopyAsync("alpha");
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal("Not downloaded", Row(cut, "alpha").QuerySelector(".skill-state-chip-notdownloaded .status-chip")?.TextContent.Trim());
        await OpenMenuAsync(cut, "alpha");
        await cut.InvokeAsync(() => cut.Find(".skills-menu-copy-prompt").ClickAsync());

        JSRuntimeInvocation copy = Assert.Single(ctx.Module(JsModule.Clipboard).Invocations["copy"]);
        Assert.Contains("alpha", Assert.IsType<string>(copy.Arguments[0]), StringComparison.Ordinal); // contains-ok: the prompt text itself is pinned by SkillPromptBuilderTests
        Snackbar shown = Assert.Single(ctx.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
        Assert.Equal(PromptClipboard.CopiedMessage, shown.Message);
    }

    /// <summary>A Skill's description carries its full text as the cell's tooltip, because the grid clamps it to two lines (#474).</summary>
    [Fact]
    public async Task Description_IsClampedByCssAndCarriesItsFullTextAsATooltip()
    {
        await this.fixture.SeedDownloadedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IElement description = Assert.IsAssignableFrom<IElement>(Row(cut, "alpha").QuerySelector(".skills-description"));
        Assert.False(string.IsNullOrWhiteSpace(description.TextContent));
        Assert.Equal(description.TextContent.Trim(), description.GetAttribute("title")?.Trim());
    }

    /// <summary>A built-in Skill shows Built in and no registry state.</summary>
    [Fact]
    public async Task BuiltIn_ShowsBuiltIn()
    {
        await this.fixture.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IElement row = Row(cut, "team-building");
        Assert.NotNull(row.QuerySelector(".skills-builtin-chip"));
        Assert.Null(row.QuerySelector(".skill-state-chip-available"));
    }

    /// <summary>The Source cell is one short name, never the joined repository, commit and licence line, and a Skill nobody holds reads "None" in Used by (#739).</summary>
    [Fact]
    public async Task SourceCell_IsAShortName_AndAnEmptyUsedByReadsNone()
    {
        await this.fixture.SeedDownloadedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IElement row = Row(cut, "alpha");
        string source = Assert.IsAssignableFrom<IElement>(row.QuerySelector(".skills-origin")).TextContent.Trim();
        Assert.DoesNotContain(" · ", source, StringComparison.Ordinal);
        Assert.Equal("None", Assert.IsAssignableFrom<IElement>(row.QuerySelector(".skills-used-by-none")).TextContent.Trim());
    }

    /// <summary>The page's one intro covers both sections and names who downloads: the Chief of Staff, never
    /// Huddle (#739).</summary>
    [Fact]
    public async Task Intro_CoversBothSections()
    {
        await this.fixture.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        string intro = cut.Find(".settings-intro").TextContent.Trim();
        Assert.Equal(
            "A Skill is a folder of instructions that an Agent reads when its work calls for it. "
            + "Your Skills lists those on this computer; giving one to an Agent copies it, so later changes reach it only when you apply an update. "
            + "Get more lists what your catalogs offer: tick what you want and ask your Chief of Staff, who is told to say what it would download and wait for your yes. "
            + "Huddle itself never downloads Skills.",
            intro);
    }

    /// <summary>Hide removes the row; Show hidden brings it back with the Hidden chip.</summary>
    [Fact]
    public async Task Hide_RemovesRow_ShowHiddenBringsItBack()
    {
        await this.fixture.SeedDownloadedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await OpenMenuAsync(cut, "alpha");
        await cut.InvokeAsync(() => cut.Find(".skills-menu-hide").ClickAsync());
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-skill='alpha']")));

        await cut.InvokeAsync(() => cut.Find(".skills-tab-show-hidden input").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = true }));

        cut.WaitForAssertion(() => Assert.NotNull(Row(cut, "alpha").QuerySelector(".skill-state-chip-hidden")));
    }

    /// <summary>The State filter narrows the rows to that state.</summary>
    [Fact]
    public async Task StateFilter_NarrowsRows()
    {
        this.fixture.Host.Agent("Jane", ["alpha"]);
        await this.fixture.SeedDownloadedAsync("alpha", "beta");
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.Find(".skills-tab-state-filter button").ClickAsync());
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-menu-item")));
        await cut.InvokeAsync(() => cut.FindAll(".mud-menu-item").First(static item => item.TextContent.Trim() == "In use").ClickAsync());

        cut.WaitForAssertion(() => Assert.Equal(["alpha"], Names(cut)));
    }

    /// <summary>Reload is the one button beside Your Skills: adding a Skill is the Chief of Staff's job (ADR-0111).</summary>
    [Fact]
    public async Task Actions_HoldReloadOnly()
    {
        await this.fixture.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal("Reload", Assert.Single(cut.FindAll(".skills-tab-actions button")).TextContent.Trim());
    }

    /// <summary>Problems lists a catalog whose file is missing, once, and its Copy fix prompt copies a prompt naming the
    /// row.</summary>
    [Fact]
    public async Task Problems_MissingCatalogFile_ListedOnceWithCopyFixPrompt()
    {
        this.fixture.Host.SkillsMd("catalogs/gone.skillcatalog.json");
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IElement problem = Assert.Single(cut.FindAll(".skills-problem"));
        Assert.Matches(@"^gone\.skillcatalog\.json: \S", problem.TextContent.Trim());
        await cut.InvokeAsync(() => cut.Find(".skills-problem-copy-fix").ClickAsync());

        string copied = Assert.IsType<string>(Assert.Single(ctx.Module(JsModule.Clipboard).Invocations["copy"]).Arguments[0]);
        Assert.Contains("catalogs/gone.skillcatalog.json", copied, StringComparison.Ordinal); // contains-ok: the prompt text is pinned by SkillPromptBuilderTests
    }

    /// <summary>Problems lists what is wrong with SKILLS.md itself, which has no Copy fix prompt of its own.</summary>
    [Fact]
    public async Task Problems_ListsARegistryProblem()
    {
        Agency.Huddle.Tests.SkillPacks.RegistryService.RegistryHost.Write(this.fixture.Host.Dir, "SKILLS.md", "# Skills registry\n\nNo tables here.\n");
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Matches(@"\(R001\)$", Assert.Single(cut.FindAll(".skills-problem")).TextContent.Trim());
        Assert.Empty(cut.FindAll(".skills-problem-copy-fix"));
    }

    /// <summary>A catalog with nothing downloaded is no problem.</summary>
    [Fact]
    public async Task Problems_NotDownloadedCatalog_IsNone()
    {
        this.fixture.Host.Source();
        this.fixture.Host.SkillsMd(this.fixture.Host.Catalog("extra", ["alpha"]));
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Empty(cut.FindAll(".skills-problem"));
    }

    /// <summary>With five thousand catalog Skills the grid is virtualised and renders only a window of rows.</summary>
    [Fact]
    public async Task SkillsTab_FiveThousandRows_RendersWindowOnly()
    {
        this.fixture.Host.Source();
        string folder = this.fixture.Host.CloneSkill("shared");
        string catalog = this.fixture.Host.Catalog("huge", [.. Enumerable.Range(0, 5000).Select(static index => $"skill-{index:D4}")], _ => folder);
        this.fixture.Host.SkillsMd(catalog);
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.True(this.fixture.Host.Registry.Current.Resolved.Skills.Count >= 5000);
        Assert.True(cut.FindComponent<MudDataGrid<SkillRow>>().Instance.Virtualize);
        Assert.InRange(Names(cut).Count, 0, SkillsTab.VirtualizeAbove);
    }

    /// <summary>The Skill names of the grid's rows, in order.</summary>
    private static IReadOnlyList<string> Names(IRenderedComponent<ContainerFragment> cut) =>
        [.. cut.FindAll("[data-skill]").Select(static cell => cell.GetAttribute("data-skill") ?? string.Empty)];

    /// <summary>A catalog listing <c>alpha</c>, whose folder is here, and <c>beta</c>, which has none; and a catalog <c>documents</c> whose
    /// <c>docx</c> is here.</summary>
    private async Task SeedOneOfTwoDownloadedAsync()
    {
        this.fixture.Host.Source();
        string documents = this.fixture.Host.Catalog("documents", ["docx"], _ => this.fixture.Host.CloneSkill("docx"));
        string catalog = this.fixture.Host.Catalog("extra", ["alpha", "beta"],
            name => string.Equals(name, "alpha", StringComparison.Ordinal) ? this.fixture.Host.CloneSkill(name) : null);
        this.fixture.Host.SkillsMd(documents, catalog);
        await this.fixture.Host.ReadAsync();
    }

    /// <summary>Writes a copy in <c>Skills/</c> and waits for the Skill store to see it.</summary>
    private async Task WriteCopyAsync(string name)
    {
        string folder = Path.Combine(this.fixture.Host.Settings.SkillsDir, name);
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "SKILL.md"), $"---\nname: {name}\ndescription: Does {name} things.\n---\nBody.\n", Xunit.TestContext.Current.CancellationToken);
        await Eventually.UntilAsync(
            () => this.fixture.Host.Skills.Get(name) is not null,
            Xunit.TestContext.Current.CancellationToken,
            timeout: TestBudgets.Slow,
            interval: TimeSpan.FromMilliseconds(50));
    }

    /// <summary>Renders the tab with its popovers.</summary>
    private static IRenderedComponent<ContainerFragment> Render(MudBunitContext ctx)
    {
        return ctx.RenderWithPopovers(static builder =>
        {
            builder.OpenComponent<SkillsTab>(0);
            builder.AddAttribute(1, nameof(SkillsTab.Revision), 1L);
            builder.CloseComponent();
        });
    }

    /// <summary>The grid row of a Skill.</summary>
    private static IElement Row(IRenderedComponent<ContainerFragment> cut, string name)
    {
        return cut.Find($"tr:has([data-skill='{name}'])");
    }

    /// <summary>Opens a row's ⋯ menu.</summary>
    private static async Task OpenMenuAsync(IRenderedComponent<ContainerFragment> cut, string name)
    {
        await cut.InvokeAsync(() => cut.Find($"tr:has([data-skill='{name}']) .skills-row-menu button").ClickAsync());
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-menu-item")));
    }
}
