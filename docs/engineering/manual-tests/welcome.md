# Welcome page

Prove, in a real browser, that the Welcome page opens as a Tab when the app starts, on a first run as well, that its assistant item offers a prompt only on this computer and only when `START.md` is there, that its switch is saved at once, that each item goes where it says, that a tick set by hand is kept and shrinks its item, that Settings can open it again, and that the user guide it opens is a read-only Library root with its images.

**7 tests** · 7 free · none paid · about 1.3 hours. Written 2026-11-23, checklist added 2026-11-24; **not yet run** by a person. Design: [the Welcome specification](../../Huddle.Welcome-Specifications.md) and [ADR-0105](../../adr/0105-the-welcome-page-opens-on-start-and-the-user-guide-is-a-bundled-read-only-library-root.md).

Read [the manual test script](../manual-tests.md) first, then [Common procedures](common.md), which defines the terminals, procedures and oracles this page names. Both are assumed below.

## Setup

1. Run [`P-BUILD`](common.md#p-build), then [`P-LAUNCH-FREE`](common.md#p-launch-free). On the free lane `<data>` is `<repo>\src\Huddle.App\App_Data`.
2. Save a profile on **Settings › Profile** if `<data>\profile.json` does not exist. WELCOME-01 starts from the first-run state on purpose.
3. For WELCOME-06 put a file named `START.md` in an `onboarding` folder beside the built `Huddle.App.dll` (for a source run, `src\Huddle.App\bin\Debug\net11.0\onboarding\START.md`; any text will do). Until the onboarding package ships, no build has one.
4. Open a browser at `http://localhost:5100`.

## Tests

### WELCOME-01 — The Welcome Tab opens on start, on a first run too

**Free** · about 10 min

*Proves the startup rule (spec §4): the Tab opens once per start when the preference is on, with or without a saved profile; the first-run redirect lets it through and still sends every other page to the Profile tab.*

**Before you start**

- Setup is done. `<data>\welcome.json` does not exist. A profile is saved.

**Steps**

1. Stop the app, move `<data>\profile.json` aside, start the app and open the browser at the root address.
2. Look at the open Tabs and the page shown.
3. Stop the app, put `profile.json` back, start it and reload the browser.
4. Look at the open Tabs and the page shown, then close the Welcome Tab and navigate to a Room and back.

**Pass if — all of these**

- At step 2 a Tab titled **Welcome** is open and active and its page shows the heading **Welcome**, though no profile is saved.
- At step 2 opening any other page in a new browser tab, such as `/tasks`, still lands on Settings › Profile until a profile is saved.
- At step 4 a Tab titled **Welcome** is open and active.
- At step 4 after closing it, moving between pages does not open it again until the app or the browser page is started again.
- Starting the browser on a link to a Room (for example `http://localhost:5100/rooms/<id>`) with a saved profile shows that Room, active, with **Welcome** open beside it and the Room's Tab not lost.
- Starting a private window on the root address with a saved profile and at least one active Room shows that Room, active, with **Welcome** open beside it.
- Pressing an item's button on the Welcome page leaves the **Welcome** Tab open beside the page it opened.

### WELCOME-02 — Unticking the switch is saved at once and stops it opening

**Free** · about 10 min

*Proves the preference (spec §5): the switch, in the page's footer, writes `welcome.json` the moment it is flipped, and the Tab no longer opens on the next start.*

**Before you start**

- A profile is saved and the Welcome Tab is open.

**Steps**

1. Untick **Show welcome page on startup**, then open `<data>\welcome.json`.
2. Close the Welcome Tab, reload the browser and look at the Tabs.
3. Edit `welcome.json` by hand to `{ "showOnStartup": true }`, save it, and look at **Settings › Appearance** in a second Tab.
4. Replace the file's text with `{ not json`, restart the app and reload.

**Pass if — all of these**

- At step 1 the file exists and reads `showOnStartup` `false`.
- At step 2 no Welcome Tab opens.
- At step 3 the switch under **Welcome page** on the Appearance tab is ticked within a few seconds, with no reload.
- At step 4 the Welcome Tab opens, because a broken file never hides it.

### WELCOME-03 — Each item goes where it says

**Free** · about 15 min

*Proves the items (spec §3): Learn (the User guide and the feature overview) and Recent at the left, beside the assistant panel and Get started (profile, Team, chat) at the right, and the Recent list.*

**Before you start**

- The Welcome Tab is open and the switch is ticked. Two other Tabs are open, for example **Settings** and **Scheduled**. No item is ticked.

**Steps**

1. Read the page from the top in a window at least 1000px wide, with the Left sidebar open. Then narrow the window to about 600px and read it again.
2. Press **Open the user guide**, go back, then press **See the features**.
3. Go back to Welcome and press **Profile**, then **Build a Team**, then **Chat**, returning to Welcome each time.
4. Look at **Recent**, press one entry, and follow the **Appearance settings** link in the footer.
5. Where `START.md` is bundled (setup step 3), read **Open it again**; under its label a caption says where to paste the commands (PowerShell on Windows, Terminal on macOS, a terminal elsewhere). Press the copy button beside `huddle stop` and paste into a text editor, then do the same beside `huddle shortcut`.

**Pass if — all of these**

- At step 1 the page shows two stacks with a clear gap between them. At the left, about a third of the width, **Learn** and **Recent** are stacked at the top. At the right, about two thirds, come **Set up with your AI assistant** in its own raised panel (when WELCOME-06 applies) and then **Get started**. The top of the **Learn** heading is level with the top of the panel. Without the assistant item the **Get started** and **Learn** headings are on the same line. At the narrow width the page is one column in the order assistant panel, **Get started**, **Learn**, **Recent**. Get started holds **Set up your profile**, **Hire your first Team** and **Open a chat**, in that order, Learn holds **User guide** and **What Huddle can do** with no checkbox, and none of the items uses the words "user", "bot" or "assistant" for an Agent.
- At step 2 the Library opens on **Huddle.UserGuide.md** in the **User guide** root and the guide's pictures are drawn. **See the features** opens **Features-&-Capabilities.md** in the same root, its links to the feature pages and the guide open, and its pictures are drawn.
- At step 3 the pages shown are Settings › Profile, the Build a team page, and the root chat.
- At step 4 **Recent** lists the other open Tabs and not Welcome itself, an entry opens its Tab, and the link opens Settings › Appearance.
- At step 1 the **See the features** button on **What Huddle can do** wears a compass icon, not the checklist glyph of the Tasks view, and the second lines are short ("Your name and avatar.", "Pick a Team type and its Agents.", "Nothing needs setting up first.", "How Huddle works, start to finish.", "Every feature, with pictures.").
- At step 5 the group holds one-line rows with an icon each: **Open** ("Start menu › Agency Huddle" on Windows, "Applications › Agency Huddle (or Spotlight)" on macOS, no row on another system), **Add a Desktop icon** (`huddle shortcut`, Windows and macOS only) and **Stop** (`huddle stop (closing the tab does not stop it)`). Each command's copy button is reachable with the keyboard, says "Copied huddle stop" or "Copied huddle shortcut", and the pasted text is exactly the command. Nothing tells you to bookmark the page.

### WELCOME-04 — Settings can open the page again and shows the same switch

**Free** · about 8 min

*Proves spec §6: Settings › Appearance has a Welcome page section with the switch and an Open Welcome page button; there is no other entry.*

**Before you start**

- The Welcome Tab is closed.

**Steps**

1. Open **Settings › Appearance** and find **Welcome page**.
2. Press **Open Welcome page**.
3. Untick the switch on the Welcome Tab, return to Appearance and look at its switch.
4. Look for a Welcome button in the Activity bar and on the other Settings tabs.

**Pass if — all of these**

- At step 2 the Welcome Tab opens and is active.
- At step 3 the Appearance switch is unticked without a reload.
- At step 4 there is no Welcome entry in the Activity bar and no other Settings tab has one.

### WELCOME-05 — The user guide is a read-only Library root that no search returns

**Free** · about 12 min

*Proves the bundled guide (spec §7): a built-in read-only root with its pictures, no write verbs, and out of search.*

**Before you start**

- The app was started from a build that has `UserGuide\Huddle.UserGuide.md` beside `Huddle.App.dll`.

**Steps**

1. Open the **Library** and find the **User guide** root. Open **Huddle.UserGuide.md**, then follow a link to **UserGuide/library.md**.
2. Right-click the root, a folder and a page, and try to edit the page.
3. Search for a sentence from the guide in Global Search.
4. On **Settings › Library** hide the **User guide** root, then show it again.

**Pass if — all of these**

- At step 1 both pages open, their links work and the pictures are drawn, not broken.
- At step 2 Rename, Move and Delete are disabled and an edit is refused with "This folder is read only."
- At step 3 no hit comes from the User guide root.
- At step 4 the root leaves and returns in the Library tree.

### WELCOME-06 — The assistant item offers the prompt only here, and only when START.md is there

**Free** · about 12 min

*Proves spec §8: the assistant item holds the prompt with the right paths and Copy puts exactly that text on the clipboard; no `START.md` means no item; a remote session sees a line instead.*

**Before you start**

- Setup is done, including step 3 (a fake `START.md`). The Welcome Tab is open on this computer.

**Steps**

1. Read the item **Set up with your AI assistant**, the first thing in the right stack, in its own panel above **Get started**. Then press **Show what gets copied** (Enter or Space on the keyboard) and read the block.
2. Press **Copy prompt** (with the block open, then again after closing it with **Hide what gets copied**), paste into a text editor and compare it with the block. Reload the page and look at the panel.
3. Delete `START.md`, reload and look at the Welcome page. Put it back.
4. Open Huddle from another device or through Tailscale, if one is set up, and open the Welcome page there.

**Pass if — all of these**

- At step 1 the item is titled **Set up with your AI assistant**, says "Copy a prompt, then paste it into an AI assistant that can run commands on this computer.", and shows **Copy prompt**, the line "Huddle sends this nowhere. It goes to your clipboard only." and **Show what gets copied**, with no block. After the press the toggle reads **Hide what gets copied**, and the block starts `Help me set up Agency.Huddle. Read "` followed by the full path of `START.md` in double quotes, with the paragraph naming the assistants under it.
- At step 2 the panel is collapsed again after the reload, and **Copy prompt** and the privacy line are in view whether it is open or closed.
- At step 1 the block names the address Huddle listens on and the data folder in double quotes, names an install folder only on an installed copy, uses no `%` or `~`, and holds no token or link with `bootstrap` in it.
- At step 2 the pasted text is identical to the block and the Prompt copied message appears.
- At step 3 no assistant item is drawn.
- At step 4 the item holds a single line, "Open Huddle on that computer to use guided onboarding.", and its tick, with no prompt and no Copy button.

### WELCOME-07 — A tick is set by hand, kept, and shrinks its item in place

**Free** · about 10 min

*Proves the checklist (spec §3, §5): a tick means "I don't need to worry about this anymore", saves at once, never changes by itself, and the switch and the ticks never lose each other.*

**Before you start**

- Setup is done, including a fake `START.md`. The Welcome Tab is open on this computer and no item is ticked (`<data>\welcome.json` has no `done`, or an empty one).

**Steps**

1. Save a profile if none is saved, and look at the **Set up your profile** item. Then tick **Hire your first Team** with the keyboard (Tab to its checkbox, press Space) and look at the row and at `<data>\welcome.json`.
2. Tick **Set up with your AI assistant**. Press the **Open a chat** item's button, return to Welcome and look at the page.
3. Untick the switch in the footer, then look at `welcome.json`. Reload the browser and look at the page.
4. Untick **Hire your first Team** and the assistant item.

**Pass if — all of these**

- At step 1 **Set up your profile** is not ticked though a profile is saved: nothing is ticked by the app. The Team item shrinks to its title in secondary ink and a quiet **Build a Team** button, stays in the same place, and keeps keyboard focus on its checkbox; `welcome.json` holds `"done": ["team"]` and `"showOnStartup": true`.
- At step 2 the assistant item is its title line only, with no prompt and no **Copy prompt**. **Open a chat** still opens the root chat and its item is not ticked.
- At step 3 the file keeps both ticks (`"done": ["assistant", "team"]`) and shows `"showOnStartup": false`. After the reload the same two items are ticked.
- At step 4 the descriptions return, and the assistant item shows its prompt and **Copy prompt** again.
- **User guide** and **What Huddle can do** have no checkbox at any time, and `welcome.json` never gains "guide" or "features".
- With the assistant ticked and shrunk, **Get started** moves up directly under it and leaves no gap.
- At 375px wide the page is one column with no horizontal scroll, and each open item's button sits under its text while a ticked item stays on one line. The Learn entries' buttons sit under their text too.
