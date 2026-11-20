// ES module. C# calls it through JsModule.ChatImagePreview; only the exports below are reachable from outside, and module
// state (the handler) stays private to it.

// The chat image preview's Left and Right arrow keys (docs/Huddle.ChatImages-Specifications.md 6.4). MudDialog has no key
// handling of its own for them, and the key must work wherever focus is inside the dialog (its focus trap, the close
// button, a step button that has just disabled itself), so the listener is on the document for as long as the preview is open.
// attach is safe to call twice, and detach to call when nothing is attached. Each dialog passes its own token to both calls, and
// detach(token) removes the handler only when the token is the one that attached it, so an old dialog's late detach cannot
// remove the handler of a newer dialog.
const preview = {
    _handler: null,
    _token: null,
    attach(dotnetRef, token) {
        preview.detach();
        preview._token = token ?? null;
        preview._handler = (e) => {
            if ((e.key !== "ArrowLeft" && e.key !== "ArrowRight") || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) {
                return;
            }

            e.preventDefault();
            dotnetRef.invokeMethodAsync("Step", e.key === "ArrowRight" ? 1 : -1).catch(() => { });
        };
        document.addEventListener("keydown", preview._handler);
    },
    detach(token) {
        if (preview._handler && (token === undefined || token === null || token === preview._token)) {
            document.removeEventListener("keydown", preview._handler);
            preview._handler = null;
            preview._token = null;
        }
    },
};

// The Room's chat panel (docs/Huddle.ChatImages-Specifications.md 6.7), watched by ChatImagePreviewHost for as long as the Room is open.
// One ResizeObserver reports the panel's width (floored, so 859.6 is never taken for 860; at most once per 100 ms, and only when it changed) to OnPanelWidth, which decides
// pane or dialog; one keydown listener passes Left, Right and Escape to OnPaneKey, but only while the pane is on the page and only for
// a key pressed inside the pane or on a picture's button, so the Composer, a menu and another dialog keep their own keys.
const watched = new WeakMap();

const watcher = {
    watch(el, dotnetRef) {
        if (!el) {
            return;
        }

        watcher.unwatch(el);
        let last = null;
        let timer = 0;
        const report = () => {
            timer = 0;
            const width = Math.floor(el.getBoundingClientRect().width);
            if (width !== last) {
                last = width;
                dotnetRef.invokeMethodAsync("OnPanelWidth", width).catch(() => { });
            }
        };
        const observer = new ResizeObserver(() => {
            if (!timer) {
                timer = setTimeout(report, last === null ? 0 : 100);
            }
        });
        observer.observe(el);

        const onKey = (e) => {
            if ((e.key !== "ArrowLeft" && e.key !== "ArrowRight" && e.key !== "Escape")
                || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey || e.defaultPrevented
                || !el.querySelector(".chat-image-pane")) {
                return;
            }

            const target = e.target instanceof Element ? e.target : null;
            if (!target || target.closest("input, textarea, select, [contenteditable]")
                || !(target.closest(".chat-image-pane") || target.closest("button.chat-image-button"))) {
                return;
            }

            e.preventDefault();
            dotnetRef.invokeMethodAsync("OnPaneKey", e.key).catch(() => { });
        };
        el.addEventListener("keydown", onKey);

        watched.set(el, () => {
            observer.disconnect();
            clearTimeout(timer);
            el.removeEventListener("keydown", onKey);
        });
    },
    unwatch(el) {
        const off = el ? watched.get(el) : undefined;
        if (off) {
            off();
            watched.delete(el);
        }
    },
};

export const { attach, detach } = preview;
export const { watch, unwatch } = watcher;
