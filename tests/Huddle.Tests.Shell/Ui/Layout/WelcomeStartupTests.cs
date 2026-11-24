using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.App.Components.Layout;
using Agency.Huddle.App.Components.Shared;
using Agency.Huddle.App.Profile;
using Agency.Huddle.App.Tabs;
using Agency.Huddle.App.WelcomePrefs;

namespace Agency.Huddle.Tests.Ui.Layout;

/// <summary>Pins the Welcome page's startup rule in <see cref="TabPersistence"/>: it opens once when the preference is on, with or without a saved profile, is kept, and takes focus only for the root address or a first run.</summary>
public sealed class WelcomeStartupTests
{
    private static MudBunitContext NewContext(TempDataDir dataDir, bool profileSaved, bool showOnStartup, out TabService tabs)
    {
        MudBunitContext ctx = new();
        tabs = new TabService();
        WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);
        if (!showOnStartup)
        {
            store.SaveShowOnStartup(false);
        }

        ctx.Services.AddSingleton(tabs);
        // A factory, so the container owns the store and disposes it (and its file watcher) with the context.
        ctx.Services.AddSingleton<WelcomeStore>(_ => store);
        ctx.Services.AddSingleton<IHumanIdentity>(new FakeHuman(profileSaved));
        ctx.Module(JsModule.Storage).Setup<string?>("get", "huddle:tabs").SetResult(null);
        ctx.Module(JsModule.Storage).SetupVoid("set", _ => true).SetVoidResult();
        return ctx;
    }

    /// <summary>With the preference on and a saved profile, the first render opens the Welcome Tab, makes it active and navigates to it.</summary>
    [Fact]
    public async Task FirstRender_ShowOnStartupAndProfileSaved_OpensWelcome()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, profileSaved: true, showOnStartup: true, out TabService tabs);

        _ = ctx.Render<TabPersistence>();

        Assert.Equal("welcome", Assert.Single(tabs.Tabs).Key);
        Assert.Equal("welcome", tabs.Active?.Key);
        Assert.Equal("/welcome", new Uri(ctx.Services.GetRequiredService<NavigationManager>().Uri).AbsolutePath);
    }

    /// <summary>A later render of the layout does not open the Welcome Tab again after the Human closed it.</summary>
    [Fact]
    public async Task LaterRender_AfterTheTabWasClosed_DoesNotReopenWelcome()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, profileSaved: true, showOnStartup: true, out TabService tabs);
        IRenderedComponent<TabPersistence> cut = ctx.Render<TabPersistence>();
        tabs.Close(Assert.Single(tabs.Tabs).Id);

        cut.Render();

        Assert.Empty(tabs.Tabs);
    }

    /// <summary>With the preference unticked the Welcome Tab is not opened.</summary>
    [Fact]
    public async Task FirstRender_ShowOnStartupOff_DoesNotOpenWelcome()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, profileSaved: true, showOnStartup: false, out TabService tabs);

        _ = ctx.Render<TabPersistence>();

        Assert.Empty(tabs.Tabs);
    }

    /// <summary>On a first run (no saved profile) the Welcome Tab opens too: it is where the Human is shown how to set up, and MainLayout lets its address through the redirect to the Profile tab.</summary>
    [Fact]
    public async Task FirstRender_NoSavedProfile_OpensWelcome()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, profileSaved: false, showOnStartup: true, out TabService tabs);

        _ = ctx.Render<TabPersistence>();

        Assert.Equal("welcome", Assert.Single(tabs.Tabs).Key);
    }

    /// <summary>A first run with the switch unticked opens no Welcome Tab.</summary>
    [Fact]
    public async Task FirstRender_NoSavedProfile_ShowOnStartupOff_DoesNotOpenWelcome()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, profileSaved: false, showOnStartup: false, out TabService tabs);

        _ = ctx.Render<TabPersistence>();

        Assert.Empty(tabs.Tabs);
    }

    /// <summary>A Welcome Tab restored from storage is not opened a second time.</summary>
    [Fact]
    public async Task FirstRender_WelcomeAlreadyRestored_OpensNoSecondTab()
    {
        using TempDataDir dataDir = new();
        TabService source = new();
        Tab welcome = source.Open("/welcome");
        source.Keep(welcome.Id);
        string stored = source.Export().ToJson();
        await using MudBunitContext ctx = NewContext(dataDir, profileSaved: true, showOnStartup: true, out TabService tabs);
        ctx.Module(JsModule.Storage).Setup<string?>("get", "huddle:tabs").SetResult(stored);

        _ = ctx.Render<TabPersistence>();

        // The arrival at "/" is the Tab that stays active: reopening Welcome would have made it active and navigated to it.
        _ = Assert.Single(tabs.Tabs, static tab => string.Equals(tab.Key, "welcome", StringComparison.Ordinal));
        Assert.Equal("chat", tabs.Active?.Key);
        Assert.Equal("/", new Uri(ctx.Services.GetRequiredService<NavigationManager>().Uri).AbsolutePath);
    }

    /// <summary>The Welcome Tab is kept, so opening another page, as a click on a card does, leaves it open.</summary>
    [Fact]
    public async Task WelcomeTab_IsKept_SoANavigationDoesNotReplaceIt()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, profileSaved: true, showOnStartup: true, out TabService tabs);
        _ = ctx.Render<TabPersistence>();

        _ = tabs.Open("/rooms/abc");

        Assert.Equal(["welcome", "room:abc"], tabs.Tabs.Select(static tab => tab.Key));
        Assert.False(tabs.Tabs[0].IsPreview);
    }

    /// <summary>A link to a Room opens the Room first; Welcome opens beside it, does not take focus and does not replace the Room's Tab.</summary>
    [Fact]
    public async Task Arrival_AtARoom_KeepsTheRoomTabAndItsFocus()
    {
        using TempDataDir dataDir = new();
        await using MudBunitContext ctx = NewContext(dataDir, profileSaved: true, showOnStartup: true, out TabService tabs);
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/rooms/abc");
        _ = tabs.Open(navigation.Uri);

        _ = ctx.Render<TabPersistence>();

        Assert.Equal(["room:abc", "welcome"], tabs.Tabs.Select(static tab => tab.Key));
        Assert.Equal("room:abc", tabs.Active?.Key);
        Assert.Equal("/rooms/abc", new Uri(navigation.Uri).AbsolutePath);
        Assert.All(tabs.Tabs, static tab => Assert.False(tab.IsPreview));
    }

    private sealed class FakeHuman(bool saved) : IHumanIdentity
    {
        public string Name => "Human";

        public HumanProfile Current => new(this.Name, null, null, null);

        public bool IsSaved => saved;

        public event Action? ProfileChanged
        {
            add { /* Never raised. */ }
            remove { /* Nothing was stored by add. */ }
        }

        public bool Matches(string? nameOrAlias) => string.Equals(nameOrAlias, this.Name, StringComparison.OrdinalIgnoreCase);
    }
}
