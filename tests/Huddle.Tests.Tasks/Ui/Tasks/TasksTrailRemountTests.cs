namespace Agency.Huddle.Tests.Ui.Tasks;

using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Agency.Huddle.App.Components.Layout;
using Agency.Huddle.App.Components.Shared;
using Agency.Huddle.App.Tabs;
using Agency.Huddle.App.Tasks.Views;
using Agency.Huddle.Tests.Acp.Tools;
using TasksPage = Agency.Huddle.App.Components.Pages.Tasks;

/// <summary>
/// Pins the Tasks page's breadcrumb trail across a remount. The page clears its trail when disposed and publishes it after render; a
/// keyed swap of the Tab's page must therefore dispose the old instance before the new one publishes, or the clear wins.
/// </summary>
public sealed class TasksTrailRemountTests
{
    private const string ViewUrl = "/tasks/platform-board";

    private const string NeighbourUrl = "/tasks/all-tasks";

    private static readonly TrailCrumb[] ViewTrail = [new("Tasks", "/tasks", "tasks"), new("Platform board", null, string.Empty)];

    /// <summary>Restoring the stored Tabs gives the Tab a new id, which remounts the page; the new instance's trail stays.</summary>
    [Fact]
    public async Task RestoringStoredTabs_RemountsThePage_AndKeepsItsTrail()
    {
        using TaskToolHarness harness = new();
        await using MudBunitContext ctx = CreateContext(harness);
        TabService tabs = ctx.Services.GetRequiredService<TabService>();
        TabService source = new();
        source.Keep(source.Open(NeighbourUrl).Id);
        Tab stored = source.Open(ViewUrl);
        JSRuntimeInvocationHandler<string?> read = ctx.Module(JsModule.Storage).Setup<string?>("get", "huddle:tabs");

        // MainLayout's order: TabPersistence, then TabHost.
        IRenderedComponent<ContainerFragment> cut = ctx.RenderWithPopovers(builder =>
        {
            builder.OpenComponent<TabPersistence>(0);
            builder.CloseComponent();
            builder.OpenComponent<TabHost>(1);
            builder.CloseComponent();
        });
        TasksPage first = cut.FindComponent<TasksPage>().Instance;
        Assert.Equal(ViewTrail, tabs.Trail(Assert.Single(tabs.Tabs)));

        await cut.InvokeAsync(() => read.SetResult(source.Export().ToJson()));

        cut.WaitForAssertion(() => Assert.Equal(stored.Id, tabs.Active?.Id));
        Assert.NotSame(first, cut.FindComponent<TasksPage>().Instance);
        Tab active = tabs.Active ?? throw new InvalidOperationException("No Tab is active.");
        // On the dispatcher, so anything the swap queued there has run first.
        await cut.InvokeAsync(() => Assert.Equal(ViewTrail, tabs.Trail(active)));
    }

    /// <summary>Moving the Tab to a new group on either side remounts the page under another pane; the new instance's trail stays.</summary>
    /// <param name="left">True to move into a new group on the left, which renders before the pane the Tab leaves.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MovingTheTabToAnotherGroup_RemountsThePage_AndKeepsItsTrail(bool left)
    {
        using TaskToolHarness harness = new();
        await using MudBunitContext ctx = CreateContext(harness);
        TabService tabs = ctx.Services.GetRequiredService<TabService>();
        tabs.Keep(tabs.Open(NeighbourUrl).Id);
        IRenderedComponent<ContainerFragment> cut = ctx.RenderWithPopovers(builder =>
        {
            builder.OpenComponent<TabHost>(0);
            builder.CloseComponent();
        });
        Tab tab = tabs.Active ?? throw new InvalidOperationException("No Tab is active.");
        TasksPage first = BoardPage(cut);

        await cut.InvokeAsync(() => Assert.True(left ? tabs.MoveLeft(tab.Id) : tabs.MoveRight(tab.Id)));

        cut.WaitForAssertion(() => Assert.NotSame(first, BoardPage(cut)));
        await cut.InvokeAsync(() => Assert.Equal(ViewTrail, tabs.Trail(tab)));
    }

    private static TasksPage BoardPage(IRenderedComponent<ContainerFragment> cut) =>
        Assert.Single(cut.FindComponents<TasksPage>(), static page => string.Equals(page.Instance.ViewId, "platform-board", StringComparison.Ordinal)).Instance;

    private static MudBunitContext CreateContext(TaskToolHarness harness)
    {
        Assert.True(harness.Views.Save(new TaskView { Id = "platform-board", Name = "Platform board", Kind = ViewKind.List }).Saved);
        MudBunitContext ctx = UiTestHost.Create().WithHarness(harness);
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<TabService>();
        ctx.Services.AddSingleton(new TabPageRoutes(typeof(TasksPage).Assembly));
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(ViewUrl);
        return ctx;
    }
}
