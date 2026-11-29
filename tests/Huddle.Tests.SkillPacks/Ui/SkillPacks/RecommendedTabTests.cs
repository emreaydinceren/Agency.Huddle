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

namespace Agency.Huddle.Tests.Ui.SkillPacks;

/// <summary>Pins <see cref="RecommendedTab"/> (Skill Packs spec §6.9.14, ADR-0110): the catalogs grouped by Source, Skills
/// drawn only for an expanded catalog as pills with a checkbox, the Downloaded and Withdrawn states, and a Source's one Ask
/// Chief of Staff to Install posting a request for the ticked Skills to the Chief's Room.</summary>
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

    /// <summary>Catalogs are listed under their Source, Sources in order, and a collapsed catalog draws none of its Skills.</summary>
    [Fact]
    public async Task Catalogs_GroupedBySource_SkillsNotDrawnWhileCollapsed()
    {
        await this.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal(["github.com/acme/skills", "local/test"], cut.FindAll(".recommended-source-name").Select(static name => name.TextContent.Trim()));
        Assert.Equal(["acme", "extra"], cut.FindAll(".recommended-catalog").Select(static panel => panel.GetAttribute("data-catalog")));
        Assert.Empty(cut.FindAll("[data-recommended-skill]"));
    }

    /// <summary>An expanded catalog shows each Skill as a pill holding a checkbox named by the Skill and described by its
    /// description, with no button of its own.</summary>
    [Fact]
    public async Task ExpandedCatalog_ShowsPillsWithACheckboxNamedByTheSkill()
    {
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "extra");

        Assert.Equal(["alpha", "beta"], cut.FindAll("[data-recommended-skill]").Select(static row => row.GetAttribute("data-recommended-skill")));
        IElement box = Box(cut, "alpha");
        IElement? label = box.Closest("label");
        Assert.Equal("Alpha", label?.TextContent.Trim());
        string? described = box.GetAttribute("aria-describedby");
        Assert.Equal("Does alpha things.", Row(cut, "alpha").QuerySelector($"[id='{described}']")?.TextContent.Trim());
        Assert.False(box.HasAttribute("disabled"));
        Assert.True(box.HasAttribute("checked"));
        Assert.Empty(cut.FindAll("[data-recommended-skill] button"));
        Assert.Empty(cut.FindAll(".recommended-no-chief"));
    }

    /// <summary>Each Source has one Install button on its heading, counting every installable Skill of its catalogs from the
    /// start, panels that were never opened included.</summary>
    [Fact]
    public async Task InstallButton_OnePerSource_CountsEveryInstallableSkillFromTheStart()
    {
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IReadOnlyList<IElement> buttons = cut.FindAll("button.recommended-ask");
        Assert.Equal(["Ask Chief of Staff to Install (1)", "Ask Chief of Staff to Install (2)"], buttons.Select(static button => button.TextContent.Trim()));
        Assert.Equal(
            ["Ask Chief of Staff to Install (1): github.com/acme/skills", "Ask Chief of Staff to Install (2): local/test"],
            buttons.Select(static button => button.GetAttribute("aria-label")));
        Assert.All(buttons, static button => Assert.False(button.HasAttribute("disabled")));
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
        await ExpandAsync(cut, "extra");

        await TickAsync(cut, "alpha", ticked: false);

        Assert.Equal("Ask Chief of Staff to Install (1)", Install(cut, "local/test").TextContent.Trim());
        Assert.False(Box(cut, "alpha").HasAttribute("checked"));
        Assert.True(Box(cut, "beta").HasAttribute("checked"));
        Assert.Equal("Ask Chief of Staff to Install (1)", Install(cut, "github.com/acme/skills").TextContent.Trim());

        await TickAsync(cut, "beta", ticked: false);
        await AskAsync(cut, "local/test");

        Assert.Equal("Ask Chief of Staff to Install", Install(cut, "local/test").TextContent.Trim());
        Assert.True(Install(cut, "local/test").HasAttribute("disabled"));
        Assert.Equal(address, navigation.Uri);
        Assert.Empty(ctx.Services.GetRequiredService<ISnackbar>().ShownSnackbars);

        await TickAsync(cut, "beta", ticked: true);

        Assert.Equal("Ask Chief of Staff to Install (1)", Install(cut, "local/test").TextContent.Trim());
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
        await ExpandAsync(cut, "extra");
        await TickAsync(cut, "alpha", ticked: false);
        this.fixture.Host.Hidden.Unhide("beta");
        _ = this.fixture.Host.Catalog("extra", ["alpha", "beta", "delta"]);
        await this.fixture.Host.ReadAsync();

        await ExpandAsync(cut, "acme");

        Assert.False(Box(cut, "alpha").HasAttribute("checked"));
        Assert.True(Box(cut, "beta").HasAttribute("checked"));
        Assert.True(Box(cut, "delta").HasAttribute("checked"));
        Assert.Equal("Ask Chief of Staff to Install (2)", Install(cut, "local/test").TextContent.Trim());
    }

    /// <summary>A Skill whose folder is on this computer shows a check mark, says Downloaded to a screen reader and has no
    /// checkbox.</summary>
    [Fact]
    public async Task DownloadedSkill_ShowsACheckMarkAndNoCheckbox()
    {
        this.fixture.Host.Source();
        string folder = this.fixture.Host.CloneSkill("alpha");
        string catalog = this.fixture.Host.Catalog("extra", ["alpha", "beta"], name => name == "alpha" ? folder : null);
        this.fixture.Host.SkillsMd(catalog);
        await this.fixture.Host.ReadAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "extra");

        IElement? pill = Row(cut, "alpha").QuerySelector(".recommended-downloaded");
        Assert.NotNull(pill);
        Assert.NotNull(pill.QuerySelector("svg.recommended-check"));
        Assert.Equal("Downloaded", pill.QuerySelector(".visually-hidden.recommended-state")?.TextContent.Trim());
        Assert.Equal("Alpha", pill.QuerySelector(".recommended-skill-name")?.TextContent.Trim());
        Assert.Null(Row(cut, "alpha").QuerySelector("input"));
        Assert.NotNull(Row(cut, "beta").QuerySelector("input[type=checkbox]"));
        Assert.Equal("Ask Chief of Staff to Install (1)", Install(cut, "local/test").TextContent.Trim());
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

        await ExpandAsync(cut, "extra");

        Assert.Equal("Withdrawn", Row(cut, "alpha").QuerySelector(".recommended-withdrawn .recommended-state")?.TextContent.Trim());
        Assert.Null(Row(cut, "alpha").QuerySelector(".recommended-withdrawn .visually-hidden.recommended-state"));
        Assert.Null(Row(cut, "alpha").QuerySelector("input"));
        Assert.Equal("Ask Chief of Staff to Install", Install(cut, "local/test").TextContent.Trim());
        Assert.True(Install(cut, "local/test").HasAttribute("disabled"));
    }

    /// <summary>A hidden Skill is not recommended.</summary>
    [Fact]
    public async Task HiddenSkill_IsNotListed()
    {
        this.fixture.Host.Hidden.Hide("alpha");
        await this.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "extra");

        Assert.Equal(["beta"], cut.FindAll("[data-recommended-skill]").Select(static row => row.GetAttribute("data-recommended-skill")));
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

        Assert.Equal("Ask Chief of Staff to Install (2)", Install(cut, "local/test").TextContent.Trim());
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
        await ExpandAsync(cut, "extra");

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
        Assert.Equal("Ask Chief of Staff to Install (2)", Install(cut, "local/test").TextContent.Trim());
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

    /// <summary>The ticked Skills of every catalog of a Source go in its one request, those of a panel never opened or closed
    /// again too; an unticked Skill and another Source's stay out of it.</summary>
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
        await ExpandAsync(cut, "extra");
        await TickAsync(cut, "delta", ticked: false);
        await ExpandAsync(cut, "extra");
        Assert.Empty(cut.FindAll("[data-recommended-skill]"));
        Assert.Equal("Ask Chief of Staff to Install (2)", Install(cut, "local/test").TextContent.Trim());

        await AskAsync(cut, "local/test");

        string[] lines = (await PostedAsync(ctx, ct)).Split('\n');
        Assert.Equal(["- alpha", "- beta"], lines.Where(static line => line is "- alpha" or "- beta" or "- gamma" or "- delta"));
        Assert.Contains("  - Catalog: second", lines); // contains-ok: the prompt holds much more than this
        await ExpandAsync(cut, "extra");
        Assert.False(Box(cut, "delta").HasAttribute("checked"));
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
        await ExpandAsync(cut, "extra");
        await this.ChangeAlphaAsync(change);

        await AskAsync(cut, "local/test");

        string[] lines = (await PostedAsync(ctx, ct)).Split('\n');
        Assert.Equal(["- beta"], lines.Where(static line => line is "- alpha" or "- beta"));
    }

    /// <summary>When no ticked Skill can still be installed, the redrawn button has no count and a click sends nothing.</summary>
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
        await ExpandAsync(cut, "extra");
        this.fixture.Host.Source("withdrawn");
        await this.fixture.Host.ReadAsync();

        await AskAsync(cut, "local/test");

        Assert.Equal(address, navigation.Uri);
        Assert.Empty(ctx.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
        Assert.Equal("Ask Chief of Staff to Install", Install(cut, "local/test").TextContent.Trim());
        Assert.True(Install(cut, "local/test").HasAttribute("disabled"));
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

        Task first = AskAsync(cut, "local/test");
        Task second = AskAsync(cut, "local/test");
        await cut.WaitForAssertionAsync(() => Assert.All(cut.FindAll("button.recommended-ask"), static button => Assert.True(button.HasAttribute("disabled"))));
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
        await ExpandAsync(cut, "extra");
        await TickAsync(cut, "beta", ticked: false);

        await AskAsync(cut, "local/test");

        Snackbar shown = Assert.Single(ctx.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
        Assert.Equal($"{Chief} is not connected yet. Try again in a moment.", shown.Message);
        Assert.Equal(address, navigation.Uri);
        Assert.Equal("Ask Chief of Staff to Install (1)", Install(cut, "local/test").TextContent.Trim());
        Assert.True(Box(cut, "alpha").HasAttribute("checked"));
        Assert.False(Box(cut, "beta").HasAttribute("checked"));
    }

    /// <summary>The check-for-updates button is one per Source, only on a Source with a downloaded Skill.</summary>
    [Fact]
    public async Task CheckUpdates_OnlyOnASourceWithADownloadedSkill()
    {
        await this.SeedDownloadedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IElement button = Assert.Single(cut.FindAll("button.recommended-check-updates"));
        Assert.Equal("Ask Chief of Staff to check for updates", button.TextContent.Trim());
        Assert.Equal("Ask Chief of Staff to check for updates: local/test", button.GetAttribute("aria-label"));
        Assert.False(button.HasAttribute("disabled"));
    }

    /// <summary>With no downloaded Skill anywhere there is no check-for-updates button.</summary>
    [Fact]
    public async Task CheckUpdates_NothingDownloaded_NoButton()
    {
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Empty(cut.FindAll("button.recommended-check-updates"));
    }

    /// <summary>With no Chief of Staff the check-for-updates button is disabled.</summary>
    [Fact]
    public async Task CheckUpdates_NoChief_Disabled()
    {
        await this.SeedDownloadedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.True(cut.Find("button.recommended-check-updates").HasAttribute("disabled"));
    }

    /// <summary>The click posts the Source and each downloaded Skill, and no other, into the Chief's Room and goes there.</summary>
    [Fact]
    public async Task CheckUpdates_PostsTheDownloadedSkillsAndNavigates()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        string folder = await this.SeedDownloadedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        await ConnectChiefAsync(ctx, ct);
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await CheckUpdatesAsync(cut);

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
    }

    /// <summary>Each listed Skill states its own catalog entry's <c>sha256</c> as the file gives it, also when the folder no
    /// longer matches it, or says the entry has none; a Skill two catalogs list gets each entry's own value.</summary>
    [Fact]
    public async Task CheckUpdates_StatesEachCatalogEntrysSha256_OrThatItHasNone()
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

        await CheckUpdatesAsync(cut);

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

    /// <summary>A second click while the first request is still being sent posts nothing more.</summary>
    [Fact]
    public async Task CheckUpdates_ClickedTwice_PostsOnce()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        await this.SeedDownloadedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ctx.Services.AddSingleton(static _ => DispatchProxy.Create<ITeamDirectory, GatedDirectory>());
        GatedDirectory gated = (GatedDirectory)ctx.Services.GetRequiredService<ITeamDirectory>();
        gated.Inner = ctx.Services.GetRequiredService<SqliteTeamDirectory>();
        await ConnectChiefAsync(ctx, ct);
        gated.Gate = gate.Task;
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Task first = CheckUpdatesAsync(cut);
        Task second = CheckUpdatesAsync(cut);
        gate.SetResult();
        await Task.WhenAll(first, second);

        string room = new Uri(ctx.Services.GetRequiredService<NavigationManager>().Uri).AbsolutePath["/rooms/".Length..];
        Assert.Single(await RequestsAsync(ctx, room, ct));
    }

    /// <summary>The Add another box and its button are at the top with or without catalogs, the button off while the box is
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

        Assert.Equal("Add another", cut.Find(".recommended-add-link label").TextContent.Trim());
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
        await TypeLinkAsync(cut, "https://github.com/o/r");

        Task first = PressEnterAsync(cut);
        Task second = PressEnterAsync(cut);
        await cut.WaitForAssertionAsync(() => Assert.All(cut.FindAll("button.recommended-ask, button.recommended-add"), static button => Assert.True(button.HasAttribute("disabled"))));
        gate.SetResult();
        await Task.WhenAll(first, second);

        string room = new Uri(ctx.Services.GetRequiredService<NavigationManager>().Uri).AbsolutePath["/rooms/".Length..];
        Assert.Single(await ctx.Services.GetRequiredService<IChatStore>().ReadAllAsync(room, ct));
    }

    /// <summary>The Add another button.</summary>
    private static IElement AddButton(IRenderedComponent<ContainerFragment> cut) => cut.Find("button.recommended-add");

    /// <summary>Types into the Add another box.</summary>
    private static Task TypeLinkAsync(IRenderedComponent<ContainerFragment> cut, string link) =>
        cut.InvokeAsync(() => cut.Find(".recommended-add-link input").InputAsync(new ChangeEventArgs { Value = link }));

    /// <summary>Presses Enter in the Add another box.</summary>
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

    /// <summary>Clicks the one check-for-updates button.</summary>
    private static Task CheckUpdatesAsync(IRenderedComponent<ContainerFragment> cut) =>
        cut.InvokeAsync(() => cut.Find("button.recommended-check-updates").ClickAsync());

    /// <summary><see cref="SeedAsync"/> with <c>alpha</c> downloaded; returns its folder.</summary>
    private async Task<string> SeedDownloadedAsync()
    {
        await this.SeedAsync();
        string folder = this.fixture.Host.CloneSkill("alpha");
        _ = this.fixture.Host.Catalog("extra", ["alpha", "beta"], name => name == "alpha" ? folder : null);
        await this.fixture.Host.ReadAsync();
        return folder;
    }

    /// <summary>The tab under the popover and dialog providers.</summary>
    private static IRenderedComponent<ContainerFragment> Render(MudBunitContext ctx) =>
        ctx.RenderWithPopovers(static builder =>
        {
            builder.OpenComponent<RecommendedTab>(0);
            builder.CloseComponent();
        });

    /// <summary>Opens one catalog's panel.</summary>
    private static Task ExpandAsync(IRenderedComponent<ContainerFragment> cut, string catalog) =>
        cut.InvokeAsync(() => cut.Find($".recommended-catalog[data-catalog='{catalog}'] .mud-expand-panel-header").ClickAsync());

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

    /// <summary>One Skill's pill.</summary>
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
