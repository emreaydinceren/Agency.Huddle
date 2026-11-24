using Agency.Huddle.App.Components.Layout;
using Agency.Huddle.Tests.Css;

namespace Agency.Huddle.Tests.Ui.Layout;

/// <summary>
/// Issue 782: below 600px the Sidebar starts closed and opens over the page, and at 600px and wider nothing changes.
/// <see cref="SidebarOverlay"/> holds that rule without a browser; MainLayout feeds it the window's width and the Activity bar's clicks.
/// </summary>
public sealed class SidebarOverlayTests
{
    /// <summary>A narrow window starts with the Sidebar closed, so no page loses its width to it.</summary>
    [Fact]
    public void Narrow_StartsClosed()
    {
        SidebarOverlay overlay = new();

        overlay.SetNarrow(true);

        Assert.False(overlay.Visible);
    }

    /// <summary>A wide window shows the Sidebar whenever a view is selected: the overlay state does not matter there.</summary>
    [Fact]
    public void Wide_IsAlwaysVisible()
    {
        SidebarOverlay overlay = new();

        overlay.SetNarrow(false);

        Assert.True(overlay.Visible);
    }

    /// <summary>At 600px and wider a click on the selected tile collapses the Sidebar and any other tile switches the view, exactly as before.</summary>
    [Fact]
    public void Wide_Select_ReturnsTheClickedResultAndOpensNothing()
    {
        SidebarOverlay overlay = new();

        SidebarView? switched = overlay.Select(SidebarView.Tasks, SidebarView.Rooms);
        SidebarView? collapsed = overlay.Select(null, SidebarView.Tasks);

        Assert.Equal(SidebarView.Tasks, switched);
        Assert.Null(collapsed);
        Assert.False(overlay.Open);
    }

    /// <summary>In a narrow window a tile click opens the Sidebar over the page on that view.</summary>
    [Fact]
    public void Narrow_Select_OpensTheOverlayOnTheClickedView()
    {
        SidebarOverlay overlay = new();
        overlay.SetNarrow(true);

        SidebarView? view = overlay.Select(SidebarView.Library, SidebarView.Rooms);

        Assert.Equal(SidebarView.Library, view);
        Assert.True(overlay.Visible);
    }

    /// <summary>Closing the overlay hides it but keeps the view a wide window shows, so widening again finds the Human's choice.</summary>
    [Fact]
    public void Narrow_SelectNull_ClosesTheOverlayAndKeepsTheView()
    {
        SidebarOverlay overlay = new();
        overlay.SetNarrow(true);
        _ = overlay.Select(SidebarView.Tasks, SidebarView.Rooms);

        SidebarView? view = overlay.Select(null, SidebarView.Tasks);

        Assert.Equal(SidebarView.Tasks, view);
        Assert.False(overlay.Visible);
    }

    /// <summary>A page chosen in the overlay closes it.</summary>
    [Fact]
    public void Navigated_ClosesAnOpenOverlay()
    {
        SidebarOverlay overlay = new();
        overlay.SetNarrow(true);
        _ = overlay.Select(SidebarView.Rooms, SidebarView.Rooms);

        overlay.Navigated();

        Assert.False(overlay.Open);
    }

    /// <summary>A navigation on its own never opens the overlay.</summary>
    [Fact]
    public void Navigated_NeverOpensTheOverlay()
    {
        SidebarOverlay overlay = new();
        overlay.SetNarrow(true);

        overlay.Navigated();

        Assert.False(overlay.Open);
    }

    /// <summary>Narrowing the window closes an overlay left open, and widening it shows the Sidebar again without any click.</summary>
    [Fact]
    public void Resizing_ClosesTheOverlayAndWideShowsTheSidebar()
    {
        SidebarOverlay overlay = new();
        overlay.SetNarrow(true);
        _ = overlay.Select(SidebarView.Rooms, SidebarView.Rooms);

        overlay.SetNarrow(false);
        bool wideVisible = overlay.Visible;
        overlay.SetNarrow(true);

        Assert.True(wideVisible);
        Assert.False(overlay.Visible);
    }

    /// <summary>Every rule that draws the Sidebar over the page sits in the one block for a window narrower than 600px, so 600px and wider is untouched.</summary>
    [Fact]
    public void ShellCss_OverlayRules_LiveOnlyInTheBelow600Block()
    {
        string css = System.Text.RegularExpressions.Regex.Replace(CssText.AppCss(CssNewlines.Lf), @"/\*.*?\*/", string.Empty, System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
        int start = css.IndexOf("@media not all and (min-width: 600px) {", StringComparison.Ordinal);
        Assert.True(start >= 0, "the below-600px block is missing");
        int depth = 0;
        int end = start;
        for (int i = css.IndexOf('{', start); i < css.Length; i++)
        {
            if (css[i] == '{')
            {
                depth++;
            }
            else if (css[i] == '}')
            {
                depth--;
            }

            if (depth == 0)
            {
                end = i;
                break;
            }
        }

        string block = css[start..end];
        string outside = css.Remove(start, end - start);

        Assert.Contains(".shell-nav.sidebar-overlay-open .sidebar-views", block, StringComparison.Ordinal); // contains-ok: a source pin on one selector in a block that holds several rules
        Assert.Contains("--mud-drawer-width-left: 53px;", block, StringComparison.Ordinal); // contains-ok: a source pin on the one declaration that keeps the page's width
        Assert.Contains(".shell-nav .sidebar-resize-handle", block, StringComparison.Ordinal); // contains-ok: a source pin on the hidden drag handle
        Assert.DoesNotContain("sidebar-overlay-open", outside, StringComparison.Ordinal);
        Assert.DoesNotContain("--mud-drawer-width-left: 53px", outside, StringComparison.Ordinal);
    }

    /// <summary>MainLayout hands the overlay to the stylesheet through one class and listens for the window's width through the watcher.</summary>
    [Fact]
    public void MainLayout_WiresTheWatcherAndTheOverlayClass()
    {
        string layout = File.ReadAllText(CssSource.RepoPath("src", "Huddle.App", "Components", "Layout", "MainLayout.razor"));

        Assert.Contains("<NarrowWindowWatcher NarrowChanged=\"this.OnNarrowChanged\" />", layout, StringComparison.Ordinal); // contains-ok: a source pin on one element in a file that holds much else
        Assert.Contains("shell-nav sidebar-overlay-open", layout, StringComparison.Ordinal); // contains-ok: a source pin on the class the stylesheet reads
    }
}
