---
status: accepted
date: 2026-10-08
---

# Team types are data in JSON and Markdown files

> **Amended by [ADR-0049](0049-a-hiring-pool-holds-the-jobs-and-a-team-type-lists-them.md).** Roles
> and their candidates now live in a global hiring pool; a type's `roles` name the jobs it uses,
> and presets are gone. Everything else here stands.
>
> **Amended by [ADR-0112](0112-packs-are-removed-and-a-role-names-its-skills.md):** there are no Skill packs; a job names its Skills in `skillRefs`.

A **team type** describes a kind of Team: its roles, the candidates that fill them, its
process and its skill packs. Every team type is a set of files. The built-in types ship
embedded in the app, and the user's own types live in a folder beside the data. Code knows
managers, roles, packs, gates and Requests, but never a role name. The original
Teams specification has been retired; this record, [ADR-0049](0049-a-hiring-pool-holds-the-jobs-and-a-team-type-lists-them.md)
and the [Hiring Pool specification](../Huddle.HiringPool-Specifications.md) carry the design.

## The problem

The first version of the Teams design put roles in code: a Development Team would have a
developer class, a QA class and a manager class, and a Household would need its own. Every new
kind of Team would then mean a release, and the roles of one type would leak into every
service that touches a Team. The Human wants to add a type, such as a Household or a
research group, by writing files, not by changing the app.

## The decision

**A team type is a folder with a manifest and its candidates and processes.**

```text
TeamTypes/<type>/
  team-type.json            the manifest: roles, manager, retro role, skill packs
  candidates/<role>.md      one candidate per role: who the Agent is and what it does
  processes/<process>.md    a process template a Team copies into its Process.md
```

- **Built-ins are embedded.** The two built-in types, `development` and `household`, are
  embedded resources under `TeamTypes/Builtin/`, as the SkillCatalog defaults are. A new
  built-in file needs no project change.
- **The user's folder replaces by id.** `{DataDir}/TeamTypes/<id>/` with a manifest of the same
  id replaces the built-in manifest. Candidate and process files resolve the user folder first,
  then the built-in one, so a user can add one file without copying the whole type.
- **Skill packs are files too.** `SkillPacks/*.json` are shared across types.
- **Manifests name tiers, not models.** A role says which tier it needs. The app maps a tier to
  a model through `Team:Teams:Tiers:<adapterId>:<tier>`, and no entry means the adapter's
  default model.
- **A bad type is excluded, not fatal.** `TeamTypeValidator` checks each manifest against the
  Spec's rules and returns a stable rule code. A type that fails is left out of `Types` and
  listed in `TeamTypeCatalog.Problems` with its reason, and loading never throws for bad
  content. The rule codes include `no-manager`, `many-managers`, `duplicate-role`,
  `candidate-missing`, `coverage-uncovered`, `process-missing` and `retro-role-unknown`.
- **A user type cannot reach outside its folder.** A candidate or process file is read only
  when its path stays under the type folder, and a junction or symbolic link on the way that
  resolves elsewhere (or cannot be inspected) is refused, because the string check on the path
  cannot see a link.
- **A Custom Role is written under one lock.** `UserCandidateWriter` saves the candidate file
  and extends the user's copy of the manifest inside a single `saveGate`, so two saves cannot
  interleave their manifest writes. It writes only the user's `TeamTypes` folder, never a
  built-in.
- **Hiring checks everything before it writes anything.** `HireService.StartTeamAsync` checks
  every card, name, role limit and required role, then installs the missing Skills, and only
  then hires the manager and the rest. A failed check or install leaves no Agent behind.
  A member who already exists in the same Team and role of the same type, from an earlier start
  that timed out waiting for the manager, counts as started, so a retry does not collide with it.
  *Note (2026-11-14, #562):* `StartTeamAsync` had no production caller and was removed, with its
  retry rule. The check lives on the production path now: **Approve & hire** in Build a team runs
  `HireService.CheckDrafts` (names and hire limits for the whole batch) and `EnsureSkillsAsync`
  before it creates the Team or writes an Agent; a single `HireService.Hire` checks the name, the
  role limit and the hire limits under one lock; and `TeamDuplicator` hires the manager first.
- **`FindTeam` reads, `EnsureTeam` creates.** `ITeamFolders.EnsureTeam` creates a Team folder
  and refuses a Team that already exists. `FindTeam` only locates an existing folder on disk
  and never creates one. It reads the disk, so it also finds a Team folder the catalog has not
  noticed yet. The services that work on a Team that already exists (the process gates, the
  cadence, the retro files and proposals, onboarding) use `FindTeam`; only the "new Team"
  action in the Teams navigation calls `EnsureTeam`.
- **The code stays neutral.** `RoleNeutralityTests` scans every `.cs` and `.razor` file under
  `src/Huddle.App` for the role titles and ids of the built-in manifests. A file that
  legitimately names a role is listed in `neutrality-allow.txt`, which may shrink but never
  grow. The Household type is the proof: it runs end to end with no role code.

## Rejected

| Alternative | Why not |
| --- | --- |
| Roles as C# classes or enums | Every new kind of Team becomes a release, and role names spread through the services that act on Teams |
| One database table per team type | Candidates and processes are prose the Human reads and edits, and a file is the form they already take in Agents and Skills |
| A single file per Team type holding all text inline | A process or candidate is long Markdown. Inline JSON strings are hard to read and to diff |
| A user type that must copy every built-in file | A user who wants one changed candidate would have to copy the whole type, and the copy would drift from the built-in |
| Models named in the manifest | A manifest would have to change whenever a model is retired. A tier name stays valid, and the model is picked in configuration |

## Consequences

- **A team type is changed without a build.** The Human edits a file in `TeamTypes/` and the
  catalog reloads it. A built-in can be overridden by id, and the override is visible in
  `IsUserDefined`.
- **A broken manifest disappears from the offer and says why.** The Problems list is the place
  to look, and no Team can be hired from a type that is in it.
- **The neutrality guard is a test, not a rule of style.** A new role title in app code fails
  `RoleNeutralityTests`. The allow-list has a ceiling, so it cannot quietly grow to cover
  everything.
- **Adding a type can still need code when it needs a new kind of check.** A new gate or a new
  Request kind is code, because the app enforces it. A new role, candidate, process or pack is
  files only.
