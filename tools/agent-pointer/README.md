# Agent pointer

`pointer.js` lets an agent show the person watching where to click. It draws a green finger (or
a cursor), a pulsing ring and an outline on an element in a page the agent drives: Claude Code's
browser pane or a Playwright browser. It does not block clicks and leaves the page's own elements
alone; it adds one `<div>` of its own while it shows, and scrolls the target into view.

It works on any page, not only Huddle, and nothing in the product loads it. An agent runs it in
the page when it wants to point.

| File | What it is |
| --- | --- |
| [instructions.md](instructions.md) | **Give this to the agent.** How to load the pointer, choose a target, check the reply and wait for the click. |
| `pointer.js` | The pointer itself. |
| `demo.html` | A test page with one section per hard case. |

## How it behaves

- **On top of everything.** It sits in the browser's top layer (`popover`), and puts itself back on
  top when a modal dialog or popover opens after it, so no `z-index` covers it.
- **Follows the element.** It tracks the element every frame through scrolling and layout changes.
  When the page replaces the node (Blazor re-renders do), it finds the target again by the same
  description (a role and name, text or selector; an element handed to it directly cannot be found
  again).
- **Never in the way.** It ignores the mouse (`pointer-events: none`) and lives in a shadow root,
  so the page's CSS does not reach it and its CSS does not reach the page.
- **Reports back.** `point` says what it found, and `status()` says whether the person clicked it.

## Try it

Open `demo.html` in the browser pane, load `pointer.js` as [instructions.md](instructions.md)
says, and point at each section: nested text, two names where one is a prefix, a field by its
label, a node replaced every second, a modal dialog opened after the pointer, a `z-index: 99999`
banner, a link far down the page and a button in a bottom bar, where the finger points down
instead.
