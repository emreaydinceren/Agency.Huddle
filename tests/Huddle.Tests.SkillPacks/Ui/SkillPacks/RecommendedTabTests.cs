using System.Reflection;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Components.Settings.Skills;
using Agency.Huddle.App.Data;
using Agency.Huddle.Contracts;
using Agency.Huddle.Tests.SkillPacks.RegistryService;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Extensions;

namespace Agency.Huddle.Tests.Ui.SkillPacks;

/// <summary>Pins <see cref="RecommendedTab"/> (Skill Packs spec §6.9.14, ADR-0110): one collapsed row per repository with its
/// counts, Skills drawn only for an open row as a list with a checkbox each, the Installed and Withdrawn states, the action
/// bar with its tick-all box, the update and remove buttons of an open row, and the requests they post to the Chief's
/// Room.</summary>
public sealed class RecommendedTabTests : IDisposable
{
    private const string Chief = "Margot";

    /// <summary>The catalog <c>acme</c> of the GitHub Source, holding <c>gamma</c>.</summary>
    private const string AcmeCatalog = """
        { "schemaVersion": 1, "id": "acme", "title": "acme title", "source": "github.com/acme/skills",
          "skills": [{ "name": "gamma", "description": "Does gamma things.", "origin": "https://github.com/acme/skills/tree/0123456789abcdef0123456789abcdef01234567/gamma", "publisher": "Acme", "license": "MIT", "path": "" }] }
        """;

    private readonly SkillsUiFixture fixture = new();

    /// <summary>Disposes the fixture.</summary>
    public void Dispose()
    {
        this.fixture.Dispose();
    }

    /// <summary>Each repository is one collapsed row, in Source id order, named <c>owner/repo</c> with its count of Skills; a
    /// collapsed row has no button but its ⋮ and draws no Skill.</summary>
    [Fact]
    public async Task Repositories_OneCollapsedRowEach_WithNameAndCountAndNoButtons()
    {
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal(["github.com/acme/skills", "local/test"], cut.FindAll(".recommended-source").Select(static row => row.GetAttribute("data-source")));
        Assert.Equal(["acme/skills", "local/test"], cut.FindAll(".recommended-source-name").Select(static name => name.TextContent.Trim()));
        Assert.Equal(["1 Skill", "2 Skills"], cut.FindAll(".recommended-source-summary").Select(static summary => summary.TextContent.Trim()));
        Assert.All(cut.FindAll(".recommended-source button"), static button => Assert.NotNull(button.Closest(".source-row-menu")));
        Assert.Empty(cut.FindAll(".recommended-actions"));
        Assert.Empty(cut.FindAll(".recommended-source input"));
        Assert.Empty(cut.FindAll("[data-recommended-skill]"));
        Assert.Empty(cut.FindAll(".mud-panel-expanded"));
    }

    /// <summary>A repository's row says what it holds, with the whole text as its title because the line is cut; a
    /// repository nothing describes has no such text.</summary>
    [Fact]
    public async Task Repositories_Description_ShowsBesideTheNameOfTheDescribedOne()
    {
        await this.SeedAsync();
        RegistryHost.Write(this.fixture.Host.Dir, "sources/local/test/source.json", """{ "schemaVersion": 1, "kind": "local", "fetchedBy": "Test", "signIn": "none", "status": "active", "description": "Skills for the school run." }""");
        await this.fixture.Host.ReadAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IElement about = Assert.Single(cut.FindAll(".recommended-source-about"));
        Assert.Equal("Skills for the school run.", about.TextContent.Trim());
        Assert.Equal("Skills for the school run.", about.GetAttribute("title"));
        Assert.Equal("local/test", about.Closest(".recommended-source")?.GetAttribute("data-source"));
    }

    /// <summary>A repository's name is a link to its web page, opening in a new browser tab, with the address as its
    /// title. A local Source has no web page, so its name is text.</summary>
    [Fact]
    public async Task Repositories_Name_LinksToTheWebPageInANewTab()
    {
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IElement link = Assert.Single(cut.FindAll("a.recommended-source-name"));
        Assert.Equal("acme/skills", link.TextContent.Trim());
        Assert.Equal("https://github.com/acme/skills", link.GetAttribute("href"));
        Assert.Equal("https://github.com/acme/skills", link.GetAttribute("title"));
        Assert.Equal("_blank", link.GetAttribute("target"));
        Assert.Equal("noopener noreferrer", link.GetAttribute("rel"));
        Assert.Equal("local/test", cut.Find("span.recommended-source-name").TextContent.Trim());
    }

    /// <summary>The address <c>source.json</c> gives is where the files came from, so the name links there rather than to
    /// the address its id stands for.</summary>
    [Fact]
    public async Task Repositories_Name_LinksToTheAddressSourceJsonGives()
    {
        await this.SeedAsync();
        RegistryHost.Write(this.fixture.Host.Dir, "sources/github.com/acme/skills/source.json", """{ "schemaVersion": 1, "kind": "github", "url": "https://github.com/Acme/Skills_Repo", "fetchedBy": "Test", "signIn": "none", "status": "active" }""");
        await this.fixture.Host.ReadAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal("https://github.com/Acme/Skills_Repo", cut.Find("a.recommended-source-name").GetAttribute("href"));
    }

    /// <summary>The name sits in the row's header, which opens and closes the row; a click on the link stops before it
    /// gets there, so following the link leaves the row as it was.</summary>
    [Fact]
    public async Task Repositories_NameLink_ClickDoesNotReachTheRowHeader()
    {
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.Find("a.recommended-source-name").ClickAsync();

        Assert.Empty(cut.FindAll(".mud-panel-expanded"));
    }

    /// <summary>An open repository lists each Skill with a checkbox named by the Skill and described by its description, with
    /// no button of its own and, for its one catalog, no subheading.</summary>
    [Fact]
    public async Task OpenRepository_ListsEachSkillWithACheckboxNamedByTheSkill()
    {
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "local/test");

        Assert.Equal(["alpha", "beta"], cut.FindAll("li[data-recommended-skill]").Select(static row => row.GetAttribute("data-recommended-skill")));
        IElement box = Box(cut, "alpha");
        IElement? label = box.Closest("label");
        Assert.Equal("Alpha", label?.TextContent.Trim());
        IElement about = Assert.Single(Row(cut, "alpha").QuerySelectorAll(".recommended-skill-about"));
        Assert.Equal("Does alpha things.", about.TextContent.Trim());
        Assert.Equal(about.Id, box.GetAttribute("aria-describedby"));
        Assert.False(box.HasAttribute("disabled"));
        Assert.True(box.HasAttribute("checked"));
        Assert.Empty(cut.FindAll("[data-recommended-skill] button"));
        Assert.Empty(cut.FindAll(".recommended-catalog-title"));
        Assert.Empty(cut.FindAll(".recommended-no-chief"));
    }

    /// <summary>Each open repository has one action bar, counting every installable Skill of its catalogs from the
    /// start.</summary>
    [Fact]
    public async Task ActionBar_OnePerOpenRepository_CountsEveryInstallableSkillFromTheStart()
    {
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "github.com/acme/skills");
        await ExpandAsync(cut, "local/test");

        IReadOnlyList<IElement> buttons = cut.FindAll("button.recommended-ask");
        Assert.Equal(["Ask Chief of Staff to install 1", "Ask Chief of Staff to install 2"], buttons.Select(static button => button.TextContent.Trim()));
        Assert.Equal(
            ["Ask Chief of Staff to install 1: github.com/acme/skills", "Ask Chief of Staff to install 2: local/test"],
            buttons.Select(static button => button.GetAttribute("aria-label")));
        Assert.All(buttons, static button => Assert.False(button.HasAttribute("disabled")));
        Assert.Equal(["1 of 1 ticked", "2 of 2 ticked"], cut.FindAll(".recommended-ticked").Select(static text => text.TextContent.Trim()));
    }

    /// <summary>The tick-all box is ticked when every installable Skill is, mixed when some are and clear when none is;
    /// ticking it ticks them all and unticking it unticks them all, and the count and button follow.</summary>
    [Fact]
    public async Task TickAll_ShowsAllSomeOrNone_AndTicksOrUnticksEveryInstallableSkill()
    {
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await ExpandAsync(cut, "local/test");
        Assert.True(TickAllValue(cut));
        Assert.Equal("Tick all Skills of local/test", cut.Find(".recommended-tick-all input").GetAttribute("aria-label"));

        await TickAsync(cut, "beta", ticked: false);

        Assert.Null(TickAllValue(cut));
        Assert.Equal("1 of 2 ticked", Ticked(cut, "local/test"));
        Assert.Equal("Ask Chief of Staff to install 1", Install(cut, "local/test").TextContent.Trim());

        await TickAllAsync(cut, ticked: true);

        Assert.True(TickAllValue(cut));
        Assert.True(Box(cut, "alpha").HasAttribute("checked"));
        Assert.True(Box(cut, "beta").HasAttribute("checked"));
        Assert.Equal("2 of 2 ticked", Ticked(cut, "local/test"));

        await TickAllAsync(cut, ticked: false);

        Assert.False(TickAllValue(cut));
        Assert.False(Box(cut, "alpha").HasAttribute("checked"));
        Assert.False(Box(cut, "beta").HasAttribute("checked"));
        Assert.Equal("0 of 2 ticked", Ticked(cut, "local/test"));
        Assert.Equal("Ask Chief of Staff to install", Install(cut, "local/test").TextContent.Trim());
        Assert.True(Install(cut, "local/test").HasAttribute("disabled"));
    }

    /// <summary>With every Skill of a repository installed the row says so and its panel has no action bar.</summary>
    [Fact]
    public async Task AllInstalled_SaysSo_AndHasNoActionBar()
    {
        this.fixture.Host.Source();
        string folder = this.fixture.Host.CloneSkill("alpha");
        this.fixture.Host.SkillsMd(this.fixture.Host.Catalog("extra", ["alpha"], _ => folder));
        await this.fixture.Host.ReadAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "local/test");

        Assert.Equal("1 Skill · all installed", cut.Find(".recommended-source-summary").TextContent.Trim());
        Assert.NotEmpty(cut.FindAll("[data-recommended-skill='alpha']"));
        Assert.Empty(cut.FindAll(".recommended-actions"));
    }

    /// <summary>A repository the Human has not seen shows a New chip, which stays while the page is open even after its rows
    /// are marked seen elsewhere.</summary>
    [Fact]
    public async Task UnseenRepository_ShowsANewChip_ThatStaysOnceMarkedSeen()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        this.fixture.Host.Settings.SetSeen([]);
        await this.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        Assert.Equal(["New", "New"], cut.FindAll(".source-row-new").Select(static chip => chip.TextContent.Trim()));

        await this.fixture.Host.Registry.MarkSeenAsync([.. this.fixture.Host.Registry.Current.NewKeys], ct);
        Assert.Empty(this.fixture.Host.Registry.Current.NewKeys);
        await ExpandAsync(cut, "local/test");

        Assert.Equal(["New", "New"], cut.FindAll(".source-row-new").Select(static chip => chip.TextContent.Trim()));
    }

    /// <summary>A repository whose rows were all seen before has no New chip.</summary>
    [Fact]
    public async Task SeenRepository_HasNoNewChip()
    {
        await this.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.NotEmpty(cut.FindAll(".recommended-source"));
        Assert.Empty(cut.FindAll(".source-row-new"));
    }

    /// <summary>Using the ⋮ menu neither opens nor closes the repository's panel.</summary>
    [Fact]
    public async Task Menu_DoesNotTogglePanel()
    {
        await this.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        _ = await OpenMenuAsync(cut, "local/test");

        Assert.Empty(cut.FindAll(".mud-panel-expanded"));
        Assert.Empty(cut.FindAll("[data-recommended-skill]"));
    }

    /// <summary>The Skill Sources folder line is one line at the bottom of the section, after the repositories.</summary>
    [Fact]
    public async Task FolderLine_FollowsTheRepositories()
    {
        await this.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IReadOnlyList<IElement> parts = cut.FindAll(".recommended-add-link, .recommended-repositories, .recommended-folder");
        Assert.Equal(3, parts.Count);
        Assert.True(parts[0].ClassList.Contains("recommended-add-link"));
        Assert.True(parts[1].ClassList.Contains("recommended-repositories"));
        Assert.True(parts[2].ClassList.Contains("recommended-folder"));
    }

    /// <summary>Unticking counts the Source's button down, and no other; with all unticked it has no count, is off and a click
    /// sends nothing; ticking again brings it back.</summary>
    [Fact]
    public async Task Unticking_CountsDownOnItsSourcesButtonOnly()
    {
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        string address = navigation.Uri;
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await ExpandAsync(cut, "local/test");
        await ExpandAsync(cut, "github.com/acme/skills");

        await TickAsync(cut, "alpha", ticked: false);

        Assert.Equal("Ask Chief of Staff to install 1", Install(cut, "local/test").TextContent.Trim());
        Assert.False(Box(cut, "alpha").HasAttribute("checked"));
        Assert.True(Box(cut, "beta").HasAttribute("checked"));
        Assert.Equal("Ask Chief of Staff to install 1", Install(cut, "github.com/acme/skills").TextContent.Trim());

        await TickAsync(cut, "beta", ticked: false);
        await AskAsync(cut, "local/test");

        Assert.Equal("Ask Chief of Staff to install", Install(cut, "local/test").TextContent.Trim());
        Assert.True(Install(cut, "local/test").HasAttribute("disabled"));
        Assert.Equal(address, navigation.Uri);
        Assert.Empty(ctx.Services.GetRequiredService<ISnackbar>().ShownSnackbars);

        await TickAsync(cut, "beta", ticked: true);

        Assert.Equal("Ask Chief of Staff to install 1", Install(cut, "local/test").TextContent.Trim());
        Assert.False(Install(cut, "local/test").HasAttribute("disabled"));
    }

    /// <summary>A Skill that appears in a catalog later, or becomes installable again, starts ticked; one the Human unticked
    /// stays unticked.</summary>
    [Fact]
    public async Task LaterSkill_StartsTicked_AndAnUntickedOneStaysUnticked()
    {
        this.fixture.Host.Hidden.Hide("beta");
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await ExpandAsync(cut, "local/test");
        await TickAsync(cut, "alpha", ticked: false);
        this.fixture.Host.Hidden.Unhide("beta");
        _ = this.fixture.Host.Catalog("extra", ["alpha", "beta", "delta"]);
        await this.fixture.Host.ReadAsync();

        await ExpandAsync(cut, "github.com/acme/skills");

        Assert.False(Box(cut, "alpha").HasAttribute("checked"));
        Assert.True(Box(cut, "beta").HasAttribute("checked"));
        Assert.True(Box(cut, "delta").HasAttribute("checked"));
        Assert.Equal("Ask Chief of Staff to install 2", Install(cut, "local/test").TextContent.Trim());
    }

    /// <summary>A Skill whose folder is on this computer shows a check mark and the word Installed, has no checkbox and is
    /// not counted among what can be ticked; the row counts it.</summary>
    [Fact]
    public async Task InstalledSkill_ShowsACheckMarkAndTheWord_AndNoCheckbox()
    {
        this.fixture.Host.Source();
        string folder = this.fixture.Host.CloneSkill("alpha");
        string catalog = this.fixture.Host.Catalog("extra", ["alpha", "beta"], name => name == "alpha" ? folder : null);
        this.fixture.Host.SkillsMd(catalog);
        await this.fixture.Host.ReadAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "local/test");

        IElement row = Row(cut, "alpha");
        Assert.NotNull(row.QuerySelector("svg.recommended-check"));
        Assert.Equal("Installed", row.QuerySelector(".recommended-state")?.TextContent.Trim());
        Assert.Equal("Alpha", row.QuerySelector(".recommended-skill-name")?.TextContent.Trim());
        Assert.Equal("Does alpha things.", row.QuerySelector(".recommended-skill-about")?.TextContent.Trim());
        Assert.Null(row.QuerySelector("input"));
        Assert.NotNull(Row(cut, "beta").QuerySelector("input[type=checkbox]"));
        Assert.Null(Row(cut, "beta").QuerySelector(".recommended-state"));
        Assert.Equal("2 Skills · 1 installed", cut.Find(".recommended-source-summary").TextContent.Trim());
        Assert.Equal("1 of 1 ticked", Ticked(cut, "local/test"));
        Assert.Equal("Ask Chief of Staff to install 1", Install(cut, "local/test").TextContent.Trim());
    }

    /// <summary>A Skill from a withdrawn Source says Withdrawn in words and has no checkbox.</summary>
    [Fact]
    public async Task WithdrawnSource_SaysWithdrawnAndHasNoCheckbox()
    {
        this.fixture.Host.Source("withdrawn");
        this.fixture.Host.SkillsMd(this.fixture.Host.Catalog("extra", ["alpha"]));
        await this.fixture.Host.ReadAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "local/test");

        IElement state = Assert.Single(Row(cut, "alpha").QuerySelectorAll(".recommended-state"));
        Assert.Equal("Withdrawn", state.TextContent.Trim());
        Assert.False(state.ClassList.Contains("visually-hidden"));
        Assert.Null(Row(cut, "alpha").QuerySelector("input"));
        Assert.Empty(cut.FindAll(".recommended-actions"));
    }

    /// <summary>A hidden Skill is not recommended.</summary>
    [Fact]
    public async Task HiddenSkill_IsNotListed()
    {
        this.fixture.Host.Hidden.Hide("alpha");
        await this.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "local/test");

        Assert.Equal(["beta"], cut.FindAll("[data-recommended-skill]").Select(static row => row.GetAttribute("data-recommended-skill")));
        Assert.Equal("1 Skill", cut.Find(".recommended-source[data-source='local/test'] .recommended-source-summary").TextContent.Trim());
    }

    /// <summary>With no catalog at all the tab says so.</summary>
    [Fact]
    public async Task NoCatalogs_ShowsTheEmptyState()
    {
        this.fixture.Host.SkillsMd([]);
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal("No catalogs yet", cut.Find(".empty-state-title").TextContent.Trim());
    }

    /// <summary>With no Chief of Staff the button stays disabled although Skills are ticked, and the tab says why.</summary>
    [Fact]
    public async Task NoChief_ButtonDisabled_AndSaysWhy()
    {
        await this.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await ExpandAsync(cut, "local/test");

        Assert.Equal("Ask Chief of Staff to install 2", Install(cut, "local/test").TextContent.Trim());
        Assert.True(Install(cut, "local/test").HasAttribute("disabled"));
        Assert.Equal("There is no Chief of Staff to ask, so installing from here is off.", cut.Find(".recommended-no-chief").TextContent.Trim());
    }

    /// <summary>The click posts one request naming every ticked Skill, as the Human, into the one Room with the Chief and goes
    /// there; posting changes no tick, and a second request reuses that Room.</summary>
    [Fact]
    public async Task Ask_PostsOneRequestForTheTickedSkills_KeepsTheTicks_ReusingTheRoom()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        await ConnectChiefAsync(ctx, ct);
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await ExpandAsync(cut, "local/test");

        await AskAsync(cut, "local/test");

        string first = new Uri(navigation.Uri).AbsolutePath;
        Assert.Matches("^/rooms/[^/]+$", first);
        string room = first["/rooms/".Length..];
        ChatMessage posted = Assert.Single(await RequestsAsync(ctx, room, ct));
        Assert.Equal(KnownIds.Human, posted.SenderId);
        string[] lines = posted.Text.Split('\n');
        string catalog = Path.Combine(this.fixture.Host.Dir, "catalogs", "extra.skillcatalog.json");
        Assert.Equal(
            [
                "- alpha",
                "  - Catalog: extra",
                $"  - Catalog file: `\"{catalog}\"`",
                "  - Origin: https://github.com/o/r/tree/0123456789abcdef0123456789abcdef01234567/skills/alpha",
                "- beta",
                "  - Catalog: extra",
                $"  - Catalog file: `\"{catalog}\"`",
                "  - Origin: https://github.com/o/r/tree/0123456789abcdef0123456789abcdef01234567/skills/beta",
            ],
            lines.SkipWhile(static line => line != "- alpha").TakeWhile(static line => line.Length > 0));
        Assert.Contains($"- Skill folder: `\"{Path.Combine(this.fixture.Host.Dir, "downloads")}\"`", lines);
        Assert.Contains($"- Registry file: `\"{Path.Combine(this.fixture.Host.Dir, "SKILLS.md")}\"`", lines);
        Assert.Equal("Ask Chief of Staff to install 2", Install(cut, "local/test").TextContent.Trim());
        Assert.True(Box(cut, "alpha").HasAttribute("checked"));
        Assert.True(Box(cut, "beta").HasAttribute("checked"));

        await TickAsync(cut, "alpha", ticked: false);
        await AskAsync(cut, "local/test");

        Assert.Equal(first, new Uri(navigation.Uri).AbsolutePath);
        IReadOnlyList<ChatMessage> requests = await RequestsAsync(ctx, room, ct);
        Assert.Equal(2, requests.Count);
        Assert.Equal(["- beta"], requests[1].Text.Split('\n').Where(static line => line is "- alpha" or "- beta"));
        Assert.False(Box(cut, "alpha").HasAttribute("checked"));
    }

    /// <summary>The ticked Skills of every catalog of a Source go in its one request, each catalog under its own subheading,
    /// and a tick survives closing the panel; an unticked Skill and another Source's stay out of it.</summary>
    [Fact]
    public async Task Ask_TakesEveryCatalogOfTheSource_AndNoOtherSources()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        this.fixture.Host.Source();
        this.WriteCatalog("extra", ("alpha", string.Empty, null), ("delta", string.Empty, null));
        this.WriteCatalog("second", ("beta", string.Empty, null));
        RegistryHost.Write(this.fixture.Host.Dir, "catalogs/acme.skillcatalog.json", AcmeCatalog);
        this.fixture.Host.SkillsMd("catalogs/extra.skillcatalog.json", "catalogs/second.skillcatalog.json", "catalogs/acme.skillcatalog.json");
        await this.fixture.Host.ReadAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        await ConnectChiefAsync(ctx, ct);
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await ExpandAsync(cut, "local/test");
        Assert.Equal(["extra title", "second title"], cut.FindAll(".recommended-catalog-title").Select(static title => title.TextContent.Trim()));
        Assert.Single(cut.FindAll("button.recommended-ask"));
        await TickAsync(cut, "delta", ticked: false);
        await ExpandAsync(cut, "local/test");
        Assert.Empty(cut.FindAll("[data-recommended-skill]"));
        Assert.Empty(cut.FindAll("button.recommended-ask"));
        await ExpandAsync(cut, "local/test");
        Assert.Equal("Ask Chief of Staff to install 2", Install(cut, "local/test").TextContent.Trim());
        Assert.False(Box(cut, "delta").HasAttribute("checked"));

        await AskAsync(cut, "local/test");

        string[] lines = (await PostedAsync(ctx, ct)).Split('\n');
        Assert.Equal(["- alpha", "- beta"], lines.Where(static line => line is "- alpha" or "- beta" or "- gamma" or "- delta"));
        Assert.Contains("  - Catalog: second", lines); // contains-ok: the prompt holds much more than this
    }

    /// <summary>A ticked Skill that is downloaded, hidden or gone from its catalog by the time of the click is not sent, even
    /// before the tab has redrawn, and is not counted once it has.</summary>
    [Theory]
    [InlineData("downloaded")]
    [InlineData("hidden")]
    [InlineData("gone")]
    public async Task Ask_LeavesOutATickedSkillThatCanNoLongerBeInstalled(string change)
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        await ConnectChiefAsync(ctx, ct);
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await ExpandAsync(cut, "local/test");
        await this.ChangeAlphaAsync(change);

        await AskAsync(cut, "local/test");

        string[] lines = (await PostedAsync(ctx, ct)).Split('\n');
        Assert.Equal(["- beta"], lines.Where(static line => line is "- alpha" or "- beta"));
    }

    /// <summary>When no ticked Skill can still be installed, a click sends nothing and the action bar goes.</summary>
    [Fact]
    public async Task Ask_SourceWithdrawnAfterTicking_CountsAndSendsNothing()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        await ConnectChiefAsync(ctx, ct);
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        string address = navigation.Uri;
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await ExpandAsync(cut, "local/test");
        this.fixture.Host.Source("withdrawn");
        await this.fixture.Host.ReadAsync();

        await AskAsync(cut, "local/test");

        Assert.Equal(address, navigation.Uri);
        Assert.Empty(ctx.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".recommended-actions")));
    }

    /// <summary>A second click while the first is still being sent posts nothing more, and every Install button is off while
    /// it is being sent.</summary>
    [Fact]
    public async Task Ask_ClickedTwice_PostsOnce()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ctx.Services.AddSingleton(static _ => DispatchProxy.Create<ITeamDirectory, GatedDirectory>());
        GatedDirectory gated = (GatedDirectory)ctx.Services.GetRequiredService<ITeamDirectory>();
        gated.Inner = ctx.Services.GetRequiredService<SqliteTeamDirectory>();
        await ConnectChiefAsync(ctx, ct);
        gated.Gate = gate.Task;
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await ExpandAsync(cut, "local/test");
        await ExpandAsync(cut, "github.com/acme/skills");

        Task first = AskAsync(cut, "local/test");
        Task second = AskAsync(cut, "local/test");
        await cut.WaitForAssertionAsync(() =>
        {
            IReadOnlyList<IElement> buttons = cut.FindAll("button.recommended-ask");
            Assert.Equal(2, buttons.Count);
            Assert.All(buttons, static button => Assert.True(button.HasAttribute("disabled")));
        });
        gate.SetResult();
        await Task.WhenAll(first, second);

        string room = new Uri(ctx.Services.GetRequiredService<NavigationManager>().Uri).AbsolutePath["/rooms/".Length..];
        Assert.Single(await RequestsAsync(ctx, room, ct));
    }

    /// <summary>A Chief that has never connected has no user yet: a snackbar says so, the page stays and what the Human
    /// unticked stays unticked.</summary>
    [Fact]
    public async Task Ask_ChiefNotConnected_SaysSoInASnackbar()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        await ctx.Services.GetRequiredService<ITeamDirectory>().InitializeAsync("You", ct);
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        string address = navigation.Uri;
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await ExpandAsync(cut, "local/test");
        await TickAsync(cut, "beta", ticked: false);

        await AskAsync(cut, "local/test");

        Snackbar shown = Assert.Single(ctx.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
        Assert.Equal($"{Chief} is not connected yet. Try again in a moment.", shown.Message);
        Assert.Equal(address, navigation.Uri);
        Assert.Equal("Ask Chief of Staff to install 1", Install(cut, "local/test").TextContent.Trim());
        Assert.True(Box(cut, "alpha").HasAttribute("checked"));
        Assert.False(Box(cut, "beta").HasAttribute("checked"));
    }

    /// <summary>An open repository with an installed Skill has the update button, named with the repository; a closed one
    /// has not, and the menu no longer offers the check.</summary>
    [Fact]
    public async Task Update_ButtonOnlyWhileTheRowIsOpen()
    {
        await this.SeedDownloadedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        Assert.Empty(cut.FindAll(".source-row-asks"));

        Assert.Equal(["Show notes", "Remove"], await OpenMenuAsync(cut, "local/test"));
        await ExpandAsync(cut, "local/test");

        IElement button = Assert.Single(cut.FindAll("button.source-row-update"));
        Assert.Equal("Ask Chief of Staff to update", button.TextContent.Trim());
        Assert.Equal("Ask Chief of Staff to update: local/test", button.GetAttribute("aria-label"));
        Assert.False(button.HasAttribute("disabled"));

        await ExpandAsync(cut, "local/test");

        Assert.Empty(cut.FindAll(".source-row-asks"));
    }

    /// <summary>With nothing of the repository installed its open row has neither button.</summary>
    [Fact]
    public async Task Asks_NothingInstalled_NoButtons()
    {
        await this.SeedDownloadedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "github.com/acme/skills");

        Assert.Empty(cut.FindAll(".source-row-asks"));
        Assert.Empty(cut.FindAll("button.source-row-update, button.source-row-remove-downloads"));
    }

    /// <summary>With no Chief of Staff both buttons are off.</summary>
    [Fact]
    public async Task Asks_NoChief_Disabled()
    {
        await this.SeedUnderDownloadsAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "local/test");

        Assert.True(cut.Find("button.source-row-update").HasAttribute("disabled"));
        Assert.True(cut.Find("button.source-row-remove-downloads").HasAttribute("disabled"));
    }

    /// <summary>The click posts the Source and each downloaded Skill, and no other, into the Chief's Room and goes there,
    /// leaving the row open.</summary>
    [Fact]
    public async Task Update_PostsTheDownloadedSkillsAndNavigates_LeavingTheRowOpen()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        string folder = await this.SeedDownloadedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        await ConnectChiefAsync(ctx, ct);
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await UpdateAsync(cut);

        string path = new Uri(navigation.Uri).AbsolutePath;
        Assert.Matches("^/rooms/[^/]+$", path);
        ChatMessage posted = Assert.Single(await RequestsAsync(ctx, path["/rooms/".Length..], ct));
        Assert.Equal(KnownIds.Human, posted.SenderId);
        string[] lines = posted.Text.Split('\n');
        Assert.Contains("- Source: local/test", lines);
        Assert.Contains($"- Registry file: `\"{Path.Combine(this.fixture.Host.Dir, "SKILLS.md")}\"`", lines);
        Assert.Equal(
            [
                "- alpha",
                $"  - Catalog file: `\"{Path.Combine(this.fixture.Host.Dir, "catalogs", "extra.skillcatalog.json")}\"`",
                "  - Origin: https://github.com/o/r/tree/0123456789abcdef0123456789abcdef01234567/skills/alpha",
                $"  - Folder: `\"{folder}\"`",
                "  - sha256: none (the catalog entry has no \"sha256\")",
            ],
            lines.SkipWhile(static line => line != "- alpha").TakeWhile(static line => line.Length > 0));
        Assert.DoesNotContain("- beta", lines);
        Assert.Single(cut.FindAll(".mud-panel-expanded"));
        Assert.NotEmpty(cut.FindAll("[data-recommended-skill]"));
    }

    /// <summary>Each listed Skill states its own catalog entry's <c>sha256</c> as the file gives it, also when the folder no
    /// longer matches it, or says the entry has none; a Skill two catalogs list gets each entry's own value.</summary>
    [Fact]
    public async Task Update_StatesEachCatalogEntrysSha256_OrThatItHasNone()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        string first = new('a', 64);
        string second = new('b', 64);
        this.fixture.Host.Source();
        string alpha = this.fixture.Host.CloneSkill("alpha");
        string beta = this.fixture.Host.CloneSkill("beta");
        this.WriteCatalog("extra", ("alpha", alpha, first), ("beta", beta, null));
        this.WriteCatalog("second", ("alpha", alpha, second));
        this.fixture.Host.SkillsMd("catalogs/extra.skillcatalog.json", "catalogs/second.skillcatalog.json");
        await this.fixture.Host.ReadAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        await ConnectChiefAsync(ctx, ct);
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await UpdateAsync(cut);

        string room = new Uri(ctx.Services.GetRequiredService<NavigationManager>().Uri).AbsolutePath["/rooms/".Length..];
        ChatMessage posted = Assert.Single(await RequestsAsync(ctx, room, ct));
        Assert.Equal(
            [
                "- alpha", $"  - sha256: `{first}`",
                "- beta", "  - sha256: none (the catalog entry has no \"sha256\")",
                "- alpha", $"  - sha256: `{second}`",
            ],
            posted.Text.Split('\n').Where(static line => line is "- alpha" or "- beta" || line.StartsWith("  - sha256:", StringComparison.Ordinal)));
    }

    /// <summary>While one request is being sent its button shows a spinner and both buttons are off, so one request is
    /// posted.</summary>
    /// <param name="clicked">The class of the button clicked.</param>
    [Theory]
    [InlineData("source-row-update")]
    [InlineData("source-row-remove-downloads")]
    public async Task Asks_WhileSending_ClickedButtonIsBusy_AndBothAreOff(string clicked)
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        await this.SeedUnderDownloadsAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ctx.Services.AddSingleton(static _ => DispatchProxy.Create<ITeamDirectory, GatedDirectory>());
        GatedDirectory gated = (GatedDirectory)ctx.Services.GetRequiredService<ITeamDirectory>();
        gated.Inner = ctx.Services.GetRequiredService<SqliteTeamDirectory>();
        await ConnectChiefAsync(ctx, ct);
        gated.Gate = gate.Task;
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await ExpandAsync(cut, "local/test");

        Task first = cut.InvokeAsync(() => cut.Find($"button.{clicked}").ClickAsync());

        await cut.WaitForAssertionAsync(() =>
        {
            IElement? busy = Assert.Single(cut.FindAll(".action-button-spinner")).Closest("button");
            Assert.NotNull(busy);
            Assert.True(busy.ClassList.Contains(clicked));
            Assert.True(cut.Find("button.source-row-update").HasAttribute("disabled"));
            Assert.True(cut.Find("button.source-row-remove-downloads").HasAttribute("disabled"));
        });
        gate.SetResult();
        await first;

        string room = new Uri(ctx.Services.GetRequiredService<NavigationManager>().Uri).AbsolutePath["/rooms/".Length..];
        Assert.Single(await RequestsAsync(ctx, room, ct));
    }

    /// <summary>Remove names only the Skills in the <c>downloads</c> folder: one in a folder anywhere else, even one whose
    /// path starts the same way, is the Human's own and is never named for deletion.</summary>
    [Fact]
    public async Task Remove_PostsOnlyTheSkillsUnderDownloads()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        string folder = await this.SeedUnderDownloadsAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        await ConnectChiefAsync(ctx, ct);
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await ExpandAsync(cut, "local/test");
        IElement button = cut.Find("button.source-row-remove-downloads");
        Assert.Equal("Ask Chief of Staff to remove", button.TextContent.Trim());
        Assert.Equal("Ask Chief of Staff to remove: local/test", button.GetAttribute("aria-label"));

        await cut.InvokeAsync(() => cut.Find("button.source-row-remove-downloads").ClickAsync());

        string[] lines = (await PostedAsync(ctx, ct)).Split('\n');
        Assert.Contains("- Source: local/test", lines); // contains-ok: the prompt holds much more than this
        Assert.Contains($"- Skill folder: `\"{Path.Combine(this.fixture.Host.Dir, "downloads")}\"`", lines); // contains-ok: the prompt holds much more than this
        Assert.Equal(
            [
                "- alpha",
                $"  - Catalog file: `\"{Path.Combine(this.fixture.Host.Dir, "catalogs", "extra.skillcatalog.json")}\"`",
                $"  - Folder: `\"{folder}\"`",
            ],
            lines.SkipWhile(static line => line != "- alpha").TakeWhile(static line => line.Length > 0));
        Assert.DoesNotContain("- beta", lines);
        Assert.True(Directory.Exists(folder));
    }

    /// <summary>With the repository's Skills only outside the <c>downloads</c> folder there is an update button and no
    /// remove button.</summary>
    [Fact]
    public async Task Remove_NothingUnderDownloads_NoButton()
    {
        await this.SeedDownloadedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "local/test");

        Assert.Single(cut.FindAll("button.source-row-update"));
        Assert.Empty(cut.FindAll("button.source-row-remove-downloads"));
    }

    /// <summary>The link box and its Add button are at the top with or without catalogs, the button off while the box is
    /// blank.</summary>
    /// <param name="withCatalogs">Whether SKILLS.md lists any catalog.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddAnother_IsShown_OffWhileBlank(bool withCatalogs)
    {
        if (withCatalogs)
        {
            await this.SeedAsync();
        }
        else
        {
            this.fixture.Host.SkillsMd([]);
            await this.fixture.Host.ReadAsync();
        }

        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal("Get more skills here or manage existing", cut.Find(".recommended-add-link label").TextContent.Trim());
        Assert.Equal("Add", AddButton(cut).TextContent.Trim());
        Assert.True(AddButton(cut).HasAttribute("disabled"));
        Assert.Empty(cut.FindAll(".recommended-add-link .mud-input-error"));
        Assert.Empty(cut.FindAll(".recommended-no-chief"));
    }

    /// <summary>With no catalog the empty state points at the link box and the Chief of Staff.</summary>
    [Fact]
    public async Task NoCatalogs_EmptyStatePointsAtTheBox()
    {
        this.fixture.Host.SkillsMd([]);
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal(
            "A catalog listed in SKILLS.md shows here. Type a link above to ask your Chief of Staff to list its Skills.",
            cut.Find(".empty-state-text").TextContent.Trim());
    }

    /// <summary>A link that is not valid keeps the button off and the box says what is wanted; Enter sends nothing.</summary>
    [Fact]
    public async Task AddAnother_InvalidLink_SaysWhatIsWanted_AndSendsNothing()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        this.fixture.Host.SkillsMd([]);
        await this.fixture.Host.ReadAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        await ConnectChiefAsync(ctx, ct);
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        string address = navigation.Uri;
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await TypeLinkAsync(cut, "github.com/o/r");
        await PressEnterAsync(cut);

        Assert.True(AddButton(cut).HasAttribute("disabled"));
        Assert.Equal("Type one http:// or https:// link, with no spaces or password, up to 2,000 characters.", cut.Find(".recommended-add-link .mud-input-helper-text").TextContent.Trim());
        Assert.Equal(address, navigation.Uri);
        Assert.Empty(ctx.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
    }

    /// <summary>The button and Enter each post one request with the link, as the Human, into the Room with the Chief, go
    /// there and clear the box.</summary>
    /// <param name="enter">Whether Enter sends it rather than the button.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AddAnother_PostsOneRequestWithTheLink_GoesThere_AndClearsTheBox(bool enter)
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        this.fixture.Host.SkillsMd([]);
        await this.fixture.Host.ReadAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        await ConnectChiefAsync(ctx, ct);
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await TypeLinkAsync(cut, "  https://github.com/o/r  ");
        Assert.False(AddButton(cut).HasAttribute("disabled"));

        await (enter ? PressEnterAsync(cut) : cut.InvokeAsync(() => AddButton(cut).ClickAsync()));

        string path = new Uri(navigation.Uri).AbsolutePath;
        Assert.Matches("^/rooms/[^/]+$", path);
        ChatMessage posted = Assert.Single(await ctx.Services.GetRequiredService<IChatStore>().ReadAllAsync(path["/rooms/".Length..], ct));
        Assert.Equal(KnownIds.Human, posted.SenderId);
        string[] lines = posted.Text.Split('\n');
        Assert.Contains("- Link: https://github.com/o/r", lines); // contains-ok: the prompt holds much more than this
        Assert.Contains($"- Skill Sources folder: `\"{this.fixture.Host.Dir}\"`", lines); // contains-ok: the prompt holds much more than this
        Assert.Contains($"- Registry file: `\"{Path.Combine(this.fixture.Host.Dir, "SKILLS.md")}\"`", lines); // contains-ok: the prompt holds much more than this
        Assert.Equal(string.Empty, cut.Find(".recommended-add-link input").GetAttribute("value") ?? string.Empty);
        Assert.True(AddButton(cut).HasAttribute("disabled"));
        Assert.False(Directory.Exists(Path.Combine(this.fixture.Host.Dir, "catalogs")));
    }

    /// <summary>With no Chief of Staff the button stays off, Enter sends nothing and the tab says why, with no catalog
    /// too.</summary>
    [Fact]
    public async Task AddAnother_NoChief_Off_AndSaysWhy()
    {
        this.fixture.Host.SkillsMd([]);
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        string address = navigation.Uri;
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await TypeLinkAsync(cut, "https://github.com/o/r");
        await PressEnterAsync(cut);

        Assert.True(AddButton(cut).HasAttribute("disabled"));
        Assert.Equal("There is no Chief of Staff to ask, so installing from here is off.", cut.Find(".recommended-no-chief").TextContent.Trim());
        Assert.Equal(address, navigation.Uri);
        Assert.Empty(ctx.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
    }

    /// <summary>A request that cannot be posted says so in a snackbar and keeps what was typed.</summary>
    [Fact]
    public async Task AddAnother_ChiefNotConnected_SaysSo_AndKeepsTheLink()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        await ctx.Services.GetRequiredService<ITeamDirectory>().InitializeAsync("You", ct);
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await TypeLinkAsync(cut, "https://github.com/o/r");

        await cut.InvokeAsync(() => AddButton(cut).ClickAsync());

        Snackbar shown = Assert.Single(ctx.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
        Assert.Equal($"{Chief} is not connected yet. Try again in a moment.", shown.Message);
        Assert.Equal("https://github.com/o/r", cut.Find(".recommended-add-link input").GetAttribute("value"));
        Assert.False(AddButton(cut).HasAttribute("disabled"));
    }

    /// <summary>While the request is being sent a second Enter posts nothing more and every Ask button is off.</summary>
    [Fact]
    public async Task AddAnother_SentTwice_PostsOnce_AndTurnsEveryAskButtonOff()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ctx.Services.AddSingleton(static _ => DispatchProxy.Create<ITeamDirectory, GatedDirectory>());
        GatedDirectory gated = (GatedDirectory)ctx.Services.GetRequiredService<ITeamDirectory>();
        gated.Inner = ctx.Services.GetRequiredService<SqliteTeamDirectory>();
        await ConnectChiefAsync(ctx, ct);
        gated.Gate = gate.Task;
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await ExpandAsync(cut, "local/test");
        await TypeLinkAsync(cut, "https://github.com/o/r");

        Task first = PressEnterAsync(cut);
        Task second = PressEnterAsync(cut);
        await cut.WaitForAssertionAsync(() =>
        {
            IReadOnlyList<IElement> buttons = cut.FindAll("button.recommended-ask, button.recommended-add");
            Assert.Equal(2, buttons.Count);
            Assert.All(buttons, static button => Assert.True(button.HasAttribute("disabled")));
        });
        gate.SetResult();
        await Task.WhenAll(first, second);

        string room = new Uri(ctx.Services.GetRequiredService<NavigationManager>().Uri).AbsolutePath["/rooms/".Length..];
        Assert.Single(await ctx.Services.GetRequiredService<IChatStore>().ReadAllAsync(room, ct));
    }

    /// <summary>The Add button beside the link box.</summary>
    private static IElement AddButton(IRenderedComponent<ContainerFragment> cut) => cut.Find("button.recommended-add");

    /// <summary>Types into the link box.</summary>
    private static Task TypeLinkAsync(IRenderedComponent<ContainerFragment> cut, string link) =>
        cut.InvokeAsync(() => cut.Find(".recommended-add-link input").InputAsync(new ChangeEventArgs { Value = link }));

    /// <summary>Presses Enter in the link box.</summary>
    private static Task PressEnterAsync(IRenderedComponent<ContainerFragment> cut) =>
        cut.InvokeAsync(() => cut.Find(".recommended-add-link input").KeyDownAsync(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" }));

    /// <summary>Writes a catalog of the Source <c>local/test</c>; an entry with no <c>Sha256</c> has no such property.</summary>
    private void WriteCatalog(string id, params (string Name, string Folder, string? Sha256)[] skills)
    {
        IEnumerable<string> entries = skills.Select(static skill =>
        {
            string path = skill.Folder.Replace("\\", "\\\\", StringComparison.Ordinal);
            string pin = skill.Sha256 is null ? string.Empty : $", \"sha256\": \"{skill.Sha256}\"";
            return $$"""{ "name": "{{skill.Name}}", "description": "Does {{skill.Name}} things.", "origin": "https://github.com/o/r/tree/0123456789abcdef0123456789abcdef01234567/skills/{{skill.Name}}", "publisher": "Pub", "license": "MIT", "path": "{{path}}"{{pin}} }""";
        });
        RegistryHost.Write(this.fixture.Host.Dir, $"catalogs/{id}.skillcatalog.json", $$"""
            { "schemaVersion": 1, "id": "{{id}}", "title": "{{id}} title", "source": "local/test", "skills": [{{string.Join(',', entries)}}] }
            """);
    }

    /// <summary>Opens <c>local/test</c>'s row and clicks its update button.</summary>
    private static async Task UpdateAsync(IRenderedComponent<ContainerFragment> cut)
    {
        await ExpandAsync(cut, "local/test");
        await cut.InvokeAsync(() => cut.Find("button.source-row-update").ClickAsync());
    }

    /// <summary>Opens a repository's ⋮ menu and returns its items' words.</summary>
    private static async Task<IReadOnlyList<string>> OpenMenuAsync(IRenderedComponent<ContainerFragment> cut, string source)
    {
        await cut.InvokeAsync(() => cut.Find($".recommended-source[data-source='{source}'] .source-row-menu button").ClickAsync());
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-menu-item")));
        return [.. cut.FindAll(".mud-menu-item").Select(static item => item.TextContent.Trim())];
    }

    /// <summary>What the one open action bar's tick-all box shows: true all, false none, null some.</summary>
    private static bool? TickAllValue(IRenderedComponent<ContainerFragment> cut) =>
        cut.FindComponent<MudCheckBox<bool?>>().Instance.GetState(static box => box.Value);

    /// <summary>Ticks or unticks the one open action bar's tick-all box.</summary>
    private static Task TickAllAsync(IRenderedComponent<ContainerFragment> cut, bool ticked) =>
        cut.InvokeAsync(() => cut.Find(".recommended-tick-all input").ChangeAsync(new ChangeEventArgs { Value = ticked }));

    /// <summary>The "X of Y ticked" text of a repository's action bar.</summary>
    private static string Ticked(IRenderedComponent<ContainerFragment> cut, string source) =>
        cut.Find($".recommended-source[data-source='{source}'] .recommended-ticked").TextContent.Trim();

    /// <summary><see cref="SeedAsync"/> with <c>alpha</c> downloaded; returns its folder.</summary>
    private async Task<string> SeedDownloadedAsync()
    {
        await this.SeedAsync();
        string folder = this.fixture.Host.CloneSkill("alpha");
        _ = this.fixture.Host.Catalog("extra", ["alpha", "beta"], name => name == "alpha" ? folder : null);
        await this.fixture.Host.ReadAsync();
        return folder;
    }

    /// <summary><see cref="SeedAsync"/> with <c>alpha</c> in the <c>downloads</c> folder and <c>beta</c> in a folder beside
    /// it whose path starts the same way; returns <c>alpha</c>'s folder.</summary>
    private async Task<string> SeedUnderDownloadsAsync()
    {
        await this.SeedAsync();
        string alpha = this.SkillIn("downloads", "alpha");
        string beta = this.SkillIn("downloads-own", "beta");
        _ = this.fixture.Host.Catalog("extra", ["alpha", "beta"], name => name == "alpha" ? alpha : beta);
        await this.fixture.Host.ReadAsync();
        return alpha;
    }

    /// <summary>Writes a Skill folder under <paramref name="parent"/> in the Skill Sources folder and returns it.</summary>
    private string SkillIn(string parent, string name)
    {
        string folder = Path.Combine(this.fixture.Host.Dir, parent, name);
        RegistryHost.Write(folder, "SKILL.md", $"---\nname: {name}\ndescription: Does {name} things.\nlicense: MIT\n---\nBody.\n");
        return folder;
    }

    /// <summary>The tab under the popover and dialog providers.</summary>
    private static IRenderedComponent<ContainerFragment> Render(MudBunitContext ctx) =>
        ctx.RenderWithPopovers(static builder =>
        {
            builder.OpenComponent<RecommendedTab>(0);
            builder.CloseComponent();
        });

    /// <summary>Opens one repository's panel, or closes an open one.</summary>
    private static Task ExpandAsync(IRenderedComponent<ContainerFragment> cut, string source) =>
        cut.InvokeAsync(() => cut.Find($".recommended-source[data-source='{source}'] .mud-expand-panel-header").ClickAsync());

    /// <summary>Clicks a Source's Install button.</summary>
    private static Task AskAsync(IRenderedComponent<ContainerFragment> cut, string source) =>
        cut.InvokeAsync(() => Install(cut, source).ClickAsync());

    /// <summary>A Source's Install button.</summary>
    private static IElement Install(IRenderedComponent<ContainerFragment> cut, string source) =>
        cut.Find($".recommended-source[data-source='{source}'] button.recommended-ask");

    /// <summary>Ticks or unticks one Skill's checkbox.</summary>
    private static Task TickAsync(IRenderedComponent<ContainerFragment> cut, string skill, bool ticked) =>
        cut.InvokeAsync(() => Box(cut, skill).ChangeAsync(new ChangeEventArgs { Value = ticked }));

    /// <summary>One Skill's checkbox.</summary>
    private static IElement Box(IRenderedComponent<ContainerFragment> cut, string skill) =>
        cut.Find($"[data-recommended-skill='{skill}'] input[type=checkbox]");

    /// <summary>One Skill's row.</summary>
    private static IElement Row(IRenderedComponent<ContainerFragment> cut, string skill) =>
        cut.Find($"[data-recommended-skill='{skill}']");

    /// <summary>The text of the one request posted in the Room the tab went to.</summary>
    private static async Task<string> PostedAsync(MudBunitContext ctx, CancellationToken ct)
    {
        string path = new Uri(ctx.Services.GetRequiredService<NavigationManager>().Uri).AbsolutePath;
        Assert.Matches("^/rooms/[^/]+$", path);
        return Assert.Single(await RequestsAsync(ctx, path["/rooms/".Length..], ct)).Text;
    }

    /// <summary>Makes <c>alpha</c> downloaded, hidden or gone, and reads the registry again.</summary>
    private async Task ChangeAlphaAsync(string change)
    {
        if (change == "downloaded")
        {
            string folder = this.fixture.Host.CloneSkill("alpha");
            _ = this.fixture.Host.Catalog("extra", ["alpha", "beta"], name => name == "alpha" ? folder : null);
        }
        else if (change == "hidden")
        {
            this.fixture.Host.Hidden.Hide("alpha");
        }
        else
        {
            _ = this.fixture.Host.Catalog("extra", ["beta"]);
        }

        await this.fixture.Host.ReadAsync();
    }

    /// <summary>Gives the Chief a directory user, as its Adapter registering would.</summary>
    private static async Task ConnectChiefAsync(MudBunitContext ctx, CancellationToken ct)
    {
        ITeamDirectory directory = ctx.Services.GetRequiredService<ITeamDirectory>();
        await directory.InitializeAsync("You", ct);
        _ = await directory.UpsertAgentUserAsync(Chief, null, ct);
    }

    /// <summary>The install requests posted in a Room.</summary>
    private static async Task<IReadOnlyList<ChatMessage>> RequestsAsync(MudBunitContext ctx, string room, CancellationToken ct)
    {
        IReadOnlyList<ChatMessage> messages = await ctx.Services.GetRequiredService<IChatStore>().ReadAllAsync(room, ct);
        return [.. messages.Where(static message => message.Text.Contains("install-skill", StringComparison.Ordinal))];
    }

    /// <summary>Two Sources: <c>local/test</c> with the catalog <c>extra</c> (alpha, beta), and a GitHub one with <c>acme</c>.</summary>
    private async Task SeedAsync()
    {
        this.fixture.Host.Source();
        string extra = this.fixture.Host.Catalog("extra", ["alpha", "beta"]);
        RegistryHost.Write(this.fixture.Host.Dir, "catalogs/acme.skillcatalog.json", AcmeCatalog);
        this.fixture.Host.SkillsMd(extra, "catalogs/acme.skillcatalog.json");
        await this.fixture.Host.ReadAsync();
    }

    /// <summary>Adds the built-in Chief of Staff, under a Name the Human gave it.</summary>
    private void AddChief() =>
        this.fixture.Host.Personas.Add(new PersonaIdentity(Chief, "Chief of Staff", "margot", [], Builtin: "chief-of-staff"), "You coordinate.");
}
