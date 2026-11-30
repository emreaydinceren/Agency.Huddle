---
status: accepted
date: 2026-11-29
---

# A hired Agent gets new Skills of its role without a restart

The owner: "If a skill installed after agent is hired, the chief of staff should assign a newly installed skill to existing
agents based on their role." Asked how: "Chief of staff should ask permission first but it should do it during skill
installation." Asked about the restart: "What if we tell the agent in the next turn"; "Build it that way."

[ADR-0113](0113-a-role-mapping-file-adds-skills-to-pool-roles.md) said a role mapping reaches only later hires. With the shipped
mapping, most roles name Skills that are not installed when a Team is hired, so its Agents never got them. Giving them a Skill on
the Edit card restarted each one, and a restart clears what it remembers of every conversation.

## The decision

| | Decision |
| --- | --- |
| Who gives | The Chief of Staff, through the `give_skills` App Tool, which only `install-skill` grants (`SkillGrants.Grantable`) |
| When it asks | In the install question itself: the Skills to download and, for each, the hired Agents whose role names it. One yes can cover both; the Human may agree to the download and not to some Agents |
| What a call may give | One Agent per call. Only Skills its own role names (`_role`, as the type defines it now, mapped Skills included), only ones present or copyable, never a mapped Skill that grants an App Tool. Anything else is refused and nothing is written |
| How it writes | It copies the Skills into `Skills/` as a hire does, then writes `skills:` with `PersonaStore.TryReplaceText`, so a change made meanwhile is never overwritten |
| Finding the Agents | `give_skills` without `agent` lists, for each Skill, the hired Agents whose role names it and who already has it. It changes nothing |
| No restart | `PersonaSupervisor.NeedsRestart` lets through a change to `skills:` alone (`SkillsOnlyChange`): the texts with that line removed are equal and so are Model, Effort, Work Mode, Adapter, connectors and browser |
| Still a restart | When the host started with no Skill, since only then is `read_skill` not offered; and when the granted App Tools differ, since a host's tools are fixed at start |
| Telling the Agent | `SkillsChangedTurnHook` compares, before each Turn, the Skills the session was told with the Agent's file now, and says once what was added (name and description) or removed. A fresh session starts from the host's starting Skills, which its system prompt lists. The state is kept with the Room Session, so a change made while Huddle was off is told after the resume. A Skill named but not in `Skills/` is told once it arrives |
| Any writer | The hook reads the file, so a change through the Edit card or an editor is handled the same way as one by the Chief |

## Consequences

- An Agent's `skills:` and its system prompt can now differ until the session restarts for another reason. The Turn notices and
  `read_skill`, which checks the live file, cover the gap.
- `started` in `PersonaSupervisor` stays the Persona the host started with, so a later comparison is still against what the
  session really holds.
- The Human's yes is an instruction to the model, as in ADR-0113. The tool limits what a call can do instead: the Agent's own role,
  installed Skills, all or nothing.
- An Agent hired by hand has no role, so only the Human gives it Skills, on its Edit card.
- The Edit card's line under Skills now says a change restarts the Agent only if it had none before or a Skill gives it new tools.
