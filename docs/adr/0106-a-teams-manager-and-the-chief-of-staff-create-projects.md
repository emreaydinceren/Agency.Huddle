---
status: accepted
date: 2026-11-25
---

# A Team's manager and the Chief of Staff create Projects

A Team's manager, and the Chief of Staff, create a Project with the `create_project` tool, with no Human approval.
This amends [ADR-0098](0098-a-team-has-a-manager-and-a-member-playbook.md), which kept creating a Project for the
Human alone.

## The problem

Under ADR-0098 a manager that met an ask too large for a few Tasks could only suggest a Project and wait. The Project
is the container a mission needs, so the work stopped on a folder the Human had to make by hand.

## The decision

| | Decision |
| --- | --- |
| Who may | A Team's manager, in a Team it manages, and the Chief of Staff, in any Team. The same rule as writing Team Memory ([ADR-0071](0071-memory-is-written-through-the-memory-tool-and-team-memory-by-its-manager.md)) |
| The tool | `create_project`, with `team` and `project`. It makes the folder through the same code as the **New Project** button, so the name rules are the same: an existing or archived name and a reserved name are refused with the reason |
| Approval | None. No Accept, no Needs You ask |
| Who is offered it | Every Persona, whenever Tasks or the Library is on, as the button is. It is not gated by a Skill: the role check inside the tool is the gate, so a manager named during a session needs no restart |
| When | Only for work too large for a few Tasks, and the creator tells the Human what it started and why. This is Playbook text, not code |
| The mission | A manager that started the Project creates the mission Task in it, assigned to itself, and writes `mission.md` |
| What stays the Human's | Archiving and renaming a Project, and its Needs You level. No tool does any of these |

## Why

- A Project is one empty folder that the Human can rename or archive, so a wrong one costs little to undo.
- The tool returns only after the Project is known to Huddle, so a `create_task` naming it straight afterwards files
  into it.

## Rejected

| Alternative | Why not |
| --- | --- |
| A Proposal the Human accepts first | The wait is what this record removes |
| A Skill that grants the tool | The Chief of Staff and every manager would each need it, and a manager is named by a Team's file, not by a Skill |
| Every member creates Projects | Starting a piece of work is part of running a Team |
| A Needs You level that gates it | Nothing leaves the Team and nothing is spent by making a folder |

## Consequences

- The Manager Huddle rules name `create_project`, and the shipped Manager Playbook tells the manager to start a
  Project rather than suggest one.
- A Team with a customized Manager Playbook keeps its own text. The Huddle rules reach every manager.
- This record adds no migration. An installed Chief of Staff follows the existing rule: an untouched file is updated at
  start-up, and an edited one is kept, with the usual Notification that an update exists.
- A new Project has no Needs You level of its own, so it follows its Team's.
