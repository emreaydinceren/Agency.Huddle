using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.App.Components.Pages;
using Agency.Huddle.App.Components.Shared;
using Agency.Huddle.App.Gateway;
using Agency.Huddle.Tests.SkillPacks.Prompts;
using Agency.Huddle.Tests.WelcomePrefs;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Tabs;
using Agency.Huddle.App.WelcomePrefs;

namespace Agency.Huddle.Tests.Ui;

/// <summary>Renders <see cref="WelcomePage"/>: the startup switch saves at once, the four cards are there with the User guide first, and each card opens its place.</summary>
public sealed class WelcomePageTests
{
    private static MudBunitContext NewContext(TempDataDir dataDir, out WelcomeStore store, out TabService tabs, bool withStart = false, bool loopback = true)
    {
        MudBunitContext ctx = new();
        store = new WelcomeStore(dataDir.Options(), NullLogger<WelcomeStore>.Instance);
        tabs = new TabService();
        string app = Path.Combine(dataDir.Path, "app");
        _ = Directory.CreateDirectory(Path.Combine(app, "onboarding"));
        if (withStart)
        {
            File.WriteAllText(Path.Combine(app, "onboarding", "START.md"), "# Start");
        }

        ctx.Services.AddSingleton(store);
        ctx.Services.AddSingleton(tabs);
        ctx.Services.AddSingleton(new OnboardingPrompt(new RecordingPromptSource(), dataDir.Options(), new StubServer("http://127.0.0.1:5123"), null, app));
        if (loopback)
        {
            ctx.SignInWithIngress(IngressKindText.Of(IngressKind.Loopback), "operator.read");
        }

        ctx.Module(JsModule.Clipboard).Setup<bool>("copy", _ => true).SetResult(true);
        return ctx;
    }

    /// <summary>With <c>START.md</c> beside the application and a session on this computer, the card shows the lead sentence, the prompt and the words.</summary>
    [Fact]
    public async Task OnboardingCard_WithStartAndALoopbackSession_ShowsThePrompt()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: true);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        Assert.Equal("Copy and paste this into your AI assistant for guided quick onboarding.", cut.Find(".welcome-onboarding-lead").TextContent.Trim());
        string start = Path.GetFullPath(Path.Combine(dataDir.Path, "app", "onboarding", "START.md"));
        Assert.Equal($"Help me set up Agency.Huddle. Read \"{start}\" and follow it.", cut.Find(".welcome-onboarding-prompt").TextContent.Split('\n')[0]);
        Assert.Equal(
            "Paste this into an AI assistant that can run commands on this computer, such as Claude Code, Claude Cowork, Codex or GitHub Copilot. Claude Sonnet at medium effort is plenty.",
            cut.Find(".welcome-onboarding-words").TextContent.Trim());
        string[] titles = [.. cut.FindAll(".welcome-onboarding, .welcome-card").Select(static card => card.QuerySelector("h2")?.TextContent.Trim() ?? string.Empty)];
        Assert.Equal("Set up with your AI assistant", titles[0]);
        Assert.Equal("User guide", titles[1]);
    }

    /// <summary>Copy puts exactly the text shown in the block on the clipboard.</summary>
    [Fact]
    public async Task OnboardingCard_Copy_PutsTheExactTextOnTheClipboard()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: true);
        using WelcomeStore owned = store;
        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();
        string shown = cut.Find(".welcome-onboarding-prompt").TextContent;

        await cut.InvokeAsync(() => cut.Find(".welcome-onboarding-copy").ClickAsync());

        IReadOnlyList<JSRuntimeInvocation> copies = await ctx.InvocationsOnDispatcherAsync(JsModule.Clipboard, "copy");
        Assert.Equal(shown, Assert.Single(copies).Arguments[0]);
    }

    /// <summary>Without <c>START.md</c> there is no onboarding card at all, and no remote-session notice either.</summary>
    [Fact]
    public async Task OnboardingCard_WithoutStart_IsNotShown()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: false);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        Assert.Empty(cut.FindAll(".welcome-onboarding"));
        Assert.Equal(5, cut.FindAll(".welcome-card").Count);
    }

    /// <summary>A session that did not come in on this computer sees a line saying to open Huddle there, and no prompt.</summary>
    [Fact]
    public async Task OnboardingCard_RemoteSession_ShowsTheNoticeOnly()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: true, loopback: false);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        Assert.Equal("Open Huddle on that computer to use guided onboarding.", cut.Find(".welcome-onboarding-remote").TextContent.Trim());
        Assert.Empty(cut.FindAll(".welcome-onboarding-prompt"));
        Assert.Empty(cut.FindAll(".welcome-onboarding-copy"));
    }

    /// <summary>The page shows the five cards, the User guide first, and the startup switch ticked by default.</summary>
    [Fact]
    public async Task Render_ShowsTheFiveCardsInOrder_AndTheSwitchOn()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        string[] titles = [.. cut.FindAll(".welcome-card h2").Select(static heading => heading.TextContent.Trim())];
        Assert.Equal(["User guide", "What Huddle can do", "Set up your profile", "Hire your first Team", "Open a chat"], titles);
        Assert.Equal("checked", cut.Find(".welcome-startup-switch input").GetAttribute("checked") is null ? "unchecked" : "checked");
    }

    /// <summary>Unticking the switch saves <c>showOnStartup: false</c> to the store at once.</summary>
    [Fact]
    public async Task Switch_Unticked_SavesToTheStore()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _);
        using WelcomeStore owned = store;
        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        cut.Find(".welcome-startup-switch input").Change(false);

        Assert.False(store.ShowOnStartup);
        Assert.True(File.Exists(Path.Combine(dataDir.Path, "welcome.json")));
    }

    /// <summary>The first card opens the bundled guide in the Library.</summary>
    [Fact]
    public async Task UserGuideCard_NavigatesToTheGuideInTheLibrary()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _);
        using WelcomeStore owned = store;
        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        cut.Find(".welcome-card-guide button").Click();

        BunitNavigationManager navigation = ctx.Services.GetRequiredService<BunitNavigationManager>();
        Assert.Equal(LibraryLinkQuery.BuildPageUri("user-guide", "Huddle.UserGuide.md"), new Uri(navigation.Uri).PathAndQuery);
    }

    /// <summary>The features card opens the bundled feature overview in the same Library root as the guide.</summary>
    [Fact]
    public async Task FeaturesCard_NavigatesToTheFeatureOverviewInTheLibrary()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _);
        using WelcomeStore owned = store;
        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        cut.Find(".welcome-card-features button").Click();

        BunitNavigationManager navigation = ctx.Services.GetRequiredService<BunitNavigationManager>();
        Assert.Equal(LibraryLinkQuery.BuildPageUri("user-guide", "FeaturesSummary/Features-&-Capabilities.md"), new Uri(navigation.Uri).PathAndQuery);
    }

    /// <summary>The other three cards open the profile, the Team builder and the root chat.</summary>
    /// <param name="selector">The card's hook class.</param>
    /// <param name="expected">The address it opens.</param>
    [Theory]
    [InlineData(".welcome-card-profile button", "/settings/profile")]
    [InlineData(".welcome-card-team button", "/teams/build")]
    [InlineData(".welcome-card-chat button", "/")]
    public async Task OtherCards_NavigateToTheirPlace(string selector, string expected)
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _);
        using WelcomeStore owned = store;
        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();
        ctx.Services.GetRequiredService<BunitNavigationManager>().NavigateTo("/welcome");

        cut.Find(selector).Click();

        Assert.Equal(expected, new Uri(ctx.Services.GetRequiredService<BunitNavigationManager>().Uri).AbsolutePath);
    }

    /// <summary>Recent lists the open Tabs other than Welcome itself.</summary>
    [Fact]
    public async Task Recent_ListsTheOpenTabs_NotWelcome()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out TabService tabs);
        using WelcomeStore owned = store;
        _ = tabs.Open("/welcome");
        _ = tabs.Open("/scheduled");

        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        Assert.Equal(["Scheduled"], cut.FindAll(".welcome-recent-tab").Select(static button => button.TextContent.Trim()));
    }
}
