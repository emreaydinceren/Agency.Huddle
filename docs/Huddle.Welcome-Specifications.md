# Welcome page: specification

The decision is [ADR-0105](adr/0105-the-welcome-page-opens-on-start-and-the-user-guide-is-a-bundled-read-only-library-root.md). This page holds the details. The manual tests are [welcome](engineering/manual-tests/welcome.md).

## 1. What it is

A page at `/welcome` that opens as a Tab each time the app starts. It is a checklist: it sends the Human to their profile, a first Team, a chat, an AI assistant that sets Huddle up, and it points to the guide. The Human ticks a setup item by hand when they do not need to worry about it anymore. The two guide entries have no tick. Nothing is detected: the page never reads the profile or the Teams. It is modelled on the welcome page of a code editor.

## 2. Decisions

| # | Decision |
| --- | --- |
| W1 | The page is `Components/Pages/WelcomePage.razor`. Its Tab key is `welcome`, its title **Welcome**, its icon `welcome` |
| W2 | The items are fixed in markup, each a `WelcomeItem` (a title, a line and one button, and a tick where the item has a `DoneChanged` handler), in two groups: **Get started** (**Set up your profile**, **Hire your first Team**, **Open a chat**) and **Learn** (**User guide**, **What Huddle can do**). **Set up with your AI assistant**, where it is offered, is the primary path: it sits at the top of the same column as Get started, outside any group. The Learn entries have no tick, no done state and no stored id |
| W3 | The page keeps two things in `welcome.json`: `showOnStartup`, saved the moment the switch is flipped, and `done`, the ids of the setup items the Human ticked, saved the moment a tick is set. A tick means "I don't need to worry about this anymore"; it is never set by the app |
| W4 | The page has no Activity bar entry and no Settings tab. It is reached on start and from Settings › Appearance |
| W5 | The user guide is a built-in, read-only Library root and is not searchable |

## 3. The page

The page is 1080px wide at most, centred. The title is **Welcome**, the subtitle "Start here. Tick anything you don't need to worry about anymore." Then a grid of two stacks and a footer. The main stack is the assistant panel (where it is offered) and the group **Get started**. The side stack is the groups **Learn**, **Open it again** (only where `START.md` is bundled) and **Recent**. An item in a group sits on the page ground between hairlines, with no box around it.

- **Columns.** The page's own width decides, through a container query (`welcome-page`, not the viewport: the Left sidebar takes up to about 300px of it). From 720px of page width the grid has two columns, `minmax(0, 1fr) minmax(0, 2fr)` with a 32px gap: the side stack at the left and the main stack at the right, both starting on the same line, so **Learn** sits beside the assistant panel (the top of its heading level with the top of the panel). With no assistant item, the headings of **Get started** and **Learn** sit on the same line. Under 720px it is one column: the assistant, Get started, Learn, Recent.
- **Two stacks, not shared rows.** Each stack flows on its own. When the assistant item is ticked and shrinks, Get started moves up under it and leaves no gap.
- **DOM order** is main, then side (`welcome-main`, `welcome-side`), so a phone shows setup first; the grid areas (`grid-template-areas`) place the side stack at the left, with no `order` and no reordering of the DOM.
- **Running text** is capped at 72ch (`.welcome-item-text`); the prompt block uses the full panel width.
- **Rows** stack by the width of their own column: below 440px an open row puts its button under its text (a container query on the group and on the assistant panel), and a done row stays one line.

| Part | Behaviour |
| --- | --- |
| Item, not ticked | A checkbox at the left, the title and a line of secondary text in the middle, a secondary button at the right (below the text when its column is under 440px). The checkbox is named "{title}: I don't need to worry about this anymore" and ticking it saves at once through `WelcomeStore.SaveDone` |
| Item, ticked | The same row shrinks to one line: the title in secondary ink, no text, and the button kept but quiet. The checkbox is the same element, so keyboard focus stays on it. Unticking restores the row |
| Item, plain | An item with no `DoneChanged` handler (the Learn entries) has no checkbox, is never drawn done, and has the class `welcome-item-plain`. Its title sits flush left under the group heading, with the button at the right, or under the text when its column is under 440px |
| Get started lines | Each item's second line is about six words and its button is short, so a row stays on one line. **Set up your profile**: "Your name and avatar.", button **Profile**, `/settings/profile`. **Hire your first Team**: "Pick a Team type and its Agents.", button **Build a Team**, `/teams/build`, the page **Build a team** in the Teams view opens. **Open a chat**: "Nothing needs setting up first.", button **Chat**, `/`, the root chat |
| Set up with your AI assistant | At the top of the main stack, in its own raised panel above Get started (no group heading, so its title is an `h2`), drawn as section 8 says. Its title leads with `Outlined.SmartToy`. It has no button of its own: its Copy prompt button is in its body. Ticked, the panel stays and is its title line only |
| User guide | "How Huddle works, start to finish." Opens `LibraryLinkQuery.BuildPageUri("user-guide", "Huddle.UserGuide.md")` |
| What Huddle can do | "Every feature, with pictures." Its button wears `Outlined.Explore`, not `Outlined.Checklist`, which is the Tasks view's icon. Opens `LibraryLinkQuery.BuildPageUri("user-guide", "FeaturesSummary/Features-&-Capabilities.md")`: the feature overview, bundled in the same root as the guide (section 7) |
| Open it again | Between Learn and Recent, up to three plain one-line rows (no tick, no stored id), drawn only when `onboarding/START.md` is bundled (an installed copy; a source run sees nothing), for a remote session too. Each row is a `WelcomeItem` with a leading outlined icon (`Icon`), a short title and a second line; a command's row has a small `ActionIconButton` inline on the second line, right after the `<code>` (not in `.welcome-item-action`, so the row stays short), named "Copy {command}", that copies the command through `ClipboardCopier.CopyAsync` and says "Copied {command}". Under the group label a `Typo.caption` line (`#welcome-open-again-hint`, `OpenAgainGuide.TerminalHint(platform)`) says where to paste the commands: "Paste the commands below into PowerShell." on Windows, "... into Terminal." on macOS, "... into a terminal." on another system. The rows come from `OpenAgainGuide.Rows(platform)` by the system of the computer Huddle runs on (`OpenAgainGuide.Detect`, `OperatingSystem.IsWindows` / `IsMacOS`; the page's `Platform` parameter overrides it for tests). **Open** (`Launch`; Windows and macOS only): "Start menu › Agency Huddle", or "Applications › Agency Huddle (or Spotlight)". **Add a Desktop icon** (`InstallDesktop`; Windows and macOS only): `huddle shortcut` and its copy button. **Stop** (`PowerSettingsNew`; every system): `huddle stop`, its copy button and "(closing the tab does not stop it)". Another system sees only **Stop**. There is no bookmark advice: the page cannot load while Huddle is stopped. Commands are `<code>` |
| Recent | The open Tabs except Welcome, at most six, each opening its address |
| Footer | The switch **Show welcome page on startup**, a `SettingSwitch` bound to `WelcomeStore.ShowOnStartup`, at the left, and a link **Appearance settings** to `/settings/appearance` at the right, under a hairline |

## 4. The startup rule

`TabPersistence.OnAfterRenderAsync` (first render only, so never while prerendering) opens `/welcome` and navigates to it after the stored Tabs are restored, when all of these hold:

- `WelcomeStore.ShowOnStartup` is true;
- no restored Tab already has the key `welcome`.

The Human's profile need not be saved. A blank install redirects every page to Settings › Profile (`MainLayout.RedirectFirstRun`), but `/welcome` is let through that redirect, and the Welcome Tab opens from the first render, so a new Human is shown the page and its assistant item (section 8) first. Every other address is still redirected until the profile is saved.

**Focus and the arriving Tab.** The Welcome Tab is kept (permanent), so pressing an item's button never replaces it. It takes focus, and the browser navigates to `/welcome`, only when the first render is still at `/` or the profile is not saved (a first run). With a saved profile the first render is at `/` only while there is no active Room: otherwise `Chat` redirects `/` to the first active Room while prerendering, and that counts as an arrival at the Room. Any other arrival, such as a link to `/rooms/abc`, keeps its page: that Tab is kept so Welcome cannot replace it, Welcome opens beside it, and the arrival stays active. "Open Welcome page" on Appearance also keeps the Tab it was pressed in, then opens and shows Welcome kept.

It runs once per layout, so a re-render never opens it again after the Human closed it.

## 5. The store

`WelcomeStore` (`Welcome/WelcomeStore.cs`, namespace `Agency.Huddle.App.WelcomePrefs`) keeps `{DataDir}/welcome.json`:

```json
{ "showOnStartup": true, "done": ["profile", "team"] }
```

- The ids are the constants of `WelcomeItemIds`: `assistant`, `profile`, `team`, `chat`. The Learn entries have no id here; a `done` list that holds "guide" or "features" from an earlier build still loads, the ids are ignored by the page and kept through a save. `IsDone(id)` reads one; `SaveDone(id, done)` and `SaveShowOnStartup(value)` save, and each writes both keys, so a tick never loses the switch and the switch never loses the ticks.
- Ids are written in ordinal order without duplicates. An id the store does not know, read from the file, is kept through a save.
- An absent file is normal, means true with nothing done, and is never created by a read. The first save writes it with `AtomicFile.WriteText`. A missing `done` means nothing done.
- A malformed file means true with nothing done and sets `LoadError`. A `showOnStartup` that is not true or false means true and sets `LoadError`; a `done` that is not a list of strings means nothing done and sets `LoadError`, and `showOnStartup` keeps its own value. When both are bad, `LoadError` is the `showOnStartup` one.
- The file is watched, so a hand edit reaches the page. `Changed` is raised after a save or an edit that changes the switch or the set of ticked ids; saving the same tick twice, or an edit that only reorders the ids, raises nothing.
- It is registered as a singleton with no interface, as `AppearanceStore` is.

## 6. Opening it again

Settings › Appearance has a **Welcome page** section: the same switch and an **Open Welcome page** button, which opens the Tab and shows it.

## 7. The bundled user guide

- `Huddle.App.csproj` copies `docs/Huddle.UserGuide.md`, `docs/UserGuide/**/*.md` and `docs/images/**` to `UserGuide/` beside `Huddle.App.dll`, in the layout `docs/` has, for a build and a publish. The installer packages the publish folder, so it needs no change. The feature documentation (`docs/FeaturesSummary/`, without `UPDATING.md`) ships the same way, under `UserGuide/FeaturesSummary/`, with the pictures its pages link. Both are written for GitHub as well, so they use `<details>`, `<br>` and `<img>`; the Library draws those on this root only (ADR-0028, `MarkdownRenderer.ShippedPages.cs`), and any other HTML stays escaped.
- `LibraryRootStore` adds the root `user-guide` (**User guide**, kind `UserGuide`, read only) when that folder exists. It can be hidden from Settings › Library like the other built-in roots, and its id is reserved against a pinned root's slug.
- A refusal on the guide reads "The user guide ships with Huddle and is replaced when Huddle updates, so it is read only." (`LibraryPath.ReadOnlyMessage`); Skill Sources keeps "The Skill Sources folder is read only. Ask your AI tool to change it."
- An @-referenced guide page is labelled "user guide" in an Agent's Library documents, not as an Agent's file.
- A pinned root named "User guide" gets the id `user-guide-2`, because `user-guide` is reserved; there is no migration.
- The folder is `Welcome/` and the namespace `Agency.Huddle.App.WelcomePrefs` on purpose: `Welcome` is the wire message in `Huddle.Contracts`.
- **Known limit.** The guide links a few pages outside the bundle (`Huddle.EngineeringGuide.md`, `engineering/installer.md`, `Huddle.SecondBrain.md`, `engineering/known-limits.md`). Those links do not open in the User guide root.
- `LibrarySearchProvider` leaves the root out, as it does Memory backups, so Global Search and an Agent's `search` tool never return it. An Agent's Library context is built from the Teams, Agents and pinned roots, so the guide is not injected.
- Pictures are served through `/library-files/` like any Library root's.

## 8. The assistant item

The item **Set up with your AI assistant**, the primary path and the first thing on the page, offers a prompt the Human pastes into their own AI assistant, which then reads `onboarding/START.md` and takes over. It needs the onboarding package (emre/Huddle PR 790), which ships `onboarding/` beside the application's binaries; until then the file is absent and the item is not drawn. Not ticked, its body is the lead sentence ("Copy a prompt, then paste it into an AI assistant that can run commands on this computer."), the page's one primary button **Copy prompt**, the privacy line, and a disclosure **Show what gets copied** that opens the prompt block and the words below it. The disclosure is an `ActionButton` with `aria-expanded` and `aria-controls` and the block is drawn only while it is open (the pattern of the Build a Team role grid); it is closed on every visit and the choice is not stored. Copy prompt and the privacy line stay in view whether it is open or closed, and Copy prompt copies the prompt either way. Ticked, it is its title line only.

- **Panel.** The item sits in a panel (`.welcome-assistant`): the raised ground (`--hu-ground-raised`), a 1px `--ink-line` border, the card radius, 16px of side padding, no hairline under the row and 16px below the panel. The prompt block keeps its sunk ground, border and radius.
- **Wording** lives in one place, the Prompt `welcomePrompt.onboarding` (Settings › Prompts, group "Welcome page: prompt you paste"), filled in by `OnboardingPrompt` (`Welcome/OnboardingPrompt.cs`), which is `SkillPromptBuilder`'s pattern. The first sentence, `Help me set up Agency.Huddle. Read "…" and follow it.`, is the one the installers print and must stay.
- **Values.**

| Placeholder | Source | When missing |
| --- | --- | --- |
| `{{start}}` | `Path.Combine(AppContext.BaseDirectory, "onboarding", "START.md")` | No card at all |
| `{{running}}` | "Huddle is running at {address}. Its data folder is", the address being `GatewayListener.AppUrl`, else the first unmanaged address of `BoundServerAddresses.Of(server)`, then `BootstrapLinks.NormalizeListenAddress` (never the browser's address) | "Huddle's data folder is" |
| `{{data}}` | `Path.GetFullPath(TeamOptions.DataDir)` | Always there |
| `{{installLine}}` | A new line, `Its install folder is "…".`, the install folder being the parent of `AppContext.BaseDirectory` only when it holds `release-info.json` | The line is left out (a source run) |

- **Rules.** Full paths in double quotes, never `%LOCALAPPDATA%` or `~`. No stop token, no bootstrap link, no secret: the assistant reads the token from `instance.json` and asks for its own link. Shown only to a session that came in over loopback (`GatewayClaims.Ingress`); a remote session sees "Open Huddle on that computer to use guided onboarding." in the item, which keeps its tick.
- **Copy** is `PromptClipboard.CopyAsync`, and the text is shown in a read-only block once the disclosure is open. Copy path (WSL) is not offered.
- **Words inside the disclosure, under the block:** "Paste this into an AI assistant that can run commands on this computer, such as Claude Code, Claude Cowork, Codex or GitHub Copilot. Claude Sonnet at medium effort is plenty." Neither the item nor guided onboarding mentions cost (the assistant answers if asked). Huddle sends nothing anywhere; the text only goes to the clipboard.

## 9. Tests

`WelcomeStoreTests` (the switch, the ticks, and neither losing the other), `OnboardingPromptTests`, `WelcomePageTests` (the order: assistant, then Get started, Learn, Open it again, Recent; the prompt collapsed by default, opened and closed by its toggle, never remembered, with Copy prompt and the privacy line always in view; Open it again's gate, its Windows, macOS and other-system rows, their icons and the copy button of each command; the short lines and button labels and the Explore icon; the two stacks, main then side; no checkbox in Learn; an old file that lists "guide" as done; h2 for the assistant and h3 for the rest; each item's place ticked and not, a tick saved and shown in the same place, the checkbox name), `ReconnectModalTests` (the words of the dialog's failed state, "Huddle isn't running"), `WelcomeStartupTests`, `FirstRunRedirectTests`, `TabKeysTests` (Welcome), `UserGuideRootTests`, and the Settings and Library panel tests that list roots.
