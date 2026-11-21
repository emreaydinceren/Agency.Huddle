# ✅ Tracking work with Tasks

Part of the [Huddle user guide](../Huddle.UserGuide.md).

A **Task** is a Markdown file under a Team or Project. You and your Agents
see the same Tasks, and a change to an assigned Task that the assignee acts on wakes the assignee.

[Opening and editing a Task](#opening-and-editing-a-task) · [The Timeline and comments](#the-timeline-and-comments) · [What a Task file looks like](#what-a-task-file-looks-like) · [Statuses](#statuses) · [Creating and editing Tasks](#creating-and-editing-tasks) · [How Task changes reach Agents](#how-task-changes-reach-agents) · [Chips](#chips) · [Views: lists and boards](#views-lists-and-boards) · [Editing Task files by hand](#editing-task-files-by-hand) · [Sprints](#sprints)

## Opening and editing a Task

Click a Task in the List or on the Board and it opens in a panel on the right. The panel is for reading: it shows
the Task's status, priority, assignee, Team and Project, Sprint, parent, blockers, tags, dates, origin and its
description, then the Human gate, Proof and your decision if the Task has them, and the **Timeline**. Nothing in it
changes the Task, so a stray key cannot leave an unsaved edit behind, except the comment box under the Timeline.

You can still **Accept**, **Request changes**
or **Decline** a gated Task there, **Ask** for Proof, copy the id or link, make a copy, and close or reopen the Task.

Choose **Edit** to change the Task. The Task opens in a Tab of its own, "Edit BUSI-0001", next to the Tab you were in.
Choosing Edit again on the same Task goes back to that Tab. The Tab keeps its place until you close it, and closing it with unsaved edits asks "Discard changes?". **Cancel** and
**Save** are at the top right of the page and stay in view as you scroll, and the Tab shows a dot (●) while you have
edits that are not saved. **View task** goes back to the read-only panel. The page is two columns when it is wide
enough (about 1024 pixels), and one column when the sidebars take its room.

The description has the same formatting buttons as a note in the Library (bold, italic, heading, code, bulleted list
and task list), with the same shortcuts (Ctrl+B, Ctrl+I, Ctrl+E). **New task** and **Make a copy** open the same editor in their own Tab, so there is one place to edit a Task.

While an edit Tab is open, the [Right sidebar](../Huddle.UserGuide.md#the-right-sidebar) shows what Huddle works out about the Task:
**Activity** (the Room it last woke an Agent in, how many of its wakes are used, and who is working on it now),
**Blocked by**, **Blocks** (the open Tasks waiting on it) and **Linked documents** (the Library files its description
links to). They show the Task as saved, not your unsaved edits.

## The Timeline and comments

A Task is its description plus a **Timeline**, like an issue in a tracker. The description is the only text anyone
edits. The Timeline lists, oldest first:

- **Comments**, from you or an Agent, in Markdown.
- **Evidence**, marked with an Evidence chip: the command an Agent ran, its exit code (green for 0, red otherwise),
  the full path of its tool-call log line, and any note. A remark with no command shows just the note.
- **Events**, the Task's history: `created`, `status: To Do → In Progress`, `description edited` and the rest.

Type in **Add a comment** under the Timeline and choose **Comment** to add yours. It is saved at once, on its own: it
does not save or discard edits you have pending on the edit page.

> [!TIP]
> A comment wakes only the Agents you @-mention, the assignee included: write `@Name` to get an
> Agent's attention, and a comment with no Mention wakes no one.

Agents comment with the `add_comment` tool and add Evidence with `add_evidence`.

Nothing on the Timeline can be edited or deleted, by an Agent or by you. Editing the description, by the form or by an
Agent's `update_task`, never touches it, so the Evidence the Proof reads cannot be lost that way. Only an edit to the
Task file in another program can change a Timeline line; Huddle reads the file as written.

## What a Task file looks like

`Teams/Business/_tasks/BUSI-0002.md`:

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
due_date: 2026-10-15
---
Draft the October invoice run and check it against last month.

## Timeline
- 2026-09-25T08:30:00Z | You | event | created
- 2026-09-25T09:12:41Z | You | event | assignee: — → Nova
- 2026-09-25T10:02:17Z | Nova | comment | Last month's run is in the Library.\nStarting on the draft now.
```

<details>
<summary>Every field in a Task file</summary>

| Field | Meaning |
| --- | --- |
| `id` | `<PREFIX>-<number>`. The prefix is the first four letters of the Team name, upper-cased, chosen once and stored in `team.db`. Numbers are never reused. |
| `title` | One line, 1–200 characters. |
| `status` | One of the eight statuses below. |
| `priority` | Low, Medium, High or Urgent. |
| `rank` | Optional. The order of the Team's backlog: 1 is handled first, and a Task with no rank comes after the ranked ones. Gaps and ties are fine; Huddle never renumbers. Set it in the Task window, or drag a card up or down within its Board column. |
| `creator`, `assignee` | An Agent's name, or your name. One assignee at most. |
| `origin` | The Room the Task was created from, if any. |
| `parent`, `blocked_by`, `duplicate_of` | Links to other Tasks. |
| `tags`, `start_date`, `due_date` | Dates are `yyyy-MM-dd`. |
| `request`, `from_team`, `requester`, `triage`, `decline_reason`, `confirmed_by` | Present on a Request from another Team; see [Requests between Teams](requests-between-teams.md). |
| Body | The description, in Markdown. |
| `## Timeline` | One line per entry: time, author, kind (`comment`, `evidence` or `event`) and text. Huddle adds lines and never edits old ones. A comment's line breaks are written as `\n`. See [The Timeline and comments](#the-timeline-and-comments). |

A Task file written before the Timeline has an `## Evidence` section and a `## Change log` instead. Huddle reads it as
it is, with the same Proof, and rewrites it in the form above the first time it changes the Task. Its Change log lines
are copied over unchanged.

</details>

The Team and Project are not fields. They come from the folder the file is in.

## Statuses

| Status | Group |
| --- | --- |
| Backlog, To Do, In Progress, Needs you | Open |
| Done | Finished |
| Cancelled, Duplicate, Rejected | Won't do |

**Needs you** is a status: a Task whose Proof is in and whose decision is
yours. See [The Human gate](human-gate.md).

You can move a Task from any status to any other, except that a Task under the
Human gate reaches Done only through your **Accept**. **Duplicate** requires naming
the original Task. **Cancelled** and **Rejected** accept an optional reason.

**Closed is separate from status.** Closing a Task hides it from active Views and
boards; it does not change its status. Huddle never closes Tasks automatically.
There is no delete.

## Creating and editing Tasks

Select **New task** on the Tasks page or a Project page's Tasks tab. A new Tab,
"New task", opens with the same editor you get from **Edit**: Title, Status,
Priority, Assignee, Team / Project, Parent, blockers, Tags, Start and Due date,
and a description with **Edit** and **Preview**. Select **Save** at the top
right. If the Task is assigned to an Agent, the button reads **Save & notify
{Name}**. After the first save the same Tab becomes that Task's edit page.

| Action | In the background |
| --- | --- |
| **Create** | Writes a new `<ID>.md` in the Team's or Project's `_tasks/` folder, with a `created` Timeline line. Defaults are Backlog and Medium. |
| **Edit any field** | Rewrites the frontmatter and appends one Timeline line summarising what changed, such as `status: To Do → In Progress`. |
| **Drag a card on the Board** | Saves immediately, same as an edit. |
| **Change Team or Project** | Moves the file to the other folder's `_tasks/`, and logs `moved: A → B`. A new Project name typed here creates the Project folder. |
| **Close task** / **Reopen** | In the **⋮** menu of the read-only panel or the edit page. Moves the file into or out of `_tasks/_closed/` and logs `closed` or `reopened`. |
| **Make a copy** | In the **⋮** menu of the read-only panel or the edit page. Opens a "New task" Tab holding an unsaved copy titled `Copy of …`. Nothing is written until you save. The copy is of the Task as saved, not of edits still pending. |

Every write goes to a temporary file first and is then moved into place, so a
Task file is never half-written. If someone else (an Agent, or you in another
window) changed the same Task while you were editing, Huddle merges changes to
different fields silently and asks **Keep mine** or **Take theirs** for a field
you both changed.

## How Task changes reach Agents

When a Task assigned to an Agent changes in a way the assignee acts on (the assignee, title,
description, blockers, Action, a move to another Team or Project, or a status move that starts, stops,
finishes or reopens work), Huddle **wakes** the assignee by posting a message in a Room, as the person
who made the change:

```text
@nova Task BUSI-0002 "Second task for the Board" (In Progress, Business) was changed by You:
status: To Do → In Progress
Call get_task with taskId BUSI-0002 for the full task.
```

- The Room is, in order of preference: the Task's origin Room; a Room with
  exactly you, the creator and the assignee; otherwise a new Room.
- Changing rank, priority, tags, dates, sprint, parent or the Human gate wakes no one, and neither
  does filing away a Task nobody started (Backlog to Cancelled). The **Save** button then reads plain **Save**,
  not **Save & notify**.
- Changes by the same person within 5 seconds are combined into one message.
- No one is woken for their own changes, for Tasks assigned to you, or for
  assignees that are not known Agents.
- Agents changing each other's Tasks could loop, so each Task allows 10
  Agent-made wake-ups.
  - After that, changes are still saved but nobody is woken until you select
    **Allow 10 more** in the Task panel.
  - Any change you make resets the count. The count also resets when Huddle restarts.
  - A hand-off that was waiting on a spent budget stays in the Feed as a Notification on
    the Task, with **Wake {Agent}** on its card.
  - Nobody wakes at startup; **Wake** starts the Agent once.

When an Agent asks another Agent for something in a Room that has reached its Budget:

1. The request is held, not sent. The Feed shows a "held a request" Notification for each
   Agent asked.
2. Before a restart, **Continue** on the Room sends it.
3. After a restart the Room starts fresh and the Notification stays; expand its row and select
   **Wake {Agent}** to send one Message that starts that Agent once. Nothing is sent at startup.
4. The Notification goes if the Agent, or the Room, is gone, or the Agent has already written
   in the Room.

The panel tells you what will happen before you save, for example "Nova is
offline, so this change won't reach them."

Agents use the tools `create_task`, `get_task`, `list_tasks`, `update_task`,
`close_task`, `reopen_task`, `add_evidence` and `add_comment`. Their changes follow the same rules
and write the same files, and they are also subject to a Team's
[gates](team-process.md#the-seven-gates) and to the [Request](requests-between-teams.md) rules, which
you can override from the Task panel and they cannot.

## Chips

Huddle draws a small label in one of four looks, and each look has one job:

| Look | Means | Example |
| --- | --- | --- |
| Status or priority: a tinted label with an icon | A state or a priority; its colour follows [Status at a glance](agents.md#status-at-a-glance) (amber needs attention) | **High**, **In Progress** |
| Tag: a plain grey label | A word you or an Agent attached | `api`, `pricing` |
| Filter: dashed until set, outlined in the accent once set | A filter on a View; press it to change it, **Close (×)** to clear it | **Assignee: Me** |
| Meta: plain small text, no label at all | A count or a detail | "@jane", "3 need you" |

## Views: lists and boards

A **View** is a saved way of looking at Tasks. **All Tasks** and **My Tasks**
are built in. Select **New view** to make your own: it is created at once under
the name **New view** (or **New view 2** and so on), and you rename it from its More (⋮) menu.

| Setting | Options |
| --- | --- |
| Kind | **List** or **Board** |
| Filters | Team, Project, Assignee, Sprint, Status, Priority, and Blocked / Unblocked / All |
| Grouping | The **Group by** chip: None, Team, Project, Assignee, Sprint, or Status in a List |
| Fields shown | **Fields…** in the View's More (⋮) menu: drag to reorder, switch a field off, remove it or add it back |
| Column widths | Drag the right edge of a List column header |

In a List, Tags show as tag chips and the Assignee as their avatar and name.

Dates read the way you would say them: "Today", "Tomorrow", "Fri", "Oct 27", and
"Oct 27, 2025" for another year. Hover a date for the full one. An overdue date has a
warning icon and is shown in bold.

![A card on the Platform board, in the In Progress column](../images/user-guide/board-card.png)

<details>
<summary>What the numbers point to</summary>

1. The status column, with how many Tasks are in it.
2. The Task's id.
3. Its priority chip, amber because **High** needs attention.
4. **More (⋮)**, the Task's **Actions for {id}** menu.
5. The Task's title.
6. Its Tags.
7. The assignee's avatar, with the [presence badge](agents.md#status-at-a-glance) on it (here a hollow grey ring: offline).
8. The due date, overdue: a warning icon, in bold.

</details>

The toolbar above a View has a **Filter** menu, a filter chip for each filter that is set
(press its **Close (×)** to clear it) and a search box. There is no Save button:
**every change is saved to the View as you make it**, apart from the search text.
**Reset filters** clears the filter and the search; it is the button on an empty result.

A View's More (⋮) menu has **Rename**, **Fields…** and **Delete view**. **Rename** opens a
small dialog (1 to 60 characters, not the name of another View). **Delete view** asks
`Delete 'name'?` and says that Tasks are not affected.

A Task's More (⋮) menu is titled **Actions for {id}**. It has **Copy id** and **Copy link**
(the message at the bottom of the window reads "Copied link to {id}"). A Task's panel shows **Created**, **Updated**
and **Closed** dates. A Task an Agent is working on shows a **Agent working**
chip, and a Task that woke an Agent links to **Woken in Room {name}**.

**In the background:** Views are saved to `views.json` in the data root. If that
file has a syntax error, Huddle shows the line and column and makes Views
read-only until you fix it.

## Editing Task files by hand

You can edit a Task file in any editor. Huddle watches the `Teams/` folder:

- **While Huddle runs**, it notices the save within half a second, appends
  `edited outside Huddle: <what changed>` to the Timeline, and wakes the
  assignee.
- **While Huddle is stopped**, it notices at the next start, logs the same line,
  and wakes no one.
- **Deleting a Task file** makes the Task disappear without a log entry.

A file that fails to load is shown under **Tasks that didn't load**, with the
reason.

## Sprints

A **Sprint** groups Tasks in time. It has a name, nothing else — no dates, no state, no screen.
Type a new Sprint name in the Sprint field on the Task panel to create one; pick an existing
Sprint from the list, or leave it blank. A Sprint disappears when the last Task leaves it.

In a View, you can filter by Sprint (including **@current** for the newest, or **@none** for
Tasks with no Sprint), group by it, or sort by it. Agents can set a Task's Sprint by name
or id, or use **current** to mean the newest. Only you can create a new Sprint by typing a
name; Agents cannot — they must pick from the existing ones.

## See also

- [The Human gate](human-gate.md)
- [Requests between Teams](requests-between-teams.md)
- [Team process](team-process.md)
