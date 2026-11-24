namespace Agency.Huddle.App.Components.Layout;

/// <summary>
/// Whether the Sidebar is on screen when the window is narrower than 600px, where it is drawn over the page rather than beside it.
/// There it starts closed and only a click on an Activity bar tile opens it; a navigation never does. At 600px and wider this
/// class changes nothing: <see cref="Select"/> returns what the click meant before, and the Sidebar shows whenever a view is
/// selected. The view the Human last chose stays in MainLayout, so a narrow window never loses a wide window's choice.
/// MainLayout owns one per circuit.
/// </summary>
internal sealed class SidebarOverlay
{
    /// <summary>Gets whether the window is narrower than 600px.</summary>
    public bool Narrow { get; private set; }

    /// <summary>Gets whether the Human opened the Sidebar over a narrow page.</summary>
    public bool Open { get; private set; }

    /// <summary>Gets whether the Sidebar is on screen: always in a wide window (when a view is selected), only while opened in a narrow one.</summary>
    public bool Visible => !this.Narrow || this.Open;

    /// <summary>The window crossed 600px, or was measured for the first time: the overlay is closed either way, so rotating never pops it open.</summary>
    /// <param name="narrow">Whether the window is now narrower than 600px.</param>
    public void SetNarrow(bool narrow)
    {
        this.Narrow = narrow;
        this.Open = false;
    }

    /// <summary>An Activity bar tile or Team shortcut was clicked.</summary>
    /// <param name="clicked">What the click selected: a view, or <see langword="null"/> when it collapsed the Sidebar.</param>
    /// <param name="current">The view selected before the click, or <see langword="null"/> while collapsed.</param>
    /// <returns>The view to select. A narrow window never collapses it: closing only hides the overlay.</returns>
    public SidebarView? Select(SidebarView? clicked, SidebarView? current)
    {
        if (!this.Narrow)
        {
            return clicked;
        }

        this.Open = clicked is not null;
        return clicked ?? current;
    }

    /// <summary>The focused page changed, which in a narrow window is a page chosen in the overlay: it closes.</summary>
    public void Navigated()
    {
        this.Open = false;
    }
}
