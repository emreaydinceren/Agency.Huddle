using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Agency.Huddle.App.Components.Layout;
using Agency.Huddle.App.Sidebar;
using Agency.Huddle.App.Tabs;
using Agency.Huddle.Tests.Ui.Sidebar;
using Agency.Huddle.Tests.Factories;
using Agency.Huddle.App.Components.Shared;

namespace Agency.Huddle.Tests.Ui.Layout;

/// <summary>
/// Pins the Right sidebar (<c>S4</c>): the Top bar's toggle opens and closes it and, until the panel host lands, shows only its empty state.
/// </summary>
public sealed class RightSidebarTests
{
    private static IElement ToggleButton(IRenderedComponent<RightSidebarToggle> toggle) => toggle.Find("button.right-sidebar-toggle");

    /// <summary>With nothing remembered and no panel for the page, the sidebar stays closed rather than sitting open on its empty state; the viewer's own open is remembered (#702).</summary>
    [Fact]
    public async Task NothingRemembered_NoPanels_StaysClosed_AndRemembersTheViewersOpen()
    {
        await using MudBunitContext ctx = UiTestHost.Create(services => services.AddSingleton(new SidebarPanelCatalog([], TestOptions.Create()))).WithTabs().WithRoutes("/sidebar");
        ctx.RememberSidebarOpen(null);
        _ = ctx.Render<TabHost>();
        IRenderedComponent<RightSidebar> sidebar = ctx.Render<RightSidebar>();
        RightSidebarService service = ctx.Services.GetRequiredService<RightSidebarService>();

        Assert.False(service.IsOpen);
        await sidebar.InvokeAsync(service.Toggle);

        Assert.True(service.IsOpen);
        sidebar.WaitForAssertion(() => Assert.Contains(ctx.Module(JsModule.Storage).Invocations["set"], static call => call.Arguments is ["shell:rightSidebarOpen", "true"]));
        Assert.Equal("Open a Room or a Task to see its panels.", sidebar.Find(".empty-state-text").TextContent.Trim());
    }

    /// <summary>A sidebar the viewer left closed stays closed.</summary>
    [Fact]
    public async Task RememberedClosed_StaysClosed()
    {
        await using MudBunitContext ctx = UiTestHost.Create(services => services.AddSingleton(new SidebarPanelCatalog([], TestOptions.Create()))).WithTabs().WithRoutes("/sidebar");
        ctx.RememberSidebarOpen(false);
        _ = ctx.Render<TabHost>();
        _ = ctx.Render<RightSidebar>();

        Assert.False(ctx.Services.GetRequiredService<RightSidebarService>().IsOpen);
    }

    /// <summary>A sidebar the viewer left open opens again.</summary>
    [Fact]
    public async Task RememberedOpen_OpensAgain()
    {
        await using MudBunitContext ctx = UiTestHost.Create(services => services.AddSingleton(new SidebarPanelCatalog([], TestOptions.Create()))).WithTabs().WithRoutes("/sidebar");
        ctx.RememberSidebarOpen(true);
        _ = ctx.Render<TabHost>();
        IRenderedComponent<RightSidebar> sidebar = ctx.Render<RightSidebar>();

        sidebar.WaitForAssertion(() => Assert.True(ctx.Services.GetRequiredService<RightSidebarService>().IsOpen));
    }

    /// <summary>Below 960px a sidebar the viewer left open does not open by itself, so the page keeps its width (issues 782, 794); the Human opens it with the toggle.</summary>
    [Fact]
    public async Task RememberedOpen_InANarrowWindow_StaysClosed()
    {
        await using MudBunitContext ctx = UiTestHost.Create(services => services.AddSingleton(new SidebarPanelCatalog([], TestOptions.Create()))).WithTabs().WithRoutes("/sidebar");
        Bunit.JSRuntimeInvocationHandler<MudBlazor.Services.BrowserWindowSize> windowSize = ctx.JSInterop.Setup<MudBlazor.Services.BrowserWindowSize>("mudResizeListener.getBrowserWindowSize");
        ctx.RememberSidebarOpen(true);
        _ = ctx.Render<TabHost>();
        IRenderedComponent<RightSidebar> sidebar = ctx.Render<RightSidebar>();
        RightSidebarService service = ctx.Services.GetRequiredService<RightSidebarService>();

        // The sidebar asks the window's size first; answer it only once it asked, then let everything it queued run before asserting.
        sidebar.WaitForAssertion(() => Assert.Contains(ctx.JSInterop.Invocations, static call => call.Identifier == "mudResizeListener.getBrowserWindowSize"));
        windowSize.SetResult(new MudBlazor.Services.BrowserWindowSize { Width = 375, Height = 812 });
        await sidebar.InvokeAsync(static () => { });

        Assert.False(service.IsOpen);
        Assert.DoesNotContain(ctx.Module(JsModule.Storage).Invocations, static call => call.Identifier == BrowserStorage.GetFunction);
        await sidebar.InvokeAsync(service.Toggle);

        Assert.True(service.IsOpen);
    }

    /// <summary>Renders the Tabs and the sidebar in a window of the given width, answering the sidebar's size question once it asked.</summary>
    private static async Task<IRenderedComponent<RightSidebar>> RenderAtAsync(MudBunitContext ctx, int width)
    {
        Bunit.JSRuntimeInvocationHandler<MudBlazor.Services.BrowserWindowSize> windowSize = ctx.JSInterop.Setup<MudBlazor.Services.BrowserWindowSize>("mudResizeListener.getBrowserWindowSize");
        _ = ctx.Render<TabHost>();
        IRenderedComponent<RightSidebar> sidebar = ctx.Render<RightSidebar>();
        sidebar.WaitForAssertion(() => Assert.Contains(ctx.JSInterop.Invocations, static call => call.Identifier == "mudResizeListener.getBrowserWindowSize"));
        windowSize.SetResult(new MudBlazor.Services.BrowserWindowSize { Width = width, Height = 812 });
        await sidebar.InvokeAsync(static () => { });
        return sidebar;
    }

    /// <summary>A sidebar the viewer left open opens at 960px and wider, and at an unmeasured width, but starts closed below 960px (issue 794).</summary>
    [Theory]
    [InlineData(599, false)]
    [InlineData(600, false)]
    [InlineData(768, false)]
    [InlineData(959, false)]
    [InlineData(960, true)]
    [InlineData(1280, true)]
    [InlineData(0, true)]
    public async Task RememberedOpen_StartsOpenOnlyFrom960px(int width, bool expectOpen)
    {
        await using MudBunitContext ctx = UiTestHost.Create(services => services.AddSingleton(new SidebarPanelCatalog([], TestOptions.Create()))).WithTabs().WithRoutes("/sidebar");
        ctx.RememberSidebarOpen(true);
        IRenderedComponent<RightSidebar> sidebar = await RenderAtAsync(ctx, width);
        RightSidebarService service = ctx.Services.GetRequiredService<RightSidebarService>();

        if (expectOpen)
        {
            sidebar.WaitForAssertion(() => Assert.True(service.IsOpen));
        }
        else
        {
            Assert.False(service.IsOpen);
        }
    }

    /// <summary>With nothing remembered, a page with panels opens the sidebar by itself from 960px, and never below it (issue 794).</summary>
    [Theory]
    [InlineData(599, false)]
    [InlineData(600, false)]
    [InlineData(959, false)]
    [InlineData(960, true)]
    [InlineData(1280, true)]
    [InlineData(0, true)]
    public async Task NothingRemembered_PanelsApplyLater_OpensOnlyFrom960px(int width, bool expectOpen)
    {
        SidebarPanel panel = new("narrow-room", "Room panel", "icon", 10, static subject => subject is RoomSubject, typeof(ProbePanel));
        await using MudBunitContext ctx = UiTestHost.Create(services => services.AddSingleton(new SidebarPanelCatalog([panel], TestOptions.Create()))).WithTabs().WithRoutes("/sidebar");
        ctx.RememberSidebarOpen(null);
        IRenderedComponent<RightSidebar> sidebar = await RenderAtAsync(ctx, width);
        RightSidebarService service = ctx.Services.GetRequiredService<RightSidebarService>();
        string tabId = ctx.Services.GetRequiredService<TabService>().Active?.Id ?? string.Empty;

        await sidebar.InvokeAsync(() => service.Set(service.NewId(), tabId, new RoomSubject("r1")));

        if (expectOpen)
        {
            sidebar.WaitForAssertion(() => Assert.True(service.IsOpen));
        }
        else
        {
            Assert.False(service.IsOpen);
        }
    }

    /// <summary>A narrow start neither reads nor writes the remembered value; the toggle then opens it, and that open is remembered as at any width (issue 794).</summary>
    [Fact]
    public async Task NarrowStart_TouchesNoStorage_AndTheToggleOpens()
    {
        await using MudBunitContext ctx = UiTestHost.Create(services => services.AddSingleton(new SidebarPanelCatalog([], TestOptions.Create()))).WithTabs().WithRoutes("/sidebar");
        ctx.RememberSidebarOpen(true);
        IRenderedComponent<RightSidebar> sidebar = await RenderAtAsync(ctx, 768);
        RightSidebarService service = ctx.Services.GetRequiredService<RightSidebarService>();

        Assert.False(service.IsOpen);
        Assert.DoesNotContain(ctx.Module(JsModule.Storage).Invocations, static call => call.Identifier is BrowserStorage.GetFunction or "set");

        await sidebar.InvokeAsync(service.Toggle);

        Assert.True(service.IsOpen);
        sidebar.WaitForAssertion(() => Assert.Contains(ctx.Module(JsModule.Storage).Invocations["set"], static call => call.Arguments is ["shell:rightSidebarOpen", "true"]));
    }

    /// <summary>The sidebar starts closed; the toggle opens it and says so, then closes it again.</summary>
    [Fact]
    public async Task Toggle_OpensAndClosesTheSidebar()
    {
        await using MudBunitContext ctx = UiTestHost.Create(services => services.AddSingleton(new SidebarPanelCatalog([], TestOptions.Create()))).WithTabs().WithRoutes("/sidebar");
        _ = ctx.Render<TabHost>();
        IRenderedComponent<RightSidebar> sidebar = ctx.Render<RightSidebar>();
        IRenderedComponent<RightSidebarToggle> toggle = ctx.Render<RightSidebarToggle>();

        Assert.Equal("false", ToggleButton(toggle).GetAttribute("aria-pressed"));
        Assert.Equal("Show right sidebar", ToggleButton(toggle).GetAttribute("aria-label"));
        Assert.Empty(sidebar.FindAll(".right-sidebar-section"));

        await ToggleButton(toggle).ClickAsync(new());

        Assert.Equal("true", ToggleButton(toggle).GetAttribute("aria-pressed"));
        Assert.Equal("Hide right sidebar", ToggleButton(toggle).GetAttribute("aria-label"));
        Assert.Equal(RightSidebar.ElementId, ToggleButton(toggle).GetAttribute("aria-controls"));
        sidebar.WaitForAssertion(() => Assert.Contains("mud-drawer--open", sidebar.Find("#right-sidebar").ClassList));

        await ToggleButton(toggle).ClickAsync(new());

        Assert.Equal("false", ToggleButton(toggle).GetAttribute("aria-pressed"));
        sidebar.WaitForAssertion(() => Assert.Empty(sidebar.FindAll(".right-sidebar-section")));
    }

    /// <summary>A page that puts nothing in the sidebar gets the empty state, not the previous page's blocks.</summary>
    [Fact]
    public async Task OpenSidebar_OnAPageWithNoBlocks_ShowsTheEmptyState()
    {
        await using MudBunitContext ctx = UiTestHost.Create(services => services.AddSingleton(new SidebarPanelCatalog([], TestOptions.Create()))).WithTabs().WithRoutes("/sidebar");
        TabService tabs = ctx.Services.GetRequiredService<TabService>();
        _ = ctx.Render<TabHost>();
        IRenderedComponent<RightSidebar> sidebar = ctx.Render<RightSidebar>();
        await sidebar.InvokeAsync(ctx.Services.GetRequiredService<RightSidebarService>().Toggle);
        await sidebar.InvokeAsync(() => ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/settings"));

        sidebar.WaitForAssertion(() =>
        {
            Assert.Empty(sidebar.FindAll(".right-sidebar-section"));
            Assert.Equal("Nothing to show here", sidebar.Find("[role='status']").TextContent.Trim());
        });
        Assert.Equal("/settings", tabs.Active?.Url);
    }
}
