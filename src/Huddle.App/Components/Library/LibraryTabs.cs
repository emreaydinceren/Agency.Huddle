using Agency.Huddle.App.Tabs;
using Microsoft.AspNetCore.Components;

namespace Agency.Huddle.App.Components.Library;

/// <summary>
/// Opens a Library file for editing from another page in a Tab of its own, so the page the Human came from stays open beside it:
/// a Team's Process and Playbook tabs open their document this way. The page's Tab is kept first, so a preview Tab is not
/// replaced by the file, and the file's Tab is permanent, so the next page opened does not replace a draft in progress.
/// One Tab per address, so the same file goes back to the Tab already open.
/// </summary>
internal static class LibraryTabs
{
    /// <summary>Keeps the active Tab, opens <paramref name="url"/> in its own permanent Tab and goes there.</summary>
    /// <param name="tabs">The circuit's Tabs.</param>
    /// <param name="navigation">The navigation manager the router follows.</param>
    /// <param name="url">The Library page address, from <c>LibraryLinkQuery.BuildPageUri</c>.</param>
    public static void OpenInOwnTab(TabService tabs, NavigationManager navigation, string url)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(navigation);

        if (tabs.Active is { } from)
        {
            tabs.Keep(from.Id);
        }

        Tab target = tabs.Open(url);
        tabs.Keep(target.Id);
        navigation.NavigateTo(target.Url);
    }
}
