using System.Text.RegularExpressions;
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

/// <summary>Pins <see cref="SkillsTab"/>, the Installed tab (Skill Packs spec §6.9.3): a row per Skill on this computer,
/// grouped by source, Go to Catalog on a copy whose source folder is gone, Built in, Hide and Show hidden, the State filter, the keys it marks as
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

    /// <summary>A copy whose source folder is not here keeps its row and shows Not downloaded. Its menu offers Go to Catalog,
    /// which raises the host's switch to that tab, and no Copy prompt: nothing is copied and no snackbar is shown.</summary>
    [Fact]
    public async Task CopyWithoutSourceFolder_ShowsNotDownloaded_AndOffersGetMoreInPlaceOfCopyPrompt()
    {
        await this.WriteCopyAsync("alpha");
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();
        int jumps = 0;
        IRenderedComponent<ContainerFragment> cut = Render(ctx, () => jumps++);

        Assert.Equal("Not downloaded", Row(cut, "alpha").QuerySelector(".skill-state-chip-notdownloaded .status-chip")?.TextContent.Trim());
        await OpenMenuAsync(cut, "alpha");
        Assert.Empty(cut.FindAll(".skills-menu-copy-prompt"));
        Assert.DoesNotContain(cut.FindAll(".mud-menu-item"), static item => item.TextContent.Contains("Copy prompt", StringComparison.Ordinal));
        await cut.InvokeAsync(() => cut.Find(".skills-menu-go-to-catalog").ClickAsync());

        Assert.Equal(1, jumps);
        Assert.Empty(ctx.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
    }

    /// <summary>The Not downloaded state sentence sends the Human to the Chief of Staff through Catalog, not to their AI tool.</summary>
    [Fact]
    public void NotDownloadedText_SendsTheHumanToGetMoreAndTheChiefOfStaff()
    {
        string sentence = SkillStateText.For(Agency.Huddle.SkillPacks.Resolving.ItemState.NotDownloaded).Sentence;

        Assert.Equal(
            "Huddle knows this exists, but there is no folder for it on this computer. Open Catalog and select Ask Chief of Staff to install to have your Chief of Staff fetch it.",
            sentence);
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

    /// <summary>The grid is grouped by source: the repositories in alphabetical order, then Yours, then Built in. Each
    /// group starts open and its heading says how many rows it holds.</summary>
    [Fact]
    public async Task Rows_AreGroupedBySource_RepositoriesThenYoursThenBuiltIn()
    {
        await this.SeedGroupsAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal(["acme/zeta", "o/r", "Zed/alpha", "Yours", "Built in"], Groups(cut));
        Assert.Equal("1", GroupCount(cut, "acme/zeta"));
        Assert.Equal("2", GroupCount(cut, "o/r"));
        Assert.Equal("1", GroupCount(cut, "Yours"));
        Assert.Equal(cut.FindAll(".skills-builtin-chip").Count.ToString(System.Globalization.CultureInfo.InvariantCulture), GroupCount(cut, "Built in"));
        Assert.Equal("acme/zeta", GroupOf(cut, "from-acme"));
        Assert.Equal("o/r", GroupOf(cut, "docx"));
        Assert.Equal("Yours", GroupOf(cut, "mine"));
        Assert.Equal("Built in", GroupOf(cut, "team-building"));
    }

    /// <summary>A group with no row that passes the search is not shown, and its heading counts the rows that do.</summary>
    [Fact]
    public async Task Search_HidesEmptyGroups_AndCountsWhatPasses()
    {
        await this.SeedGroupsAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await SearchAsync(cut, "docx");

        cut.WaitForAssertion(() => Assert.Equal(["o/r"], Groups(cut)));
        Assert.Equal("1", GroupCount(cut, "o/r"));
    }

    /// <summary>A collapsed group stays collapsed while the search narrows and widens and when a new registry snapshot
    /// redraws the grid.</summary>
    [Fact]
    public async Task CollapsedGroup_StaysCollapsed_AcrossSearchAndRefresh()
    {
        await this.SeedGroupsAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        Assert.NotNull(cut.Find("[data-skill='docx']"));

        await cut.InvokeAsync(() => cut.Find("tr:has(.skills-group[data-source='o/r']) button").ClickAsync());
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-skill='docx']")));

        await SearchAsync(cut, "from-acme");
        cut.WaitForAssertion(() => Assert.Equal(["acme/zeta"], Groups(cut)));
        await SearchAsync(cut, string.Empty);
        cut.WaitForAssertion(() => Assert.Equal(["acme/zeta", "o/r", "Zed/alpha", "Yours", "Built in"], Groups(cut)));
        Assert.Empty(cut.FindAll("[data-skill='docx']"));
        Assert.NotNull(cut.Find("[data-skill='from-acme']"));

        await this.WriteCopyAsync("later");
        cut.FindComponent<SkillsTab>().Render(static parameters => parameters.Add(tab => tab.Revision, 2L));

        cut.WaitForAssertion(() => Assert.Equal("2", GroupCount(cut, "Yours")));
        Assert.Empty(cut.FindAll("[data-skill='docx']"));
        Assert.Equal("2", GroupCount(cut, "o/r"));
    }

    /// <summary>Grouping makes a Source column redundant, so there is none.</summary>
    [Fact]
    public async Task Grid_HasNoSourceColumn()
    {
        await this.fixture.SeedDownloadedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal(["Name", "State", "Used by", string.Empty], cut.FindAll("thead th").Select(static heading => heading.TextContent.Trim()));
    }

    /// <summary>Every column of the grouped grid has a width of its own. A group heading spans <c>colspan="1000"</c>, so under
    /// the grid's fixed layout a column with no width shares the leftover with hundreds of empty ones and collapses.</summary>
    [Fact]
    public async Task Grid_EveryColumnHasAWidth()
    {
        await this.fixture.SeedDownloadedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();
        string css = SettingsCss();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal(
            [true, true, true, true],
            cut.FindAll("thead th").Select(heading => heading.ClassList.Any(name =>
                Regex.IsMatch(css, $@"\.skills-grid \.{Regex.Escape(name)}\s*\{{\s*width:", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2)))));
    }

    /// <summary>The column widths apply to the table layout only. Under 600px the grid is one card per row, where a
    /// percentage width squeezes each line of the card and its chips spill out of it.</summary>
    [Fact]
    public void Grid_ColumnWidths_StopAtTheCardLayout()
    {
        string css = SettingsCss();
        Match table = Regex.Match(css, @"@media \(min-width: 600px\)\s*\{(?<rules>(?:[^{}]*\{[^{}]*\})*)\s*\}", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
        const string WidthRule = @"\.skills-grid \.skills-[a-z-]+-cell\s*\{\s*width:";

        int inTableLayout = Regex.Count(table.Groups["rules"].Value, WidthRule, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

        Assert.Equal(4, inTableLayout);
        Assert.Equal(4, Regex.Count(css, WidthRule, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2)));
    }

    /// <summary>The name cell holds one block. A card cell lays its children side by side, so a bare name and description
    /// would sit in two columns instead of one under the other.</summary>
    [Fact]
    public async Task NameCell_HoldsOneBlock()
    {
        await this.fixture.SeedDownloadedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IElement block = Assert.Single(Row(cut, "alpha").QuerySelector(".skills-name-cell")?.Children ?? Enumerable.Empty<IElement>());
        Assert.NotNull(block.QuerySelector(".skills-name"));
        Assert.NotNull(block.QuerySelector(".skills-description"));
    }

    /// <summary>The publisher, short commit and licence of a registry Skill are a tooltip on its name, which the keyboard
    /// reaches; the heading above names the repository, and a Skill nobody holds reads "None" in Used by (#739).</summary>
    [Fact]
    public async Task Name_CarriesTheSourceDetail_ReachableByKeyboard()
    {
        await this.fixture.SeedDownloadedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal("o/r", GroupOf(cut, "alpha"));
        Assert.Equal("None", Assert.IsAssignableFrom<IElement>(Row(cut, "alpha").QuerySelector(".skills-used-by-none")).TextContent.Trim());
        Assert.Equal("0", Row(cut, "alpha").QuerySelector("[data-skill]")?.GetAttribute("tabindex"));
        Assert.Equal("Pub · 0123456 · MIT", await NameTooltipAsync(cut, "alpha"));
    }

    /// <summary>A Skill with nothing more to say about its source is no extra stop for the keyboard.</summary>
    [Fact]
    public async Task Name_WithNoSourceDetail_IsNotFocusable()
    {
        await this.fixture.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IElement name = Assert.IsAssignableFrom<IElement>(Row(cut, "team-building").QuerySelector("[data-skill]"));
        Assert.Null(name.GetAttribute("tabindex"));
    }

    /// <summary>A copy is grouped under its repository as <c>owner/repo</c>, and a value that is not a web address is
    /// shown as recorded rather than left blank; the publisher is in the name's tooltip and a licence of "none" is
    /// not.</summary>
    /// <param name="repo">The repository the copy's provenance records.</param>
    /// <param name="shown">What the heading shows.</param>
    [Theory]
    [InlineData("https://github.com/obra/superpowers", "obra/superpowers")]
    [InlineData("obra/superpowers", "obra/superpowers")]
    [InlineData("local:superpowers", "local:superpowers")]
    public async Task Copy_IsGroupedUnderItsRepository(string repo, string shown)
    {
        await this.WriteProvenanceCopyAsync("brainstorming", repo, "Jesse Vincent", "none");
        await this.fixture.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal(shown, GroupOf(cut, "brainstorming"));
        Assert.Equal("Jesse Vincent · 0123456", await NameTooltipAsync(cut, "brainstorming"));
    }

    /// <summary>A tab hides whatever spills past it, so the count of what is new on a Skills tab is laid out inside the
    /// tab. Floated over the corner, as MudBlazor draws it, a two-digit count was cut off.</summary>
    [Fact]
    public void TabCounts_AreLaidOutInsideTheirTab()
    {
        string css = SettingsCss();

        Assert.Matches(
            @"\.skills-tabs \.mud-tab-badge,\s*\.skills-tabs \.mud-tab-badge \.mud-badge-wrapper,\s*\.skills-tabs \.mud-tab-badge \.mud-badge\s*\{\s*position: static;\s*\}",
            css);
    }

    /// <summary>The Settings pages' stylesheet, read from the repository.</summary>
    private static string SettingsCss()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Huddle.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        return File.ReadAllText(Path.Combine(root.FullName, "src", "Huddle.App", "wwwroot", "css", "settings.css"));
    }

    /// <summary>Hovers a row's name and returns the tooltip's words.</summary>
    private static async Task<string> NameTooltipAsync(IRenderedComponent<ContainerFragment> cut, string name)
    {
        IElement root = Assert.IsAssignableFrom<IElement>(Row(cut, name).QuerySelector("[data-skill]")?.Closest(".mud-tooltip-root"));
        await cut.InvokeAsync(() => root.PointerEnterAsync(new Microsoft.AspNetCore.Components.Web.PointerEventArgs()));
        return Assert.Single(cut.FindAll(".mud-tooltip").Select(static tooltip => tooltip.TextContent.Trim()), static text => text.Length > 0);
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

    /// <summary>The actions are Reload and the way to Catalog: adding a Skill is the Chief of Staff's job (ADR-0111).</summary>
    [Fact]
    public async Task Actions_HoldReloadAndTheJumpOnly()
    {
        await this.fixture.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal(["Reload", "Go to Catalog"], cut.FindAll(".skills-tab-actions button").Select(static button => button.TextContent.Trim()));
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

    /// <summary>The source names of the group headings, in order.</summary>
    private static IReadOnlyList<string> Groups(IRenderedComponent<ContainerFragment> cut) =>
        [.. cut.FindAll(".skills-group").Select(static group => group.GetAttribute("data-source") ?? string.Empty)];

    /// <summary>The row count a group heading shows.</summary>
    private static string GroupCount(IRenderedComponent<ContainerFragment> cut, string source) =>
        cut.Find($".skills-group[data-source='{source}'] .skills-group-count").TextContent.Trim();

    /// <summary>The source of the heading above a Skill's row.</summary>
    private static string? GroupOf(IRenderedComponent<ContainerFragment> cut, string name)
    {
        for (IElement? row = Row(cut, name); row is not null; row = row.PreviousElementSibling)
        {
            if (row.QuerySelector(".skills-group") is { } group)
            {
                return group.GetAttribute("data-source");
            }
        }

        return null;
    }

    /// <summary>Types into Search Skills.</summary>
    private static async Task SearchAsync(IRenderedComponent<ContainerFragment> cut, string text)
    {
        await cut.InvokeAsync(() => cut.Find(".skills-tab-search input").InputAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = text }));
    }

    /// <summary>Two copies from other repositories, one Skill the Human wrote, and two downloaded from <c>o/r</c>.</summary>
    private async Task SeedGroupsAsync()
    {
        await this.WriteProvenanceCopyAsync("from-zed", "https://github.com/Zed/alpha", "Zed", "MIT");
        await this.WriteProvenanceCopyAsync("from-acme", "https://github.com/acme/zeta", "Acme", "MIT");
        await this.WriteCopyAsync("mine");
        await this.fixture.SeedDownloadedAsync("alpha");
    }

    /// <summary>Writes a copy with a provenance record naming its repository.</summary>
    private async Task WriteProvenanceCopyAsync(string name, string repo, string publisher, string license)
    {
        string folder = Path.Combine(this.fixture.Host.Settings.SkillsDir, name);
        Directory.CreateDirectory(folder);
        new Agency.Huddle.App.Skills.SkillProvenance(
            repo,
            $"skills/{name}",
            "0123456789abcdef0123456789abcdef01234567",
            "hash",
            publisher,
            license,
            new DateTimeOffset(2026, 10, 1, 12, 0, 0, TimeSpan.Zero)).Write(folder);
        await this.WriteCopyAsync(name);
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
    private static IRenderedComponent<ContainerFragment> Render(MudBunitContext ctx, Action? onGetMore = null)
    {
        return ctx.RenderWithPopovers(builder =>
        {
            builder.OpenComponent<SkillsTab>(0);
            builder.AddAttribute(1, nameof(SkillsTab.Revision), 1L);
            if (onGetMore is not null)
            {
                builder.AddAttribute(2, nameof(SkillsTab.OnGetMore), Microsoft.AspNetCore.Components.EventCallback.Factory.Create(onGetMore.Target ?? onGetMore, onGetMore));
            }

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
