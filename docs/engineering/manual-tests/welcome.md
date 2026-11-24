# Welcome page

Prove, in a real browser, that the Welcome page opens as a Tab when the app starts, on a first run as well, that its onboarding card offers a prompt only on this computer and only when `START.md` is there, that its switch is saved at once, that each card goes where it says, that Settings can open it again, and that the user guide it opens is a read-only Library root with its images.

**6 tests** · 6 free · none paid · about 1.1 hours. Written 2026-11-23; **not yet run** by a person. Design: [the Welcome specification](../../Huddle.Welcome-Specifications.md) and [ADR-0105](../../adr/0105-the-welcome-page-opens-on-start-and-the-user-guide-is-a-bundled-read-only-library-root.md).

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
- At step 2 opening any other address, such as `/rooms`, still lands on Settings › Profile until a profile is saved.
- At step 4 a Tab titled **Welcome** is open and active.
- At step 4 after closing it, moving between pages does not open it again until the app or the browser page is started again.
- Starting the browser on a link to a Room (for example `http://localhost:5100/rooms/<id>`) with a saved profile shows that Room, active, with **Welcome** open beside it and the Room's Tab not lost.
- Pressing a card on the Welcome page leaves the **Welcome** Tab open beside the page it opened.

### WELCOME-02 — Unticking the switch is saved at once and stops it opening

**Free** · about 10 min

*Proves the preference (spec §5): the switch writes `welcome.json` the moment it is flipped, and the Tab no longer opens on the next start.*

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

### WELCOME-03 — Each card goes where it says

**Free** · about 15 min

*Proves the cards (spec §3): the User guide first, then profile, Team and chat, and the Recent list.*

**Before you start**

- The Welcome Tab is open and the switch is ticked. Two other Tabs are open, for example **Settings** and **Scheduled**.

**Steps**

1. Read the five cards from the top left.
2. Press **Open the user guide**, go back, then press **See the features**.
3. Go back to Welcome and press **Open your profile**, then **Build a Team**, then **Open a chat**, returning to Welcome each time.
4. Look at **Recent**, press one entry, and follow the **Appearance** link.

**Pass if — all of these**

- At step 1 the cards read **User guide**, **What Huddle can do**, **Set up your profile**, **Hire your first Team** and **Open a chat**, in that order, and none uses the words "user", "bot" or "assistant" for an Agent.
- At step 2 the Library opens on **Huddle.UserGuide.md** in the **User guide** root and the guide's pictures are drawn. **See the features** opens **Features-&-Capabilities.md** in the same root, its links to the feature pages and the guide open, and its pictures are drawn.
- At step 3 the pages shown are Settings › Profile, the Build a team page, and the root chat.
- At step 4 **Recent** lists the other open Tabs and not Welcome itself, an entry opens its Tab, and the link opens Settings › Appearance.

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

### WELCOME-06 — The onboarding card offers the prompt only here, and only when START.md is there

**Free** · about 12 min

*Proves spec §8: the first card holds the prompt with the right paths and Copy puts exactly that text on the clipboard; no `START.md` means no card; a remote session sees a line instead.*

**Before you start**

- Setup is done, including step 3 (a fake `START.md`). The Welcome Tab is open on this computer.

**Steps**

1. Read the first card, above **User guide**.
2. Press **Copy prompt**, paste into a text editor and compare it with the block.
3. Delete `START.md`, reload and look at the Welcome page. Put it back.
4. Open Huddle from another device or through Tailscale, if one is set up, and open the Welcome page there.

**Pass if — all of these**

- At step 1 the card is titled **Set up with your AI assistant**, says "Copy and paste this into your AI assistant for guided quick onboarding.", and shows a block that starts `Help me set up Agency.Huddle. Read "` followed by the full path of `START.md` in double quotes.
- At step 1 the block names the address Huddle listens on and the data folder in double quotes, names an install folder only on an installed copy, uses no `%` or `~`, and holds no token or link with `bootstrap` in it.
- At step 2 the pasted text is identical to the block and the Prompt copied message appears.
- At step 3 no onboarding card is drawn.
- At step 4 the card is a single line, "Open Huddle on that computer to use guided onboarding.", with no prompt and no Copy button.
