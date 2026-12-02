using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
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

/// <summary>
/// Renders <see cref="WelcomePage"/>, the checklist: the groups and items come in their order (the assistant item only where it is
/// offered), each item opens its place whether ticked or not, a tick saves at once and shows the done line in the same place, the
/// startup switch and a tick never lose each other, and the page repaints when the store changes.
/// </summary>
public sealed class WelcomePageTests
{
    private const string Prompt = ".welcome-onboarding-prompt";
    private const string TeamText = "Pick a Team type and hire the Agents who will do the work with you.";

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

    private static string[] ItemTitles(IRenderedComponent<WelcomePage> cut) =>
        [.. cut.FindAll(".welcome-item .welcome-item-title").Select(static heading => heading.TextContent.Trim())];

    /// <summary>The five fixed items and the address each opens, path and query.</summary>
    public static TheoryData<string, string> Places => new()
    {
        { "profile", "/settings/profile" },
        { "team", "/teams/build" },
        { "chat", "/" },
        { "guide", LibraryLinkQuery.BuildPageUri("user-guide", "Huddle.UserGuide.md") },
        { "features", LibraryLinkQuery.BuildPageUri("user-guide", "FeaturesSummary/Features-&-Capabilities.md") },
    };

    /// <summary>The three tickable fixed items and the address each opens, path and query.</summary>
    public static TheoryData<string, string> TickablePlaces => new()
    {
        { "profile", "/settings/profile" },
        { "team", "/teams/build" },
        { "chat", "/" },
    };

    /// <summary>The checkbox component of the item at <paramref name="position"/> in the page, so a test can tell a kept checkbox from a re-created one (bUnit re-parses the markup on every render, so a DOM node says nothing).</summary>
    private static MudCheckBox<bool> CheckBoxAt(IRenderedComponent<WelcomePage> cut, int position) =>
        cut.FindComponents<MudCheckBox<bool>>()[position].Instance;

    private static IRenderedComponent<WelcomePage> RenderOn(MudBunitContext ctx, HostPlatform platform) =>
        ctx.Render<WelcomePage>(parameters => parameters.Add(page => page.Platform, platform));

    private static string TickSelector(string id) => $".welcome-item-{id} input[type=checkbox]";

    /// <summary>With <c>START.md</c> beside the application and a session on this computer, the assistant item shows the lead sentence, the prompt and the words.</summary>
    [Fact]
    public async Task AssistantItem_WithStartAndALoopbackSession_ShowsThePrompt()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: true);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        Assert.Equal("Copy and paste this into your AI assistant for guided quick onboarding.", cut.Find(".welcome-onboarding-lead").TextContent.Trim());
        string start = Path.GetFullPath(Path.Combine(dataDir.Path, "app", "onboarding", "START.md"));
        Assert.Equal($"Help me set up Agency.Huddle. Read \"{start}\" and follow it.", cut.Find(Prompt).TextContent.Split('\n')[0]);
        Assert.Equal(
            "Paste this into an AI assistant that can run commands on this computer, such as Claude Code, Claude Cowork, Codex or GitHub Copilot. Claude Sonnet at medium effort is plenty.",
            cut.Find(".welcome-onboarding-words").TextContent.Trim());
        Assert.DoesNotContain("cost", cut.Find(".welcome-assistant").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Huddle sends this nowhere. It goes to your clipboard only.", cut.Find(".welcome-onboarding-nowhere").TextContent.Trim());
    }

    /// <summary>Copy puts exactly the text shown in the block on the clipboard.</summary>
    [Fact]
    public async Task AssistantItem_Copy_PutsTheExactTextOnTheClipboard()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: true);
        using WelcomeStore owned = store;
        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();
        string shown = cut.Find(Prompt).TextContent;

        await cut.InvokeAsync(() => cut.Find(".welcome-onboarding-copy").ClickAsync());

        IReadOnlyList<JSRuntimeInvocation> copies = await ctx.InvocationsOnDispatcherAsync(JsModule.Clipboard, "copy");
        Assert.Equal(shown, Assert.Single(copies).Arguments[0]);
    }

    /// <summary>Without <c>START.md</c> there is no assistant item at all, and no remote-session notice either.</summary>
    [Fact]
    public async Task AssistantItem_WithoutStart_IsNotShown()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: false);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        Assert.Empty(cut.FindAll(".welcome-item-assistant"));
        Assert.Empty(cut.FindAll(".welcome-onboarding-remote"));
        Assert.Equal(["Set up your profile", "Hire your first Team", "Open a chat", "User guide", "What Huddle can do"], ItemTitles(cut));
    }

    /// <summary>A session that did not come in on this computer sees a line saying to open Huddle there, and no prompt; the item still has its tick.</summary>
    [Fact]
    public async Task AssistantItem_RemoteSession_ShowsTheNoticeOnly()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: true, loopback: false);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        Assert.Equal("Open Huddle on that computer to use guided onboarding.", cut.Find(".welcome-onboarding-remote").TextContent.Trim());
        Assert.Empty(cut.FindAll(Prompt));
        Assert.Empty(cut.FindAll(".welcome-onboarding-copy"));
        Assert.Single(cut.FindAll(TickSelector("assistant")));
    }

    /// <summary>The page reads the assistant first, then Get started (profile, Team, chat), Learn (guide, features) and Recent in DOM order: the assistant and Get started in the main stack, Learn and Recent in the side stack, both inside the columns grid.</summary>
    [Fact]
    public async Task Render_WithThePrompt_ShowsTheAssistantFirstThenTheGroupsInOrder()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: true);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = RenderOn(ctx, HostPlatform.Windows);

        Assert.Equal(
            ["Set up with your AI assistant", "Set up your profile", "Hire your first Team", "Open a chat", "User guide", "What Huddle can do", "Open Agency Huddle again", "Stopping Huddle"],
            ItemTitles(cut));
        Assert.Equal(["Get started", "Learn", "Open it again", "Recent"], cut.FindAll("h2.group-label").Select(static heading => heading.TextContent.Trim()));
        Assert.Equal("Welcome", cut.Find("h1").TextContent.Trim());
        Assert.Equal("Start here. Tick anything you don't need to worry about anymore.", cut.Find(".page-header-subtitle").TextContent.Trim());
    }

    /// <summary>The columns grid holds two stacks in DOM order, main then side; main is the assistant panel then Get started, side is Learn then Recent, so Learn can sit beside the assistant.</summary>
    [Fact]
    public async Task Render_HoldsTwoStacks_MainThenSide()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: true);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = RenderOn(ctx, HostPlatform.Windows);

        Assert.Equal(["welcome-main", "welcome-side"], cut.Find(".welcome-columns").Children.Select(static child => child.ClassName));
        Assert.Equal(["welcome-assistant", "welcome-group welcome-start"], cut.Find(".welcome-main").Children.Select(static child => child.ClassName));
        Assert.Equal(["welcome-group welcome-learn", "welcome-group welcome-open-again", "welcome-group welcome-recent-group"], cut.Find(".welcome-side").Children.Select(static child => child.ClassName));
        Assert.Equal("welcome-columns", cut.Find(".welcome-body").FirstElementChild?.ClassName);
    }

    /// <summary>Learn has no checkbox and no tick wrapper while each of the four tickable items has one; its rows are plain, never done.</summary>
    [Fact]
    public async Task Learn_HasNoCheckbox_WhileTheOtherItemsHaveOne()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: true);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        Assert.Empty(cut.FindAll(".welcome-learn input[type=checkbox]"));
        Assert.Empty(cut.FindAll(".welcome-learn .welcome-item-check"));
        Assert.Equal(4, cut.FindAll(".welcome-columns input[type=checkbox]").Count);
        Assert.Equal(
            ["welcome-item welcome-item-guide welcome-item-plain", "welcome-item welcome-item-features welcome-item-plain"],
            cut.FindAll(".welcome-learn .welcome-item").Select(static row => row.ClassName));
    }

    /// <summary>Without the assistant item there are three checkboxes, none of them in Learn.</summary>
    [Fact]
    public async Task Learn_WithoutTheAssistant_StillHasNoCheckbox()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: false);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        Assert.Empty(cut.FindAll(".welcome-learn input[type=checkbox]"));
        Assert.Equal(3, cut.FindAll(".welcome-columns input[type=checkbox]").Count);
    }

    /// <summary>An old <c>welcome.json</c> that lists "guide" and "features" as done still loads, and the rows stay open with their text and button.</summary>
    [Fact]
    public async Task Learn_WithOldGuideAndFeaturesTicksInTheFile_StaysOpen()
    {
        using TempDataDir dataDir = new();
        File.WriteAllText(Path.Combine(dataDir.Path, "welcome.json"), "{ \"showOnStartup\": true, \"done\": [\"guide\", \"features\"] }");
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();
        ctx.Services.GetRequiredService<BunitNavigationManager>().NavigateTo("/welcome");

        Assert.Equal("welcome-item welcome-item-guide welcome-item-plain", cut.Find(".welcome-item-guide").ClassName);
        Assert.Equal(
            "Read how Agency.Huddle works, from your first chat to Teams, Tasks and the Library.",
            cut.Find(".welcome-item-guide .welcome-item-text").TextContent.Trim());
        cut.Find(".welcome-item-guide .welcome-item-action button").Click();
        Assert.Equal(
            LibraryLinkQuery.BuildPageUri("user-guide", "Huddle.UserGuide.md"),
            new Uri(ctx.Services.GetRequiredService<BunitNavigationManager>().Uri).PathAndQuery);
        Assert.NotEmpty(cut.FindAll(".welcome-item-features .welcome-item-text"));
    }

    /// <summary>The startup switch is on by default, and the footer links to the Appearance tab of Settings.</summary>
    [Fact]
    public async Task Render_ShowsTheSwitchOn_AndTheAppearanceLink()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        Assert.Equal("checked", cut.Find(".welcome-footer .welcome-startup-switch input").GetAttribute("checked") is null ? "unchecked" : "checked");
        AngleSharp.Dom.IElement link = cut.Find(".welcome-footer a");
        Assert.Equal("Appearance settings", link.TextContent.Trim());
        Assert.Equal("/settings/appearance", link.GetAttribute("href"));
        Assert.DoesNotContain("Pick a light and a dark theme", cut.Markup, StringComparison.Ordinal);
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

    /// <summary>The five fixed items open their place: the guide and the features (plain rows) in the Library, the rest in the app.</summary>
    /// <param name="id">The item's id.</param>
    /// <param name="expected">The address it opens, path and query.</param>
    [Theory]
    [MemberData(nameof(Places))]
    public async Task Items_NotDone_OpenTheirPlace(string id, string expected)
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _);
        using WelcomeStore owned = store;
        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();
        ctx.Services.GetRequiredService<BunitNavigationManager>().NavigateTo("/welcome");

        cut.Find($".welcome-item-{id} .welcome-item-action button").Click();

        Assert.Equal(expected, new Uri(ctx.Services.GetRequiredService<BunitNavigationManager>().Uri).PathAndQuery);
    }

    /// <summary>A ticked item still has its button, and the button still opens the same place.</summary>
    /// <param name="id">The item's id.</param>
    /// <param name="expected">The address it opens, path and query.</param>
    [Theory]
    [MemberData(nameof(TickablePlaces))]
    public async Task Items_Done_StillOpenTheirPlace(string id, string expected)
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _);
        using WelcomeStore owned = store;
        store.SaveDone(id, true);
        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();
        ctx.Services.GetRequiredService<BunitNavigationManager>().NavigateTo("/welcome");
        Assert.Equal($"welcome-item welcome-item-{id} welcome-item-done", cut.Find($".welcome-item-{id}").ClassName);

        cut.Find($".welcome-item-{id} .welcome-item-action button").Click();

        Assert.Equal(expected, new Uri(ctx.Services.GetRequiredService<BunitNavigationManager>().Uri).PathAndQuery);
    }

    /// <summary>Ticking an item saves it at once and shows its done line in the same place: the same row, the title only, a quiet button, and the same checkbox.</summary>
    [Fact]
    public async Task Tick_SavesAtOnce_AndShowsTheDoneLineInTheSamePlace()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _);
        using WelcomeStore owned = store;
        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();
        string[] before = ItemTitles(cut);
        AngleSharp.Dom.IElement checkbox = cut.Find(TickSelector("team"));
        MudCheckBox<bool> keptCheckbox = CheckBoxAt(cut, 1);
        Assert.Equal(TeamText, cut.Find(".welcome-item-team .welcome-item-text").TextContent.Trim());

        checkbox.Change(true);

        Assert.True(store.IsDone(WelcomeItemIds.Team));
        Assert.Equal(before, ItemTitles(cut));
        Assert.Equal("welcome-item welcome-item-team welcome-item-done", cut.Find(".welcome-item-team").ClassName);
        Assert.Empty(cut.FindAll(".welcome-item-team .welcome-item-text"));
        Assert.Equal("Build a Team", cut.Find(".welcome-item-team .welcome-item-action button").TextContent.Trim());
        Assert.Same(keptCheckbox, CheckBoxAt(cut, 1));
        Assert.NotNull(cut.Find(TickSelector("team")).GetAttribute("checked"));
    }

    /// <summary>Unticking a done item restores its description and saves the removal.</summary>
    [Fact]
    public async Task Untick_RestoresTheItem()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _);
        using WelcomeStore owned = store;
        store.SaveDone(WelcomeItemIds.Team, true);
        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();
        Assert.Empty(cut.FindAll(".welcome-item-team .welcome-item-text"));

        cut.Find(TickSelector("team")).Change(false);

        Assert.False(store.IsDone(WelcomeItemIds.Team));
        Assert.Equal("welcome-item welcome-item-team", cut.Find(".welcome-item-team").ClassName);
        Assert.Equal(TeamText, cut.Find(".welcome-item-team .welcome-item-text").TextContent.Trim());
    }

    /// <summary>A done assistant item is its title line only: no prompt, no Copy prompt, no small print; ticking it again brings them back.</summary>
    [Fact]
    public async Task AssistantItem_Done_HidesThePromptAndCopy()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: true);
        using WelcomeStore owned = store;
        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        cut.Find(TickSelector("assistant")).Change(true);

        Assert.True(store.IsDone(WelcomeItemIds.Assistant));
        Assert.Empty(cut.FindAll(Prompt));
        Assert.Empty(cut.FindAll(".welcome-onboarding-copy"));
        Assert.Empty(cut.FindAll(".welcome-onboarding-lead"));
        Assert.Empty(cut.FindAll(".welcome-onboarding-nowhere"));
        Assert.Empty(cut.FindAll(".welcome-item-assistant button"));
        Assert.Equal("Set up with your AI assistant", cut.Find(".welcome-assistant h2.welcome-item-title").TextContent.Trim());
        Assert.Empty(cut.FindAll(".welcome-assistant h3"));

        cut.Find(TickSelector("assistant")).Change(false);

        Assert.Single(cut.FindAll(Prompt));
        Assert.Single(cut.FindAll(".welcome-onboarding-copy"));
    }

    /// <summary>A tick saved through the store, as a hand edit or another window would, repaints the page.</summary>
    [Fact]
    public async Task StoreSave_RepaintsThePage()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _);
        using WelcomeStore owned = store;
        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();
        Assert.Equal("welcome-item welcome-item-chat", cut.Find(".welcome-item-chat").ClassName);

        await cut.InvokeAsync(() => store.SaveDone(WelcomeItemIds.Chat, true));

        cut.WaitForAssertion(() => Assert.Equal("welcome-item welcome-item-chat welcome-item-done", cut.Find(".welcome-item-chat").ClassName));
    }

    /// <summary>Items under a group heading are h3 by default, and the assistant item (no group heading above it) is an h2, so the outline has no gap.</summary>
    [Fact]
    public async Task ItemTitles_AreH3InGroups_AndH2ForTheAssistant()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: true);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = RenderOn(ctx, HostPlatform.Windows);

        Assert.Equal(7, cut.FindAll(".welcome-group .welcome-item h3.welcome-item-title").Count);
        Assert.Empty(cut.FindAll(".welcome-group .welcome-item h2"));
        Assert.Single(cut.FindAll(".welcome-assistant > .welcome-item-assistant h2.welcome-item-title"));
    }

    /// <summary>Without the assistant item the columns come first inside the page body, and there is no assistant panel.</summary>
    [Fact]
    public async Task Render_WithoutTheAssistant_ColumnsComeFirst()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: false);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        Assert.Empty(cut.FindAll(".welcome-assistant"));
        Assert.Equal("welcome-columns", cut.Find(".welcome-body").FirstElementChild?.ClassName);
        Assert.Equal("welcome-group welcome-start", cut.Find(".welcome-main").FirstElementChild?.ClassName);
    }

    /// <summary>The checkbox's accessible name is on the <c>input</c> itself: the item's title, then what the tick means.</summary>
    [Fact]
    public async Task Checkbox_NamesItsItem_OnTheInput()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        Assert.Equal("Open a chat: I don't need to worry about this anymore", cut.Find(TickSelector("chat")).GetAttribute("aria-label"));
        Assert.Equal("I don't need to worry about this anymore", cut.Find(".welcome-item-chat .welcome-item-check").GetAttribute("title"));
    }

    /// <summary>Flipping the switch keeps the ticks, and a tick keeps the switch, through the page.</summary>
    [Fact]
    public async Task SwitchAndTicks_KeepEachOther()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _);
        using WelcomeStore owned = store;
        IRenderedComponent<WelcomePage> cut = ctx.Render<WelcomePage>();

        cut.Find(TickSelector("profile")).Change(true);
        cut.Find(".welcome-startup-switch input").Change(false);
        cut.Find(TickSelector("team")).Change(true);

        Assert.False(store.ShowOnStartup);
        Assert.True(store.IsDone(WelcomeItemIds.Profile));
        Assert.True(store.IsDone(WelcomeItemIds.Team));
        using WelcomeStore reloaded = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);
        Assert.False(reloaded.ShowOnStartup);
        Assert.True(reloaded.IsDone(WelcomeItemIds.Profile));
    }

    /// <summary>With the installer bundled, the group "Open it again" sits between Learn and Recent as two plain items, with no tick.</summary>
    [Fact]
    public async Task OpenItAgain_WithTheInstallerBundled_IsShownBetweenLearnAndRecentWithoutTicks()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: true);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = RenderOn(ctx, HostPlatform.Windows);

        Assert.Equal(["Learn", "Open it again", "Recent"], cut.FindAll(".welcome-side h2.group-label").Select(static heading => heading.TextContent.Trim()));
        Assert.Equal(
            ["welcome-item welcome-item-open-again welcome-item-plain", "welcome-item welcome-item-stop welcome-item-plain"],
            cut.FindAll(".welcome-open-again .welcome-item").Select(static row => row.ClassName));
        Assert.Empty(cut.FindAll(".welcome-open-again input[type=checkbox]"));
    }

    /// <summary>A copy run from source (no <c>START.md</c>) shows no "Open it again" group, whatever the system.</summary>
    [Fact]
    public async Task OpenItAgain_WithoutTheInstaller_IsHidden()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: false);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = RenderOn(ctx, HostPlatform.Windows);

        Assert.Empty(cut.FindAll(".welcome-open-again"));
        Assert.DoesNotContain("Open it again", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>A remote session still sees the group, since it names the computer Huddle runs on.</summary>
    [Fact]
    public async Task OpenItAgain_RemoteSession_IsStillShown()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: true, loopback: false);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = RenderOn(ctx, HostPlatform.MacOS);

        Assert.Single(cut.FindAll(".welcome-open-again"));
        Assert.Single(cut.FindAll(".welcome-open-line"));
    }

    /// <summary>Windows names the Start menu and the Desktop icon, macOS the Applications folder and Spotlight, and any other system has no opening line at all; the stop line is the same on all three.</summary>
    /// <param name="platform">The system of the computer Huddle runs on.</param>
    /// <param name="expectedStart">The start of the opening line, or null when there is none.</param>
    [Theory]
    [InlineData(HostPlatform.Windows, "To open Agency Huddle again, choose Agency Huddle in the Start menu, or use the icon on your Desktop if you made one. No Desktop icon? In a PowerShell window, run: huddle shortcut")]
    [InlineData(HostPlatform.MacOS, "To open Agency Huddle again, open Agency Huddle from your Applications folder, or find it with Spotlight. Want an icon on your Desktop? In Terminal, run: huddle shortcut")]
    [InlineData(HostPlatform.Other, null)]
    public async Task OpenItAgain_ByPlatform_ShowsThatSystemsText(HostPlatform platform, string? expectedStart)
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, out WelcomeStore store, out _, withStart: true);
        using WelcomeStore owned = store;

        IRenderedComponent<WelcomePage> cut = RenderOn(ctx, platform);

        if (expectedStart is null)
        {
            Assert.Empty(cut.FindAll(".welcome-open-line"));
        }
        else
        {
            Assert.Equal(expectedStart, cut.Find(".welcome-open-line").TextContent.Trim());
            Assert.Equal("huddle shortcut", cut.Find(".welcome-open-line code").TextContent);
        }

        Assert.Equal(
            "Closing this browser tab does not stop Huddle. To stop it, run: huddle stop. Bookmark this page: it works whenever Huddle is running.",
            cut.Find(".welcome-stop-line").TextContent.Trim());
        Assert.Equal("huddle stop", cut.Find(".welcome-stop-line code").TextContent);
    }

    /// <summary>The detected system is one of the three, and matches this machine's own.</summary>
    [Fact]
    public void Detect_MatchesTheMachine()
    {
        HostPlatform detected = OpenAgainGuide.Detect();

        Assert.Equal(OperatingSystem.IsWindows(), detected == HostPlatform.Windows);
        Assert.Equal(OperatingSystem.IsMacOS(), detected == HostPlatform.MacOS);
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
