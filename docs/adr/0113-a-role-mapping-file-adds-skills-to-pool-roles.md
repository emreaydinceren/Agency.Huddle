---
status: accepted
date: 2026-11-29
---

# A role mapping file adds Skills to pool roles

> Amended by [ADR-0115](0115-skills-never-block-a-hire.md): the mapping is now the only place a role names Skills, built-in
> ones included, a Skill that is not ready never blocks a hire, and the App Tools rule below does not apply to built-in Skills.

The owner: "We need chief of staff to be able to add new mapping when it is adding new skills." Asked whether it asks
first: "Ask first".

[ADR-0112](0112-packs-are-removed-and-a-role-names-its-skills.md) left the role-to-Skill mapping only in the hiring
pool's `skillRefs` and did not decide how it grows. The user pool's `hiringpool.json` is no way to do it: a user job
replaces a shipped job of the same id, so an Agent adding one Skill would have to copy the whole job and would freeze
it.

## The decision

| | Decision |
| --- | --- |
| File | `{DataDir}/HiringPool/rolemapping.json`: `{ "schemaVersion": 1, "roles": [ { "id": "<role id>", "skillRefs": [ { "name", "source", "path" } ] } ] }`. A `skillRefs` entry is the same record the pool uses |
| Effect | It only adds Skills to a role the pool already has, after the built-in and user pools are merged. It never replaces a job, removes a Skill or creates a role. A Skill the role already names is ignored |
| Refused | An unknown role, a built-in Skill name, a name that is not lower-case letters, digits and hyphens, an entry with no name or source, an unreadable file. Each goes to the pool's **Problems**; loading never throws |
| No App Tools | A Skill the mapping adds is given only if it grants no App Tools. A Skill under `Skills/` with no `.source.json` keeps its `tools:`, so without this a mapping would hand tool access to every later hire of the role. Checked when the card is made and again when the Agent is written |
| Not available | A mapped Skill that is neither in `Skills/` nor downloaded (its Source was removed, it was never fetched, the name is wrong) is left off: no **Needs setup**, and the hire goes ahead. A failed copy of one does not stop an approval. `skillRefs` from the shipped and user pools behave as before |
| Where a skip shows | **Problems** on Settings › Team Types, worked out when the tab is drawn. A skip found only at the write is a warning in the log |
| Reload | The file is watched, and read once more when watching starts. The next hire sees the mapping. Agents already hired get a mapped Skill only through the Chief of Staff, on the Human's yes ([ADR-0114](0114-a-hired-agent-gets-new-skills-of-its-role-without-a-restart.md)) |
| Who writes it | The Chief of Staff, after the Skills are installed and only after the Human says yes to the mapping, which is a yes of its own. It suggests the roles first. It removes a mapping only when the Human asks |
| Shipped mapping | Huddle also embeds `HiringPool/rolemapping.json`, applied the same way just before the user's file. It maps Skills of the Sources listed in Get more, whose content Huddle never ships. A shipped Skill that is not installed is not a problem, so **Problems** leaves it out. The owner: "We don't ship anyone's repo we just add them to Get More and to the role - skill mapping" |
| Where that is told | Appendix D of `InstallSkillPack.md`, which Huddle writes: the file's full path, the format, the rules and the current roles with their Skills. The editable body prompt is unchanged. The **Ask Chief of Staff to Install** request points at the appendix |

## What a hire reads

A mapped Skill is matched by name only: the Skill of that name in `Skills/`, else the one a catalog lists with a
downloaded folder. `source` is not used to choose it, and neither is `path`; both only record where the Skill came from.
So a mapping meant for one Source's Skill resolves to another Skill of the same name if that one is what is there. Two
catalogs listing one name resolve to the first.

## Consequences

- "Ask first" is an instruction to the model. Huddle does not enforce it: an Agent that can write files can write this
  one.
- The role mapping is the one file under the data folder an AI tool following `InstallSkillPack.md` may write.
- The App Tools rule is about what a hire writes. An Agent already hired with a Skill gets whatever that Skill later
  grants, as with any Skill. A Human who removes a mapped Skill from a draft and adds it again has chosen it themselves.
- A role defined only by a Team type's own candidate file, and a Custom role, cannot be mapped.
- Only `rolemapping.json` is watched. A hand edit of the user pool's `hiringpool.json` still needs **Reload** on
  Settings › Team Types.
- Adding a catalog for a new repository installs nothing, so that request has no mapping step.
