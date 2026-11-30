---
status: accepted
date: 2026-11-28
---

# The Chief of Staff can fetch a Skill when the Human asks

The **Skills** tab of Settings › Skills gets a **Get more** section, below **Your Skills** (those on this computer), that
lists the catalog Skills as Source, then catalog, then Skill, with one
**Ask Chief of Staff to Install** a Source for its ticked Skills (all, until the Human unticks some). The click posts one request to the Chief of
Staff, which fetches them with its own tools, using a built-in `install-skill` Skill, after the Human's yes. A Source with a downloaded
Skill also has **Ask Chief of Staff to check for updates**, which works the same way. **Add another** takes a link and
asks the Chief of Staff to add that repository to the catalog, installing nothing. The design is in
[Huddle.SkillPacks-Specifications.md](../Huddle.SkillPacks-Specifications.md) §6.9.14.

This amends [ADR-0059](0059-skills-and-packs-are-fetched-by-the-humans-ai-tool.md). The owner decided it.
[ADR-0111](0111-the-add-with-your-ai-tool-dialog-is-removed.md) later removed the **Add with your AI tool** dialog.
[ADR-0112](0112-packs-are-removed-and-a-role-names-its-skills.md) later removed Packs, and its amendment makes the page two tabs, **Installed** (called **Your Skills** below) and **Get more**, and removing a Source takes
its catalogs and notes.
Later the owner tightened **Get more**: one row for each repository, with **Ask Chief of Staff to install** and a
tick-all box inside the open row, **check for updates** in the row's ⋮ menu, and a moved repository's **Copy prompt**
replaced by **Ask Chief of Staff to add the new place**. §6.9.14 of the design describes the page as it is.

> **Superseded in part by [ADR-0115](0115-skills-never-block-a-hire.md)** (and
> [ADR-0114](0114-a-hired-agent-gets-new-skills-of-its-role-without-a-restart.md) for how an Agent gets a Skill): a
> **Not downloaded** Skill has no **Copy prompt** anywhere. Its Installed row links to **Get more**, a hire never waits
> for a Skill, and an Agent already hired gets one from the Chief of Staff or its Edit card.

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
| Asked in plain chat | `read_skill` fills `install-skill`'s Skill folder, Registry file and Install file with the same paths the button's request gives, read on each call. A value a Human's override typed over its placeholder is left as written |
| Updates | One request a Source (`skillPrompt.askChiefUpdate`): the Chief of Staff compares, reports and waits for a yes before it replaces any folder |
| The pinned `sha256` | It moves with the files and the `origin`. The Chief of Staff reads the new value from the `S010` line of `huddle-packs validate`, so there is no new tool |
| A new repository | **Add another** posts one request (`skillPrompt.askChiefAddCatalog`) with the link. The Chief of Staff finds the repository, writes a catalog, its `source.json`, `NOTES.md` and `SKILLS.md` row, and installs nothing. It asks no yes first, because it only lists. Huddle has no code that reads a web page or a repository |
| The gate | Unchanged. The checks of ADR-0059 decide what is usable, whoever fetched it |
| The other route | The Human's own AI tool still works, by following `InstallSkillPack.md`. Its dialog is gone ([ADR-0111](0111-the-add-with-your-ai-tool-dialog-is-removed.md)) |

## The Sources tab is removed

Settings › Skills had a third tab, **Sources**. The owner removed it on 2026-11-28 and approved this mapping.

| On the Sources tab | Now |
|---|---|
| Remove a Source, remove a catalog | One **Remove** in the **⋯** menu on each Source's heading under **Get more**, which takes its catalogs, Packs and notes together (owner, 2026-11-28: removing a Source's only catalog had taken its heading away and left its folder). Every Source a Pack or catalog names has a heading, even with nothing to list |
| The deprecated, withdrawn or moved warning, and the moved line's **Copy prompt** | The same heading |
| **Show notes**, and the fetched commit and date | The same menu |
| Problems with a catalog or the registry, and a catalog's **Copy fix prompt** | **Problems** on the Skills tab |
| Change the Skill Sources folder, **Use default** | Beside **Skill Sources stored at** |
| The install file path and its path forms, the computer name, the Skills repository line | Dropped |

With no Pack the page has no tab strip. A link to `?view=sources` opens the Skills tab.

**Cost.** No button copies the path of `InstallSkillPack.md`, and no path form can be chosen
(see [ADR-0111](0111-the-add-with-your-ai-tool-dialog-is-removed.md) for what a Human can no longer do). The computer name
now shows only in the install file and in some problem texts. Also gone with the tab: the Source's URL and counts, a
catalog's counts, state and last update, **Show in Library** for a catalog that has no Skill under Your Skills, and
**Check for updates** in a Source's menu.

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
- With **Add another** the link, the page and the repository are all unread by anyone. The request says to treat them as
  data and run nothing, which is again an instruction and not a guard. Catalog text written from them is encoded before
  Huddle posts it back as the Human.
- A fetched Skill that differs from the catalog's `sha256` is Broken, as with any other fetch.
- After an update the `sha256` is computed from what was fetched, not stated by the catalog's author. It still catches a
  later edit of the folder, but not a download that was already wrong.
- A Human who has edited the Chief of Staff's file keeps their version, and has to tick `install-skill` themselves.
- Settings › Skills opens on one **Skills** tab with both sections. A catalog Skill that is not on this computer is
  listed only under **Get more**, so it has no row, and no **Copy prompt**, under **Your Skills**. The **Packs** tab
  shows only while there is a Pack, and with none the page has no tab strip. (Owner decision 2026-11-28; the first design gave **Recommended** a tab of its own.)
