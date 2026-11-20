namespace Agency.Huddle.Tests.Ui.ChatImages;

/// <summary>
/// Pins the chat image script and stylesheet as source facts, because the repo has no JavaScript runner and no browser in its tests
/// (<c>AppJsSourceTests</c> is the same approach). What the script does in a browser is covered by the live check in the manual tests.
/// </summary>
public sealed class ChatImageSourceTests
{
    /// <summary>The text of <c>scroll.js</c>.</summary>
    private static string Scroll() => File.ReadAllText(CssSource.RepoPath("src", "Huddle.App", "wwwroot", "scroll.js"));

    /// <summary>The text of <c>room.css</c> with LF line endings.</summary>
    private static string RoomCss() => File.ReadAllText(CssSource.RepoPath("src", "Huddle.App", "wwwroot", "css", "room.css")).ReplaceLineEndings("\n");

    /// <summary>The script exports the three functions C# calls, and the load and error listeners are on the list and capturing, because neither event bubbles.</summary>
    [Fact]
    public void ScrollJs_WatchImages_AttachesCapturingLoadAndErrorListeners()
    {
        string text = Scroll();

        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("export const { toBottom, toMessage, intoView, isAtBottom, watchImages, unwatchImages, focusImageOpener } = scroll;", text, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("listen(\"load\"", text, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("listen(\"error\"", text, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Equal(2, text.Split("}, true);", StringSplitOptions.None).Length - 1);
    }

    /// <summary>The stay-at-bottom decision is made from what the last scroll event recorded, never by measuring after the load has already moved scrollHeight.</summary>
    [Fact]
    public void ScrollJs_LoadHandler_UsesTheRecordedAtBottom()
    {
        string text = Scroll();
        int load = text.IndexOf("listen(\"load\"", StringComparison.Ordinal);
        int error = text.IndexOf("listen(\"error\"", StringComparison.Ordinal);
        string handler = text[load..error];

        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("state.atBottom", handler, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("el.scrollTop = el.scrollHeight", handler, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.DoesNotContain("isAtBottom(", handler, StringComparison.Ordinal);
    }

    /// <summary>A failed picture is swapped for its alt text through <c>textContent</c>, never <c>innerHTML</c> (the alt text is Message text), and the button goes with it.</summary>
    [Fact]
    public void ScrollJs_Error_SwapsInAltTextAsText()
    {
        string text = Scroll();
        int start = text.IndexOf("function swapForAltText", StringComparison.Ordinal);
        int end = text.IndexOf("function openPreview", StringComparison.Ordinal);
        string swap = text[start..end];

        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("textContent = img.getAttribute(\"alt\")", swap, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("chat-image-missing", swap, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("closest(\"button.chat-image-button\")", swap, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.DoesNotContain("innerHTML", text, StringComparison.Ordinal);
    }

    /// <summary>The click handler collects the pictures of the same Message that sit in a button and are not refused (<c>#</c>), so a picture inside a link is left to the link.</summary>
    [Fact]
    public void ScrollJs_Click_CollectsTheMessagesButtonPictures()
    {
        string text = Scroll();
        int start = text.IndexOf("function openPreview", StringComparison.Ordinal);
        string open = text[start..];

        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("closest(\".message-body\")", open, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("button.chat-image-button > img.chat-image", open, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("getAttribute(\"src\") !== \"#\"", open, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("OpenImagePreviewAsync", open, StringComparison.Ordinal);
    }

    /// <summary>Calling <c>watchImages</c> twice replaces the first watch, and <c>unwatchImages</c> removes every listener it added.</summary>
    [Fact]
    public void ScrollJs_WatchImages_IsSafeToCallTwice()
    {
        string text = Scroll();

        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("scroll.unwatchImages(el);", text, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("new WeakMap()", text, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("removeEventListener(type, handler, options)", text, StringComparison.Ordinal);
    }

    /// <summary>The preview's key module listens on the document for plain Left and Right only, calls <c>Step</c> with 1 or -1, and removes its listener in <c>detach</c>.</summary>
    [Fact]
    public void PreviewJs_ListensForPlainArrowKeys_AndDetaches()
    {
        string text = File.ReadAllText(CssSource.RepoPath("src", "Huddle.App", "wwwroot", "chat-image-preview.js"));

        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("export const { attach, detach } = preview;", text, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("document.addEventListener(\"keydown\", preview._handler);", text, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("document.removeEventListener(\"keydown\", preview._handler);", text, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("e.altKey || e.ctrlKey || e.metaKey || e.shiftKey", text, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("invokeMethodAsync(\"Step\", e.key === \"ArrowRight\" ? 1 : -1)", text, StringComparison.Ordinal);
    }

    /// <summary>Focus goes back to the thumbnail only after the dialog has left the page, because MudBlazor's focus trap moves focus again as it closes.</summary>
    [Fact]
    public void ScrollJs_FocusImageOpener_WaitsForTheDialogToLeave()
    {
        string text = Scroll();
        int start = text.IndexOf("focusImageOpener(el)", StringComparison.Ordinal);
        string block = text[start..text.IndexOf("\n};", start, StringComparison.Ordinal)];

        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("document.querySelector(\".chat-image-dialog\")", block, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("opener.isConnected", block, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("opener.focus({ preventScroll: true });", block, StringComparison.Ordinal);
    }

    /// <summary>When the wait runs out with a dialog still on the page, focus is not taken from it: the final branch needs the dialog gone as well (F5).</summary>
    [Fact]
    public void ScrollJs_FocusImageOpener_NeverStealsFocusFromAStillOpenDialog()
    {
        string text = Scroll();
        int start = text.IndexOf("focusImageOpener(el)", StringComparison.Ordinal);
        string block = text[start..text.IndexOf("\n};", start, StringComparison.Ordinal)];

        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("} else if (!document.querySelector(\".chat-image-dialog\") && opener.isConnected) {", block, StringComparison.Ordinal);
    }

    /// <summary>The sweep for pictures that failed before the listener attached skips a lazy picture the browser has not requested yet (F8).</summary>
    [Fact]
    public void ScrollJs_Sweep_SkipsLazyPicturesNotYetRequested()
    {
        string text = Scroll();
        int start = text.IndexOf("A picture that failed before the listener", StringComparison.Ordinal);
        string sweep = text[start..text.IndexOf("watched.set(el, state);", start, StringComparison.Ordinal)];

        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("img.getAttribute(\"loading\") !== \"lazy\" || img.currentSrc", sweep, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("requested && img.complete && img.naturalWidth === 0", sweep, StringComparison.Ordinal);
    }

    /// <summary>Each dialog passes its own token to <c>attach</c> and <c>detach</c>, and a detach with another dialog's token leaves the handler in place (F9).</summary>
    [Fact]
    public void PreviewJs_Detach_RemovesOnlyTheHandlerItAttached()
    {
        string text = File.ReadAllText(CssSource.RepoPath("src", "Huddle.App", "wwwroot", "chat-image-preview.js"));

        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("attach(dotnetRef, token)", text, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("detach(token)", text, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("token === preview._token", text, StringComparison.Ordinal);
    }

    /// <summary>The sizing rules the spec lists (6.2): a single image is capped to the column and to the lesser of 60vh and 28rem, a grid is two columns with three on a wide window for 3 or 5 and more, and a tile is 16 / 10 cover.</summary>
    [Fact]
    public void RoomCss_PinsSingleImageAndGridSizing()
    {
        string css = RoomCss();

        // contains-ok: source-fact test, CSS has no runner here - room.css's own text is what's pinned.
        Assert.Contains("max-height: min(60vh, 28rem);", css, StringComparison.Ordinal);
        // contains-ok: source-fact test, CSS has no runner here - room.css's own text is what's pinned.
        Assert.Contains(".message-body .chat-images:not([data-count=\"2\"], [data-count=\"4\"])", css, StringComparison.Ordinal);
        // contains-ok: source-fact test, CSS has no runner here - room.css's own text is what's pinned.
        Assert.Contains("@media (max-width: 600px) {\n    .message-body .chat-images:not([data-count=\"2\"], [data-count=\"4\"]) {\n        grid-template-columns: repeat(2, minmax(0, 1fr));", css, StringComparison.Ordinal);
        // contains-ok: source-fact test, CSS has no runner here - room.css's own text is what's pinned.
        Assert.Contains("aspect-ratio: 16 / 10;", css, StringComparison.Ordinal);
        // contains-ok: source-fact test, CSS has no runner here - room.css's own text is what's pinned.
        Assert.Contains("object-fit: cover;", css, StringComparison.Ordinal);
        // contains-ok: source-fact test, CSS has no runner here - room.css's own text is what's pinned.
        Assert.Contains(".message-body .chat-image-missing", css, StringComparison.Ordinal);
        // contains-ok: source-fact test, CSS has no runner here - room.css's own text is what's pinned (the preview cap that keeps the caption inside the dialog).
        Assert.Contains("max-height: calc(100vh - 12.5rem);", css, StringComparison.Ordinal);
    }

    /// <summary>The preview module exports the panel watch, which uses one ResizeObserver and one keydown listener on the chat panel, and removes both.</summary>
    [Fact]
    public void PreviewJs_Watch_UsesOneResizeObserverAndOneKeydownListener_AndRemovesThem()
    {
        string text = File.ReadAllText(CssSource.RepoPath("src", "Huddle.App", "wwwroot", "chat-image-preview.js"));
        int start = text.IndexOf("const watcher = {", StringComparison.Ordinal);
        string watcher = text[start..];

        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("export const { watch, unwatch } = watcher;", text, StringComparison.Ordinal);
        Assert.Equal(1, watcher.Split("new ResizeObserver(", StringSplitOptions.None).Length - 1);
        Assert.Equal(1, watcher.Split("el.addEventListener(", StringSplitOptions.None).Length - 1);
        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("observer.disconnect();", watcher, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("el.removeEventListener(\"keydown\", onKey);", watcher, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned (the 100 ms report throttle).
        Assert.Contains("setTimeout(report, last === null ? 0 : 100)", watcher, StringComparison.Ordinal);
    }

    /// <summary>The pane's key listener acts only while a pane is on the page, only for a key pressed in the pane or on a picture's button, and never in an input, a textarea or an editable element.</summary>
    [Fact]
    public void PreviewJs_PaneKeys_AreGuarded()
    {
        string text = File.ReadAllText(CssSource.RepoPath("src", "Huddle.App", "wwwroot", "chat-image-preview.js"));
        int start = text.IndexOf("const onKey", StringComparison.Ordinal);
        int end = text.IndexOf("el.addEventListener(", StringComparison.Ordinal);
        string handler = text[start..end];

        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("e.key !== \"ArrowLeft\" && e.key !== \"ArrowRight\" && e.key !== \"Escape\"", handler, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("e.altKey || e.ctrlKey || e.metaKey || e.shiftKey || e.defaultPrevented", handler, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("!el.querySelector(\".chat-image-pane\")", handler, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("target.closest(\"input, textarea, select, [contenteditable]\")", handler, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("target.closest(\".chat-image-pane\") || target.closest(\"button.chat-image-button\")", handler, StringComparison.Ordinal);
    }

    /// <summary>The message list watches its own width and, when it changes while the list was at the bottom, scrolls to the bottom again; the observer is disconnected with the list's other listeners.</summary>
    [Fact]
    public void ScrollJs_WatchImages_KeepsTheBottomWhenTheListChangesWidth()
    {
        string text = Scroll();
        int start = text.IndexOf("const widthWatch = new ResizeObserver", StringComparison.Ordinal);
        int end = text.IndexOf("// A picture that failed before", StringComparison.Ordinal);
        string watch = text[start..end];

        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("el.clientWidth", watch, StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("if (state.atBottom) {\n                    el.scrollTop = el.scrollHeight;", watch.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        // contains-ok: source-fact test, no JS runner - scroll.js's own text is what's pinned.
        Assert.Contains("state.off.push(() => widthWatch.disconnect());", watch, StringComparison.Ordinal);
    }

    /// <summary>The reported panel width is floored, never rounded up, so a panel of 859.6px is not reported as 860 and given a pane it has no room for.</summary>
    [Fact]
    public void PreviewJs_Watch_ReportsTheFlooredWidth()
    {
        string text = File.ReadAllText(CssSource.RepoPath("src", "Huddle.App", "wwwroot", "chat-image-preview.js"));

        // contains-ok: source-fact test, no JS runner - chat-image-preview.js's own text is what's pinned.
        Assert.Contains("Math.floor(el.getBoundingClientRect().width)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Math.round", text, StringComparison.Ordinal);
    }

    /// <summary>The pane shows a focus ring from the focus token instead of hiding its outline, so focus parked on it after a step to an end is visible.</summary>
    [Fact]
    public void RoomCss_Pane_ShowsAFocusRing()
    {
        string css = RoomCss();

        Assert.DoesNotContain("outline: none;", css[css.IndexOf("\n.chat-image-pane {", StringComparison.Ordinal)..css.IndexOf(".chat-image-pane-header", StringComparison.Ordinal)], StringComparison.Ordinal);
        // contains-ok: source-fact test, CSS has no runner here - room.css's own text is what's pinned.
        Assert.Contains(".chat-image-pane:focus-visible {\n    outline: 2px solid var(--hu-focus);", css, StringComparison.Ordinal);
    }

    /// <summary>The pane's stylesheet holds the two columns to 480px and 380px minimum, the same numbers as the placement rule, and keeps the picture inside the pane.</summary>
    [Fact]
    public void RoomCss_PaneSplit_HoldsTheMinimumWidths()
    {
        string css = RoomCss();

        // contains-ok: source-fact test, CSS has no runner here - room.css's own text is what's pinned.
        Assert.Contains(".room-split:has(.chat-image-pane) > .room-chat {\n    min-width: 480px;", css, StringComparison.Ordinal);
        int paneStart = css.IndexOf("\n.chat-image-pane {", StringComparison.Ordinal);
        string paneRule = css[paneStart..css.IndexOf('}', paneStart)];
        // contains-ok: source-fact test, CSS has no runner here - the .chat-image-pane rule's own text is what's pinned.
        Assert.Contains("min-width: 380px;", paneRule, StringComparison.Ordinal);
        // contains-ok: source-fact test, CSS has no runner here - room.css's own text is what's pinned.
        Assert.Contains(".chat-image-pane .chat-image-preview-image {\n    flex: 0 1 auto;\n    max-width: 100%;\n    max-height: 100%;", css, StringComparison.Ordinal);
        Assert.DoesNotContain("@media", css[css.IndexOf(".room-split {", StringComparison.Ordinal)..css.IndexOf(".chat-image-pane .chat-image-caption", StringComparison.Ordinal)], StringComparison.Ordinal);
    }
}
