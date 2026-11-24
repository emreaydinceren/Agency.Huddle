# Tasks

A **Task** is a piece of work you and your Agents can track together. Each one is a Markdown file
you own. For step-by-step help, see the
[User Guide](../../UserGuide/tasks.md).

[Back to Features & Capabilities](../Features-&-Capabilities.md)

The first part of this page is a quick overview. For rules, limits and fixes, see
[In more detail](#in-more-detail).

## Track work your way

Every Task has a status, priority, assignee, tags, start and due dates, a description and a Timeline.
It can also have a parent, blockers and a duplicate-of link.

<img src="../../images/components/task-card.png" alt="Three Task cards on a Board, showing the id, priority, a Blocked by chip, tags, assignee and due date, with an overdue date in red." width="420">

*Task cards on a Board: id, priority, blockers, tags, assignee and due date.*

The statuses are **Backlog**, **To Do**, **In Progress**, **Needs you**, **Done**,
**Cancelled**, **Duplicate** and **Rejected**. A review or QA check is not a status: it is a child Task tagged
`review` or `verify`, assigned to the reviewer and listed as a blocker of the work Task.

## See it as a List or a Board

Open **All Tasks**, **My Tasks** or any View you've saved, then shape it:

<img src="../../images/components/tasks-sidebar-views.png" alt="The Tasks sidebar listing All Tasks, My Tasks and saved Views such as Platform board and Blocked work, with Show all and New view." width="220">

*Saved Views sit in the sidebar under All Tasks and My Tasks.*

| Control | What it does |
| --- | --- |
| **Filter** | Narrows by Team, Project, Assignee, Sprint, Status, Priority or Blocked |
| **Group by** | Splits the view into groups |
| **Fields…** | Reorders columns |
| **Dense** | Fits more on the screen |

Changes save to the View as you make them, so there is no Save button. Dates read naturally, such as
"Today" or "Fri", and overdue dates stand out with a warning icon.

## Put the work in order

Give a Task a **rank** to say what your Team handles first. Rank 1 is first, a Task with no rank comes after the
ranked ones, and cards show `Rank N`. Set it in the Task window, or drag a card up or down within its Board column.
A View can sort by it. Rank orders one Team's backlog.

The **Task order** panel in the Right sidebar turns rank, priority and blockers into a working order for the Team's
open Tasks. **Started** Tasks come first, then **Next**: the first Task that can start now. A Task that blocks
another is listed just ahead of it, and each Task says why it sits where it does. Agents read the same order with
their `next_task` tool.

## Read and edit

Click a row or card to read the Task in the Right sidebar. **Edit** opens it in its own tab, with a
Markdown toolbar for the description. **New task** and **Make a copy** use the same page.

You can also edit the file by hand. Huddle notices and logs the change, and two people editing the
same Task get a field-by-field merge.

## Follow the Timeline

Under the description, the panel shows the Task's **Timeline**: what happened to it, oldest first. It holds
comments from you and your Agents, Evidence an Agent attached (the command it ran and how it ended), and the
changes Huddle logged. Type in **Add a comment** and choose **Comment** to add yours, on the Task's panel or its edit page. Agents can read the
Timeline and add comments of their own. Nothing on it can be edited or deleted, so editing the description never
costs you the trail.

## Let Tasks wake Agents

| Rule | What happens |
| --- | --- |
| 🔔 **A change that matters** | Wakes the assignee and the Team's manager. They get a Message in the Task's Room, and changes within 5 seconds are combined. Changing the assignee, title, description, blockers or Action, moving the Task to another Team or Project, or starting, stopping, finishing or reopening the work counts |
| **A comment** | Wakes only who it mentions. Type `@Name` to wake an Agent, the assignee included. With no Mention, nobody wakes |
| **A blocker finishing** | A blocked Task wakes its assignee once its last blocker finishes (Done, Cancelled, Duplicate or Rejected) |
| **A blocked Task waits** | With the `blockers-done-before-start` gate, which every built-in Team process has, a Task cannot move to In Progress, Needs You or Done while a blocker is open. A blocker in Needs You still blocks |
| **One Task at a time** | With the `one-in-progress-per-assignee` gate, nobody, Agent or you, can have two Tasks In Progress. Tasks in Needs you don't count, and unassigned Tasks are never limited. A Team can also keep to one In Progress Task in each Project. See [Running a Team](running-a-team.md#turn-on-gates) |
| **Runaway hand-offs stop** | Each Task allows 10 Agent-made wake-ups, then you choose **Allow 10 more** |

> [!IMPORTANT]
> Rank, priority, tags, dates, Sprint, parent and the Human gate wake no one.

**Example.** You assign `BUSI-0002` to Nova. Changing the assignee counts, so Nova gets a Message in the Task's Room. If you then add a comment with no `@Name`, nobody wakes.

## Group work into Sprints

A Sprint is a name. Type a new one on a Task to create it. It disappears with its last Task. Views
can filter, group and sort by Sprint, using `@current` and `@none`.

## Attach files

Link a Library file to a Task, or upload one to the Task's own folder.

## Good to know

- Task IDs, such as `BUSI-0001`, are never reused.
- A Task asked for in a Room that belongs to a Project is filed in that Project.
- Some Tasks need your acceptance before they can be Done. See
  [Needs you and the Human gate](needs-you-and-human-gate.md). A Team or Project set to **Run inside the Team**
  lets a Task's local merge into main go ahead without your Accept.

> [!NOTE]
> There is no delete. **Closing** a Task moves its file to `_closed/`.

## In more detail

### What's in a Task file

<details>
<summary>See a Task file and its fields</summary>

A Task lives at `Teams/<Team>/[<Project>/]_tasks/<ID>.md`:

```markdown
---
id: BUSI-0002
title: Second task for the Board
status: To Do
priority: Medium
creator: You
assignee: Nova
tags:
  - billing
rank: 10
due_date: 2026-10-15
---
Draft the October invoice run and check it against last month.

## Timeline
- 2026-09-25T08:30:00Z | You | event | created
- 2026-09-25T09:12:41Z | You | event | assignee: — → Nova
- 2026-09-25T11:04:27Z | Nova | evidence | dotnet test | exit 0
- 2026-09-25T11:20:05Z | You | comment | Looks right. Send it on Friday.
```

The description comes first. Everything after `## Timeline` is one line per entry, oldest first, in the
form `- time | author | kind | text`. The kind is `event` (a change Huddle logged), `comment` or
`evidence`.

| Field | Rules |
| --- | --- |
| `id` | A prefix from the Team's name and a number that is never reused |
| `title` | One line, 1 to 200 characters |
| `priority` | Low, Medium, High or Urgent |
| `assignee` | An Agent or you, with one at most |
| `rank` | Optional whole number, 1 or more. 1 is handled first, and ranked Tasks come before unranked ones. Gaps and ties are fine, and Huddle never renumbers, so leave room such as 10, 20, 30 |
| `origin` | The Room the Task was created from, if any |
| `start_date`, `due_date` | `yyyy-MM-dd` |
| `## Timeline` | Huddle adds lines and never edits old ones. Evidence is an `evidence` entry here |

The Team and Project aren't fields. They come from the folder the file is in.

</details>

### Statuses and closing

| Group | Statuses |
| --- | --- |
| Open | Backlog, To Do, In Progress, Needs you |
| Finished | Done |
| Won't do | Cancelled, Duplicate, Rejected |

You can move a Task from any status to any other, except that a Task under the Human gate reaches Done only
through your **Accept**. **Duplicate** requires naming the original. **Cancelled** and **Rejected** accept an
optional reason.

Closing hides a Task from active Views and doesn't change its status. Huddle never closes Tasks by itself.

### What each action does

| Action | Result |
| --- | --- |
| **New task** | A new file with a `created` line, defaulting to Backlog and Medium |
| Edit any field | One `event` line on the Timeline, such as `status: To Do → In Progress` |
| Drag a card to another column | Changes the status and saves immediately |
| Drag a card up or down in its column | Sets its rank and saves immediately |
| Change Team or Project | Moves the file and logs `moved: A → B`. A new Project name creates the folder |
| **Close task** or **Reopen** | Moves the file in or out of `_closed/` |
| **Make a copy** | Opens an unsaved `Copy of …` of the Task as last saved |

If someone else changed the same Task while you were editing, Huddle merges different fields silently and
asks **Keep mine** or **Take theirs** for a field you both changed. If your change would wake the assignee, the
button reads **Save & notify {Name}**. When nothing would wake, it reads plain **Save**.

### Who gets woken, and where

An Agent is woken with a Message in the first of these that fits: the Task's origin Room, a Room with exactly
you, the creator and the assignee, or a new Room.

Besides the assignee, Huddle wakes the Team's manager, unless the manager made the change, is the assignee, or is you.
Both wake when work starts, stops, finishes or is reopened, and when the assignee, title, description, blockers or
Action change or the Task moves to another Team or Project. A change that only orders, labels or schedules the work
(rank, priority, tags, dates, Sprint, parent, the Human gate) wakes no one, and neither does filing away a Task nobody
started, such as Backlog to Cancelled. A comment wakes only the Agents it mentions with `@Name`.

Nobody is woken for their own changes, for Tasks assigned to you, or for assignees that aren't known Agents.
The Task panel warns you first, such as "Nova is offline, so this change won't reach them."

Past the 10 wake-ups, changes still save, and nobody wakes until you select **Allow 10 more**. Any change you
make resets the count, and so does a restart. A waiting hand-off stays in the Feed, with **Wake {Agent}** on
its card after a restart.

A review Task is assigned to the reviewer, so the ordinary assignee wake reaches them; there is no separate wake
for a Task entering a review state.

### The Timeline in depth

| Entry | What it shows |
| --- | --- |
| Comment | Markdown from you or an Agent, 1 to 4,000 characters. A closed Task can be commented on |
| Evidence | An **Evidence** chip, the command, its exit code (green for 0, red otherwise), where the tool call was logged, and any note. A remark with no command shows just the note |
| Event | A change Huddle logged, such as `created` or `status: To Do → In Progress` |

- **Comments save at once.** A comment doesn't save or discard edits you have pending on the edit page. It wakes only
  the Agents it mentions with `@Name`, the assignee included.
- **Nothing is edited or deleted**, by you or an Agent. Only an edit to the file in another program can change a
  Timeline line.
- **Where it shows.** The read-only panel and the edit page of a saved Task both end with the Timeline and the
  comment box. A new Task has none yet.
- **Fresh-eyes work.** A comment or change made by an Agent in goldfish mode is marked with its name and
  "goldfish", so you can tell it from the Agent's own.

### Where a new Task is filed

A Task goes in the Project you name. When nobody names one, Huddle files it in the first of these that applies:
the Project of the Room it was asked for in, the Project of its parent Task, then the Project of the Task the Agent
was woken for. Each must be in the Task's own Team and still listed. Otherwise the Task goes in the Team's own
folder. A Project's Task wakes its Agent in a Room of that Project.

### Tasks and the Needs You level

At **Run inside the Team**, a Task's local merge into main goes ahead without your Accept once its Proof is
complete. A push, a Task with an Action and a connector call still wait. A Task stays at the level where Huddle
placed it and can only get stricter, but a Task an Agent creates straight into a Project at **Run inside the Team**
is not caught. See [Needs you and the Human gate](needs-you-and-human-gate.md).

### Views in depth

<details>
<summary>Every View setting</summary>

| Setting | Options |
| --- | --- |
| Kind | **List** or **Board** |
| Filters | Team, Project, Assignee, Sprint, Status, Priority, and Blocked, Unblocked or All |
| **Group by** | None, Team, Project, Assignee, Sprint, or Status in a List |
| **Fields…** | Drag to reorder, switch a field off, or remove it and add it back |
| Column widths | Drag the right edge of a List column header |
| **Dense** | Compact or roomier List rows, on by default |

- **New view** creates the View at once. Rename it from its More (⋮) menu, using 1 to 60 characters.
- **Reset filters** clears the filter and search. The search text isn't saved to the View.
- **Delete view** leaves Tasks untouched.
- **Saved in `views.json`.** With a syntax error there, Huddle shows the line and column and makes Views
  read-only until you fix it.

</details>

### Editing in depth

<details>
<summary>Shortcuts, layout and the read-only panel</summary>

- **Shortcuts.** The description editor has `Ctrl+B`, `Ctrl+I` and `Ctrl+E`.
- **Layout.** The edit page has two columns at about 1024 pixels wide, and one when sidebars take its room.
- **The panel.** The read-only panel can still **Accept**, **Request changes** or **Decline** a gated Task, ask
  for Proof, copy the id or link, make a copy, and close or reopen.
- **Actions.** A Task's More (⋮) menu has **Copy id** and **Copy link**.

</details>

### Editing files by hand

<details>
<summary>What Huddle does when you edit a Task file yourself</summary>

| When | What happens |
| --- | --- |
| While Huddle runs | It notices within half a second, logs `edited outside Huddle: <what changed>` and wakes the assignee |
| While Huddle is stopped | It notices at the next start, logs the same line and wakes no one |
| You delete the file | The Task disappears with no log entry |
| A gate refuses a status change | Huddle puts the status back, keeps the rest and logs `outside edit refused by gate` |

A file that fails to load appears under **Tasks that didn't load**, with the reason.

</details>

### Sprints in depth

`@current` means the newest Sprint, and `@none` means Tasks with no Sprint. Only you can create a Sprint by
typing a name. Agents pick from existing ones, or propose one for your approval.

### Attachments in depth

An uploaded file goes under `raw/Tasks/`. A Task that links to a file also appears in that file's
**Backlinks**.

### If something goes wrong

<details>
<summary>Symptoms and fixes</summary>

| Symptom | Cause and fix |
| --- | --- |
| A Task didn't wake its assignee | The change was only rank, priority, tags, dates, Sprint, parent or the Human gate, or a comment without an `@Mention`. Otherwise the assignee is you, made the change, is offline or no longer exists, or the wake budget is spent. Use **Allow 10 more**, or **Wake** on its Notification after a restart |
| A Task is missing from every View | It's under **Tasks that didn't load**, or in `_closed/` while the View shows Active |
| A Task wouldn't move, naming a gate | Add the Evidence it asks for, finish the blocker or the person's other In Progress Task, or use **Move anyway** in the Task panel |
| A hand-edited status went back | A gate refused it, and the Timeline says so |
| An Agent's Task landed in a Project nobody named | It was asked for in that Project's Room. Change the Project on the Task |
| A comment won't save | It's empty or over 4,000 characters |

</details>
