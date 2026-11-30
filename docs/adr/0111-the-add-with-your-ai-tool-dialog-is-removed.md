---
status: accepted
date: 2026-11-28
---

# The "Add with your AI tool" dialog is removed

> **Amended by [ADR-0112](0112-packs-are-removed-and-a-role-names-its-skills.md):** Packs are removed too, so the **Add a Pack** and **Find Packs** rows below no longer apply, and
> there is no **Packs** tab.
> A moved Source's **Copy prompt** was later replaced by **Ask Chief of Staff to add the new place**
> ([ADR-0110](0110-the-chief-of-staff-can-fetch-a-skill-when-the-human-asks.md)).
>
> **Superseded in part by [ADR-0115](0115-skills-never-block-a-hire.md):** the row **Kept** below no longer holds for
> **Copy prompt**. A Skill that is not downloaded has no **Copy prompt** on a row, a card or in the role form; its row
> and the profile card's **Not downloaded** group link to Settings › Skills › Get more, and the Agent gets the Skill from the
> Chief of Staff (`give_skills`, [ADR-0114](0114-a-hired-agent-gets-new-skills-of-its-role-without-a-restart.md)) or from
> the Edit card. **Copy fix prompt** on a Broken catalog still stands.

Settings › Skills no longer has the **Add with your AI tool** dialog or any way into it: **Import skill** on the
**Skills** tab, **Add with your AI tool** on the Pack bar and the Packs empty state, **Check for updates** on the Pack
bar and **Find more Packs** on the Agent card. The owner decided it: the Chief of Staff does this job now.

This amends [ADR-0110](0110-the-chief-of-staff-can-fetch-a-skill-when-the-human-asks.md), which kept the dialog
beside the Chief of Staff. [ADR-0059](0059-skills-and-packs-are-fetched-by-the-humans-ai-tool.md) still holds: Huddle
fetches nothing, and any AI tool that follows `InstallSkillPack.md` can add to `SKILLS.md`.

## The decision

| | Decision |
| --- | --- |
| Removed | The dialog, its five entry points, and the prompts `skillPrompt.findForRole` and `skillPrompt.update` |
| Kept | **Copy prompt** and **Copy fix prompt** on rows and cards, **Copy prompt** on a moved Source, and their prompts |
| Kept | The Chief of Staff's buttons and **Add another** (ADR-0110) |
| Kept | `InstallSkillPack.md`, which every copied prompt names by its Windows path |
| Saved Prompt overrides | No migration. A saved override of a removed key is listed as unknown on Settings › Prompts and ignored, as for any other removed key |

## Copy path is removed too

The owner removed the unreachable **Copy path** menu the same day, its WSL path choice with it. It sat only on the
**Packs** empty state, and the **Packs** tab shows only while there is a Pack (ADR-0110), so no Human could reach it.
The empty state went with it for the same reason, as did `PathFormat`, `PathFormatChoice` and the sentences for the
menu. The form was held in memory for one browser circuit, so no saved choice exists on disk and nothing needs
migrating. The Pack concept is unchanged.

## What has no button now

| Task | What is left |
| --- | --- |
| Add a Skill from a link or folder | Ask the Chief of Staff in its Room |
| Add a Pack | An AI tool of the Human's own, following `InstallSkillPack.md`. `install-skill` makes no Packs |
| Find Packs for a role | Ask an Agent or an AI tool in your own words |
| Check a Pack's Source for updates | **Ask Chief of Staff to check for updates** covers only a Source's downloaded catalog Skills. A Source with Packs and no catalog has no update check in the app |
| Copy where `InstallSkillPack.md` is | Any **Copy prompt** or **Copy fix prompt** button: the prompt it copies names the file |
| Get that path in the WSL (`/mnt/…`) or forward-slash form | Nothing: every prompt carries the Windows path, so a Human whose AI tool runs under WSL converts it by hand |

## Consequences

- A user with no Chief of Staff has no in-app way to add a Skill that no row or card names.
