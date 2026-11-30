---
status: accepted
date: 2026-11-29
---

# Packs are removed and a role names its Skills

A **Pack** was a named set of Skills for some roles, added to an Agent with one chip. The owner decided the Human does
not need to know about Packs, and that what is worth keeping is the mapping from a role to its Skills. That mapping now
lives only in the hiring pool, as each job's `skillRefs`.

This amends [ADR-0059](0059-skills-and-packs-are-fetched-by-the-humans-ai-tool.md),
[ADR-0110](0110-the-chief-of-staff-can-fetch-a-skill-when-the-human-asks.md) and
[ADR-0111](0111-the-add-with-your-ai-tool-dialog-is-removed.md). What they say about Skills, catalogs, Sources and
`SKILLS.md` still holds. What they say about Packs no longer does.

## The decision

| | Decision |
| --- | --- |
| Removed | The Packs tab, its cards and dialogs, the Pack chips on an Agent card, the `_packs` front matter key, the Pack file format and its schema, the Packs table of `SKILLS.md`, `Team:SkillsRepositoryDir`, and the checks `R008` and `P001` to `P009` |
| Not carried over | The Pack's Skill, `target-authoring`, is in no role. It stays in the shipped catalog, so **Get more** still offers it, and the Chief of Staff can map it back to a role, asking first ([ADR-0113](0113-a-role-mapping-file-adds-skills-to-pool-roles.md)). Neither Pack's `consult_when` phrase went into a role's |
| Kept | Catalogs, Sources, `InstallSkillPack.md`, the `huddle-packs` command, and the project names `Huddle.SkillPacks` and `Huddle.Packs`. Renaming them changes nothing a Human sees |
| Settings › Skills | One page with **Your Skills** and **Get more**, with no tab strip. Amended 2026-11-29, see below |
| Existing data | No migration and no notice. Installed Teams are throwaway test data |

## What an existing data folder keeps

- An Agent that listed `_packs` keeps every Skill it had: hiring wrote each Skill name into `skills:` and the phrases
  into `consult_when`. `_packs` is now an ignored key.
- A `SKILLS.md` with a Packs table still loads. Its rows are ignored, and the writer leaves them alone.
- An old `hidden.json` with a `packs` list, a user `hiringpool.json` with a `packs` list and an old move report still
  load.

## Consequences

- No one can add several Skills to an Agent with one click, or remove or update them as a set.
- Huddle no longer records which Agents got a Skill from the same set.
- A Skill that only a Pack's own `path` listed, and that was never copied into `Skills/`, is no longer listed. List it
  in a catalog to get it back.
- The one-time move no longer carries over Packs from the old `SkillPacks/` folder.
- A hire card's setup check is now per Skill. The old path skipped a Pack that was missing; a `skillRefs` Skill that is
  not downloaded makes the card say **Needs setup**. That is why `target-authoring` is in no role: naming it would have
  stopped a stock install from hiring `release-engineer`, which needs no download.
- A `developer` or `release-engineer` hired from now on has neither `target-authoring` nor a phrase about build files
  in `consult_when`.
- An AI tool can no longer be asked to make a Pack.
- Removing a Source keeps a downloaded Skill folder only when a catalog lists it. One that only a Pack row pointed at
  is not recognised, and goes with the Source's folder.
- Removing a Source leaves its old Pack rows in `SKILLS.md` and its files under `packs/`. Nothing in Huddle lists them.
- An Agent's card no longer warns about a deprecated Pack, a withdrawn Pack or a Pack no `SKILLS.md` row provides. The
  warning for a withdrawn Skill stays.
- Huddle no longer writes `row-appeared`, `row-broken` or `row-recovered` lines to a Source's `log.jsonl`; they were
  written for Pack rows only.
- The next time a Skill is hidden or unhidden, the `packs` list is dropped from `hidden.json`, which every Huddle on
  the Skill Sources folder shares. An older Huddle on that folder would show those Packs again.
- The appendices of `InstallSkillPack.md` changed letters: the roles appendix is gone, so Installed Skills, `SKILLS.md`
  today and Where to look are now A, B and C, and D is [Role mapping](0113-a-role-mapping-file-adds-skills-to-pool-roles.md).
  A prompt override saved before this that cites a letter points at the wrong appendix.

## Not decided here

Letting the Chief of Staff add a role-to-Skill mapping when it adds a new Skill was left for a later change:
[ADR-0113](0113-a-role-mapping-file-adds-skills-to-pool-roles.md).

## Amendment, 2026-11-29

The owner asked for the two parts of Settings › Skills to be tabs. The page is now **Installed** (the list this record
calls **Your Skills**, grouped by source) and **Get more**, with the selected tab in the address. Nothing else here changes.
