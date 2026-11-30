# 💾 What happens when… (reference)

Part of the [Huddle user guide](../Huddle.UserGuide.md).

Find what you did in the left column; the other two say which files Huddle writes and what the Agents see.

[Agents](#agents) · [Teams and Projects](#teams-and-projects) · [Rooms](#rooms) · [Tasks and Views](#tasks-and-views) · [Library and Skills](#library-and-skills)

## Agents

| You… | Huddle writes | Agent effect |
| --- | --- | --- |
| Add an Agent | `Agents/<Name>/<Name>.md`, `team.db`, `Teams/<label>/` if missing | Comes online |
| Edit an Agent, or change Model, Effort, Work mode, Skills or Teams | Rewrites `<Name>.md` (Model, Effort and Work mode in `team.db`) | Restarts; conversation memory cleared. Changing only the Skills of an Agent that has one keeps it running, unless a Skill adds tools: it is told on its next Turn |
| Rename an Agent | Moves `Agents/<Old>/`; renames entries in `room-sessions/`, `file-state/`, `avatars.json`, `team.db`; rewrites Task creators and assignees and View filters | Restarts |
| Rename yourself on **Settings > Profile** | `profile.json`; renames your entry in `avatars.json` and your row in `team.db`; rewrites Task creators and assignees and View filters | None; Agents see your new Name on new and old messages from their next turn |
| Remove an Agent | Deletes `<Name>.md` only | Goes offline; Rooms, transcripts and `work/` stay |
| Restart an Agent | Deletes `room-sessions/<Name>.json` | Every Room starts fresh, with catch-up |

## Teams and Projects

| You… | Huddle writes | Agent effect |
| --- | --- | --- |
| Build a team (**Approve & hire**) | `Teams/<Team>/_team.md`, then an Agent file for each draft | The Agents are hired; start them from their cards |
| Details tab (**Save changes**) | `Teams/<Team>/_team.md` (purpose, Library folder) | Nothing else |
| Agents tab (**Save changes**) | An Agent file for each new draft, `_team.md`'s manager, the `teams:` line of each member taken off the Team, and removes the deleted Agents' files | The new Agents are hired; the ones taken off restart; the deleted ones are gone |
| Duplicate a Team | A new `Teams/<Team>/` and new Agent files; no memory, notes or Tasks | New Agents start |
| Use a process | `Teams/<Team>/AGENTS.md`, never over an existing one, and the process's settings in `_team.md` | Members read it at their next session |
| Import a Skill | `Skills/<name>/` with `.source.json` | Read on next `read_skill` |
| Turn a gate off | The `gates:` line of `_team.md` | None |
| Approve or decline a Sprint proposal | Approve creates the Sprint and adds the Tasks | The manager reads the outcome |
| Accept or reject a retro change | Accept edits the target file and adds a row to `Retro register.md` | The proposer reads the outcome; an edited Agent file restarts that Agent |
| Override a gate | The Task, with `gate overridden by Human` in its Timeline | Assignee woken |
| Add or remove an Agent | The `teams:` line in `<Name>.md` | That Agent restarts |
| Create a Project | `Teams/<Team>/<Project>/` | Members see it as a file change |

## Rooms

| You… | Huddle writes | Agent effect |
| --- | --- | --- |
| Start a Room | `team.db` | None until you post |
| Post a message | One line appended to `rooms/<roomId>.jsonl` | Addressed Agents take a turn |
| Write `@name /compact` | One line in `rooms/<roomId>.jsonl`, then the Agent's outcome line | That Agent compacts its conversation; other Agents only read the outcome |
| Turn **Let Agents join in** on or off | `team.db` | From the next message: on, every Agent in the Room reads each one; off, Agents answer as before |
| Archive a Room | `team.db` | None; Room still works |
| Delete a Room | `team.db`; deletes `rooms/<roomId>.jsonl` permanently | Resume entry pruned at next start |

## Tasks and Views

| You… | Huddle writes | Agent effect |
| --- | --- | --- |
| Create or edit a Task | `Teams/<Team>/[<Project>/]_tasks/<ID>.md` with a Timeline line | Assignee woken |
| Close or reopen a Task | Moves the file to or from `_tasks/_closed/` | Assignee woken |
| Save a View | `views.json` | None |

## Library and Skills

| You… | Huddle writes | Agent effect |
| --- | --- | --- |
| Save a Library note | The note, atomically | Watchers see a file change next turn |
| Rename or move a Library item | The item, plus every note linking to it | Watchers see file changes |
| Delete a Library item | Moved to the Recycle Bin | Watchers see a deletion |
| Pin a Library folder | `library-roots.json` | None |
| Add or change a Skill folder | Nothing; you write `Skills/<name>/` | Read on next `read_skill` |
| Edit any of these files by hand | — | Same as the in-app action; Tasks log `edited outside Huddle` |

## See also

- [Agents](agents.md): adding, editing and removing Agents.
- [Tasks](tasks.md): Tasks, gates and Views.
- [Library](library.md): saving, moving and deleting notes.
