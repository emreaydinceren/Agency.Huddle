# Showing the person where to click

Give this page to an agent that drives a browser a person is watching: Claude Code's browser
pane, or a Playwright browser with a visible window. It tells the agent how to draw a pointer on
the page, so the person sees exactly what to click instead of reading a description.

The pointer is `pointer.js`, in the same folder as this page (in the Huddle repo:
`tools/agent-pointer/pointer.js`). It draws a green finger, a pulsing ring and an outline on one
element, with an optional label. It never blocks a click and leaves the page's own elements alone.
It does add a few things of its own: a `window.agentPointer` global, one `<div data-agent-pointer>`
at the end of `<body>` while a pointer shows, a scroll when the target is off screen (unless you
pass `scroll: false`), and popover `toggle` events on that `<div>`.

## The short version

1. Load `pointer.js` into the page (see [Loading it](#loading-it)).
2. Point at the control and say the same thing in chat:

   ```js
   agentPointer.point({ role: 'button', name: 'Save' }, { label: 'Click Save' })
   ```

   ```json
   { "ok": true, "id": 1, "matched": "button#save \"save\"", "matches": 1, "others": 1,
     "rect": { "x": 120, "y": 338, "width": 56, "height": 28 }, "point": { "x": 148, "y": 352 },
     "ttl": 10000 }
   ```

3. Check `ok` and `matched` before you tell the person anything.
4. Wait for the person to click, then go on (see [Waiting for the click](#waiting-for-the-click)).

## When to point

- **Point when the person should act.** Use it when you want them to click, type or choose
  something themselves: a walkthrough, a tour, a step only they may take.
- **Do not click it yourself.** Pointing hands the step to the person. Click only if they ask
  you to.
- **One step at a time.** Point, wait for the click, then point at the next thing. A new
  `point` replaces the old pointer, and removes it even when the new one finds nothing.
- **Say it in chat as well.** The label is a short reminder; the chat message carries the why.

## Loading it

Check first: `typeof window.agentPointer?.point` is `"function"` when it is already in the page.
(Test `point`, not `agentPointer` itself: an element with `id="agentPointer"` also shows up as
`window.agentPointer`.) Loading it again is harmless.

| Browser | How to load |
| --- | --- |
| Claude Code's browser pane | Read `pointer.js` and pass its whole text to `javascript_tool`. The reply is `"agent-pointer 3 loaded"`. |
| Playwright MCP | Call `browser_evaluate` with `() => { <the file's text> }`. The reply is `undefined`, because the file's last value is not returned from the arrow function: check with a second call, `() => typeof window.agentPointer?.point`. |
| Playwright in code | `await page.addInitScript({ path: 'tools/agent-pointer/pointer.js' })` before `page.goto`. |

A full page reload removes it, so load it again after one. `addInitScript` is the exception: it
reloads itself on every page. Navigation inside a single-page app (Blazor, React) is not a reload:
the pointer stays and finds its target again on the new page.

From Playwright code, pass the target and options as arguments:

```js
const result = await page.evaluate(([t, o]) => agentPointer.point(t, o),
  [{ role: 'button', name: 'Save' }, { label: 'Click Save' }]);
```

## Choosing the target

Name the element the way the person sees it. Prefer the first form that works:

| Target | Finds | Example |
| --- | --- | --- |
| `{ role, name }` | An element by its role and its accessible name: `aria-label`, its `<label>`, its text, `title` or `placeholder`. An exact name beats a longer one. | `{ role: 'button', name: 'New Room' }` |
| `{ text }` | The smallest visible element with that text, moved up to the button or link around it. | `{ text: 'Build a team' }` |
| A CSS selector | The first visible match. Use one when the element has a stable id. | `'#save'` |
| An `Element` | That element, when you already hold it (Playwright code). It cannot be found again if the page replaces it, so prefer a description. | `document.querySelector('#save')` |
| `{ x, y }` | A point in the page's CSS pixels. Only when nothing else names the spot. | `{ x: 600, y: 110 }` |

Roles you can use: `button`, `link`, `textbox`, `checkbox`, `radio`, `combobox`, `tab`,
`menuitem`, `option`, `heading`, `img`, or any ARIA role. Add `index: 1` (counting from 0) to
pick a later match when `matches` is more than 1.

Find names with the browser tool's own page reading (`read_page`, `find`, an accessibility
snapshot), not from a screenshot.

## Options

| Option | Default | Effect |
| --- | --- | --- |
| `label` | none | Text beside the pointer. Keep it to a short instruction: "Click Save". |
| `ttl` | `10000` | Milliseconds before it goes away by itself. `0` keeps it until the person clicks it, presses Escape, or you clear it. |
| `style` | `'finger'` | `'cursor'` draws an arrow cursor and no ring. |
| `color` | `'#72c485'` | Color of the finger, ring and outline. |
| `highlight` | `true` | Draws an outline around the element. |
| `scroll` | `true` | Scrolls the element into view first. |
| `dismissOnClick` | `true` | Removes the pointer when the person clicks the element. |

For a step the person may take a while over, pass `ttl: 0`.

## Checking it landed

Every call returns a plain object. Read it before telling the person to click.

| Reply | Meaning | What to do |
| --- | --- | --- |
| `ok: true` | Drawn. `matched` names what it found. `matches` counts the candidates that fit as well as it does; `others` counts weaker ones (a prefix or partial name). `id` names this pointer. | If `matched` is not what you meant, or `matches` is above 1, narrow the target or add `index`. `others` alone needs nothing. |
| `reason: 'not-found'` | Nothing visible fits. `candidates` lists the nearest clickable names. | Pick from `candidates`. Open the menu or panel first if the element lives inside one. |
| `reason: 'bad-selector'` | The CSS selector does not parse. | Fix it, or use `{ role, name }`. |
| `reason: 'bad-target'` | The target had none of the forms above. | Pass one of them. |

When the step matters, take a screenshot after pointing: the pointer shows in it, so you can see
it landed on the right control.

## Waiting for the click

`agentPointer.status()` tells you what happened:

```json
{ "showing": true, "id": 1, "matched": "button#save \"save\"", "point": { "x": 148, "y": 352 } }
{ "showing": false, "ended": { "id": 1, "reason": "clicked", "matched": "button#save \"save\"" } }
```

Match `ended.id` to the `id` your `point` call returned, so you never read an old pointer's
ending as this one's. `ended` is `null` after a `point` call that found nothing. `showing: true`
with the target briefly gone means the pointer is hidden until the element comes back.

| `ended.reason` | Meaning |
| --- | --- |
| `clicked` | The person clicked the element, or pressed Enter or Space on it. Go to the next step. |
| `escape` | The person pressed Escape. Ask before going on. |
| `timeout` | `ttl` ran out before a click. Point again or ask. |
| `cleared` | You called `agentPointer.clear()`. |
| `replaced` | You called `point` again, so the new call's reply is what counts. |

Check `status()` when the person says they are done, or every few seconds while you wait. Do not
loop fast: each check is a tool call.

## Troubleshooting

- **Every position is negative, or the page is 0 x 0.** Claude Code's browser pane is hidden.
  Ask the person to show it, or set a size with `resize_window`.
- **The pointer is in the wrong place after you used `{ x, y }`.** Screenshot pixels are not page
  pixels: the screenshot is often scaled. Point at the element instead. If you must use a
  point, convert it: `x * innerWidth / screenshotWidth`.
- **The element is in an iframe or inside a web component's shadow DOM.** The pointer cannot see
  into either. Load `pointer.js` inside the iframe's own page, or point at the nearest element
  outside.
- **The pointer vanished.** Check `status().ended.reason`. A page reload also removes it, and
  then `typeof window.agentPointer?.point` is `"undefined"`: load it again.
- **`status()` has an `error` field.** One frame of tracking threw; the pointer keeps running.
  Report the message if the pointer looks wrong.
