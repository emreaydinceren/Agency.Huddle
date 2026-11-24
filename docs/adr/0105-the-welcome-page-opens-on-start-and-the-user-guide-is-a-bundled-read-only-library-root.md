---
status: accepted
date: 2026-11-23
---

# The Welcome page opens on start and the user guide is a bundled, read-only Library root

The Welcome page is a Tab that opens each time the app starts, unless the Human unticks it, and it opens the user
guide that ships with the app. The guide is a built-in, read-only Library root, **User guide**. The full design is
[Huddle.Welcome-Specifications.md](../Huddle.Welcome-Specifications.md).

## The problem

A new Human meets an empty chat and has no obvious place to start. The user guide is in the repository's `docs/`
folder, which an installed app does not have, so the product cannot point at it.

## The decision

| | Decision |
| --- | --- |
| The page | `/welcome`, a Tab titled Welcome: five cards (User guide, What Huddle can do, Set up your profile, Hire your first Team, Open a chat), the Tabs open now, and a link to Appearance |
| When it opens | On each start, once, when `showOnStartup` is on, **whether or not a profile is saved**. A blank install's redirect of every page to the Profile tab lets `/welcome` through, so a new Human sees it first (amended before merge: the first draft excluded a first run) |
| Onboarding card | At the top, when `onboarding/START.md` is beside the application (shipped by the onboarding package) and the session is on this computer: a prompt for the Human's own AI assistant, built from the Prompt `welcomePrompt.onboarding`, with Copy. Otherwise no card, or a line to open Huddle on that computer |
| The preference | `{DataDir}/welcome.json`, `{ "showOnStartup": true }`, written by `WelcomeStore` on the first save. An absent or broken file means on |
| Opening it again | Settings › Appearance has a Welcome page section with the same switch and an **Open Welcome page** button. There is no Settings tab and no Activity bar entry |
| The guide | The build copies `Huddle.UserGuide.md`, `UserGuide/*.md` and `images/` into `UserGuide/` beside the application, laid out as in `docs/`, so the guide's relative links resolve. A built-in Library root `user-guide` (**User guide**, read only) points there when the folder exists |
| Search | The root is left out of search, as Memory backups is, so an Agent's `search` tool and Global Search do not return the guide |

## Why

- The Library already shows Markdown with its links and pictures, and already has a read-only root kind, so the guide
  needs no new viewer and no new editor.
- A copy of `docs/` beside the application ships in the same publish folder the installer packages, so no installer
  change is needed.
- Hiding the guide from search keeps the Agents' answers about the Human's own files, not about the product.
- A broken `welcome.json` never hides the page: the Human can always find it again.

## Consequences

- A refusal on the guide says why: "The user guide ships with Huddle and is replaced when Huddle updates, so it is read
  only." (`LibraryPath.ReadOnlyMessage`); Skill Sources keeps its own wording.
- A pinned root the Human names "User guide" gets the id `user-guide-2`, because `user-guide` is reserved. There is no
  migration: a root saved before this change keeps working under its new id.
- The names differ on purpose: the folder is `Welcome/` and the namespace `WelcomePrefs`, because `Welcome` is a wire
  message in Contracts.
- `LibraryRootKind.UserGuide` is appended, so no stored value moves.
- The configuration namespace is `Agency.Huddle.App.WelcomePrefs`, not `...Welcome`, because `Welcome` is the wire
  message in `Huddle.Contracts` and a namespace of that name would hide it.
