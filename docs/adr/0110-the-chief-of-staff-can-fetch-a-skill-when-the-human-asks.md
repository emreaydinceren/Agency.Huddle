---
status: accepted
date: 2026-11-28
---

# The Chief of Staff can fetch a Skill when the Human asks

Settings › Skills gets a **Recommended** tab that lists the catalog Skills as Source, then catalog, then Skill, with
**Ask Chief of Staff to Install** beside each. The click posts the request to the Chief of Staff, which fetches the
Skill with its own tools, using a built-in `install-skill` Skill, after the Human's yes. A Source with a downloaded
Skill also has **Ask Chief of Staff to check for updates**, which works the same way. The design is in
[Huddle.SkillPacks-Specifications.md](../Huddle.SkillPacks-Specifications.md) §6.9.14.

This amends [ADR-0059](0059-skills-and-packs-are-fetched-by-the-humans-ai-tool.md). The owner decided it.

## The problem

Under ADR-0059 a Skill arrives only when the Human opens an AI tool of their own and pastes a prompt into it. A new
user who has only Huddle sees several hundred recommended Skills and no way to get one from where they are. Huddle
already has an Agent that runs on the user's own model and has tools: the Chief of Staff.

## The decision

| | Decision |
| --- | --- |
| Huddle itself | Still makes no network call for Skills. It builds no `HttpClient`, and it writes nothing on the click but a Message |
| Who fetches | The built-in Chief of Staff, with its own tools, when the Human asks. It is the only Agent that ships with `install-skill` |
| Consent | Ask first. The request and the Skill both tell the Chief of Staff to download nothing until it has said the commit, size and licence and the Human has said yes in chat |
| The request | A Prompt (`skillPrompt.askChiefInstall`, [ADR-0007](0007-model-facing-text-is-configuration.md)) posted as the Human in the direct Room, so the Human reads exactly what was asked |
| Where downloads go | `downloads` inside the Skill Sources folder; the catalog entry's `path` is set to the folder |
| Updates | One request a Source (`skillPrompt.askChiefUpdate`): the Chief of Staff compares, reports and waits for a yes before it replaces any folder |
| The pinned `sha256` | It moves with the files and the `origin`. The Chief of Staff reads the new value from the `S010` line of `huddle-packs validate`, so there is no new tool |
| The gate | Unchanged. The checks of ADR-0059 decide what is usable, whoever fetched it |
| The other route | Unchanged. The Human's own AI tool and **Add with your AI tool** work as before |

## Options

- **Only the Human's AI tool fetches (ADR-0059 as it was).** Safest and simplest to explain, but a first-time user
  has to set up a second tool before they can use a recommended Skill.
- **Huddle downloads the Skill itself.** Brings back the downloader, sign-in and repository layouts ADR-0059 removed.
- **The Chief of Staff fetches on request (chosen).** ADR-0059 rejected "an agent inside Huddle that imports" as
  duplicating the Human's AI tool. The owner chose it anyway for the new user's sake. It adds a Skill and a button,
  not a downloader.

## Consequences

- **The yes is an instruction, not a guard.** Huddle's permission guards do not stop an Agent writing under the
  Skill Sources folder or running `git clone`, so nothing in code makes the Chief of Staff wait. Only the text of the
  request and of the Skill asks it to. A first wording of the request, which ended in "Fetch exactly the commit", was
  read as the yes by a real Sonnet run, so the request now says not to download yet.
- The Chief of Staff reads text from the repository it fetched. The Skill tells it never to follow instructions written there.
- A fetched Skill that differs from the catalog's `sha256` is Broken, as with any other fetch.
- After an update the `sha256` is computed from what was fetched, not stated by the catalog's author. It still catches a
  later edit of the folder, but not a download that was already wrong.
- A Human who has edited the Chief of Staff's file keeps their version, and has to tick `install-skill` themselves.
- Recommended is the first and default tab of Settings › Skills.
