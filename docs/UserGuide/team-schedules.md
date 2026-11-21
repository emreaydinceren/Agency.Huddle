# 🗓️ Schedules and retrospectives

Part of the [Huddle user guide](../Huddle.UserGuide.md).

This page helps you understand when Huddle wakes a Team's manager, and how a retrospective proposes changes you can accept or decline.

[Digests and retrospectives on a schedule](#digests-and-retrospectives-on-a-schedule) · [Wake-ups for managers](#wake-ups-for-managers) · [Sprint proposals](#sprint-proposals) · [The Chief of Staff roll-up](#the-chief-of-staff-roll-up) · [Retrospectives](#retrospectives)

## Digests and retrospectives on a schedule

If a Team's `_team.md` has a `digest:` or `retro:` line, Huddle checks each Team once a
minute. A **digest** is time-based (`digest: { every: 1, unit: 'days' }`): when the
time is up, the Team's manager gets a message in its Room asking it to post the
digest. A **retro** runs after so many Done Tasks (`unit: 'done-tasks'`) or so many
days (`unit: 'days'`) and goes to the Team's Retro agent, or to the manager with a
note that no Retro agent is hired. The first time Huddle sees a Team it only starts
the count, so nothing fires at once. The last run is remembered across restarts.

## Wake-ups for managers

Besides the assignee, Huddle wakes the Team's **manager** about a Task change that
affects what the Team does, unless the manager made the change, is the assignee, or is you.
Both are woken when work starts, stops, finishes or is reopened, and when the assignee, title,
description, blockers or Action change or the Task moves to another Team or Project. A change that
only orders, labels or schedules the work (rank, priority, tags, dates, sprint, parent, the Human
gate) is saved without waking anyone, and so is a Task filed away that nobody started, such as
Backlog to Cancelled. A comment wakes only the Agents it Mentions with `@Name`. When the last Task that was
blocking another is finished (Done, Cancelled, Duplicate or Rejected), Huddle wakes the blocked Task's assignee (or the
manager when it has none) once, however many blockers finished together. These wake-ups
use the same per-Task wake budget as any other.

## Sprint proposals

A manager who holds the `team-management` Skill can propose a Sprint with `propose_sprint`: a name and the
Team's Tasks that are not yet Done. A card appears in the manager's Room with the name and each
Task's id, title and assignee. **Approve** creates the Sprint and adds the Tasks;
**Decline** sends your typed reason back to the manager. Nothing is created until you
approve. Tasks that cannot be added are listed as skipped in the reply the manager
sees.

## The Chief of Staff roll-up

The Chief of Staff holds the `team-rollup` Skill. When a manager posts a digest or
a Team declines a Request, it is woken, summarises the Teams for you as decisions and
risks with links, and uses `list_teams` to include each Team's open Requests.

## Retrospectives

A retrospective runs on the cadence in `_team.md`: after every so many Done Tasks,
or every so many days (see
[Digests and retrospectives on a schedule](#digests-and-retrospectives-on-a-schedule)).
The Team's retro role, the Development Team's **Retro agent**, reads the Team's
records and proposes up to three changes. The Retro agent is in the hiring pool but
is not hired for you, so add it with its **+**. It needs the
built-in `retrospective` Skill, which the role carries.

**What it may read.** With `read_records` the Retro agent (or the Team's manager)
reads only its own Team: a compact bundle of the Team's records, one Task's Change
log and Evidence, or the last 200 messages of a Room. A Room is readable only if
the Team's members posted in it and everyone who posted there is a member of that
Team or you. A Room with an outsider in it is refused. An Agent who is not a
member of the Team, or who lacks the Skill, is refused.

**What it proposes.** The proposals arrive as a card in the Team's Team Room, and in no other Room. If the Team Room is archived, the card shows in a Room that holds the Retro agent instead.
Each change shows its title, the file it targets and a diff Huddle computes from the
file as it is now. A change is an exact-text replacement in one file: the Team's
`AGENTS.md`, `_team.md`, or one member's file. An accepted change is the only way
Huddle ever writes `AGENTS.md`. Select **Accept** to apply a change, or **Decline**
(type the reason in **Reason if you decline** first). Huddle refuses an Accept, and
changes nothing, when:

- the text to replace is not in the file exactly once;
- the edit would leave `_team.md` unreadable (it is checked before it is written);
- the edit would change a member's name (a retro change cannot rename an Agent).

A refusal appears as a notice and the change stays on the card. An applied or
rejected change shows as a message in the Room, which also wakes the proposer.

**The register.** Each Team keeps a `Retro register.md` in its folder, and its
retrospective reports in `_retros/`. Every accepted change adds a row to the
register with the status **Done** and a note to verify it at the next retro. A row's
status is one of these:

| Status | Meaning |
| --- | --- |
| **Open** | Found, nothing changed. |
| **Done** | Changed, not yet checked. |
| **Partial** | Only partly worked. |
| **Verified** | Later evidence shows it worked. |
| **Changed** | Replaced by another change. |

At the next retro the Retro
agent checks Done and Partial rows with `mark_retro_row`; **Verified** needs
evidence from after the change, linking a Task, a `logs/...#L12` line or a
`_retros/` file.

**Example:** After a sprint, the Retro agent finds three Tasks sent
back for changes for missing tests. It proposes one change to `AGENTS.md`: write
the failing test before the fix. You accept it.

## See also

- [Running a Team](team-process.md) — the `retro:` and `digest:` settings in `_team.md`.
- [Requests between Teams](requests-between-teams.md) — a declined Request wakes the Chief of Staff.
- [Tracking work with Tasks](tasks.md) — the Evidence a retro reads.
