// ES module, formerly window.teamScroll in app.js. C# calls it through JsModule.Scroll; only the exports below are
// reachable from outside, and module state (handlers, flags) stays private to it.

const scroll = {
    // Every function that takes the list guards against a null element: a list the renderer removed while a call was on the wire
    // arrives here as null, and a JSException from this module is an unhandled exception that ends the circuit.
    toBottom(el) {
        if (!el) {
            return;
        }

        el.scrollTop = el.scrollHeight;
    },
    // Scrolls the Message row with this id to the middle of the list, moves focus to it without
    // scrolling again, and flashes it (Global Search spec 9.1). Returns false when no row has the id.
    toMessage(el, id) {
        const row = el?.querySelector('[data-message-id="' + CSS.escape(id) + '"]');
        if (!row) {
            return false;
        }

        row.scrollIntoView({ block: "center" });
        row.focus({ preventScroll: true });
        row.classList.remove("search-hit-flash");
        void row.offsetWidth;
        row.classList.add("search-hit-flash");
        const clear = () => row.classList.remove("search-hit-flash");
        row.addEventListener("animationend", clear, { once: true });
        setTimeout(clear, 2000);
        return true;
    },
    // Scrolls the element with this id into the middle of the view. Returns false when no element has the id.
    // Optional second argument { block, smooth, focus }: block defaults to "center"; smooth animates the scroll; focus is a selector
    // inside the element whose match takes focus without scrolling again (Build a team's Team name after a type is picked).
    intoView(id, options) {
        const el = document.getElementById(id);
        if (!el) {
            return false;
        }

        el.scrollIntoView({ block: options?.block ?? "center", behavior: options?.smooth ? "smooth" : "auto" });
        if (options?.focus) {
            el.querySelector(options.focus)?.focus({ preventScroll: true });
        }

        return true;
    },
    // True when the list is scrolled to within 4 px of its bottom, in its own coordinates.
    isAtBottom(el) {
        return !!el && el.scrollHeight - el.scrollTop - el.clientHeight <= 4;
    },
    // Pictures in a Message list (docs/Huddle.ChatImages-Specifications.md 6.3 to 6.5). Called once after the list's first render and
    // again harmlessly: it removes what an earlier call attached to the same element first. Three listeners sit on the list itself,
    // never one per picture, so a Blazor re-render that replaces an <img> loses nothing:
    //   load (capturing, it does not bubble)  a picture that finished loading grew the list; if the list was at the bottom before it,
    //                                         scroll to the bottom again. "Was at the bottom" is what the last scroll event left, because
    //                                         by the time load fires scrollHeight has already moved.
    //   error (capturing)                     a picture that cannot be shown is swapped for its alt text (textContent, never markup).
    //   click                                 a click on a picture's button asks C# (dotnetRef.OpenImagePreviewAsync) to open the preview
    //                                         with every picture of the same Message, in order, and remembers the button for focus.
    watchImages(el, dotnetRef) {
        if (!el) {
            return;
        }

        scroll.unwatchImages(el);
        const state = { atBottom: scroll.isAtBottom(el), opener: null, off: [] };
        const listen = (type, handler, options) => {
            el.addEventListener(type, handler, options);
            state.off.push(() => el.removeEventListener(type, handler, options));
        };

        listen("scroll", () => {
            state.atBottom = scroll.isAtBottom(el);
        }, { passive: true });
        listen("load", (e) => {
            if (isChatImage(e.target) && state.atBottom) {
                el.scrollTop = el.scrollHeight;
            }
        }, true);
        listen("error", (e) => {
            if (isChatImage(e.target)) {
                swapForAltText(el, e.target);
            }
        }, true);
        listen("click", (e) => {
            openPreview(el, state, dotnetRef, e);
        });

        // The preview pane beside the chat (spec 6.7) narrows this list when it opens and widens it when it closes. A change of width
        // re-wraps every Message, so a list that was at the bottom is put back there, by the same recorded flag as a loading picture.
        let lastWidth = el.clientWidth;
        const widthWatch = new ResizeObserver(() => {
            const width = el.clientWidth;
            if (width !== lastWidth) {
                lastWidth = width;
                if (state.atBottom) {
                    el.scrollTop = el.scrollHeight;
                }
            }
        });
        widthWatch.observe(el);
        state.off.push(() => widthWatch.disconnect());

        // A picture that failed before the listener was attached never raises error again. A lazy picture the browser has not
        // requested yet (no currentSrc) is not a failure and is left alone.
        for (const img of el.querySelectorAll("img.chat-image")) {
            const requested = img.getAttribute("loading") !== "lazy" || img.currentSrc;
            if (requested && img.complete && img.naturalWidth === 0) {
                swapForAltText(el, img);
            }
        }

        watched.set(el, state);
    },
    // Removes what watchImages attached to this list. Safe to call for an element that was never watched.
    unwatchImages(el) {
        const state = el ? watched.get(el) : undefined;
        if (!state) {
            return;
        }

        for (const off of state.off) {
            off();
        }

        watched.delete(el);
    },
    // Puts focus back on the thumbnail the preview was opened from, when it is still on the page. C# calls it as the dialog starts to
    // close, and MudBlazor's focus trap moves focus again as the dialog leaves the page, so this waits (at most about a second) until
    // the dialog is gone before it focuses.
    focusImageOpener(el) {
        const state = el ? watched.get(el) : undefined;
        const opener = state ? state.opener : null;
        if (state) {
            state.opener = null;
        }

        if (!opener) {
            return;
        }

        let frames = 0;
        const settle = () => {
            if (document.querySelector(".chat-image-dialog") && frames++ < 60) {
                requestAnimationFrame(settle);
            } else if (!document.querySelector(".chat-image-dialog") && opener.isConnected) {
                // preventScroll: a pane that closes (spec 6.7) must not move the list, which stays where it was or at the bottom.
                opener.focus({ preventScroll: true });
            }
        };
        settle();
    },
};

// The lists being watched and what was attached to each, so a second watchImages replaces the first and unwatchImages can undo it.
const watched = new WeakMap();

function isChatImage(node) {
    return node instanceof HTMLImageElement && node.classList.contains("chat-image");
}

// Replaces a picture that cannot be shown by a muted span holding its alt text. The picture's button goes with it, so nothing
// is left to click or to tab to. textContent only: the alt text is Message text.
function swapForAltText(el, img) {
    const missing = document.createElement("span");
    missing.className = "chat-image-missing";
    missing.textContent = img.getAttribute("alt") || "Image unavailable";
    const button = img.closest("button.chat-image-button");
    (button && el.contains(button) ? button : img).replaceWith(missing);
}

// A click on a thumbnail's button opens the preview on the Message's pictures: the ones in a button (a picture inside a link
// belongs to the link) whose src is not "#" (an image the renderer refused), in document order.
function openPreview(el, state, dotnetRef, e) {
    const target = e.target;
    const button = target instanceof Element ? target.closest("button.chat-image-button") : null;
    const body = button ? button.closest(".message-body") : null;
    if (!button || !body || !el.contains(button)) {
        return;
    }

    const pictures = [...body.querySelectorAll("button.chat-image-button > img.chat-image")]
        .filter((img) => img.getAttribute("src") !== "#");
    const index = pictures.indexOf(button.querySelector("img.chat-image"));
    if (index < 0 || !dotnetRef) {
        return;
    }

    e.preventDefault();
    state.opener = button;
    const images = pictures.map((img) => ({ src: img.getAttribute("src"), alt: img.getAttribute("alt") || "" }));
    dotnetRef.invokeMethodAsync("OpenImagePreviewAsync", images, index).catch(() => { });
}

export const { toBottom, toMessage, intoView, isAtBottom, watchImages, unwatchImages, focusImageOpener } = scroll;
