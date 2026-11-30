using System.Reflection;
using Agency.Huddle.App.Components.Layout;
using Agency.Huddle.App.Components.Settings;
using Agency.Huddle.App.Components.Shared;
using Agency.Huddle.App.Skills.Ui;
using Agency.Huddle.App.Tabs;
using Agency.Huddle.Tests.Waiting;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agency.Huddle.Tests.Ui.SkillPacks;

/// <summary>Pins <see cref="SkillsPanel"/> (Skill Packs spec §6.9.1, §6.9.2): its Installed and Get more tabs, the tab kept in
/// the address, repainting on a snapshot raised off the UI thread, unsubscribing, the New counts and what leaving marks
/// seen, and the section badge's count.</summary>
public sealed class SkillsPanelTests : IDisposable
{
    /// <summary>The catalog row <see cref="SkillsUiFixture.SeedAsync"/> writes for the downloaded Skill.</summary>
    private const string DocumentsRow = "catalogs/documents.skillcatalog.json";

    private readonly SkillsUiFixture fixture = new();

    /// <summary>Disposes the fixture.</summary>
    public void Dispose()
    {
        this.fixture.Dispose();
    }

    /// <summary>The page has two tabs, Installed shown first, under one intro that stands outside them. The tab labels
    /// are the headings, so neither tab repeats one.</summary>
    [Fact]
    public async Task Page_HasInstalledAndGetMoreTabs_UnderOneIntro()
    {
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();

        Assert.Equal(["Installed", "Get more"], cut.FindAll(".skills-tabs .mud-tab").Select(static tab => tab.TextContent.Trim()));
        Assert.Equal("Installed", ActiveTab(cut));
        Assert.Empty(cut.FindAll("h3"));
        Assert.Null(Assert.Single(cut.FindAll(".settings-intro")).Closest(".skills-tabs"));
        Assert.NotNull(Assert.Single(cut.FindAll(".skills-grid")).Closest(".skills-installed-panel"));
        Assert.NotNull(Assert.Single(cut.FindAll(".recommended-add-link")).Closest(".skills-get-more-panel"));
        Assert.NotEmpty(cut.FindAll(".recommended-source[data-source='local/test']"));
    }

    /// <summary>The intro covers both tabs by their names and says who downloads: the Chief of Staff, never
    /// Huddle (#739).</summary>
    [Fact]
    public async Task Intro_CoversBothTabs()
    {
        await this.fixture.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();

        Assert.Equal(
            "A Skill is a folder of instructions that an Agent reads when its work calls for it. "
            + "Installed lists those on this computer; giving one to an Agent copies it, so later changes reach it only when you apply an update. "
            + "Get more lists what your catalogs offer: tick what you want and ask your Chief of Staff, who is told to say what it would download and wait for your yes. "
            + "Huddle itself never downloads Skills.",
            cut.Find(".settings-intro").TextContent.Trim());
    }

    /// <summary>The address picks the tab; anything but <c>view=get-more</c>, the old page's views too, is Installed.</summary>
    /// <param name="address">The page's address.</param>
    /// <param name="shown">The tab it shows.</param>
    [Theory]
    [InlineData("/settings/skills", "Installed")]
    [InlineData("/settings/skills?view=get-more", "Get more")]
    [InlineData("/settings/skills?view=skills", "Installed")]
    [InlineData("/settings/skills?view=packs", "Installed")]
    public async Task TheAddress_PicksTheTab(string address, string shown)
    {
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(address);

        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();

        Assert.Equal(shown, ActiveTab(cut));
    }

    /// <summary>A tab click writes the address, and what was typed on one tab is still there after a visit to the
    /// other.</summary>
    [Fact]
    public async Task TabClick_WritesTheAddress_AndKeepsTheOtherTab()
    {
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/settings/skills?view=get-more");
        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();
        await cut.InvokeAsync(() => cut.Find(".recommended-add-link input").InputAsync(new ChangeEventArgs { Value = "https://github.com/a/b" }));

        await ShowAsync(cut, "Installed");

        Assert.Equal("Installed", ActiveTab(cut));
        Assert.Equal("settings/skills", navigation.ToBaseRelativePath(navigation.Uri));

        await ShowAsync(cut, "Get more");

        Assert.Equal("Get more", ActiveTab(cut));
        Assert.Equal("settings/skills?view=get-more", navigation.ToBaseRelativePath(navigation.Uri));
        Assert.Equal("https://github.com/a/b", cut.Find(".recommended-add-link input").GetAttribute("value"));
    }

    /// <summary>Go to Get more switches to that tab, then puts focus in Add another. It is a button, so Enter and Space
    /// work.</summary>
    /// <param name="address">How the page was opened.</param>
    [Theory]
    [InlineData("/settings/skills")]
    [InlineData("/settings/skills?view=skills")]
    public async Task JumpToGetMore_SwitchesTab_AndFocusesAddAnother(string address)
    {
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();
        ctx.Module(JsModule.Scroll).Setup<bool>("intoView", static _ => true).SetResult(true);
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(address);
        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();
        IElement jump = cut.Find("button.skills-jump-get-more");
        Assert.Equal("Go to Get more", jump.TextContent.Trim());
        Assert.NotNull(jump.Closest(".skills-installed-panel"));

        await cut.InvokeAsync(() => cut.Find(".skills-jump-get-more").ClickAsync());

        await cut.WaitForAssertionAsync(async () => Assert.Single(await ctx.InvocationsOnDispatcherAsync(JsModule.Scroll, "intoView")));
        Assert.Equal("Get more", ActiveTab(cut));
        Assert.Equal("settings/skills?view=get-more", navigation.ToBaseRelativePath(navigation.Uri));
        JSRuntimeInvocation call = Assert.Single(await ctx.InvocationsOnDispatcherAsync(JsModule.Scroll, "intoView"));
        string id = Assert.IsType<string>(call.Arguments[0]);
        object options = Assert.IsAssignableFrom<object>(call.Arguments[1]);
        Assert.Equal("start", options.GetType().GetProperty("block")?.GetValue(options));
        string focus = Assert.IsType<string>(options.GetType().GetProperty("focus")?.GetValue(options));
        IElement section = cut.Find($"#{id}");
        IElement field = Assert.IsAssignableFrom<IElement>(section.QuerySelector(focus));
        Assert.NotNull(field.Closest(".recommended-add-link"));
    }

    /// <summary>Inside the app's Tabs a tab click keeps the same page, and the restore of stored Tabs, which remounts
    /// the page, does not put it back on Installed: the choice is in the address.</summary>
    [Fact]
    public async Task SelectedTab_SurvivesARemountByTheTabRestore()
    {
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.NewClockedContext().WithTabs();
        ctx.Services.AddSingleton(new TabPageRoutes(typeof(SkillsPanelTests).Assembly));
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/settings/skills");
        TabService tabs = ctx.Services.GetRequiredService<TabService>();
        _ = tabs.Open("/settings/skills");
        IRenderedComponent<TabHost> cut = ctx.Render<TabHost>();
        SkillsPanel first = cut.FindComponent<SkillsPanel>().Instance;

        await cut.InvokeAsync(() => cut.FindAll(".skills-tabs .mud-tab").Single(static tab => tab.TextContent.Trim() == "Get more").ClickAsync());

        cut.WaitForAssertion(() => Assert.Equal("Get more", cut.Find(".skills-tabs .mud-tab-active").TextContent.Trim()));
        Assert.Same(first, cut.FindComponent<SkillsPanel>().Instance);

        TabService stored = new();
        _ = stored.Open("/scheduled");
        stored.KeepByKey("scheduled");
        _ = stored.Open("/settings/skills");
        await cut.InvokeAsync(() =>
        {
            Assert.True(tabs.Restore(stored.Export()));
            _ = tabs.Open(navigation.Uri);
        });

        Assert.NotSame(first, cut.FindComponent<SkillsPanel>().Instance);
        Assert.Equal("Get more", cut.Find(".skills-tabs .mud-tab-active").TextContent.Trim());
    }

    /// <summary>Each tab's label counts what is New on it: Installed the rows marked New, Get more the repositories. The
    /// counts and the chips stay while the Human moves between the tabs.</summary>
    [Fact]
    public async Task TabLabels_CountWhatIsNew_AndKeepItAcrossTabSwitches()
    {
        this.fixture.Host.Settings.SetSeen([]);
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.NewClockedContext();
        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();
        Assert.Equal("1", Badge(cut, "Installed"));
        Assert.Equal("1", Badge(cut, "Get more"));

        this.fixture.Host.Clock.Advance(TimeSpan.FromSeconds(5));
        await ShowAsync(cut, "Get more");
        this.fixture.Host.Clock.Advance(TimeSpan.FromSeconds(5));
        await ShowAsync(cut, "Installed");

        Assert.Equal("1", Badge(cut, "Installed"));
        Assert.Equal("1", Badge(cut, "Get more"));
        Assert.NotNull(cut.Find("tr:has([data-skill='docx'])").QuerySelector(".skill-state-chip-new"));
        Assert.NotEmpty(cut.FindAll(".source-row-new"));
        Assert.Empty(this.fixture.Host.Settings.Seen ?? []);
    }

    /// <summary>Only a tab that was on screen for three seconds in one visit counts as seen: the Skill rows for
    /// Installed, the catalogs for Get more.</summary>
    /// <param name="installed">Milliseconds on Installed, the tab shown first.</param>
    /// <param name="getMore">Milliseconds on Get more afterwards; zero never opens it.</param>
    /// <param name="installedAgain">Milliseconds back on Installed; zero never goes back.</param>
    /// <param name="skillSeen">Whether the downloaded Skill is seen after leaving.</param>
    /// <param name="catalogSeen">Whether its catalog is seen after leaving.</param>
    [Theory]
    [InlineData(3000, 0, 0, true, false)]
    [InlineData(3000, 2999, 0, true, false)]
    [InlineData(2999, 3000, 0, false, true)]
    [InlineData(3000, 3000, 0, true, true)]
    [InlineData(2999, 2999, 2999, false, false)]
    [InlineData(100, 100, 3000, true, false)]
    public async Task Seen_IsCountedPerTab(int installed, int getMore, int installedAgain, bool skillSeen, bool catalogSeen)
    {
        this.fixture.Host.Settings.SetSeen([]);
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.NewClockedContext();
        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();

        this.fixture.Host.Clock.Advance(TimeSpan.FromMilliseconds(installed));
        if (getMore > 0)
        {
            await ShowAsync(cut, "Get more");
            this.fixture.Host.Clock.Advance(TimeSpan.FromMilliseconds(getMore));
        }

        if (installedAgain > 0)
        {
            await ShowAsync(cut, "Installed");
            this.fixture.Host.Clock.Advance(TimeSpan.FromMilliseconds(installedAgain));
        }

        await ctx.DisposeComponentsOnDispatcherAsync();

        // The mark is written in the background; the registry's snapshot loses the keys once it has landed.
        string[] marked = [.. skillSeen ? ["skill:docx"] : Array.Empty<string>()];
        await Eventually.UntilAsync(
            () => marked.All(key => (this.fixture.Host.Settings.Seen ?? []).Contains(key, StringComparer.Ordinal))
                && (!catalogSeen || (this.fixture.Host.Settings.Seen ?? []).Any(static key => key.StartsWith("catalogs:", StringComparison.Ordinal))),
            Xunit.TestContext.Current.CancellationToken,
            timeout: TestBudgets.Slow,
            interval: TimeSpan.FromMilliseconds(20));
        IReadOnlyList<string> seen = [.. this.fixture.Host.Settings.Seen ?? []];
        Assert.Equal(skillSeen, seen.Contains("skill:docx", StringComparer.Ordinal));
        Assert.Equal(catalogSeen, seen.Any(static key => key.StartsWith("catalogs:", StringComparison.Ordinal)));
    }

    /// <summary>A snapshot published on a thread-pool thread repaints the grid.</summary>
    [Fact]
    public async Task RegistryChanged_OffTheUiThread_Repaints()
    {
        await this.fixture.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/settings/skills");
        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();
        Assert.Empty(cut.FindAll("[data-skill='late']"));

        string catalog = this.fixture.Host.Catalog("late", ["late"], name => this.fixture.Host.CloneSkill(name));
        this.fixture.Host.SkillsMd(DocumentsRow, catalog);
        await Task.Run(this.fixture.Host.ReadAsync, Xunit.TestContext.Current.CancellationToken);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-skill='late']")));
    }

    /// <summary>Get more repaints too, so a catalog that arrives is counted without a reload, and its repository is marked
    /// New.</summary>
    [Fact]
    public async Task RegistryChanged_RepaintsGetMore()
    {
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();
        string before = cut.Find(".recommended-source-summary").TextContent.Trim();
        Assert.Empty(cut.FindAll(".source-row-new"));

        string catalog = this.fixture.Host.Catalog("late", ["late"]);
        this.fixture.Host.SkillsMd(DocumentsRow, "catalogs/extra.skillcatalog.json", catalog);
        await Task.Run(this.fixture.Host.ReadAsync, Xunit.TestContext.Current.CancellationToken);

        cut.WaitForAssertion(() => Assert.NotEqual(before, cut.Find(".recommended-source-summary").TextContent.Trim()));
        Assert.Equal("2 Skills · 1 installed", before);
        Assert.Equal("3 Skills · 1 installed", cut.Find(".recommended-source-summary").TextContent.Trim());
        Assert.Equal("New", cut.Find(".source-row-new").TextContent.Trim());
    }

    /// <summary><c>Dispose</c> unsubscribes from all three events.</summary>
    [Fact]
    public async Task Dispose_UnsubscribesAllThree()
    {
        await this.fixture.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        int registry = Subscribers(this.fixture.Host.Registry, "Changed");
        int store = Subscribers(this.fixture.Host.Skills, "SkillsChanged");
        int settings = Subscribers(this.fixture.Host.Settings, "Changed");
        _ = ctx.Render<SkillsPanel>();
        Assert.Equal(registry + 1, Subscribers(this.fixture.Host.Registry, "Changed"));

        await ctx.DisposeAsync();

        Assert.Equal(registry, Subscribers(this.fixture.Host.Registry, "Changed"));
        Assert.Equal(store, Subscribers(this.fixture.Host.Skills, "SkillsChanged"));
        Assert.Equal(settings, Subscribers(this.fixture.Host.Settings, "Changed"));
    }

    /// <summary>A New Skill row is counted on the Installed tab, and leaving the page marks it seen. Its catalog belongs
    /// to Get more, which was never opened, so it stays New.</summary>
    [Fact]
    public async Task NewSkill_IsCounted_AndSeenOnLeaving()
    {
        this.fixture.Host.Settings.SetSeen([]);
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.NewClockedContext();

        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();

        Assert.Equal("1", Badge(cut, "Installed"));
        Assert.NotNull(cut.Find("tr:has([data-skill='docx'])").QuerySelector(".skill-state-chip-new"));
        Assert.Contains("skill:docx", this.fixture.Host.Registry.Current.NewKeys); // contains-ok: membership; the set holds other keys

        this.fixture.Host.Clock.Advance(TimeSpan.FromSeconds(3));
        await ctx.DisposeComponentsAsync();

        cut.WaitForAssertion(() => Assert.DoesNotContain("skill:docx", this.fixture.Host.Registry.Current.NewKeys));
        Assert.Contains("skill:docx", this.fixture.Host.Settings.Seen ?? []); // contains-ok: membership; the set holds other keys
        Agency.Huddle.App.SkillSources.RegistrySnapshot snapshot = this.fixture.Host.Registry.Current;
        Assert.NotEmpty(snapshot.Resolved.Catalogs);
        Assert.Equal(
            snapshot.Resolved.Catalogs.Select(snapshot.Resolved.RowKey).Order(StringComparer.Ordinal),
            snapshot.NewKeys.Order(StringComparer.Ordinal));
    }

    /// <summary>Disposal marks the page's keys seen only when the page was on screen for three seconds, whatever the
    /// address: a copy replaced sooner was never looked at.</summary>
    [Theory]
    [InlineData("/settings/skills", 2999, false)]
    [InlineData("/", 2999, false)]
    [InlineData("/settings/skills", 3000, true)]
    [InlineData("/", 3000, true)]
    public async Task Disposed_MarksSeen_OnlyAfterThreeSecondsOnScreen(string address, int milliseconds, bool marked)
    {
        this.fixture.Host.Settings.SetSeen([]);
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.NewClockedContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        _ = ctx.Render<SkillsPanel>();

        this.fixture.Host.Clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        await ctx.DisposeComponentsAsync();

        Assert.Equal(marked, (this.fixture.Host.Settings.Seen ?? []).Contains("skill:docx", StringComparer.Ordinal));
    }

    /// <summary>The restore of stored Tabs after the first render gives the Skills Tab a new id, so its page is remounted.
    /// The first copy was on screen for no time and sees nothing; the second one counts its own three seconds.</summary>
    [Fact]
    public async Task RestoringStoredTabs_RemountsThePanel_AndOnlyTheStayingCopySees()
    {
        this.fixture.Host.Settings.SetSeen([]);
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.NewClockedContext().WithTabs();
        ctx.Services.AddSingleton(new TabPageRoutes(typeof(SkillsPanelTests).Assembly));
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/settings/skills");
        TabService tabs = ctx.Services.GetRequiredService<TabService>();
        _ = tabs.Open("/settings/skills");
        IRenderedComponent<TabHost> cut = ctx.Render<TabHost>();
        SkillsPanel first = cut.FindComponent<SkillsPanel>().Instance;
        TabService stored = new();
        _ = stored.Open("/scheduled");
        stored.KeepByKey("scheduled");
        _ = stored.Open("/settings/skills");

        await cut.InvokeAsync(() =>
        {
            Assert.True(tabs.Restore(stored.Export()));
            _ = tabs.Open(navigation.Uri);
        });

        Assert.NotSame(first, cut.FindComponent<SkillsPanel>().Instance);
        Assert.Empty(this.fixture.Host.Settings.Seen ?? []);

        this.fixture.Host.Clock.Advance(TimeSpan.FromSeconds(3));
        await cut.InvokeAsync(() => cut.Find(".tab-item:nth-of-type(1)").ClickAsync());

        Assert.Empty(cut.FindComponents<SkillsPanel>());
        Assert.Contains("skill:docx", this.fixture.Host.Settings.Seen ?? []); // contains-ok: membership; the set holds other keys
    }

    /// <summary>The prerendered copy of the page, which the server renders as static HTML and disposes before the Human sees
    /// anything, marks nothing seen however long it lived: it is never on screen. <see cref="HtmlRenderer"/> is the static
    /// renderer prerendering is built on.</summary>
    [Fact]
    public async Task PrerenderedCopy_Disposed_MarksNothingSeen()
    {
        this.fixture.Host.Settings.SetSeen([]);
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.NewClockedContext();

        await using (HtmlRenderer renderer = new(ctx.Services, NullLoggerFactory.Instance))
        {
            string html = await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<SkillsPanel>()).ToHtmlString());
            Assert.Contains("data-skill=\"docx\"", html, StringComparison.Ordinal); // contains-ok: the whole page's HTML; this shows the panel really rendered
            this.fixture.Host.Clock.Advance(TimeSpan.FromHours(1));
        }

        Assert.Empty(this.fixture.Host.Settings.Seen ?? []);
        Assert.Contains("skill:docx", this.fixture.Host.Registry.Current.NewKeys); // contains-ok: membership; the set holds other keys
    }

    /// <summary>A new catalog whose Skills are not downloaded has no row on Installed, so that tab counts nothing; Get
    /// more counts its repository.</summary>
    [Fact]
    public async Task CatalogNotDownloaded_IsCountedOnGetMoreOnly()
    {
        this.fixture.Host.Settings.SetSeen([]);
        this.fixture.Host.Source();
        this.fixture.Host.SkillsMd(this.fixture.Host.Catalog("extra", ["alpha"]));
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        Assert.NotEmpty(this.fixture.Host.Registry.Current.NewKeys);

        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();

        Assert.Empty(cut.FindAll(".skill-state-chip-new"));
        Assert.Null(Badge(cut, "Installed"));
        Assert.Equal("1", Badge(cut, "Get more"));
    }

    /// <summary>The section badge counts Broken rows plus SkillStore issues; with neither it is zero.</summary>
    [Fact]
    public async Task SectionBadge_CountsBrokenPlusStoreIssues()
    {
        await this.fixture.SeedAsync();
        Assert.Equal(0, SkillProblemCount.Of(this.fixture.Host.Registry, this.fixture.Host.Skills));

        string broken = Path.Combine(this.fixture.Host.Clone, "skills", "broken");
        Directory.CreateDirectory(broken);
        File.WriteAllText(Path.Combine(broken, "README.md"), "No SKILL.md.");
        string bad = this.fixture.Host.Catalog("bad", ["broken"], _ => broken);
        this.fixture.Host.SkillsMd(DocumentsRow, bad);
        await this.fixture.Host.ReadAsync();
        int broke = SkillProblemCount.Of(this.fixture.Host.Registry, this.fixture.Host.Skills);
        Assert.True(broke >= 1);

        string invalid = Path.Combine(this.fixture.Host.Settings.SkillsDir, "not-a-skill");
        Directory.CreateDirectory(invalid);
        File.WriteAllText(Path.Combine(invalid, "SKILL.md"), "No frontmatter here.");
        await Eventually.UntilAsync(
            () => this.fixture.Host.Skills.Issues.Count != 0,
            Xunit.TestContext.Current.CancellationToken,
            timeout: TestBudgets.Slow,
            interval: TimeSpan.FromMilliseconds(50));

        Assert.Equal(broke + this.fixture.Host.Skills.Issues.Count, SkillProblemCount.Of(this.fixture.Host.Registry, this.fixture.Host.Skills));
        Assert.NotEmpty(this.fixture.Host.Skills.Issues);
    }

    /// <summary>The label of the tab shown.</summary>
    private static string ActiveTab(IRenderedComponent<SkillsPanel> cut) => cut.Find(".skills-tabs .mud-tab-active").TextContent.Trim();

    /// <summary>The tab with a label, with or without a count after it.</summary>
    private static IElement TabNamed(IRenderedComponent<SkillsPanel> cut, string label) =>
        cut.FindAll(".skills-tabs .mud-tab").Single(tab => tab.TextContent.Trim().StartsWith(label, StringComparison.Ordinal));

    /// <summary>The count on a tab's label, or null when it has none.</summary>
    private static string? Badge(IRenderedComponent<SkillsPanel> cut, string label) =>
        TabNamed(cut, label).QuerySelector(".mud-badge")?.TextContent.Trim();

    /// <summary>Clicks a tab.</summary>
    private static async Task ShowAsync(IRenderedComponent<SkillsPanel> cut, string label)
    {
        await cut.InvokeAsync(() => TabNamed(cut, label).ClickAsync());
    }

    /// <summary>A context whose panel reads the registry's fake clock, which each test advances itself.</summary>
    private MudBunitContext NewClockedContext()
    {
        MudBunitContext ctx = this.fixture.NewContext();
        ctx.Services.AddSingleton<TimeProvider>(this.fixture.Host.Clock);
        return ctx;
    }

    /// <summary>Stands in for the Settings page, which needs the whole app.</summary>
    [Route("/settings/skills")]
    private sealed class SettingsStubPage : ComponentBase
    {
        /// <inheritdoc/>
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<SkillsPanel>(0);
            builder.CloseComponent();
        }
    }

    /// <summary>How many handlers an event's backing field holds.</summary>
    private static int Subscribers(object owner, string eventName)
    {
        FieldInfo field = owner.GetType().GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"{owner.GetType().Name}.{eventName} has no backing field.");
        return (field.GetValue(owner) as Delegate)?.GetInvocationList().Length ?? 0;
    }
}
