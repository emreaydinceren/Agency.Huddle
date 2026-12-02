# 📝 Memory and file changes

Part of the [Huddle user guide](../Huddle.UserGuide.md).

Agents do not keep conversations between restarts, so anything worth
remembering goes into files. Memory is kept in plain Markdown folders.

| Memory | Folder | Who sees it |
| --- | --- | --- |
| **Huddle-wide memory** | `Teams/memory/` | Every Agent. Only the Chief of Staff writes it. |
| **Personal memory** | `Agents/<Name>/work/memory/` | That Agent only. Created when the Agent starts. |
| **Team Memory** | `Teams/<Team>/memory/` | Every member of the Team. |
| **Project memory** | `Teams/<Team>/<Project>/memory/` | Every member of the Team. |

Memory is not the only way something travels between Rooms:
[every Agent can search Messages](../Huddle.UserGuide.md#how-they-relate).

The convention is **one topic per file, with a description**. A memory file starts
with a one-line `description` that says when to read it. For example,
`Teams/Business/memory/invoicing.md`:

```markdown
---
description: When invoices go out and which template to use. Read before sending or chasing an invoice.
---

Invoices go out on the last working day of each month.

Use the template in Business/templates/invoice.md.
```

An older file with no `description` still works: its first line is used instead.

There is no `MEMORY.md` to keep: Huddle builds the index from the descriptions. The name is
reserved in every memory folder. An Agent cannot create a file called `MEMORY.md`, and one you
leave there is kept on disk but never listed in the index.

Agents write memory with the `memory` tool. It lists, reads, writes, appends to,
replaces text in and deletes memory files, and it enforces what a prompt can only
ask:

- A file must have a description.
- An Agent must read a file before it writes over it.
- A file may not be larger than 16 KB (`Team:Memory:MaxFileBytes`).
- If you edit a file in the Library while an Agent holds an older copy, the Agent's next
  write is refused and it is shown your version to merge into.
- An Agent deletes a memory file only when you ask it to, and the file goes to the Recycle Bin.

**Members propose; a Helper files.** Every member reads its Team's Memory. A member who
learns something a teammate would do their work differently for knowing, such as a
decision and its reason or a cost the budget keeper should hear about, proposes it with
`propose_team_memory`; it looks up who is in the Team, and what each does, with
`list_agents`, and is told when a member joins or leaves. Once proposed, the fact lives in
the Team's file, not also in the member's own Memory. What only matters to its own work
stays in its own Memory, so the shared list stays short. The **Team Memory Helper** (one short call on your Adapter,
counted on its card in **Settings › Helpers**, 30 a day by default) decides whether it is
worth keeping and whether it belongs in an existing topic file, and Huddle writes the
file. The file's **History** shows each such write as **Team Memory (Helper)**, with who
proposed it and why. A proposal it does not file appears in the Feed's **Helpers** filter
with the reason. It reads only what a member chose to propose, never your Rooms or Tasks.

The Team's manager and the Chief of Staff can also write Team Memory directly, to fix or
tidy it. You can write it too: open the Team's **Library** tab, select the `memory` folder,
and select **New note**. Huddle creates the `memory/` folder the first time something is
written there. To stop proposals, turn the Team Memory card off; members are then told to
keep the fact in their own Memory or tell the manager.

## What an Agent already told you

An Agent that reports to you keeps a file called `reported.md` in its own Memory: one line for
each thing it told you, with the date, the Room's name and a few words of what it said.

```markdown
- 2026-11-16 · Nova and Sam · launch budget is 12% over plan
```

Before it reports, the Agent reads the file. If it already told you and nothing has changed, it
says so in one line ("no change since 2026-11-16") instead of repeating the whole item, and when
something has changed it says what. Any finding, status, result, decision or warning counts,
however you asked for it, including a question or a Job's "tell me". Small talk, and explanations
such as how something works, get no line.

- **Huddle writes the date and drops old lines.** The Agent only says what it told you. Lines
  older than 14 days are dropped (`Team:Memory:Reported:KeepDays`; zero or less keeps every line),
  counted in your own calendar days. If the file reaches the size cap, the oldest dated lines go
  first.
- **You can read and edit it.** Open it in the Library like any memory file. A line Huddle cannot
  read as a date and text is kept, so you can add your own notes.
- **The Chief of Staff reads a manager's file** before it summarises a digest, so it leaves out
  what the manager already told you directly. It reads no other file of that manager.
- **An Agent that never reports to you has no file.** One that only does Task work for a manager
  gets none.

The Agent keeps the file itself, so a report it forgot to note can come again. See
[known limits](../engineering/known-limits.md).

<details>
<summary>How Agents learn about changes</summary>

- **When a session opens**, each Agent's system prompt includes an index of
  its personal memory and of the Team Memory of every Team it belongs to. Each
  entry is the file's name and its description (or, for an older file, its first
  line), cut at 200 characters. The personal index lists at most 100 entries
  (`Team:FileChanges:MaxMemoryEntries`) and the Team index at most 50 in total
  (`Team:Teams:MaxMemoryEntries`); the `memory` tool's `list` shows every file.
- **At the start of each turn**, an Agent is told which files were added,
  changed or deleted in its **watched folders** since its last turn in that
  Room. Watched folders are its own `work/` folder, the folder of each of its
  Teams (excluding `_tasks`), and any folders it chose to watch. Huddle keeps
  what it last saw in `file-state/<Name>.json`.

The memory index and the `memory` tool do not depend on file changes: every Agent gets
them, including one whose adapter cannot read files. Telling an Agent which files changed
at the start of a turn requires `Team:FileChanges:Enabled` (on by default) and an adapter
that can read files.

</details>

> [!WARNING]
> The `memory/` folder is not protected in the Library the way Team and Project
> folders are. You can rename or delete it, and Agents will lose the index.

## See also

- [Your Second Brain](second-brain.md)
- [Skills](skills.md)
- [Settings](settings.md#helpers)
