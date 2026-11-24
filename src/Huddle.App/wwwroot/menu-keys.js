// ES module. One Escape closes an open MudMenu, and focus goes back to the button that opened it.
//
// Why this exists (MudBlazor 9.12.0, measured in issue 781): a menu closes on Escape only when the key reaches its list
// (the menu items sit in a popover, outside the menu's own element). A mouse click leaves focus on the activator button, so
// the first Escape lands there, where MudMenu only treats it as "the user is on the keyboard" and moves focus to the first
// item; the second Escape closes. And MudMenu hands focus back only to its own built-in button, never to an ActivatorContent
// button (every house menu uses one), so a closed menu left focus on the page body.
//
// The fix is one capture listener on window, with no call into .NET. It acts only while a menu list is open, and only on
// Escape: it hands the key to the menu's own handler (a keydown on the first item, so closing stays MudBlazor's) when focus is
// not already in the list, and puts focus back on the activator once the popover has closed. A menu with no item (custom
// content, such as the Tasks filter) is closed through its activator's own toggle, as MudMenu's handler has nothing to act on.
// It does nothing when focus is elsewhere at the end (an item that opened a dialog, a click on something else), so it never
// takes focus from what the user chose.

const FOCUSABLE = 'button, a[href], input, select, textarea, [tabindex]:not([tabindex="-1"])';
const CLOSE_POLL_MS = 25;
const CLOSE_POLL_LIMIT = 40;

const menuKeys = {
  _handler: null,
  _forwarding: false,

  /** The open menu list nearest the top of the page, or null. */
  openList() {
    const lists = document.querySelectorAll(".mud-popover-open .mud-menu-list-wrapper");
    return lists.length === 0 ? null : lists[lists.length - 1];
  },

  /** The activator element (MudMenu's role=button wrapper) of the menu whose list is <paramref name="list"/>, or null for a menu with none (a context menu). */
  activatorOf(list) {
    const id = list.querySelector('[role="menu"]')?.id;
    return id ? document.querySelector(`[aria-haspopup="menu"][aria-controls="${CSS.escape(id)}"]`) : null;
  },

  /**
   * The element of an activator that takes focus and clicks: the button inside MudMenu's role=button wrapper (an ActivatorContent
   * button), else the activator itself (MudMenu's built-in button, which has nothing inside it).
   */
  focusTarget(activator) {
    return activator.querySelector(FOCUSABLE) ?? activator;
  },

  /** Hands an Escape keydown to <paramref name="item"/>, so the menu's own handler closes it. */
  forward(item) {
    menuKeys._forwarding = true;
    try {
      item.dispatchEvent(new KeyboardEvent("keydown", { key: "Escape", code: "Escape", bubbles: true, cancelable: true }));
    } finally {
      menuKeys._forwarding = false;
    }
  },

  /** Puts focus on the activator once <paramref name="list"/> is closed, unless the user already moved focus somewhere real. */
  returnFocusWhenClosed(list, activator) {
    let tries = 0;
    const check = () => {
      if (list.isConnected && list.closest(".mud-popover-open")) {
        if (++tries < CLOSE_POLL_LIMIT) {
          setTimeout(check, CLOSE_POLL_MS);
        }
        return;
      }

      if (!activator.isConnected) {
        return;
      }

      const active = document.activeElement;
      if (!active || active === document.body || list.contains(active)) {
        menuKeys.focusTarget(activator).focus({ preventScroll: true });
      }
    };
    setTimeout(check, 0);
  },

  attach() {
    menuKeys.detach();
    menuKeys._handler = (e) => {
      if (e.key !== "Escape" || menuKeys._forwarding || e.defaultPrevented) {
        return;
      }

      const list = menuKeys.openList();
      if (!list) {
        return;
      }

      const activator = menuKeys.activatorOf(list);
      const item = list.querySelector('[role="menuitem"]:not([aria-disabled="true"])');
      if (!item && !activator) {
        return;
      }

      // Focus in the list of a menu with items: the key reaches MudMenu's own handler, which closes it. Every other case is
      // closed here, and the key is stopped so the page does not see it too (an expanded Feed card must not collapse on the
      // Escape that closes its menu).
      if (!item || !list.contains(document.activeElement)) {
        e.stopPropagation();
        e.preventDefault();
        if (item) {
          menuKeys.forward(item);
        } else {
          // A menu of custom content (the Tasks filter) has no item for MudMenu's handler to act on: the activator's own toggle closes it.
          menuKeys.focusTarget(activator).click();
        }
      }

      if (activator) {
        menuKeys.returnFocusWhenClosed(list, activator);
      }
    };
    window.addEventListener("keydown", menuKeys._handler, true);
  },

  detach() {
    if (menuKeys._handler) {
      window.removeEventListener("keydown", menuKeys._handler, true);
      menuKeys._handler = null;
    }
  }
};

export const { attach, detach } = menuKeys;
