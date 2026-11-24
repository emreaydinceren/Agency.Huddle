using Bunit;
using Agency.Huddle.App.Components.Shared;

namespace Agency.Huddle.Tests.Ui.Layout;

/// <summary>
/// Issue #781: a menu opened with the mouse needed two Escapes, and a closed menu left focus on the page. <c>menu-keys.js</c> is
/// the one fix; the repo has no JavaScript runner, so the script is pinned as source facts and the live behaviour is the manual
/// step in <c>docs/engineering/manual-tests/</c>.
/// </summary>
public sealed class MenuKeysTests
{
    private static string Script => File.ReadAllText(CssSource.RepoPath("src", "Huddle.App", "wwwroot", "menu-keys.js"));

    /// <summary>The host attaches the script once it has rendered, so every page gets the one-Escape rule.</summary>
    [Fact]
    public async Task FirstRender_AttachesTheMenuKeysScript()
    {
        await using MudBunitContext ctx = UiTestHost.Create();

        _ = ctx.Render<MenuKeys>();

        ctx.Module(JsModule.MenuKeys).VerifyInvoke("attach");
    }

    /// <summary>The main layout renders the host, because a menu on any page needs the rule.</summary>
    [Fact]
    public void MainLayout_RendersTheMenuKeysHost()
    {
        string layout = File.ReadAllText(CssSource.RepoPath("src", "Huddle.App", "Components", "Layout", "MainLayout.razor"));

        // contains-ok: source-fact test, no JS runner - the layout's own markup is what is pinned.
        Assert.Contains("<MenuKeys />", layout, StringComparison.Ordinal);
    }

    /// <summary>The script exports <c>attach</c> and <c>detach</c>, listens for keydown on window in the capture phase, and acts only on Escape.</summary>
    [Fact]
    public void Script_ListensForEscapeOnWindowInTheCapturePhase()
    {
        // contains-ok: source-fact test, no JS runner - menu-keys.js's own text is what is pinned.
        Assert.Contains("export const { attach, detach } = menuKeys;", Script, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - menu-keys.js's own text is what is pinned.
        Assert.Contains("window.addEventListener(\"keydown\", menuKeys._handler, true);", Script, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - menu-keys.js's own text is what is pinned.
        Assert.Contains("e.key !== \"Escape\"", Script, StringComparison.Ordinal);
    }

    /// <summary>
    /// The script hands the key to the menu's own handler with a keydown on an enabled item (so MudBlazor still closes the menu),
    /// stops the original key (an expanded Feed card must not collapse on it), and refocuses the activator only when focus is
    /// still on the page body or in the closed list, so a click elsewhere or a dialog keeps its focus.
    /// </summary>
    [Fact]
    public void Script_ForwardsToAnItem_StopsTheKey_AndNeverStealsFocus()
    {
        // contains-ok: source-fact test, no JS runner - menu-keys.js's own text is what is pinned.
        Assert.Contains("[role=\"menuitem\"]:not([aria-disabled=\"true\"])", Script, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - menu-keys.js's own text is what is pinned.
        Assert.Contains("item.dispatchEvent(new KeyboardEvent(\"keydown\"", Script, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - menu-keys.js's own text is what is pinned.
        Assert.Contains("e.stopPropagation();", Script, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - menu-keys.js's own text is what is pinned.
        Assert.Contains("menuKeys.focusTarget(activator).click();", Script, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - menu-keys.js's own text is what is pinned.
        Assert.Contains("!active || active === document.body || list.contains(active)", Script, StringComparison.Ordinal);
    }

    /// <summary>
    /// An Escape that belongs to something else is left alone: a layer above the menu (a Select's list inside the Tasks filter, a
    /// dialog), a text field outside the menu with focus, and an IME's Escape. Each rule is a line of the handler; the live rows in
    /// SHELLNAV-47 and the PR show what fails when one is removed.
    /// </summary>
    [Fact]
    public void Script_LeavesAnotherLayersEscapeAlone()
    {
        // contains-ok: source-fact test, no JS runner - menu-keys.js's own text is what is pinned.
        Assert.Contains("if (!list || !menuKeys.isTopmost(list)) {", Script, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - menu-keys.js's own text is what is pinned.
        Assert.Contains("if (menuKeys.isTypingElsewhere(list, activator)) {", Script, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - menu-keys.js's own text is what is pinned.
        Assert.Contains("e.isComposing", Script, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - menu-keys.js's own text is what is pinned.
        Assert.Contains(".mud-popover-open:not(.mud-tooltip), .mud-dialog-container", Script, StringComparison.Ordinal);
    }

    /// <summary>The script's comments are plain JSDoc: no C# <c>paramref</c> tags, which mean nothing in JavaScript.</summary>
    [Fact]
    public void Script_HasNoCSharpDocTags()
    {
        Assert.DoesNotContain("paramref", Script, StringComparison.Ordinal);
    }
}
