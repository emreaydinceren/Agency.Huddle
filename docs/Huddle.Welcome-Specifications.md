# Welcome page: specification

The decision is [ADR-0105](adr/0105-the-welcome-page-opens-on-start-and-the-user-guide-is-a-bundled-read-only-library-root.md). This page holds the details. The manual tests are [welcome](engineering/manual-tests/welcome.md).

## 1. What it is

A page at `/welcome` that opens as a Tab each time the app starts and sends the Human to the guide, their profile, a first Team or a chat. It is modelled on the welcome page of a code editor.

## 2. Decisions

| # | Decision |
| --- | --- |
| W1 | The page is `Components/Pages/WelcomePage.razor`. Its Tab key is `welcome`, its title **Welcome**, its icon `welcome` |
| W2 | The cards are fixed in markup, not a component: **User guide**, **What Huddle can do**, **Set up your profile**, **Hire your first Team**, **Open a chat**, in that order |
| W3 | The only preference is `showOnStartup`, and it is saved the moment the switch is flipped |
| W4 | The page has no Activity bar entry and no Settings tab. It is reached on start and from Settings › Appearance |
| W5 | The user guide is a built-in, read-only Library root and is not searchable |

## 3. The page

| Part | Behaviour |
| --- | --- |
| Switch | **Show welcome page on startup**, a `SettingSwitch` bound to `WelcomeStore.ShowOnStartup` |
| User guide | Opens `LibraryLinkQuery.BuildPageUri("user-guide", "Huddle.UserGuide.md")` |
| What Huddle can do | Opens `LibraryLinkQuery.BuildPageUri("user-guide", "FeaturesSummary/Features-&-Capabilities.md")`: the feature overview, bundled in the same root as the guide (section 7) |
| Set up your profile | `/settings/profile` |
| Hire your first Team | `/teams/build`, the page **Build a team** in the Teams view opens |
| Open a chat | `/`, the root chat |
| Recent | The open Tabs except Welcome, at most six, each opening its address |
| Appearance | A link to `/settings/appearance` |

## 4. The startup rule

`TabPersistence.OnAfterRenderAsync` (first render only, so never while prerendering) opens `/welcome` and navigates to it after the stored Tabs are restored, when all of these hold:

- `WelcomeStore.ShowOnStartup` is true;
- no restored Tab already has the key `welcome`.

The Human's profile need not be saved. A blank install redirects every page to Settings › Profile (`MainLayout.RedirectFirstRun`), but `/welcome` is let through that redirect, and the Welcome Tab opens from the first render, so a new Human is shown the page and its onboarding card (section 8) first. Every other address is still redirected until the profile is saved.

**Focus and the arriving Tab.** The Welcome Tab is kept (permanent), so pressing a card never replaces it. It takes focus, and the browser navigates to `/welcome`, only when the Human arrived at `/` or the profile is not saved (a first run). Any other arrival, such as a link to `/rooms/abc`, keeps its page: that Tab is kept so Welcome cannot replace it, Welcome opens beside it, and the arrival stays active. "Open Welcome page" on Appearance also keeps the Tab it was pressed in, then opens and shows Welcome kept.

It runs once per layout, so a re-render never opens it again after the Human closed it.

## 5. The store

`WelcomeStore` (`Welcome/WelcomeStore.cs`, namespace `Agency.Huddle.App.WelcomePrefs`) keeps `{DataDir}/welcome.json`:

```json
{ "showOnStartup": true }
```

- An absent file is normal, means true and is never created by a read. The first save writes it with `AtomicFile.WriteText`.
- A malformed file, or a value that is not true or false, means true and sets `LoadError`.
- The file is watched, so a hand edit reaches the page. `Changed` is raised after a save or an edit that changes the value.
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

## 8. The onboarding card

The first card, above the User guide card, offers a prompt the Human pastes into their own AI assistant, which then reads `onboarding/START.md` and takes over. It needs the onboarding package (emre/Huddle PR 790), which ships `onboarding/` beside the application's binaries; until then the file is absent and the card is not drawn.

- **Wording** lives in one place, the Prompt `welcomePrompt.onboarding` (Settings › Prompts, group "Welcome page: prompt you paste"), filled in by `OnboardingPrompt` (`Welcome/OnboardingPrompt.cs`), which is `SkillPromptBuilder`'s pattern. The first sentence, `Help me set up Agency.Huddle. Read "…" and follow it.`, is the one the installers print and must stay.
- **Values.**

| Placeholder | Source | When missing |
| --- | --- | --- |
| `{{start}}` | `Path.Combine(AppContext.BaseDirectory, "onboarding", "START.md")` | No card at all |
| `{{running}}` | "Huddle is running at {address}. Its data folder is", the address being `GatewayListener.AppUrl`, else the first unmanaged address of `BoundServerAddresses.Of(server)`, then `BootstrapLinks.NormalizeListenAddress` (never the browser's address) | "Huddle's data folder is" |
| `{{data}}` | `Path.GetFullPath(TeamOptions.DataDir)` | Always there |
| `{{installLine}}` | A new line, `Its install folder is "…".`, the install folder being the parent of `AppContext.BaseDirectory` only when it holds `release-info.json` | The line is left out (a source run) |

- **Rules.** Full paths in double quotes, never `%LOCALAPPDATA%` or `~`. No stop token, no bootstrap link, no secret: the assistant reads the token from `instance.json` and asks for its own link. Shown only to a session that came in over loopback (`GatewayClaims.Ingress`); a remote session sees "Open Huddle on that computer to use guided onboarding."
- **Copy** is `PromptClipboard.CopyAsync`, and the text is shown in a read-only block. Copy path (WSL) is not offered.
- **Words beside it:** "Paste this into an AI assistant that can run commands on this computer, such as Claude Code, Claude Cowork, Codex or GitHub Copilot. Claude Sonnet at medium effort is plenty." Agents run on the Human's own Claude account and cost money, and the assistant says what a click costs before it is pressed. Huddle sends nothing anywhere; the text only goes to the clipboard.

## 9. Tests

`WelcomeStoreTests`, `OnboardingPromptTests`, `WelcomePageTests`, `WelcomeStartupTests`, `FirstRunRedirectTests`, `TabKeysTests` (Welcome), `UserGuideRootTests`, and the Settings and Library panel tests that list roots.
