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
// takes focus from what the user chose. An Escape that belongs to something else is left alone: a layer stacked above the menu
// (a Select's list opened inside the Tasks filter, a dialog), a text field outside the menu with focus (the search box, the
// Composer), and an IME's Escape.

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

  /** An element's z-index as a number, 0 for "auto". */
  zOf(element) {
    const z = parseInt(getComputedStyle(element).zIndex, 10);
    return Number.isNaN(z) ? 0 : z;
  },

  /**
   * Whether the menu's popover is the top layer: no other open popover (a Select's list opened from inside the menu, a date picker)
   * and no dialog is stacked above it. A tooltip is not a layer; it never takes Escape. That layer's own Escape then goes first.
   */
  isTopmost(list) {
    const popover = list.closest(".mud-popover");
    const z = menuKeys.zOf(popover);
    const layers = document.querySelectorAll(".mud-popover-open:not(.mud-tooltip), .mud-dialog-container");
    return ![...layers].some((layer) => layer !== popover && !layer.contains(popover) && !popover.contains(layer) && menuKeys.zOf(layer) > z);
  },

  /** Whether focus is in a text field that is not part of the menu (the search box, the Composer): its own Escape is not ours to take. */
  isTypingElsewhere(list, activator) {
    const active = document.activeElement;
    if (!active || list.contains(active) || activator?.contains(active)) {
      return false;
    }

    return active.isContentEditable || ["INPUT", "TEXTAREA", "SELECT"].includes(active.tagName);
  },

  /** The activator element (MudMenu's role=button wrapper) of the menu whose list is the given one, or null for a menu with none (a context menu). */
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

  /** Hands an Escape keydown to a menu item, so the menu's own handler closes it. */
  forward(item) {
    menuKeys._forwarding = true;
    try {
      item.dispatchEvent(new KeyboardEvent("keydown", { key: "Escape", code: "Escape", bubbles: true, cancelable: true }));
    } finally {
      menuKeys._forwarding = false;
    }
  },

  /** Puts focus on the activator once the menu list is closed, unless the user already moved focus somewhere real. */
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
      if (e.key !== "Escape" || e.isComposing || menuKeys._forwarding || e.defaultPrevented) {
        return;
      }

      const list = menuKeys.openList();
      if (!list || !menuKeys.isTopmost(list)) {
        return;
      }

      const activator = menuKeys.activatorOf(list);
      if (menuKeys.isTypingElsewhere(list, activator)) {
        return;
      }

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
