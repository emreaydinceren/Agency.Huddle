# Huddle.ChatImages — Design Specification

**Date:** 2026-11-20 · **Status:** Built (on `feat/chat-images`; the text below describes the
build, and where the first draft differed the build won; the manual cases are
[CHATIMG-01 to 16](engineering/manual-tests/chat-images.md), not yet run by a person; §6.7, the pane beside the chat, was added and driven in a real browser the same day) · **Builds on:**
[ChatUploads](Huddle.ChatUploads-Specifications.md) §3 (which deferred inline thumbnails),
[AgentBrowser](Huddle.AgentBrowser-Specifications.md) (where an Agent's screenshots come from) ·
**Vocabulary:** [language.md](engineering/language.md)

This is the design for **pictures in the chat transcript**. A Message that links one or more
images shows them scaled to fit the chat column, a run of several images shows as a grid, and a
click opens the image large in a preview. It is written for the engineers or agents building it,
with no memory of the conversation that produced it. Read §5 for the shape and Appendix A for
the ordered, test-first task list.

> [!IMPORTANT]
> Two pages are binding before any code in this spec is written:
> [rules.md](engineering/rules.md) before editing `src/Huddle.App`, and
> [agents/CSharpPrinciples.md](../agents/CSharpPrinciples.md) for every C# file. A new
> piece of UI also follows [UXDesignGuidelines.md](engineering/UXDesignGuidelines.md): reuse a
> shared component before adding one, and update `wireframes.md`.

---

## 1. Goal

1. **One image fits the column.** It is never wider than the Message body and never taller than
   a set share of the viewport. Nothing overflows sideways.
2. **Several images form a grid.** Two or more images written together in one Message show as a
   grid of equal tiles, not a tall stack.
3. **A click opens a preview.** The full image, scaled to the window, with a way to close it and to
   step through the other images of the same Message.
4. **A long transcript stays light.** Images outside the viewport are not fetched or decoded
   until they are about to be seen, and a late-loading image never moves what the Human is reading.
5. **No new Message field.** The Message stays plain text; the images are the Markdown the Agent
   or Human already wrote (ChatUploads principle 4).

---

## 2. Example use cases

| # | Situation | What must happen |
| --- | --- | --- |
| I1 | An Agent opens a website, takes one screenshot and replies with `![home page](browser-output/home.png)` | One image, scaled to the column width, with its alt text as the tooltip |
| I2 | The Agent takes four screenshots and lists them one per line in one Message | A 2 x 2 grid of four tiles |
| I3 | The Agent separates the four images with blank lines | The same 2 x 2 grid: consecutive image-only paragraphs merge (§6.1) |
| I4 | The Agent writes a sentence between two images | Two single images, not a grid: text breaks the run |
| I5 | The Human clicks a single image | A preview opens with the full image, scaled to the window |
| I6 | The Human clicks the third tile of a grid | The preview opens on the third image; Left and Right arrows (and two on-screen buttons) move through the four |
| I7 | The preview is open | Escape, a click outside the image, or the close button closes it; focus returns to the tile that opened it |
| I8 | The Human scrolls a Room with 200 screenshots | Only images near the viewport are requested; the Human can scroll at once |
| I9 | The Human sits at the bottom of the Room and an image above the fold finishes loading | The view does not jump; if the Human is at the bottom, it stays at the bottom |
| I10 | The image file is missing or not an image Kind | A text placeholder with the alt text, not a broken-image icon; nothing is left to click. A file already missing when the Message renders is written as the placeholder from the start, with no `img`, so the browser requests nothing |
| I14 | The Human asks an Agent to show screenshots or any image it made | The Agent replies with Markdown images using the files' full absolute paths, because its prompt says to (D-8); without that line a live Agent replied with bare file names |
| I11 | A narrow window (600px and below) | The grid drops to two columns at most. The app has no mobile layout, so the preview is the same dialog (at 375px it is small, about 311 x 238) and does not fill the window |
| I12 | The Human uploads `chart.png` and the Message carries its path | The path link still opens the file in the Library (ChatUploads U17); the image does not render inline unless the Message holds a Markdown image |
| I13 | A Dark Theme | The tile frame, the preview scrim and the buttons use the Theme tokens; no new colour literal |
| I15 | The Human clicks a picture in a Room whose chat panel is wide (1800px window, Members sidebar open) | The picture opens in a **preview pane** inside the chat panel, to the right of the Messages and the Composer and to the left of the Members sidebar; the Transcript still scrolls and the Composer still takes typing (§6.7) |
| I16 | The pane is open and the Human clicks a picture of another Message | The pane shows that picture; no second pane, no flicker of close and reopen |
| I17 | The Human presses the "Show in front" button in the pane's header | The same picture and position open in the modal dialog; the dialog's "Show beside the chat" button returns it. The choice is remembered in this browser |
| I18 | The pane is open and the window narrows, or the Human opens the Members sidebar, so the chat panel is under 860px | The pane closes quietly: no dialog pops over the Human, who may be typing, and focus stays where it is. Nothing reopens when the panel widens; the next click opens by the rule. A dialog that is already open stays a dialog |
| I19 | The Human clicks a picture in a panel that is too narrow for a pane (1100px window with the Members sidebar open) | The dialog opens, as before; its "Show beside the chat" button is disabled with a tooltip saying why |

---

## 3. Non-goals

| Not in scope | Why |
| --- | --- |
| **Turning a bare path link (ChatUploads U17) into a thumbnail** | A separate step. It would change what every existing upload Message looks like; decide it after the grid is proven |
| **Zoom, pan, rotate, download or delete in the preview** | The Library already opens the file for those. The preview is a larger look, nothing more |
| **Video, PDF or SVG previews** | SVG is refused by uploads for safety (ChatUploads U7); the others are not images |
| **Uploading images to the Agent differently** | What the Agent receives is the PromptBlockPlanner's decision and does not change |
| **A custom IntersectionObserver or any JavaScript for loading** | The browser's native lazy loading does it (§6.3, D-3). The script that was built does three other things: stay at the bottom, swap a failed image for its alt text, and catch the click |
| **A Subject panel in the right sidebar, or a second modal, for the side preview** | The picture belongs to the chat panel; the right sidebar is for what a page applies to (§6.7, D-13) |
| **A draggable divider between the Messages and the pane** | Built as a fixed split: the resize handles that exist are tied to the sidebars and the Tasks columns; no new drag code (§6.7, D-16) |
| **EXIF orientation** | The width and height come from the file header and ignore the orientation tag, so a rotated photo can reserve a box of the wrong shape until it loads ([known-limits.md](engineering/known-limits.md)) |

---

## 4. Design principles

1. **Let the browser do it.** `loading="lazy"`, `decoding="async"`, `aspect-ratio` and
   `object-fit` are platform features. A script is added only for the one thing the platform has
   no answer for: the preview's keyboard stepping (MudDialog has none), keeping the list at the
   bottom, the alt-text swap and the click, each described in §6.
2. **Reuse the dialog.** The preview is a MudBlazor dialog opened through `IDialogService`, the
   way the rest of the app opens one, not a hand-built overlay.
3. **Reserve space before the bytes arrive.** The layout of a message must be knowable without
   the image, or the scroll position drifts.
4. **Group by the Message's own text.** A grid is decided from the Markdown, at render time, with
   no stored state.

---

## 5. The shape

```text
Markdown (Message.Text)
  -> MarkdownRenderer (+ MarkdownRenderer.ChatImages.cs), chat render only (an explicit `chatImages` flag on
     `Render`: `MarkdownView` passes it for chat, never for a Task's Description, comment or Evidence, whose
     images keep their pre-chat-images rendering: an unresolved path is `src="#"`, no button, no grid)
       one image          -> <p><button class="chat-image-button" aria-label="Open image: ...">
                               <img class="chat-image" loading="lazy" decoding="async" [width height]></button></p>
       a run of 2+ images -> <div class="chat-images" data-count="N"> <button>...</button> ... </div>
       an image in a link -> the <img class="chat-image" ...> alone, no button
       an image whose address is refused ("#": a local path that does not resolve or whose file is missing)
                          -> <span class="chat-image-missing">ALT</span>, no button and no img; still one image for grouping
  -> MessageList                 (the list's one click listener, in scroll.js, calls OpenImagePreviewAsync)
  -> ChatImagePreview.OpenAsync  -> ChatImagePreviewDialog (MudDialog: image, caption, previous / next)
                                    + chat-image-preview.js (Left / Right keys)
```

The built shape of a single image is `<p><button type="button" class="chat-image-button"
aria-label="Open image: ALT"><img src alt class="chat-image" loading="lazy" decoding="async"
[width height]></button></p>`. `ALT` is the alt text, or the file name when there is none, or
"image". `width` and `height` are written only when the size is known and the image is not a grid
tile.

CSS lives in `room.css` beside `.message-body` (the file that already styles message content);
nothing is added to `app.css`.

---

## 6. Subsystems

### 6.1 Grouping (MarkdownRenderer)

A **run** is one or more paragraphs in the Message body in which every inline is an image, a
soft or hard line break, or whitespace. Paragraphs that are directly adjacent siblings and each
a run merge into one (`MarkdownRenderer.ChatImages.cs`, `GroupImageRuns`, applied to the document
and to every block that holds blocks, such as a list item or a quote). A run of one image renders
as a single image in its button; a run of two or more renders as
`<div class="chat-images" data-count="N">` holding one button per image. Any other inline (text,
a link that is not an image) in the paragraph means it is not a run (I4).

**An intro line does not defeat the grid.** `Here are the screenshots:` on the line above the pictures,
with no blank line, makes one paragraph that mixes text and images. `SplitImageLines` splits such a
paragraph at its line breaks: when two or more pictures sit on consecutive image-only lines (each line
only images and whitespace), those lines become their own paragraph, which `GroupImageRuns` then turns
into a grid, and the text lines before and after become paragraphs of their own. A lone image line
among text lines stays where it is as a single image, text between two image lines breaks the run, and
images on a line with text are untouched. It applies in a list item or a quote as well. Hard line
breaks keep their kind inside the text that is left.

An image that sits inside a link keeps the link: it gets `class="chat-image"`, `loading` and
`decoding` (and `width` and `height` when known) but no button, since a button may not sit inside
an anchor. The click does not open the preview for it.

`data-count` drives the columns in CSS (§6.2); the renderer sets no other layout.

**Chat has no image path today (Q-1, answered).** `RewriteRelativeLinks` runs only when a Library
note is being rendered (`noteLibrary` and `from` set). The chat render passes neither, so a chat
`![](path)` goes straight to `IsSafe`, which admits only `http:`, `https:`, `mailto:`, `?library=`
and Task, Room and Team addresses; a local path becomes `src="#"`. The chat's `LinkLibraryPaths`
resolves an absolute path in plain text or a code span, but never an image. So the build adds a
chat image rewrite (`ResolveImagePaths`, run only when the chat passes its resolver): an image
whose URL is an absolute path `ResolvePath` accepts **and whose file exists** becomes the trusted
`/library-files/<root>/<path>` href, using the same trust token. An image the resolver declines,
or whose file is missing, keeps today's `IsSafe` handling, which makes its address `#`; a chat
image whose address is `#` is then written as `<span class="chat-image-missing">` (§6.5), never as an
`img` (a browser would request the app's own root page for `src="#"`). The only new trusted shape is a path inside a Library root, which the
`/library-files/` endpoint re-checks (Kind by bytes, SVG refused). An Agent must therefore write
an **absolute** path for the image to resolve (see [known-limits.md](engineering/known-limits.md)).

**The destination is read from the Message's own text, not from the parsed link.** CommonMark turns a
backslash before punctuation into the punctuation alone, so the parsed address of
`C:\Huddle\App_Data\Agents\Bob\work\.shots\a.png` is `...\work.shots\a.png` (the same for a segment
that starts with `_ - . ( [ # @ ~ $ & +`). A Windows path never means an escape, so `ResolveImagePaths`
cuts the destination out of the raw Markdown by the link's source span (`RawDestinationOf`), drops one
pair of enclosing `<` `>`, and hands that to `ResolvePath`; the parsed address is only the fallback when
the link has no usable span. The same rule is why the prompt asks for angle brackets: an address cannot
hold a space unless wrapped in `<...>`, and a Work Dir is `Agents/<Persona Name>/work`, so a name like
`Chief of Staff` has spaces in every picture's path.

**Chat only, by an explicit flag.** The whole chat image step (resolving the path, the lazy `img` in its
button, the grid) runs only when `MarkdownRenderer.Render` is called with `chatImages: true`. The chat's
`MarkdownView` passes it; a Task's Description, comment and Evidence (`TaskText`, and `ToTaskHtml`) do not,
because they have no click handler, no stylesheet rule and no preview, so a resolved image there would be
a dead button. Their images render as they did before chat images existed.

### 6.2 Sizing and the grid (CSS)

| Rule | Value |
| --- | --- |
| Single image | `max-width: 100%`, `max-height: min(60vh, 28rem)`, `width: auto`, `height: auto`, `border-radius: var(--hu-radius-card)` |
| Grid | `display: grid`, `gap: 8px`; columns by `data-count`: 2 -> 2, 3 -> 3, 4 -> 2, 5 and over -> 3 |
| Grid tile | `aspect-ratio: 16 / 10`, `object-fit: cover`, `width: 100%`, no max height |
| Narrow viewport | at 600px and below the three-column grids drop to 2 columns (I11) |
| Frame | a 1px `var(--ink-line)` border |
| Missing or failed image | `span.chat-image-missing`: secondary text in a framed 16 / 10 tile, centred; 20rem wide at most when single, filling its cell in a grid |

The button around each image carries no extra styling (no border or background, `cursor: pointer`).
`.chat-image-button` has no focus rule of its own in `room.css`; whatever focus outline the
browser or the app's global styles give a button applies. Colours come from the existing Theme
tokens.

### 6.3 Loading and layout stability

Every chat image gets `loading="lazy"` and `decoding="async"`. Native lazy loading defers the
request until the image is near the viewport (the distance is the browser's, tuned to connection
speed), so a Room of 200 screenshots requests only a screenful. A decoded image that scrolls
far away can be discarded by the browser under memory pressure; Huddle does not rely on that.

**Layout shift is the real risk here, not request count.** `scroll.js` keeps a list at the
bottom with `scrollTop = scrollHeight`, so an image that grows after the jump leaves the Human
above the bottom. Two defences, both required:

1. **Known size.** The renderer adds `width` and `height` to the `<img>` when the dimensions are
   known, so the browser reserves the box. `LibraryReferenceResolver.ResolvePath` reads them for
   an existing file with an image extension, through `ImageSizeCache`, which reads the first 64
   bytes of the file (enough for a PNG, GIF or WebP) and reads on, up to 64 KiB, only for a JPEG whose
   frame header is not within them, through `ImageHeaderReader` (PNG, JPEG, GIF, WebP, told apart by
   `LibraryFileKinds.ImageContentType`). A streaming draft re-renders every settled Message on each
   token, so the cache also answers existence and size from memory for a short time to live (2
   seconds, on an injected `TimeProvider`) with no disk access at all; after it, one stat checks the
   file's length and last-write time and only a changed file is read. A deleted or created picture is
   therefore noticed within 2 seconds. A zero-length file (which is also what a named pipe reports),
   a device and a folder named like an image are never opened, because opening a pipe would block the
   circuit. The size travels on `LibraryReference.Size` (an `ImageSize`, `null` when
   unknown or unreadable; nothing throws on bad bytes). A grid tile gets no `width` or `height`,
   because its `aspect-ratio` is fixed. EXIF orientation is ignored.
2. **Stay at the bottom.** `scroll.js` `watchImages(el, dotnetRef)` is called once after the
   `MessageList`'s first render. It puts three listeners on the list element itself: a capturing
   `load`, a capturing `error` and a `click`, plus a passive `scroll` listener that remembers whether the
   list was at the bottom (by the time `load` fires `scrollHeight` has already moved). A chat
   image that finishes loading while the list was at the bottom scrolls it to the bottom again.
   `unwatchImages(el)` removes them when the list is disposed.

### 6.4 Preview

A single image and each grid tile is a `<button class="chat-image-button">` wrapping the
`<img>` (keyboard focus, Enter and Space open it, the label "Open image: ALT" read by a screen
reader). A click is caught by the one `click` listener on the message list (`scroll.js`), which
collects the pictures of the *same Message* (the images in a button inside the clicked
`.message-body`, in order, skipping any whose `src` is `#`), remembers the clicked button, and
calls `MessageList.OpenImagePreviewAsync(images, index)` with each picture's `src` and alt text.
A second click while a preview is open is ignored. `ChatImagePreview.OpenAsync` then drops any
picture whose `src` is not a path on this server or an `http` / `https` address (`#`, empty,
protocol-relative, any other scheme, or one holding a control character such as a tab or line feed,
which a browser strips and so could turn `/<tab>/host` into `//host`) and opens the dialog on the
clicked one.

`ChatImagePreviewDialog` is a MudBlazor dialog through `IDialogService` (full width,
`MaxWidth.ExtraExtraLarge`, the close button, Escape and a click outside close it). It shows the
picture scaled to fit the window (`max-width: 100%`, `max-height: calc(100vh - 12.5rem)`, `object-fit: contain`,
the 12.5rem being the dialog's margins, title bar, padding and caption, measured) between the previous and next buttons, which are drawn only when the Message has more than one
picture and disable at the ends (D-5). The **caption sits under the picture**, not in the title
(a MudDialog title does not follow a step): a lone image shows only its alt text (nothing when it
has none); several show "ALT — n of N", or "n of N" without alt text. Left and Right arrows step
through `chat-image-preview.js` (`attach` and `detach`, a `keydown` listener on the document while
the dialog is open, ignoring keys pressed with Alt, Ctrl, Meta or Shift), which calls
`ChatImagePreviewDialog.Step`. The stepping state is `ChatImagePreviewModel`. When the dialog
closes, `scroll.js` `focusImageOpener` puts focus back on the button that opened it, once the dialog
has left the page; if its wait (about a second) runs out with a dialog still on the page, focus is left
alone, so a newer preview is not robbed of it. Each dialog gives `attach` and `detach` its own token, and
`detach(token)` removes the handler only when the token is the one that attached it, so an older dialog's
late disposal cannot remove a newer dialog's arrow-key handler.

The dialog content is a column that does not scroll (`overflow: hidden`), and the picture's cap leaves
room for the caption, so the caption is fully inside the dialog: measured in a real browser at 1024 x 768
(caption bottom 722.1 against dialog bottom 730.1, after the toggle joined the title bar) and at 800 x 600 (554.1 against 562.1), with a tall
screenshot and `scrollHeight` equal to `clientHeight`. (The first build capped the picture at `85vh` and
the caption fell outside the dialog at 1024 x 768, with an inner scrollbar.)

The dialog uses the same `/library-files/` URL as the tile, so the browser serves it from cache.

### 6.5 Failure

A local path whose file is already missing when the Message renders (or that no Library root holds)
is not rewritten, so its address is `#`; the renderer then writes `<span class="chat-image-missing">`
holding the alt text (or "Image unavailable" when it has none, escaped) from the start, with no button
and no `img`. A live run showed why: `<button><img src="#">` made the browser request the app's own
root page as an "image" before the error swap. In a grid the span is a plain child of `.chat-images`
and counts as one image for run detection.

An `.chat-image` that errors later (the file was deleted after the Message rendered, the Kind is not an
image) is replaced, button included, by the same span, set as text, never as markup. The one
capturing `error` listener on the list does it, and `watchImages` also sweeps the images that had
already failed before it attached. The sweep skips a `loading="lazy"` picture the browser has not
requested yet (no `currentSrc`): a deferred picture is not a failed one. Nothing is left to click or tab
to (I10); CHATIMG-07 records both.

### 6.6 The Agent's prompt

The feature includes one line in the chat rules every Agent reads (`systemPrompt.chatRules` in
`PromptCatalog`): to show the Human a picture, put it in the reply as a Markdown image with its full
absolute path **wrapped in angle brackets** (a folder name may contain spaces), the file must exist
inside the Agent's work folder (copy it there first if it was saved elsewhere), and several pictures go
together on consecutive lines of their own with **no text between them and a blank line before the
first**, described after; the chat shows them together as a grid. The example path is Windows style
(`![what it shows](<C:\full\path\to\file.png>)`) because the product is Windows-first; an Agent on
another system writes its own absolute path. See D-8.

### 6.7 Preview pane beside the chat

The preview has two **presentations** of one state: **Side** (a pane inside the chat panel) and **Front** (the dialog of §6.4,
unchanged). `ChatImagePreviewHost` wraps the Room's Transcript, notices and Composer, draws them as the left column
(`.room-chat`) and, while a preview is open in Side, the pane (`ChatImagePreviewPane`, `.chat-image-pane`) as the right column,
both inside `.room-split` (`Chat.razor`). The Members / Tasks right sidebar is a different region and is not touched: the pane
publishes no Subject and uses none of its panels.

**The rule (`ChatImagePreviewPlacement`, a pure type).** Side needs the measured width of `.room-split` (the chat panel, which
already excludes the right sidebar when it is open) to be at least **860px**: 480px for the Messages plus 380px for the pane.
Exactly 860 fits, 859 does not. Then, in order:

1. Width not measured yet: Front.
2. Width under 860: Front, whatever the preference.
3. The Human's stored preference is Front: Front.
4. Otherwise (preference Side, or none): Side.

The preference is the last toggle, kept per browser in `localStorage` (`huddle.chatImagePreview`, `side` or `front`) through
`BrowserStorage`. A narrow panel does not change it, so a Human who chose Side gets the pane on the next click once the panel is
wide again, and a Human who never chose gets the default (Side when it fits). A Human who chose Front stays in Front. The rule
decides where a preview **opens**; it never moves one that is already open (D-15).

**Lifecycle.** The host owns one state (the pictures and the position) for the Room. A click while it is open only replaces the
pictures and the position: in Side the pane repaints, never closes and reopens. Close (the pane's button, or Escape with focus in
the pane or on a picture's button) ends it. Leaving the Room ends it (a change of the host's `RoomId`, or its disposal; the chat column stays mounted, so the
Composer and the cards are not rebuilt on a Room switch). The Human's toggle moves the state between pane and dialog without
losing the position; stepping in either keeps the host's position current, so there is no flicker back to the clicked picture.
When the panel narrows below 860px while the **pane** is open, the pane closes quietly: no dialog opens over the Human (they may
be typing), focus is not moved, and the open's task completes with false so the list does not take focus back. Widening opens
nothing. A dialog already open stays a dialog whatever the width. The host handles no event by re-rendering (`IHandleEvent`) and
its markup is fixed, so a step or toggle never re-renders the Transcript; a test counts renders. Each dialog showing is a
`DialogRun` with its own reference and its own "handed over or ended" flag, so a late continuation of an older dialog cannot
close, clear or finish a newer one, and a dialog that was superseded before its reference arrived is closed at once. Focus goes back to the opening picture on close, through the
same `focusImageOpener` as for the dialog, which now focuses with `preventScroll`: a focus that scrolled the list to an
off-screen tile moved the list off the bottom when the pane closed (seen in a real browser).

**Measuring.** `chat-image-preview.js` exports `watch(element, ref)` and `unwatch(element)`: one `ResizeObserver` on
`.room-split`, reporting the floored width (859.6 is not 860) to `OnPanelWidth` at most once per 100 ms; and one `keydown` listener on the same
element. The listener acts only while a pane is on the page, only for Left, Right and Escape with no modifier, and only when the
event target is inside the pane or is a picture's button, never when it is an input, textarea, select or editable element, so the
Composer, a menu and another dialog keep their keys. C# does no layout work: the width arrives, the rule above is evaluated, and
nothing is re-rendered unless the presentation changed.

**Stay at the bottom.** Opening the pane narrows the Transcript. `scroll.js` `watchImages` also observes the list's width and,
when it changes while the list was at the bottom (the same recorded flag the image `load` handler uses), scrolls to the bottom
again.

**Pane content.** A header (the caption's "Image" title, the toggle, the close button), the picture (`object-fit: contain`, filling
the room the header and caption leave, so the pane never scrolls), the caption under it, and Previous and Next beside the picture
for 2 or more pictures, disabled at the ends (D-5). The model, `ChatImagePreview.Prepare` and its address filter are the ones the
dialog uses. A picture that fails to load shows its alt text in the muted `.chat-image-missing` style. After a step that lands on
an end, focus moves to the pane itself, because the button that was pressed has just disabled itself and a disabled control drops
keyboard events.

**The dialog's toggle.** The dialog gets the same button. When the panel is too narrow for Side the button is disabled (a Human
cannot ask for what does not fit). MudDialog renders its title once, so the toggle is a component that asks the host on each
render and repaints itself when the host reports a new width; the state follows the width while the dialog is open.

**The divider is fixed, not draggable (D-16).** The two columns share the panel equally, held by their minimum widths.

### 6.7.1 Theme

Tokens only, in `room.css`. The pane has a left border of `--ink-line` and the surface ground of the page. The widths are the
rule above, measured by the observer, so there are no window media queries for it.

---

## 7. Safety

- Grouping changes the HTML shape only. The trust marker, `IsSafe` and the `/library-files/`
  endpoint's own checks (Kind by bytes, SVG refused, path inside a root) are untouched.
- The preview never builds a URL from the Message text. It receives the same already-trusted
  `src` values the renderer emitted.
- An image from outside the Library (an `https://` URL in the Markdown) keeps whatever
  `IsSafe` decides today. This spec does not loosen it. See Q-2.

---

## 8. Testing

| Layer | What it pins |
| --- | --- |
| Renderer unit tests | `MarkdownRendererChatImageTests` and `MarkdownRendererReferenceTests` (`tests/Huddle.Tests.Library/References/`): one image -> one button around one `<img>` with `loading="lazy"`; image runs -> one `.chat-images` with `data-count`; text between two images -> two singles; a resolved Library path becomes the trusted `/library-files/` URL, a missing file stays `#`; `width` and `height` from a known size |
| Dimension sniffing | `ImageHeaderReaderTests` (`tests/Huddle.Tests.Library/Library/`): width and height from PNG, JPEG, GIF and WebP headers; a truncated or unknown file gives no size and no throw |
| Component and source facts | `tests/Huddle.Tests.Library/Ui/ChatImages/`: `ChatImagePreviewModelTests` (stepping stops at the ends, caption), `ChatImagePreviewDialogTests` (bUnit), and `ChatImageSourceTests`, which pins the text of `scroll.js`, `chat-image-preview.js` and `room.css` because there is no JavaScript or CSS runner |
| Manual tests (live, paid) | [chat-images.md](engineering/manual-tests/chat-images.md) (CHATIMG-01 to 11): the screenshot scenario in I2, I5-I7, I9 |

Browser-level lazy loading and scroll stability cannot be proven in bUnit. They are manual
cases in a real browser: scroll a Room of 50 images with the network panel open and confirm
that only the visible ones are requested; load an image above the fold while at the bottom and
confirm no jump.

---

## 9. Decisions

| # | Question | Decision | The alternative it beat |
| --- | --- | --- | --- |
| D-1 | Where is a grid decided? | At render time from the Markdown, a run of image-only paragraphs | A stored attachment list on the Message (breaks principle 5) |
| D-2 | Blank-line-separated images | Merge into one grid (I3) | Only group images on adjacent lines: agents write blank lines between list items often enough that the grid would fail half the time |
| D-3 | How are off-screen images handled? | Native `loading="lazy"` + `decoding="async"` | An IntersectionObserver in JS: more code, a Blazor re-render hazard, and the platform already does it |
| D-4 | How is layout shift avoided? | Header-sniffed `width`/`height` for a single image (`ImageHeaderReader`, `ImageSizeCache`, `LibraryReference.Size`), fixed `aspect-ratio` for tiles, re-stick to the bottom on `load` | A fixed `min-height` for every image: shifts anyway when the real height differs, and wastes space for a small image |
| D-5 | Do previous / next wrap? | Stop at the ends (the buttons disable) | Wrap: easy to lose your place in four near-identical screenshots |
| D-6 | The preview | A MudBlazor dialog | A hand-built full-screen overlay: a second pattern for focus trap, scrim and Escape that the app already has |
| D-7 | Bare upload path links | Not an image in this step (non-goal) | Auto-thumbnail every path ending in `.png`: changes every existing upload Message |
| D-8 | Does the Agent know chat renders images? | Yes: the chat rules tell every Agent to write absolute-path Markdown images in angle brackets, together on consecutive lines with no text between them (§6.6). **Reason, from two paid live runs:** (1) a Sonnet Agent with the browser took four screenshots on request and replied with file names only ("I can't display them inline here"); told to "write each as a Markdown image with the full absolute path" it produced a correct 2 x 2 grid. (2) With the first prompt sentence and no coaching it showed all four, but wrote a bold heading line before each picture, so the chat drew four stacked single images and no grid; hence "no text between them, describe them after" | Leaving it to the Agent, or fixing it per Persona or Skill: the first fails (shown), the second is missed by every Agent that has no such Skill |
| D-9 | Where does the image path come from? | The raw Markdown, by the link's source span, one pair of `<` `>` dropped (§6.1) | The parsed address: CommonMark's backslash escape ate the separator in `\.shots`, `\_x` and the like, and a path with a space never parsed without brackets |
| D-10 | An intro line before the pictures | Split the paragraph so two or more consecutive image-only lines become a grid (§6.1) | Making the Agent never write one: the prompt asks for the no-text shape, but a model still writes "Here are the screenshots:" and the grid must not depend on it |
| D-11 | Do Task texts get chat images? | No: an explicit `chatImages` flag on `Render`, true only for the chat's `MarkdownView` (§5) | Letting every render with a Library resolver do it: Task Descriptions, comments and Evidence got dead buttons with no CSS or click |
| D-12 | Re-render cost of a picture | A 2 second time-to-live answer from memory, a 64 byte first read, JPEG read on to 64 KiB (§6.3); `MarkdownView` is not memoised | Memoising `MarkdownView`'s HTML on its inputs: it would also freeze a "missing" placeholder or an unlinked path until the Message changes, since the render reads the disk; the cache already removes the disk cost |
| D-13 | Where does a side preview live? | A pane inside the chat panel, owned by the Room page (`ChatImagePreviewHost`) | A Subject panel in the existing right sidebar: the owner rejected it, because the picture belongs to the chat panel and the sidebar is for what a page applies to. A second modal: it would cover the chat the Human wants to keep reading |
| D-14 | When is Side the default? | When the chat panel (measured, not the window) keeps 480px for the Messages and gives 380px to the pane: 860px | A window media query: the right sidebar can take 300px or more out of the panel without the window changing |
| D-15 | The panel narrows while the pane is open (owner decision) | Close the pane quietly; keep the preference; never open a dialog by itself and never reopen on widening | Falling back to the dialog automatically (the first build): a modal over a Human who is typing, and a flip loop at the 860 boundary |
| D-16 | Draggable divider | Not built: a fixed equal split inside the minimum widths | Reusing `resize.js` or `task-list-resize.js`: both are bound to the sidebars' and columns' own state and storage, so a reuse is a rewrite, and the owner ruled out new drag code |
| D-17 | Who owns the open preview? | One host component for the Room, with the position kept by it and told by both presentations on every step | State in `MessageList`, as the dialog had it: the pane is outside the list, and the list would have to hand state both ways |

---

## 10. Open questions

| # | Question | Why it matters |
| --- | --- | --- |
| Q-1 | **Answered by code, 2026-11-20; the rewrite is built.** Did a browser screenshot reach chat as an image? | **Not before the build, in two steps.** The file does land inside a Library root: the Agent's browser writes to `<Work Dir>/browser-output` (AgentBrowser spec), the Work Dir is `Agents/<Name>/work/`, and `LibraryPathResolver` classifies that folder (`LibraryDocumentCollector` names it). But the chat render never rewrites an image to `/library-files/` (§6.1), so `![](path)` showed `src="#"`. The build adds the rewrite. **Proven live, 2026-11-20: the Agent writes bare file names unless told** ("I can't display them inline here"); told to use Markdown images with the full absolute path it wrote exactly that and the grid rendered, every file requested once. Hence the prompt line (D-8, §6.6). **Second live run, with no coaching:** the Agent showed all four pictures but put a bold heading before each, so no grid; the sentence was tightened (angle brackets, consecutive lines, no text between, describe after). Still to prove: that the tightened sentence alone gives a grid with no coaching (CHATIMG-01 asks for it) |
| Q-2 | Should an `https://` image URL in a Message render? | **Still open, and unchanged by the build.** An `https://` image in chat still renders: `IsSafe` admits `https:` for an image the same as a link, so an Agent can make the Human's browser fetch any URL, which leaks the Human's IP and allows a tracking pixel. The build wraps such an image in the same lazy-loading button and the preview can open it (it accepts `http` and `https` addresses). Lazy loading does not fix it. Decide whether to refuse remote images in chat (default: refuse, show the alt text). CHATIMG-10 records what happens today |
| Q-3 | Cap on grid size? | 5 and over uses 3 columns; at 40 images a Message becomes a wall. Probably "show the first 9, then a `+N` tile that opens the preview", decide when seen |

---

## Appendix A. Ordered tasks (test first)

All done on `feat/chat-images`. The first live run showed an Agent writing bare file names, so the
prompt line (item 9) was added; whether it works with no coaching is CHATIMG-01.

1. [x] **Chat image rewrite** (Q-1 answered): an absolute Library path in a chat `![](…)` becomes the trusted `/library-files/` href.
2. [x] Renderer: `loading`, `decoding`, `class="chat-image"` on a single image, then the run
   grouping (§6.1).
3. [x] Image dimensions sniffed from the header; `width`/`height` on a single image.
4. [x] CSS in `room.css`: single sizing, grid by `data-count`, narrow viewport, failed image.
5. [x] `scroll.js`: stay at the bottom when an image loads; the failed-image placeholder.
6. [x] `ChatImagePreviewDialog` and the delegated click; keyboard stepping; bUnit tests.
7. [x] `wireframes.md` (the message with an image, the grid, the preview), the `UserGuide`
   paragraph, a manual-test file and its row in `manual-tests/tracker.md`.
8. [x] `docs/Index.md`'s row for this spec: Built.
9. [x] The prompt line in `systemPrompt.chatRules` (D-8), a missing image written as the placeholder span
   from the start (§6.5), and the preview sized so its caption stays inside the dialog (§6.4).
10. [x] Review and second live run fixes: the angle-bracket, consecutive-lines prompt (D-8); the raw-source
    destination (D-9); the intro-line split (D-10); the chat-only flag (D-11); the 64 byte read, the
    2 second cache and never opening a pipe or folder (D-12); the focus, lazy-sweep, control-character and
    detach-token fixes (§6.3, §6.4).
11. [x] Preview pane beside the chat (§6.7, D-13 to D-17): `ChatImagePreviewPlacement` and its tests first, then
    `ChatImagePreviewPane`, `ChatImagePreviewHost`, the dialog's toggle, `watch` / `unwatch` in
    `chat-image-preview.js`, the width re-stick in `watchImages`, `room.css`, the CHATIMG-12 to 16 cases, and the
    wireframe, code-map and user guide rows.
