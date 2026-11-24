using Agency.Huddle.App.Components.Layout;
using Bunit;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using MudBlazor.Services;

namespace Agency.Huddle.Tests.Ui.Layout;

/// <summary>Issue 782: the watcher turns MudBlazor's breakpoint into "narrower than 600px" for the shell.</summary>
public sealed class NarrowWindowWatcherTests
{
    /// <summary>The Xs breakpoint (below 600px) reports narrow, and any wider one reports not narrow.</summary>
    /// <param name="breakpoint">The breakpoint MudBlazor reported.</param>
    /// <param name="expected">Whether the shell is told the window is narrow.</param>
    [Theory]
    [InlineData(Breakpoint.Xs, true)]
    [InlineData(Breakpoint.Sm, false)]
    [InlineData(Breakpoint.Md, false)]
    [InlineData(Breakpoint.Xl, false)]
    public async Task Notify_ReportsNarrowOnlyForXs(Breakpoint breakpoint, bool expected)
    {
        await using MudBunitContext ctx = UiTestHost.Create();
        List<bool> reports = [];
        IRenderedComponent<NarrowWindowWatcher> watcher = ctx.Render<NarrowWindowWatcher>(parameters => parameters
            .Add(p => p.NarrowChanged, EventCallback.Factory.Create<bool>(this, reports.Add)));

        await watcher.InvokeAsync(() => watcher.Instance.NotifyBrowserViewportChangeAsync(
            new BrowserViewportEventArgs(watcher.Instance.Id, new BrowserWindowSize { Width = 375, Height = 812 }, breakpoint, isImmediate: false)));

        // MudBlazor's own immediate report on subscribe (a loose test runtime answers with the default breakpoint) comes first.
        Assert.Equal(expected, reports[^1]);
    }
}
