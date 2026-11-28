using System.Reflection;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Components.Settings.Skills;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.SkillSources;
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
/// drawn only for an expanded catalog, the Downloaded and Withdrawn states, and Ask Chief of Staff to Install posting the
/// request to the Chief's Room.</summary>
public sealed class RecommendedTabTests : IDisposable
{
    private const string Chief = "Margot";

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

    /// <summary>An expanded catalog shows each Skill as a pill that carries its description, with the Ask button beside it.</summary>
    [Fact]
    public async Task ExpandedCatalog_ShowsPillsWithDescriptionsAndAskButtons()
    {
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "extra");

        Assert.Equal(["alpha", "beta"], cut.FindAll("[data-recommended-skill]").Select(static row => row.GetAttribute("data-recommended-skill")));
        Assert.Equal("Alpha: Does alpha things.", Row(cut, "alpha").QuerySelector(".recommended-skill-pill")?.GetAttribute("aria-label"));
        Assert.Equal("Ask Chief of Staff to Install", Row(cut, "alpha").QuerySelector("button.recommended-ask")?.TextContent.Trim());
        Assert.False(Row(cut, "alpha").QuerySelector("button.recommended-ask")?.HasAttribute("disabled"));
        Assert.Empty(cut.FindAll(".recommended-no-chief"));
    }

    /// <summary>A Skill whose folder is on this computer says Downloaded and offers no button.</summary>
    [Fact]
    public async Task DownloadedSkill_SaysSoInsteadOfTheButton()
    {
        this.fixture.Host.Source();
        string folder = this.fixture.Host.CloneSkill("alpha");
        string catalog = this.fixture.Host.Catalog("extra", ["alpha", "beta"], name => name == "alpha" ? folder : null);
        this.fixture.Host.SkillsMd([], [catalog]);
        await this.fixture.Host.ReadAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "extra");

        Assert.Equal("Downloaded", Row(cut, "alpha").QuerySelector(".recommended-downloaded")?.TextContent.Trim());
        Assert.Null(Row(cut, "alpha").QuerySelector("button.recommended-ask"));
        Assert.NotNull(Row(cut, "beta").QuerySelector("button.recommended-ask"));
    }

    /// <summary>A Skill from a withdrawn Source says Withdrawn and offers no button.</summary>
    [Fact]
    public async Task WithdrawnSource_SaysWithdrawnInsteadOfTheButton()
    {
        this.fixture.Host.Source("withdrawn");
        this.fixture.Host.SkillsMd([], [this.fixture.Host.Catalog("extra", ["alpha"])]);
        await this.fixture.Host.ReadAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "extra");

        Assert.Equal("Withdrawn", Row(cut, "alpha").QuerySelector(".recommended-withdrawn")?.TextContent.Trim());
        Assert.Null(Row(cut, "alpha").QuerySelector("button.recommended-ask"));
    }

    /// <summary>A hidden Skill is not recommended.</summary>
    [Fact]
    public async Task HiddenSkill_IsNotListed()
    {
        this.fixture.Host.Hidden.Hide(HiddenKind.Skill, "alpha");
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

    /// <summary>With no Chief of Staff the button is disabled and the tab says why.</summary>
    [Fact]
    public async Task NoChief_ButtonDisabled_AndSaysWhy()
    {
        await this.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await ExpandAsync(cut, "extra");

        Assert.True(Row(cut, "alpha").QuerySelector("button.recommended-ask")?.HasAttribute("disabled"));
        Assert.Equal("There is no Chief of Staff to ask, so installing from here is off.", cut.Find(".recommended-no-chief").TextContent.Trim());
    }

    /// <summary>The click posts the request, as the Human, into the one Room with the Chief and goes there; a second click
    /// reuses that Room.</summary>
    [Fact]
    public async Task Ask_PostsToTheChiefsRoomAndNavigates_ReusingTheRoom()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        await this.SeedAsync();
        this.AddChief();
        await using MudBunitContext ctx = this.fixture.NewContext();
        await ConnectChiefAsync(ctx, ct);
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await ExpandAsync(cut, "extra");

        await AskAsync(cut, "alpha");

        string first = new Uri(navigation.Uri).AbsolutePath;
        Assert.Matches("^/rooms/[^/]+$", first);
        string room = first["/rooms/".Length..];
        ChatMessage posted = Assert.Single(await RequestsAsync(ctx, room, ct));
        Assert.Equal(KnownIds.Human, posted.SenderId);
        string[] lines = posted.Text.Split('\n');
        Assert.Contains("- Skill: alpha", lines);
        Assert.Contains($"- Catalog: extra, at `\"{Path.Combine(this.fixture.Host.Dir, "catalogs", "extra.skillcatalog.json")}\"`", lines);
        Assert.Contains("- Origin: https://github.com/o/r/tree/0123456789abcdef0123456789abcdef01234567/skills/alpha", lines);
        Assert.Contains($"- Skill folder: `\"{Path.Combine(this.fixture.Host.Dir, "downloads")}\"`", lines);
        Assert.Contains($"- Registry file: `\"{Path.Combine(this.fixture.Host.Dir, "SKILLS.md")}\"`", lines);

        await AskAsync(cut, "beta");

        Assert.Equal(first, new Uri(navigation.Uri).AbsolutePath);
        Assert.Equal(2, (await RequestsAsync(ctx, room, ct)).Count);
    }

    /// <summary>A second click while the first is still being sent posts nothing more.</summary>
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
        await ExpandAsync(cut, "extra");

        Task first = AskAsync(cut, "alpha");
        Task second = AskAsync(cut, "alpha");
        gate.SetResult();
        await Task.WhenAll(first, second);

        string room = new Uri(ctx.Services.GetRequiredService<NavigationManager>().Uri).AbsolutePath["/rooms/".Length..];
        Assert.Single(await RequestsAsync(ctx, room, ct));
    }

    /// <summary>A Chief that has never connected has no user yet: a snackbar says so and the page stays.</summary>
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

        await AskAsync(cut, "alpha");

        Snackbar shown = Assert.Single(ctx.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
        Assert.Equal($"{Chief} is not connected yet. Try again in a moment.", shown.Message);
        Assert.Equal(address, navigation.Uri);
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
        this.fixture.Host.SkillsMd([], ["catalogs/extra.skillcatalog.json", "catalogs/second.skillcatalog.json"]);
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

    /// <summary>Clicks one Skill's Ask button.</summary>
    private static Task AskAsync(IRenderedComponent<ContainerFragment> cut, string skill) =>
        cut.InvokeAsync(() => cut.Find($"[data-recommended-skill='{skill}'] button.recommended-ask").ClickAsync());

    /// <summary>One Skill's row.</summary>
    private static IElement Row(IRenderedComponent<ContainerFragment> cut, string skill) =>
        cut.Find($"[data-recommended-skill='{skill}']");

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
        RegistryHost.Write(this.fixture.Host.Dir, "catalogs/acme.skillcatalog.json", """
            { "schemaVersion": 1, "id": "acme", "title": "acme title", "source": "github.com/acme/skills",
              "skills": [{ "name": "gamma", "description": "Does gamma things.", "origin": "https://github.com/acme/skills/tree/0123456789abcdef0123456789abcdef01234567/gamma", "publisher": "Acme", "license": "MIT", "path": "" }] }
            """);
        this.fixture.Host.SkillsMd([], [extra, "catalogs/acme.skillcatalog.json"]);
        await this.fixture.Host.ReadAsync();
    }

    /// <summary>Adds the built-in Chief of Staff, under a Name the Human gave it.</summary>
    private void AddChief() =>
        this.fixture.Host.Personas.Add(new PersonaIdentity(Chief, "Chief of Staff", "margot", [], Builtin: "chief-of-staff"), "You coordinate.");
}
