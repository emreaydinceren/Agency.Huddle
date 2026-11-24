# 📚 Keeping notes in the Library

Part of the [Huddle user guide](../Huddle.UserGuide.md).

The **Library** is a file browser and Markdown editor over your data folders. It
is how you and your Agents share documents.

[Library roots](#library-roots) · [Memory backups](#memory-backups) · [Reading and editing notes](#reading-and-editing-notes) · [Links between notes](#links-between-notes) · [Organising files](#organising-files)

## Library roots

A **root** is a top-level folder shown in the Library:

![The Library panel with a search box, New note and New folder buttons, and the root folders Teams, Agents, Raw, Archive, Prompts, Memory backups and Skill Sources.](../images/components/library-tree-actions.png)

| Root | Folder |
| --- | --- |
| **Teams** | `Teams/`: Team and Project folders and their notes. Task folders (`_tasks`) are hidden. |
| **Agents** | `Agents/`: each Agent's definition and `work/` folder. |
| **Raw** | `Raw/`: files attached in Rooms outside a Team, one folder per Room. |
| **Archive** | `Archive/`: archived Teams and Projects. Read-only. |
| **Prompts** | `Prompts/`: one file per prompt you changed. |
| **Memory backups** | `MemoryBackups/`: what each Memory Tidy pass changed. Read-only. See [Memory backups](#memory-backups). |
| **Skill Sources** | The Skill Sources folder. Read-only. |
| **User guide** | This guide, as it ships with Huddle, beside the application. Read-only, and left out of search. Open it from the **User guide** item on the Welcome page. It is replaced when Huddle updates, so it cannot be edited. A few links in it point at engineering pages that are not shipped with the app (the engineering guide, the installer notes, the Second Brain spec and the known limits), and those do not open there. |
| Pinned folders | Any folder on your machine you pin in **Settings › Library**, with a Name, a Path and **Add**. |

Pinned folders are saved in `library-roots.json` in the data root. The file is
created the first time you add, remove or hide a root. **Reset pinned folders**
deletes it and goes back to the configured list (`Team:Library:Roots`). Hand
edits to `library-roots.json` are only read at startup.

## Memory backups

The **Memory backups** root holds one folder per Memory Tidy pass, named by its day
(`2026-11-16`, or `2026-11-16-2` for a second pass that day). A pass folder has:

- the copies of every memory file the pass changed, as they were before;
- `pass.jsonl`, the pass's journal;
- `changes.md`, the list of what the pass did. Open it to read it.

The root is read-only, and Global Search and the Agents' `search` tool leave it out.
A pass folder is deleted after 90 days (`Team:Memory:Tidy:KeepBackupDays`).

> [!NOTE]
> There is no Restore button yet: to undo a change, open the copy and put its text back by hand.

What a pass does to each Agent's Memory is the **Memory Tidy** Helper's work: see
[Memory Tidy](settings.md#memory-tidy). Dropping the lines older than 14 days from each Agent's
`reported.md` needs no model call.

<details>
<summary>When a pass runs</summary>

A pass runs on its own by `Team:Memory:Tidy:When`, which is
`weekly on sun at 03:00` unless you change it, in your computer's time zone. Only
`weekly` and `daily` work: any other value is logged as an error at start-up and no pass
is scheduled. Huddle reads the value at start-up, so a change needs a restart.

- If Huddle was closed or the computer asleep at the time, the pass runs once when it is
  back, about five minutes after start. If the regular time is less than an hour away, it
  waits for that.
- If a pass stops at the Helper's daily cap, it goes on at the start of the next day.
  One weekly round can therefore take several days and post several Feed items.
- A pass that failed is not tried again: the next regular time is used. Closing Huddle
  during a pass does not restart it.

</details>

## Reading and editing notes

Select a file to open it. Markdown files open with **Read**, **Edit** and
**Split** modes; `Ctrl+S` saves. Text and code files are read-only. Images are
previewed. Files larger than 2 MiB are read-only.

**In the background:** a save writes a temporary file beside the note and moves
it into place, keeping the file's original encoding and line endings. If the
file changed on disk since you opened it, Huddle warns you and offers **Reload**
or **Keep mine**. Saving an Agent's definition file restarts that Agent.

Agents are told about your saves at their next turn if the file is in one of
their watched folders.

## Links between notes

Write `[[Note name]]`, `[[folder/Note]]`, `[[Note|shown text]]` or
`[[Note#Heading]]`. Links resolve within the same root, in the style of
Obsidian. Each note shows its **Backlinks**, the notes that link to it, then the open
Tasks that link to it, by a file attached to the Task or a `[[link]]` in its description. A link to
a missing note offers to create it. The notes a note links *to*, and its headings, are
listed in the [Right sidebar](../Huddle.UserGuide.md#the-right-sidebar) while the note is open.

## Organising files

Open the More (⋮) menu on any item, or right-click it.

| Action | In the background |
| --- | --- |
| **New note** | Creates an empty file (`.md` added if you give no extension). |
| **New folder** | Creates the folder. Inside a Team folder, this is a new Project. |
| **Rename** / **Move…** | Moves the file or folder, then rewrites the `[[links]]` that pointed at it. See below the table. |
| **Copy path** | Copies the full path, which you can paste into chat. |
| **Delete** | Asks `Delete 'name'?`, then sends the item to the **Windows Recycle Bin**. Refused on network or removable drives, where the Recycle Bin is not available. |

About **Rename** / **Move…**:

- **Move…** opens a folder picker with **Cancel** and **Move**.
- Huddle rewrites `[[links]]` in every note in the root that pointed at the item.
- The dialog tells you how many links will change. Notes it could not update are listed.
- Moves stay within one root.

Roots, Team folders, Project folders, Agent folders, definitions and `work/`
folders cannot be renamed, moved or deleted here. Folders that hold Tasks cannot
be moved. File names follow Windows rules: no `/ \ : < > " | ? *`, no trailing
dot or space, no device names such as `CON` or `NUL`.

The search box matches file names, not content, and shows at most 200 results.

## See also

- [Settings](settings.md): the Memory Tidy Helper and the **Library** tab for pinned folders.
- [Skills](skills.md): the Skill Sources folder shown as a root.
- [Agents](agents.md): each Agent's definition and `work/` folder.
