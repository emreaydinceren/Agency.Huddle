# Chat images

Prove, in a real browser, that an image linked in a Message shows scaled to the chat column, that several in a row form a grid, that a click opens a preview that steps through the Message's pictures, that a missing file and a narrow window and the Dark Theme look right, and that the list neither jumps nor fetches pictures far off screen: [ChatImages spec](../../Huddle.ChatImages-Specifications.md).

**16 tests** · 12 free · 4 paid · about 2.4 hours. Written 2026-11-20; **not yet run** by a person (CHATIMG-12 to 16 were also driven in a real browser by the agent that built the pane; see the [spec](../../Huddle.ChatImages-Specifications.md) §6.7).

Read [the manual test script](../manual-tests.md) first, then [Common procedures](common.md), which defines the terminals, procedures and oracles this page names. Both are assumed below.

> **Paid, Sonnet minimum.** CHATIMG-01, 02, 09 and 10 send real Turns to an Agent that has the browser (see [Agent browser](agent-browser.md)), so run them with [`P-LAUNCH-PAID`](common.md#p-launch-paid-) on Sonnet or better at Low effort, never Haiku. The free cases reuse the Messages those Turns leave in the Room: run CHATIMG-01 first, and keep the Room.

## Setup

1. Run [`P-BUILD`](common.md#p-build), then [`P-LAUNCH-PAID`](common.md#p-launch-paid-). Create one Agent with the browser on (the default) and open its root one-to-one under **Rooms**. Call the Room *the image Room*.
2. Use a browser with a network panel (the Network tab of the developer tools) for CHATIMG-08 and 09.
3. An Agent must write the image's **absolute** path in the Markdown for the picture to resolve, and the Agent's system prompt tells it to (the chat rules, decision D-8). CHATIMG-01 and 02 ask for the pictures **without** naming the Markdown or the path, to prove that the prompt alone does it. If an Agent still writes a relative path or only file names, the picture does not show (a known limit): record what it wrote, then ask again with "the full path".

## Tests

### CHATIMG-01 — Four screenshots linked as absolute paths show as a 2 by 2 grid

**Paid** 💰 · about 15 min

*Proves I2, I3 and §6.1: four image-only lines or paragraphs in one Message become one grid of four equal tiles, from the Agent's own screenshots.*

**Before you start**

- Setup is done. The Agent has the browser on, and any website you are happy for it to open is reachable.

**Steps**

1. In the image Room send, **without coaching** (do not mention Markdown, paths or images in the Message): "Open https://example.com in your browser, take four screenshots (the page, scrolled once, scrolled twice, and zoomed out) and show them to me here." Allow each browser step when its card asks.
2. When the reply arrives, look at the Message. Note the exact Markdown the Agent wrote by choosing the Message's copy action, or by reading the Transcript file.
3. Right-click a tile and open the picture's address in a new tab.

**Pass if — all of these**

- At step 2 the Message shows one grid with two columns and two rows, not a tall stack, and the four tiles are the same size with the pictures cropped to fit. **A grid is the expected result for this plain ask**: the prompt tells the Agent to put the pictures together on consecutive lines with no text between them and to describe them after. If the Agent wrote a heading or a sentence before each picture instead, the Message shows four stacked single pictures: record that as a miss of the prompt sentence (spec D-8), not as a renderer failure.
- At step 2 the Agent showed the pictures itself, as one Markdown image per file, with no coaching from you; a reply that only names the files ("I can't display them inline") is a **fail** of the prompt line (D-8), whatever else shows.
- At step 2 the Markdown held absolute paths (a drive letter or a leading `/`), wrapped in angle brackets as the prompt asks; record the path form the Agent chose.
- At step 3 the address starts with `/library-files/` and the tab shows the full picture.

### CHATIMG-02 — One screenshot is scaled to fit the column

**Paid** 💰 · about 8 min

*Proves I1 and §6.2: a single image is never wider than the Message body or taller than 60 percent of the window or 28 rem, and nothing scrolls sideways.*

**Before you start**

- CHATIMG-01 has passed, or the image Room is open with the Agent's browser on.

**Steps**

1. Send, without coaching: "Take one full-page screenshot of https://example.com and show it to me here." If the Agent wrote no alt text, note what it wrote; the accessible name below then reads *Open image:* followed by the file name.
2. Look at the Message. Hover the picture, then press Tab from the composer until the picture takes focus.
3. Make the window wider, then narrower, and watch the picture.

**Pass if — all of these**

- At step 2 the picture is one image inside the Message body, framed by a thin border with rounded corners, and not wider than the text column.
- At step 2 the picture's height is no more than about 60 percent of the window, and the page has no sideways scrollbar.
- At step 2 the picture can take keyboard focus as one control, and a screen reader (or the browser's accessibility tree) names it *Open image:* followed by its alt text (or the file name when it has none).
- At step 3 the picture shrinks with the column and keeps its proportions.

### CHATIMG-03 — A click on a tile opens the preview on that picture

**Free** · about 6 min

*Proves I5, I6 and §6.4: the preview opens on the picture clicked, among the Message's pictures in order.*

**Before you start**

- CHATIMG-01 has passed: the image Room holds the Message with the four-tile grid.

**Steps**

1. Click the third tile of the grid.
2. Look at the preview and its caption.
3. Close it. Click the single picture from CHATIMG-02, if you have run it, and look at the caption.

**Pass if — all of these**

- At step 1 a dialog opens over the page holding the third picture, scaled to fit the window.
- At step 2 the caption under the picture reads the tile's alt text followed by "3 of 4" (or just "3 of 4" when the Agent gave no alt text), and Previous and Next buttons sit either side of the picture.
- At step 3 a lone picture shows only its alt text, with no "n of N" and no Previous or Next button.
- At step 2 the caption is fully inside the dialog and the dialog's content has no scrollbar, with the window at 1024 by 768 and again at 800 by 600, even for a tall page screenshot.

### CHATIMG-04 — Arrow keys, Escape, a click outside and the close button

**Free** · about 8 min

*Proves I6, I7 and D-5: the preview steps by keyboard and button, stops at the ends, closes four ways, and returns focus to the tile that opened it.*

**Before you start**

- CHATIMG-03 has passed.

**Steps**

1. Open the first tile. Press the Right arrow three times, then once more. Press the Left arrow once.
2. Click the Next button until it will not go further, then click Previous once.
3. Close the preview with Escape. Open it again and close it with a click on the dimmed page outside the dialog. Open it again and close it with the close button.
4. After each close, look at which tile has the focus ring, then press Enter.

**Pass if — all of these**

- At step 1 each Right arrow moves one picture on and the caption follows ("2 of 4", "3 of 4", "4 of 4"); the fourth press stays on "4 of 4"; Left goes back to "3 of 4".
- At step 2 Next is disabled on the last picture and Previous is disabled on the first; neither wraps round.
- At step 3 all three ways close the preview.
- At step 4 the tile that opened the preview has focus again, and Enter opens the preview again on that tile's picture.

### CHATIMG-05 — A narrow window never has more than two columns

**Free** · about 5 min

*Proves I11 and §6.2: at 600 pixels wide or less the grid holds at most two columns. The app has no mobile layout, so the preview stays an ordinary dialog and is small at 375 pixels.*

**Before you start**

- The image Room holds a grid. If you can, also have a Message with three or five images (ask the Agent for three screenshots in a Turn, a paid Turn, if none exists).

**Steps**

1. Make the browser window (or the developer tools' device mode) 560 pixels wide.
2. Look at the four-tile grid, then at a three- or five-image grid if you have one.
3. Click a tile.

**Pass if — all of these**

- At step 2 the four-tile grid has two columns, a three- or five-image grid has two columns and not three, and nothing overflows sideways.
- At step 3 the preview opens and its picture fits inside the dialog, with the caption fully visible; it does not fill the window.

### CHATIMG-06 — The Dark Theme

**Free** · about 5 min

*Proves I13: the frame, the caption and the buttons read in the Dark Theme, with no light-only colour.*

**Before you start**

- The image Room holds a grid and, from CHATIMG-02, a single picture.

**Steps**

1. Open Settings, **Appearance**, and select the Dark Theme. Return to the image Room.
2. Look at the grid, the single picture and the thin frame round each.
3. Open the preview on a tile, and look at the caption and the Previous, Next and close buttons.
4. Select the light Theme and repeat steps 2 and 3.

**Pass if — all of these**

- At step 2 the frames are visible without being bright, and no tile has a white or black box behind the picture.
- At step 3 the caption text and all three buttons are readable and the disabled button is distinguishable from the others.
- At step 4 the same holds in the light Theme.

### CHATIMG-07 — A deleted file shows its alt text in muted text, not a broken picture

**Free** · about 6 min

*Proves I10 and §6.5: a picture whose file is gone is replaced by its alt text, with nothing left to click. A file already missing when the Message first renders is written as that same placeholder from the start (no `img`, no button), so the browser makes no request for it.*

**Before you start**

- CHATIMG-01 has passed, with the Message holding four tiles. Note the path of the file behind the second tile (the address from CHATIMG-01 step 3 maps to a file in the Agent's work folder under `browser-output`).

**Steps**

1. In a file browser, delete the file behind the second tile.
2. Without reloading, scroll the list so the Message leaves and re-enters the view, then look at the second tile.
3. Reload the page and look at the second tile again.
4. Click where the second tile is, then press Tab through the grid.

**Pass if — all of these**

- At step 2 or step 3 the second tile is not a broken-picture icon: it shows its alt text in muted (secondary) text, centred in a framed tile of the same shape as the others. At step 3 (the Message rendered after the file is gone) it is the placeholder at once, and the Network tab shows no request for it and none for the page's own address `/`. Record at which step it appeared.
- At step 4 nothing happens on a click on that tile, and Tab skips it.
- The other three tiles still open the preview, and the preview steps through the pictures that remain showable.

### CHATIMG-08 — At the bottom of the list, a late-loading picture does not move the view

**Free** · about 8 min

*Proves I9 and §6.3: a list that was at the bottom stays at the bottom when a picture above the fold finishes loading, and a picture that loads while the Human is reading higher up does not move what they are reading.*

**Before you start**

- The image Room holds the CHATIMG-01 Message and enough other Messages that the list scrolls. Add some by sending short text Messages if needed.

**Steps**

1. Open the developer tools, choose the Network tab, and set throttling to a slow connection with the cache disabled.
2. Reload the page. As soon as the list appears, scroll to the very bottom and stay there, watching the last Message while the pictures arrive.
3. Reload again. This time scroll up until a Message from the middle is at the top of the window and note its first line. Wait for the pictures to arrive.
4. Remove the throttling.

**Pass if — all of these**

- At step 2 the last Message stays in view at the bottom of the list while the pictures arrive; the list does not jump up.
- At step 3 the Message you were reading does not move out from under you by more than the height of one grid growing in place; record any jump you see.
- A single picture's space is held before it loads: it does not push the text below it down when it arrives (compare the text position before and after).

### CHATIMG-09 — A Room with many pictures asks only for the ones near the window

**Paid** 💰 · about 15 min

*Proves I8 and §6.3: native lazy loading means a long list of pictures is not fetched all at once, and scrolling stays responsive.*

**Before you start**

- The Agent's work folder holds one PNG (a screenshot from CHATIMG-01 will do). In the folder, copy it to 30 different names (`shot-01.png` to `shot-30.png`), so the browser cannot answer them from one cached file.

**Steps**

1. Send: "Reply with one Markdown image for each of these 30 files in your work folder, `shot-01.png` to `shot-30.png`, using each file's full absolute path, one per line, and no other text." Wait for the reply.
2. Open the developer tools' Network tab, clear it, choose to disable the cache, and reload the page. Scroll to the Message.
3. Count the requests whose address starts `/library-files/` before you scroll further. Then scroll down slowly and watch the count.
4. Scroll quickly to the end of the Message and back.

**Pass if — all of these**

- At step 3 the Message shows a grid of 30 tiles, and the number of picture requests when it first comes into view is well below 30 (only the tiles near the window).
- At step 3 the count rises as you scroll, not all at once on load.
- At step 4 the list scrolls without freezing and the tiles fill in as they come into view.

### CHATIMG-10 — An https image in chat: record what happens today

**Paid** 💰 · about 8 min

*Records the current behaviour behind the spec's open question Q-2. The spec did not change it: an `https://` image in chat still renders. This case does not pass or fail the feature; it fixes what is true now so the later decision starts from a fact.*

**Before you start**

- The image Room is open with the Agent's browser on.

**Steps**

1. Send: "Reply with exactly one Markdown image whose address is `https://example.com/favicon.ico` (any public https image works), alt text *remote test*, and no other text."
2. Open the Network tab, then reload the page and scroll to the Message.
3. Click the picture, if it rendered.

**Pass if — all of these**

- Record, in the run log: whether the picture rendered or showed its alt text; whether the Network tab shows a request to a host outside this machine; and whether the preview opened on click.
- If the picture rendered and a request left the machine, that confirms Q-2 is still open: the Human's browser fetched an address an Agent chose. Write the finding against the spec's Q-2, not as a failure of this page.

### CHATIMG-11 — A folder name with a space and an intro line still make a grid

**Free** · about 8 min

*Proves §6.1 (the intro-line split and the raw-source destination): pictures in a work folder whose Agent name has a space (`Chief of Staff`) show, and a sentence on the line above them does not break the grid.*

**Before you start**

- The Chief of Staff exists (it is created at the first start), so its work folder `Agents/Chief of Staff/work` exists under the data folder. Open any Room you can type in.
- Put two or three PNG files in a new folder `shots` inside that work folder, one of them with a space in its name (`a one.png`).

**Steps**

1. As the Human, send this Message, with each path written out in full as the file manager shows it, in angle brackets, and no blank line between the lines:
   `Here are the screenshots:` then one line `![first](<C:\...\Agents\Chief of Staff\work\shots\a one.png>)` for each file.
2. Look at the Message.
3. Send the same Message without the angle brackets and look at it.

**Pass if — all of these**

- At step 2 the Message is the sentence on its own line and, below it, one grid of the pictures (two or three tiles), with no sentence inside the grid and no tile showing literal Markdown text.
- At step 2 a click on a tile opens the preview, as in CHATIMG-03.
- At step 3 the pictures do not show as pictures: the text stays as written (a path with a space needs the angle brackets), which is why the prompt asks the Agent for them. Record what you see.

### CHATIMG-12 — A click opens the preview as a pane beside the chat when the chat panel is wide

**Free** · about 8 min

*Proves I15, I16 and §6.7: with room, the picture opens in a pane inside the chat panel, left of the Members sidebar, and the chat stays usable.*

**Before you start**

- CHATIMG-01 has passed: the image Room holds the Message with the four-tile grid. Use a window at least 1800 pixels wide, with the right sidebar open, and clear the remembered choice (in the browser's developer tools delete the `huddle.chatImagePreview` key from Local storage, then reload).

**Steps**

1. Click the third tile of the grid.
2. Look at the page, and measure the chat column and the pane with the developer tools (the Elements panel's box sizes).
3. Click the first tile of the grid while the pane is open.
4. Scroll the Messages and type a few words, including the Left and Right arrow keys, into the Composer.

**Pass if — all of these**

- At step 2 the pane is to the right of the Messages and the Composer, inside the chat panel, and the Members sidebar is still at the far right and unchanged; no dialog is on screen.
- At step 2 the Messages column is at least 480 pixels wide, the pane at least 380, the picture fills the pane without a scrollbar, and its caption (*alt — 3 of 4*) is fully visible under it.
- At step 3 the pane shows the first picture and there is still one pane: it did not close and reopen.
- At step 4 the Messages scroll, the Composer takes the typing, and the arrow keys move the caret in the Composer without changing the picture.

### CHATIMG-13 — The toggle moves the preview between the pane and the dialog, and the choice is remembered

**Free** · about 8 min

*Proves I17, §6.7 and D-14: the toggle keeps the picture and its position, and the browser remembers the last choice.*

**Before you start**

- As CHATIMG-12, with the pane open on the third tile.

**Steps**

1. In the pane's header press **Show in front**.
2. In the dialog's title bar press **Show beside the chat**.
3. Press **Show in front** again, close the dialog, and reload the page.
4. Click a tile.

**Pass if — all of these**

- At step 1 the dialog opens on the same (third) picture with the same caption, and the pane is gone.
- At step 2 the pane returns on the same picture and the dialog is gone.
- At step 4, after the reload, the dialog opens, not the pane, although the window is wide. Pressing **Show beside the chat** and reloading again makes a click open the pane.

### CHATIMG-14 — A panel too narrow for the pane closes it quietly and opens the dialog by the rule

**Free** · about 10 min

*Proves I18, I19 and D-15: the rule follows the chat panel's width, not the window's; a narrowing never pops a dialog over the Human and a widening never reopens anything.*

**Before you start**

- As CHATIMG-12 (the choice cleared, a window 1800 pixels wide, the right sidebar open).

**Steps**

1. Click a tile so the pane opens. Click into the Composer and type a few words.
2. Make the window narrower, to about 1280 pixels, with the right sidebar still open.
3. Make it wide again.
4. With the window at 1100 pixels and the sidebar open, click a tile and look at the dialog's title bar. Leave the dialog open, make the window wide (1800), and look at the toggle again; narrow it again.
5. Close the dialog, close the right sidebar (the top bar's sidebar button) and click a tile again.

**Pass if — all of these**

- At step 2 the pane simply closes. No dialog appears, the Composer keeps its focus and its words, and the Messages are not moved.
- At step 3 nothing opens by itself.
- At step 4 the dialog opens, and its **Show beside the chat** button is disabled with the tooltip *Not enough room beside the chat*; at 1800 the same open dialog's button becomes enabled, and disabled again when narrowed. The dialog never turns into the pane by itself.
- At step 5 the chat panel is wider and the click opens the pane when the panel is 860 pixels wide or more.

### CHATIMG-15 — Keys in the pane, and Escape returns focus to the picture

**Free** · about 6 min

*Proves I16, §6.7 and D-5: the arrow keys step the pane only where they should, and Escape closes it without taking a key from anything else.*

**Before you start**

- As CHATIMG-12, with the pane open on the second tile.

**Steps**

1. Click into the Composer and press Escape, then the Left arrow.
2. Press Tab until the focus is on a tile of the grid, then press the Right arrow, then the Left arrow.
3. Press Tab into the pane's Next button and press Enter until it disables, then press the Left arrow.
4. Press Escape.

**Pass if — all of these**

- At step 1 the pane stays open and shows the same picture: the Composer keeps its keys.
- At step 2 the picture changes with each arrow, and the caption's *n of 4* follows.
- At step 3 the picture steps back after the Next button disabled itself, so the keys still work, and the pane shows a visible focus ring while focus is parked on it.
- At step 4 the pane closes and the focus is on the tile that last opened it.

### CHATIMG-16 — The list stays at the bottom as the pane opens and closes, and the pane looks right in Dark

**Free** · about 8 min

*Proves §6.7 (the width re-stick) and I13: the split changes the list's width without making the list lose the bottom; the pane uses Theme colours.*

**Before you start**

- As CHATIMG-12, with the Messages scrolled to the very bottom.

**Steps**

1. Click a tile so the pane opens, then close it.
2. Scroll the Messages up a little, so the bottom is out of view, and open and close the pane again.
3. Switch to the Dark Theme with the top bar's toggle and open the pane.

**Pass if — all of these**

- At step 1 the Messages are still at the very bottom after the pane opens and after it closes.
- At step 2 the Messages stay where they were: they are not pulled to the bottom.
- At step 3 the pane's border, header, buttons and caption read clearly in Dark, with no light patch.

---

Back to [the manual test script](../manual-tests.md).
