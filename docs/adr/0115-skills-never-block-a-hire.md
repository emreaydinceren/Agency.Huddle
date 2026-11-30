---
status: accepted
date: 2026-11-29
---

# Skills never block a hire, and one file maps Skills to roles

The owner's rules: a Skill that is not on this computer is left off a hire, never a reason the hire waits; and every
role-to-Skill reference lives in one place, `rolemapping.json`.

[ADR-0112](0112-packs-are-removed-and-a-role-names-its-skills.md) put a role's Skills in the hiring pool's
`skillRefs`, and [ADR-0113](0113-a-role-mapping-file-adds-skills-to-pool-roles.md) added the role mapping file for
Skills added later. A Skill that came from the pool still turned a card to **Needs setup** when it was not downloaded,
and the hire waited for the Human to paste a prompt into an AI tool. Two places named Skills for a role, with two rules.

## The decision

| | Decision |
| --- | --- |
| Not ready | A Skill that is not ready on this computer (not downloaded, broken, withdrawn, unknown) is left off the card, the draft and the hire. It is never a reason for **Needs setup**. This covers a Skill the Human hand-picked on a draft. The hire says nothing in the page; the log has one line naming the role and the reason |
| Needs setup | Only a name conflict or no logged-in adapter for the role's tier. A Skill never causes it |
| One place | Every role's Skills are in `HiringPool/rolemapping.json` (embedded, plus the user's file), built-in Skills included (`team-management`, `browser-check`, `retrospective`). The Development Team's roles are mapped there too. The Team-type rule adds built-ins as well: `request-confirmation` for a role that covers verify, and the Second Brain Skills (`ingest`, `wrap-up`, `brain-check`) for a manager |
| Built-in Skills of a role | A built-in Skill (one Huddle ships) that an Agent's role carries is always on at run time (owner decision, 2026-11-29). The file need not list it, so it cannot be taken away by editing the file, and the Agents tab never lists it as a recommended Skill. A session's Skills are the file's `skills:` followed by those built-ins it does not hold, found through the Agent's `_role` and the Team type of each of its Teams (`BuiltinRoleSkills`). An Agent with no role, no typed Team or no matching role has none. They count as held from the start: they are in the starting Skills, so `SkillsChangedTurnHook` never tells them as added or removed, and an Agent whose role carries one is never taken to have started with no Skill, so adding a plain Skill to it does not restart it. A change to a Team's type reaches a running Agent at its next start. Nothing written to an Agent's file, the profile card's list or `give_skills` changes |
| Pool | A hiring pool names no Skills. `skillRefs` in any `hiringpool.json`, shipped or the user's, is reported in **Problems** ("Skills for a role belong in rolemapping.json") and ignored. The job's `skills` tag list is not a Skill reference and is unchanged |
| Built-in source | A ref with the source `builtin` must name a built-in Skill, and the reverse. Both files may name a built-in Skill (owner decision, 2026-11-29), and it gets its App Tools in either. The user's file only adds: it can never remove a Skill the shipped mapping gave a role |
| App Tools | A mapped Skill that grants App Tools is left off unless it is built in. A built-in one is Huddle's own, so `team-management` is given to a manager. A third-party Skill granting tools is still left off ([ADR-0113](0113-a-role-mapping-file-adds-skills-to-pool-roles.md)) |
| Custom roles | A role the Human writes in the Build a team page (`custom-roles.json`) keeps its own Skills; it is not in the hiring pool, so `rolemapping.json` does not apply to it. Its Skills are left off a hire by the same not-ready rule |
| A recommended Skill that is not installed | The Team page's Agents tab shows, on each Agent's card, the Skills its role recommends and it lacks (`rolemapping.json` only), as "Recommended missing skills:" followed by the Skills on one comma-delimited line in the role's order, each as source:name (the bare name when the role gives no source), a broken or withdrawn one as "source:name (not available)", and one "Get missing…" button that only opens Settings › Skills › Get more (owner decision, 2026-11-30). The card gives nothing: an Agent gets a Skill from the Chief of Staff (`give_skills`, [ADR-0114](0114-a-hired-agent-gets-new-skills-of-its-role-without-a-restart.md)) or by the Human ticking it on the Agent's Edit card. The tab's notice reads "N Agents are missing recommended skills." |
| Where to get one | The profile card's folded **Not downloaded** group links to Settings › Skills › Get more, in place of a per-Skill Copy prompt. Save of an existing Agent still asks the Human to untick a Skill that is not ready, because that edit is not a hire |

## What is removed

The setup check for Skills, the `skillPrompt.needsSetup` prompt and the placeholders only it used, the Copy prompt
on a draft card and in the role form, and the refusal that a role naming an unknown Skill got from the candidate
checker. A proposed Agent whose role names an unknown Skill is stored like any other.

## Consequences

- A hire can go ahead with fewer Skills than its role lists. The Human sees which Skills an Agent holds on its profile
  card, and installs a missing one from Get more. An Agent already hired gets it from the Chief of Staff's install question or from its Edit card ([ADR-0114](0114-a-hired-agent-gets-new-skills-of-its-role-without-a-restart.md)).
- A pool job loses its Skills when a pool file still names them. The Problems list says so.
- The existing rule that Skills the mapping adds are matched by name alone is unchanged.
