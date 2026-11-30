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

/// <summary>Pins <see cref="SkillsPanel"/> (Skill Packs spec §6.9.1, §6.9.2): its two sections and no tab strip, repainting on a
/// snapshot raised off the UI thread, unsubscribing, the New count, and the section badge's count.</summary>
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

    /// <summary>The page holds Your Skills then Get more, under one intro, with no tabs.</summary>
    [Fact]
    public async Task Page_HoldsBothSections_UnderOneIntro_WithNoTabs()
    {
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();

        Assert.Equal(["Your Skills", "Get more"], cut.FindAll("h3").Select(static heading => heading.TextContent.Trim()));
        Assert.Empty(cut.FindAll(".mud-tabs, .mud-tab"));
        Assert.Single(cut.FindAll(".settings-intro"));
        Assert.NotEmpty(cut.FindAll(".skills-grid"));
        Assert.NotEmpty(cut.FindAll(".recommended-add-link"));
        Assert.NotEmpty(cut.FindAll(".recommended-catalog[data-catalog='extra']"));
    }

    /// <summary>Go to Get more stands above the intro, so it shows without scrolling on a phone, where the section menu takes
    /// most of the first screen. It scrolls that section to the top and puts focus in Add another, however the page was
    /// opened. It is a button, so Enter and Space work, and it changes no address.</summary>
    [Theory]
    [InlineData("/settings/skills")]
    [InlineData("/settings/skills?view=skills")]
    public async Task JumpToGetMore_ScrollsToTheSection_AndFocusesAddAnother(string address)
    {
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();
        ctx.Module(JsModule.Scroll).Setup<bool>("intoView", static _ => true).SetResult(true);
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(address);
        string before = navigation.Uri;
        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();
        IElement jump = cut.Find("button.skills-jump-get-more");
        Assert.Equal("Go to Get more", jump.TextContent.Trim());
        IElement first = cut.FindAll("button.skills-jump-get-more, .settings-intro")[0];
        Assert.Equal("BUTTON", first.TagName);

        await cut.InvokeAsync(() => cut.Find(".skills-jump-get-more").ClickAsync());

        JSRuntimeInvocation call = Assert.Single(ctx.Module(JsModule.Scroll).Invocations["intoView"]);
        string id = Assert.IsType<string>(call.Arguments[0]);
        object options = Assert.IsAssignableFrom<object>(call.Arguments[1]);
        Assert.Equal("start", options.GetType().GetProperty("block")?.GetValue(options));
        string focus = Assert.IsType<string>(options.GetType().GetProperty("focus")?.GetValue(options));
        IElement section = cut.Find($"#{id}");
        Assert.Equal("Get more", section.QuerySelector("h3")?.TextContent.Trim());
        IElement field = Assert.IsAssignableFrom<IElement>(section.QuerySelector(focus));
        Assert.NotNull(field.Closest(".recommended-add-link"));
        Assert.Equal(before, navigation.Uri);
    }

    /// <summary>A snapshot published on a thread-pool thread repaints the grid.</summary>
    [Fact]
    public async Task RegistryChanged_OffTheUiThread_Repaints()
    {
        await this.fixture.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/settings/skills?view=skills");
        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();
        Assert.Empty(cut.FindAll("[data-skill='late']"));

        string catalog = this.fixture.Host.Catalog("late", ["late"], name => this.fixture.Host.CloneSkill(name));
        this.fixture.Host.SkillsMd(DocumentsRow, catalog);
        await Task.Run(this.fixture.Host.ReadAsync, Xunit.TestContext.Current.CancellationToken);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-skill='late']")));
    }

    /// <summary>Get more repaints too, so a catalog that arrives appears without a reload.</summary>
    [Fact]
    public async Task RegistryChanged_RepaintsGetMore()
    {
        await this.fixture.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();
        Assert.Empty(cut.FindAll(".recommended-catalog[data-catalog='late']"));

        string catalog = this.fixture.Host.Catalog("late", ["late"]);
        this.fixture.Host.SkillsMd(DocumentsRow, catalog);
        await Task.Run(this.fixture.Host.ReadAsync, Xunit.TestContext.Current.CancellationToken);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".recommended-catalog[data-catalog='late']")));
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

    /// <summary>A New Skill row is counted at the top of the page, and leaving the page marks every New key seen.</summary>
    [Fact]
    public async Task NewSkill_IsCounted_AndSeenOnLeaving()
    {
        this.fixture.Host.Settings.SetSeen([]);
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.NewClockedContext();

        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();

        Assert.Equal("1 new", cut.Find(".skills-panel-new").TextContent.Trim());
        Assert.NotNull(cut.Find("tr:has([data-skill='docx'])").QuerySelector(".skill-state-chip-new"));
        Assert.Contains("skill:docx", this.fixture.Host.Registry.Current.NewKeys); // contains-ok: membership; the set holds other keys

        this.fixture.Host.Clock.Advance(TimeSpan.FromSeconds(3));
        await ctx.DisposeComponentsAsync();

        cut.WaitForAssertion(() => Assert.Empty(this.fixture.Host.Registry.Current.NewKeys));
        Assert.Contains("skill:docx", this.fixture.Host.Settings.Seen ?? []); // contains-ok: membership; the set holds other keys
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
            Assert.Contains("skills-panel-new", html, StringComparison.Ordinal); // contains-ok: the whole page's HTML; this shows the panel really rendered
            this.fixture.Host.Clock.Advance(TimeSpan.FromHours(1));
        }

        Assert.Empty(this.fixture.Host.Settings.Seen ?? []);
        Assert.Contains("skill:docx", this.fixture.Host.Registry.Current.NewKeys); // contains-ok: membership; the set holds other keys
    }

    /// <summary>A new catalog whose Skills are not downloaded has no row marked New, so the page counts nothing.</summary>
    [Fact]
    public async Task CatalogNotDownloaded_ShowsNoNewCount()
    {
        this.fixture.Host.Settings.SetSeen([]);
        this.fixture.Host.Source();
        this.fixture.Host.SkillsMd(this.fixture.Host.Catalog("extra", ["alpha"]));
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        Assert.NotEmpty(this.fixture.Host.Registry.Current.NewKeys);

        IRenderedComponent<SkillsPanel> cut = ctx.Render<SkillsPanel>();

        Assert.Empty(cut.FindAll(".skill-state-chip-new"));
        Assert.Empty(cut.FindAll(".skills-panel-new"));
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
