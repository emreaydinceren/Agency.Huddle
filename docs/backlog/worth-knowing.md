# Worth knowing: the Feed follows the items you mark

> [!NOTE]
> **Status: built 2026-11-27.** The design is in [the Feed specification](../Huddle.Feed-Specifications.md) §6.15, and the
> decision in [ADR-0108](../adr/0108-a-followed-note-or-task-posts-every-agent-change-to-worth-knowing.md); it rests on
> [Feed by scope](feed-by-scope.md) ([ADR-0107](../adr/0107-every-feed-item-carries-the-scope-it-was-posted-in.md)). This
> brief is kept as the idea and its history. Drafted on 2026-11-27 from a conversation with the owner, and revised the
> same day to put the choice on the item instead of on each change. The code facts below were true on 2026-11-27,
> before it was built.

## The idea

The [Feed](../Huddle.Feed-Specifications.md) records how Huddle works: a Task was created, a Room waits,
a gate refused a move, a Helper paused. It says nothing about what the work found. An Agent that reads
the school's emails learns that the conference is now at 4:40pm and online, and the Human hears it only
by opening the right note.

This proposal adds one flag, `feed: true`, to the front matter of a Library note or a Task. On an item
with the flag, **every change reaches the Feed** as its own item, in a new **Worth knowing** Category,
offered as a third segment beside All and Needs you.
The choice is made once per item ("I want to follow this"), by the Human or by the Agent that creates
the item, not on every change by whichever Agent makes it.

It fits the closing argument of [why-agency-huddle.md](../why-agency-huddle.md): a person cannot read
everything a team of Agents produces, but a person can read less. The Feed becomes the short list of the
things the Human chose to follow.

## The worked example: a register kept in one table

The owner runs an Agent that keeps a family's school register in one Obsidian note: everything coming
up or worth knowing, one table row per thing. Its rules, written for the Agent at the top of the note,
are a data model in all but name:

- **One row per thing.** When a later email corrects or adds to it, fix the row in place, strike the
  old value and add the email to Source. Never a second row.
- **Notes** holds dated status lines ("Nov 2: signed up for Tue Nov 24, after 4pm").
- **Source** lists every email that fed the row, oldest first.
- **Flags:** ✅ done, ⚠️ due soon and nobody has acted, 🚨 due date passed and not done.
- **Past:** a row whose dates have passed, or that is done, moves to a second table.

It works, and it shows what a table cannot hold. Measured on 2026-11-27, after about five weeks:

| What | Size |
| --- | --- |
| The note | 970 KB, 67 open rows and 26 past ones |
| Spaces in it | 874 KB, about 90%: alignment pads every row to its widest cell, about 13,600 characters |
| The longest Notes cell | About 6,000 characters of dated entries, with 29 linked sources |
| One update | Read and rewrite the whole file to add one dated line |

The table mixes three things that change differently:

1. **The state:** date, due date, status, what it is. Changed in place.
2. **The diary:** the dated entries in Notes. Only ever added to.
3. **The asks:** lines such as "→ Pay the invoice today" inside Notes, struck through by hand when done.

And the flags are kept by hand, so they go stale whenever the Agent does not pass by.

## The design

Each of the three gets the place Huddle already has for it, and the flag says which items the Feed
follows.

**Most items are notes.** An upcoming meeting, a deadline, a day off school, a policy: each is a thing
with dates and a story, not work for anyone, so it is a Library note with `date` and `due` in its front
matter. A Task is the other way an item reaches the Feed, for the rows that are work someone does.

| In the register | Becomes | Built today? |
| --- | --- | --- |
| A row about a thing: a meeting, an event, a deadline, a policy, a contact | **One Library note per thing**, its dates in the front matter | Yes: any Library note |
| A row that is work someone does: homework to produce, an invoice to pay | **One Task**, assigned to whoever does it | Yes: Tasks |
| Tags, Date, Due date, status | **Front matter** of the note or the Task | Yes |
| A dated entry in Notes | **One History entry** of the note (`log_change`), or **one timeline entry** of the Task | Yes |
| Source | **Sources on the note's History entry**; a comment on the Task | Sources are **new** |
| "I want to hear about this" | **`feed: true`** in the front matter | **New** |
| ⚠️ and 🚨 | **Worked out, not typed:** from `due` and `status` in a note's front matter, or from a Task's state (open, due, overdue) | For Tasks, yes (the overdue marker); for notes, in a view only (OD-6) |
| The Past table | A **filter** on `status` or `date`; nothing moves | In Obsidian (Bases, Dataview); not in Huddle |

### The flag

`feed` is a boolean front matter key, the same on both kinds of item:

| On | Who sets it | Where |
| --- | --- | --- |
| A Task | The Human with a **Show changes in the Feed** checkbox in the Task editor; an Agent through a `feed` argument on `create_task` and `update_task` | The Task file's front matter |
| A Library note | The Human or an Agent, in the note's front matter | The note's front matter |

- **Setting or clearing it is silent.** It wakes nobody and posts nothing, like tags
  ([Smart wakes](../Huddle.SmartWakes-Specifications.md)). It must be a known Task field for that: today an
  unknown front matter key wakes the assignee and the manager (Smart wakes C-1).
- **The Human's own changes are not posted.** The Human knows what they did, and the Library already posts
  no Human saves (Feed D-10).
- **One item per save.** A save that changes three fields is one Feed item, as it is one timeline entry.

### A followed Task

`TaskService` already knows exactly what each save changed: since
[ADR-0086](../adr/0086-a-task-is-a-description-plus-an-immutable-timeline.md) every change is one timeline
entry, whose summary `TaskDiff` writes (`due_date: 2026-11-23 → 2026-11-24; status: To Do → Done`). On a
Task with `feed: true`, `TaskFeedRules` posts that summary as a `task-changed` item. No model is called,
and the text is exact.

The reason for a change is the Agent's, and it already has a place: a comment on the Task's timeline
(`add_comment`). On a followed Task an Agent's comment is posted too, its first line cut at 200
characters, so "the teacher's Nov 20 email moved it" reaches the Feed beside the change it explains.

```text
WORTH KNOWING
  SCH-14 Pay the tutoring invoice                                           5h
        Nova changed the due date from Fri Nov 20 to Mon Nov 23
        School · Tasks
  SCH-14 Pay the tutoring invoice                                           5h
        Nova commented: Invoice of Nov 20, $945, reminders say service is
        suspended if unpaid
        School · Tasks
```

### A followed note

Every change to a note is already one line in its History, a JSON Lines file under
`{DataDir}/doc-history/` that only Huddle writes
([ADR-0060](../adr/0060-a-documents-history-is-what-its-editors-report.md)). The History of a followed
note, after three weeks:

```text
Nov 20  Nova  edited   The meeting link is out              · teacher, Nov 20
Nov 15  Nova  edited   Time confirmed: Tue 4:40pm, online   · you, Nov 15
Nov 13  Nova  edited   The student must attend              · teacher, Nov 13
Nov  2  Nova  created  Signed up for Tue Nov 24, after 4pm  · newsletter, Nov 2
```

The note shows the latest picture; the History shows how it got there. The History is never edited,
only added to, so the file the Human reads stays small whatever the item's story.

`log_change(path, kind, summary)` gains one optional argument:

| Argument | Type | Rule |
| --- | --- | --- |
| `sources` | array of `{ label, url }` | Where the Agent learned it: an email, a web page, a Library note. At most 5, each label one short line, each URL `http`, `https` or a Library path. Shown on the History entry and the Feed item |

It is stored on the History entry as one more field. The entry keeps its `"v": 1`: the field is
additive, and an entry without it has no sources.

When an Agent's entry is appended to a note whose front matter has `feed: true`, `DocHistoryStore` posts
a `worth-knowing` item **in place of** the `document-changed` item it posts today, so one change is still
one item (Feed policy 3). It reads the flag from the file at that moment, so clearing the flag stops the
items at once.

```text
WORTH KNOWING
  Parent-teacher-conference.md                                             2h
        Nova edited: Time confirmed, Tue 4:40pm, online
        School · you, Nov 15
```

### In the Feed

| Source type | Wire name | Posted by | Notify | Target | Payload |
| --- | --- | --- | --- | --- | --- |
| `TaskChanged` | `task-changed` | `TaskService` (through `TaskFeedRules`) | See OD-1 | Task id | `TaskChangedPayload(Id, Title, Team, Summary)` |
| `TaskCommented` | `task-commented` | `TaskService` (through `TaskFeedRules`) | See OD-1 | Task id | `TaskCommentedPayload(Id, Title, Team, FirstLine)` |
| `WorthKnowing` | `worth-knowing` | `DocHistoryStore` | See OD-1 | Library absolute path | `WorthKnowingPayload(Path, RootName, RelativePath, Kind, Summary, Sources)` |

All three join the **Worth knowing** Category. A Feed item is never edited: each change is a new item.

### A third segment

The Category control becomes **All · Needs you · Worth knowing** (owner, 2026-11-27), on the Feed Tab
and on the Right sidebar panel. The Feed then shows its two jobs side by side: Needs you is what waits on
the Human, Worth knowing is what the Human chose to follow. The segment's address is
`?category=worth-knowing`, so a Tab opened on it is remembered, and it combines with the Agent and Team
filters as the other segments do.

It carries **no count**: only Needs you does, because it is the one number that asks something of the
Human (Feed spec §6.9). The other kind Categories (Tasks, Documents, Rooms, Gates, Helpers) stay without
a segment, as they have been since 2026-11-10. Worth knowing is the exception because it is the only
Category the Human fills by choice.

In a Team's or a Project's Feed ([Feed by scope](feed-by-scope.md)) the same segment shows that scope's
followed items: a Project's Worth knowing is that Project's highlights.
Every item about one Task or note has the same target, so the expanded card shows the item as it is now
(the Task preview, or the note) and the earlier items about it, as the Feed card already does for any
target.

Feed policy 2 is unchanged: no Message text. The summaries are the timeline's and the History's, which
the Feed already shows for Tasks and documents. A Task comment's first line is new text in the Feed; see
OD-3.

### When a Task, and when a note

A meeting or a deadline is not a Task. "Conferences are Nov 23–24" and "the sign-up form closes Nov 6"
are notes with a `date` or a `due`, followed or not; the deadline's ⚠️ comes from its `due` and
`status`, not from a Task.

A Task is for work someone does: an invoice the Human pays, a project the student produces. When a row
holds such work (the register's "→ Pay the invoice today" lines), the Agent may create a Task assigned to
whoever does it, with the note linked from its description. The Task then has what the "→" line lacked:

- an owner and a due date, with the overdue marker when it passes;
- for a Task assigned to the Human, a `task-assigned-to-you` Notification, an Ask that ends when the Task
  is done ([ADR-0104](../adr/0104-the-feed-is-the-one-list-of-what-waits-on-the-human.md));
- no hand-kept flag: ⚠️ is an open Task near its due date, 🚨 an overdue one, ✅ a done one.

The note stays the item; the Task is the work about it. This needs no code: it is guidance in the Agent's
instructions and the Second Brain prompts.

### Who does what, per change

1. The Agent finds the note or the Task for the thing, or creates it, with `feed: true` when the item is
   one it tracks for the Human.
2. It rewrites the front matter and the body or description so they are true now.
3. If the change is work for someone, such as an invoice to pay, it creates or updates a Task for it.
   A new meeting or deadline is not work: it stays in the note's front matter.
4. On a note, it calls `log_change` with the sources it read. On a Task, it adds a comment saying why.

The `log_change` Stop hook already sends an Agent back once if it wrote a Markdown file and logged
nothing, so step 4 on a note is checked the way it is today. Nothing checks the Task comment; the
`task-changed` item is posted without it.

## What already exists

Checked on 2026-11-27.

| Fact | Where |
| --- | --- |
| `log_change(path, kind, summary)`; kinds `created`, `edited`, `reviewed`, `objected`; summary one line of at most 200 characters (`MaxSummaryLength`) | `src/Huddle.App/Acp/Tools/LogChangeTool.cs`, [DocHistory spec](../Huddle.DocHistory-Specifications.md) §6.3 |
| History entries are JSON Lines under `{DataDir}/doc-history/`, 500 kept per document (`MaxEntries`), a line that does not parse skipped and logged | DocHistory spec §6.2, §6.9 |
| A Stop hook sends an Agent back once when it wrote a `.md` file and made no `log_change` call | DocHistory spec §6.3 |
| An Agent's History entry posts `document-changed` Activity with its `Kind` and `Summary`; a Human save posts nothing | [Feed spec](../Huddle.Feed-Specifications.md) §6.5.4, D-10 |
| A Task is a description plus an append-only timeline; each save's changes are one event entry, summarised by `TaskDiff` and joined with `; ` | [ADR-0086](../adr/0086-a-task-is-a-description-plus-an-immutable-timeline.md), [Tasks spec](../Huddle.Tasks-Specifications.md) §7 |
| A Task file keeps front matter keys Huddle does not parse; a change to one logs `{key} edited` and wakes the assignee and manager | Tasks spec §7, [Smart wakes](../Huddle.SmartWakes-Specifications.md) C-1 |
| `add_comment` adds a comment to a Task's timeline and is offered to every Agent | `src/Huddle.App/Acp/Tools/AddCommentTool.cs` |
| `TaskFeedPublisher` hands each `TaskEvents` change to `TaskFeedRules`, which decides the Feed items | `src/Huddle.App/Tasks/TaskFeedPublisher.cs`, `TaskFeedRules.cs` |
| The Category control offers two segments, All and Needs you (`FeedCategories.Choices`); the kind Categories (Tasks, Documents, Rooms, Gates, Helpers, Devices, Second Brain) exist with no segment since 2026-11-10, and an address naming one reads as All | `src/Huddle.App/Feed/FeedCategory.cs`, Feed spec §6.9 |
| Activity rows are deleted 30 days after creation; the History and the timeline keep the lasting copy | Feed spec D-8 |
| A Notification is an Ask (its producer resolves it) or a Notice (the Human dismisses it) | ADR-0104, Feed spec §13.1 |
| The Library reads a note's front matter as typed Properties, and a pinned root may be an Obsidian vault | `src/Huddle.App/Library/NoteProperties.cs`, [Front matter properties spec](../Huddle.FrontMatterProperties-Specifications.md), [Library spec](../Huddle.Library-Specifications.md) |
| A Task past its due date and not terminal is marked overdue | Tasks spec, the `task-overdue` marker |

## Rejected

| Alternative | Why not |
| --- | --- |
| A `worth_knowing` argument on every `log_change` call (this proposal's first draft) | The Agent decides on every change, and an Agent's sense of what to report is unreliable ([known-limits.md](../engineering/known-limits.md), `reported.md`). The flag on the item is decided once, usually by the Human |
| A Haiku Helper, run by a hook on every Task save, that writes the Feed item | `TaskService` already knows exactly what changed and the Agent knows why, so a Helper only guesses at what two components know (the inference ADR-0063 rejected). It is a model call on every save, and at the daily cap (50 by default) it pauses and the Feed goes quiet without saying why |
| Updating the Feed item already posted for an item, instead of posting a new one | ADR-0063: one stored row per event. An edited row would not raise the unseen bar or the new-items pill, has no single moment to be seen, and loses what it said before. The expanded card already shows the item as it is now |
| Append the diary as YAML, to the note or a file beside it | A YAML list is only safe to append to when every write gets the indentation right, and one torn or mis-indented item fails the parse of the whole file. JSON Lines loses one line. YAML 1.1 also reads `no` as false and a bare date as a date in text an Agent wrote |
| Keep the state in JSON too | The state is read and edited by people: the Library, Properties, `[[links]]`, backlinks and Obsidian all work on Markdown with front matter |
| Keep the diary in the note's body, as a dated list | The body grows the way the Notes cell did, and every update rewrites the note. See OD-4 |
| A new App Tool, `share_with_human` | A Feed item with no item behind it has no state to correct and no ending. An Ask it posts needs the Agent to resolve it in a later Turn, which Agents do unreliably ([ADR-0073](../adr/0073-members-propose-team-memory-and-a-helper-files-it.md) met the same problem) |
| Every Task as a followed item | Most Tasks are the Team's own work. The Human follows the few they care about |
| Worth knowing as a kind Category with no segment, like Tasks or Documents | The Human would reach it only through an address. It is the one Category the Human fills by choice, so it earns the third segment the owner chose |
| An Agent-kept index table of all the items | It brings back the one big file. A table is a view over the front matter |

## Open decisions

| # | Question | Recommendation |
| --- | --- | --- |
| OD-1 | Is a Worth knowing item a Notification (on the bell, counted) or Activity (in the timeline only)? A Notification must be an Ask or a Notice (ADR-0104); this is a Notice at most | **Decided (owner, 2026-11-27): Activity**, reached through its own segment ([A third segment](#a-third-segment)). What needs the Human is a Task assigned to them, which already notifies |
| OD-2 | Should every change to a followed item be posted, or only some fields (not `rank`, `priority`, `tags`)? | **Decided (owner, 2026-11-27):** every change in v1, the Human's own excepted. The Human chose to follow the item; a busy Task can be unfollowed. Measure in a paid run |
| OD-3 | A Task comment's first line puts Agent-written text in the Feed, as a History summary already does | **Decided (owner, 2026-11-27):** allow it, cut at 200 characters, on followed Tasks only |
| OD-4 | The History is in Huddle's data folder, so a note opened in Obsidian shows the state and none of its story | **Decided (owner, 2026-11-27):** accept it in v1: Huddle shows the History at the bottom of the note. If the owner reads mainly in Obsidian, add an optional export, not a second copy the Agent writes |
| OD-5 | Documents carry no Team in the Feed (Feed OD-4), so the Team filter never shows note items | [Feed by scope](feed-by-scope.md) solves it: every item gets a scope, a note's from its folder, and each Team and Project has its own Feed. **Decided (owner, 2026-11-27):** build Feed by scope first, then followed Tasks, then followed notes with sources |
| OD-6 | Should the Library get a view of a folder's notes by their Properties (the register as a table, Past as a filter)? | **Decided (owner, 2026-11-27):** out of scope here. Obsidian's Bases or Dataview draws it from the same files today |
| OD-7 | How is the existing register moved? | **Decided (owner, 2026-11-27):** a one-off job by an Agent, outside Huddle's code: one note per row with `feed: true` (a Task only for a row that is work, such as homework to produce), the Notes entries as History lines or comments with their dates kept in the text, the "→" lines as Tasks for the Human |

## Not in scope

- **A Feed item without a Task or note.** Everything worth knowing lives in an item first.
- **Mail, calendar or any connector.** Where the Agent reads its news is its own business; this proposal
  starts at the change it makes to an item.
- **Following a Room.** Rooms already reach the Feed through Mentions and Needs you.
- **Editing or deleting a History or timeline entry.** Both are append-only (ADR-0060, ADR-0086).
