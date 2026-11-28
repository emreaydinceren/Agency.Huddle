# Feed by scope: a Feed for each Team and Project

> [!NOTE]
> **Status: built 2026-11-27.** The design is in [the Feed specification](../Huddle.Feed-Specifications.md) §6.14, and the
> decision in [ADR-0107](../adr/0107-every-feed-item-carries-the-scope-it-was-posted-in.md). It was built before
> [Worth knowing](worth-knowing.md) ([ADR-0108](../adr/0108-a-followed-note-or-task-posts-every-agent-change-to-worth-knowing.md)),
> which needs its scopes (owner, 2026-11-27: Worth knowing OD-5). This brief is kept as the idea and its history. Drafted
> on 2026-11-27 from a conversation with the owner; the code facts in [What already exists](#what-already-exists) were
> true on that day, before it was built.

## The idea

Every Feed item records the **scope** it belongs to: **global**, a **Team** or a **Project**, the same
three scopes the Needs You level and the spend cap already use
([ADR-0088](../adr/0088-a-needs-you-level-per-scope-lets-a-teams-local-work-run-without-an-accept.md)).
Then the Feed is shown at each scope:

| View | Shows | Opened from |
| --- | --- | --- |
| **Global Feed** | Every item, whatever its scope. Today's Feed Tab and the Notifications panel, unchanged | The Activity bar's Feed link and the Top Bar's Notifications button, as today |
| **Team Feed** | The Team's items and the items of its Projects | The sidebar's sections for the Team, with Rooms, Tasks and the Library |
| **Project Feed** | The Project's items | The sidebar's sections for the Project |

A Human working on one Team sees what happened there without the rest of Huddle, and a Project's Feed is
the story of that Project.

## Why the global Feed keeps every item

The Feed's Needs you list is **the one complete list of what waits on the Human**
([ADR-0104](../adr/0104-the-feed-is-the-one-list-of-what-waits-on-the-human.md)). If the global Feed
showed only items of global scope, a Task in a Team that waits on the Human would be missing from it,
and the Human would have to open every Team to find their asks. So the global Feed stays the whole Feed,
and the Team and Project Feeds are narrower views of it. The bell's count stays global too.

## The design

### A scope on every item

Each item's scope is stored in a new sibling table, `feed_event_scopes(event_id, scope)`, indexed on
`scope`. It is a table rather than a column of `feed_events` because an existing `team.db` never gains a
column ([rules](../engineering/rules.md)). `CREATE TABLE IF NOT EXISTS` adds the table to an old database
at startup, and a row with no scope row reads as `global`. The table holds the scope key of ADR-0088:

| Scope | Value | Example |
| --- | --- | --- |
| Global | `global` | A Helper paused, an Agent's connectors turned on |
| Team | `team:<teamId>` | A Task directly under the Team, a Team Room |
| Project | `project:<projectId>` | A Task, a Room or a note in the Project |

The ids are the ones `ScopeIdStore` already mints in `team_ids` and `project_ids`, so a renamed Team or
Project keeps its items: nothing is keyed by name. A Team's Feed reads `scope = 'team:<id>'` plus the
scopes of its Projects (`project_ids.team_id`).

**The sender decides the scope**, as it decides `Notify` (Feed D-4). The Feed works nothing out. Each
producer already knows where its item lives:

| Producer | Items | Scope |
| --- | --- | --- |
| `TaskService` | `task-created`, `task-needs-you`, `task-assigned-to-you`, `gate-decision-due`, `request-awaits-you`, `task-proceeded`, and the Task items of Worth knowing | `TaskLocation`: its Project if it has one, else its Team |
| `NeedsYouTracker`, `ChatService`, `TeamRoomReconciler`, `HeldMentions` | Room items: mentions, Questions, Forms, Budget, created, joined, archived | `Room.Project`, else `Room.Team`, else `global` (a root Room) |
| `DocHistoryStore` | `document-changed` and the note items of Worth knowing | The folder the note is in: a Project's folder, a Team's folder, else `global` |
| `NeedsYouCaps` | `spend-cap-reached` | Its scope key as it is: the payload's `Scope` is already one |
| `SprintApprover` | `sprint-proceeded` | The Sprint's Team (the payload's `Team`), else `global` |
| Team Memory Helper | `team-memory-not-filed` | The Team |
| Jobs | `job-gave-up`, `room-job` | The scope of the Job's Room when it has one (the payload's `RoomId`), else `global` |
| Every other producer | Helpers, Memory Tidy, connectors and browser switches, pairing, admin, built-in Agent updates | `global` |

An Agent's own items (its connectors or browser turned on) are global: an Agent may belong to several
Teams.

**A scope is stored as it was**, like a Name (Feed spec §6.3). A Task moved to another Team keeps its old
items in the old Team's Feed; its new items go to the new one.

**It replaces the Team in the payload as the filter.** Today the Feed Tab's Team select reads
`json_extract(payload, '$.data.team')`, a Team's Name, and documents carry no Team, so a Team filter
never shows them (Feed OD-4). The stored scope fixes both: the Team select reads it, and a note in a Team's
folder is in that Team's Feed.

### The Team and Project Feeds

Each is the Feed Tab as it is today, narrowed to one scope: the same cards, Categories, grouping, new-items
pill and unseen bar. It has its own address, so its Tab is remembered
([ADR-0045](../adr/0045-a-tab-is-a-remembered-url-and-only-the-active-one-is-mounted.md)):

| View | Address |
| --- | --- |
| Global | `/feed`, as today |
| Team | `/teams/{Team}/feed` |
| Project | `/teams/{Team}/projects/{Project}/feed` |

The sidebar shows a **Feed** link among the selected scope's sections, beside Rooms, Tasks and the Library,
with the count of that scope's Needs you items.

The Category control (All, Needs you, and Worth knowing once [Worth knowing](worth-knowing.md#a-third-segment)
is built), the Agent filter and the Needs you list work inside the scope. Deciding on a card
works as in the global Feed: the card is the same component.

### What does not change

- **Producers still post once.** An item is one row with one scope. The three views are three queries.
- **The Notifications panel and its count** stay global.
- **Retention** (30 days for Activity, dismissed and resolved Notifications) is the same for every scope.

## What already exists

Checked on 2026-11-27.

| Fact | Where |
| --- | --- |
| The three scopes and their keys, `global`, `team:<teamId>`, `project:<projectId>`, for the Needs You level and the spend cap | [ADR-0088](../adr/0088-a-needs-you-level-per-scope-lets-a-teams-local-work-run-without-an-accept.md) |
| `team_ids` and `project_ids` map a Name to an id minted on first need; a rename keeps the id | `src/Huddle.App/Data/ScopeIdStore.cs` |
| `feed_events` has no scope column; the Team filter reads `json_extract(payload, '$.data.team')` | `src/Huddle.App/Feed/FeedStore.cs` |
| A Task knows its Team and its Project | `TaskLocation(Team, Project, Closed)` |
| A Room knows its Team and its Project, both fixed at creation; a root Room has neither | `src/Huddle.App/Data/Room.cs` ([ADR-0052](../adr/0052-a-room-belongs-to-the-root-or-to-one-team.md)) |
| Documents carry no Team in the Feed | [Feed spec](../Huddle.Feed-Specifications.md) §6.3, OD-4 |
| The Feed's Needs you list is the one complete list of asks | ADR-0104 |
| The Feed Tab is `/feed` with `category`, `agent` and `team` query values; one seen mark, `tab_seen_up_to` in `feed_state` | `src/Huddle.App/Components/Pages/FeedPage.razor`, `FeedStore.cs` |
| The Teams sidebar shows one Team with a scope list (the Team, then its Projects) and the sections of the selected scope | [wireframes.md](../engineering/wireframes.md) `S2c` |

## Rejected

| Alternative | Why not |
| --- | --- |
| The global Feed shows only items of global scope | The Needs you list would stop being the one list of asks (ADR-0104): a Team's asks would be in the Team's Feed only |
| A Team Feed of the Team's own items only, without its Projects | Most of a Team's work is in its Projects, so its Feed would be nearly empty, and the Human would open every Project to catch up. The Project Feed is the narrow view |
| The Team's Name as the scope | A rename would orphan every item. ADR-0088 met the same problem and keys by id |
| The scope in the JSON payload, as the Team is today (Feed D-18) | The scope is the main filter of three views, and `json_extract` cannot use an index. Feed D-18 kept the column list as first set; the sibling table leaves it as it is |
| The Feed works out an item's scope from its target | Feed D-3: the Feed infers nothing. The producer already holds the Task's location, the Room or the path |
| A separate Feed table per Team | One event would need copying into several tables, and the global Feed would have to merge them |
| A Team or Project tab on the Team page | The Project page now has only Process, and the sidebar's sections are where Tasks and the Library are reached for a scope (Team pages spec §6.6, superseded 2026-11-26). The Feed follows them |

## Open decisions

| # | Question | Recommendation |
| --- | --- | --- |
| OD-1 | Rows written before scopes have no scope | **Decided (owner, 2026-11-27):** read them as `global` and backfill nothing. Activity is deleted after 30 days; an older open ask still shows in the global Feed, where every ask is |
| OD-2 | The unseen bar uses one seen mark for the Feed Tab. Does each view keep its own? | **Decided (owner, 2026-11-27):** one mark per view, keyed by scope (`tab_seen_up_to:team:<id>`), so viewing a Team's Feed does not clear the global Feed's bar |
| OD-3 | Should the global Feed's Team select become a scope select (a Team or one of its Projects)? | **Decided (owner, 2026-11-27):** keep the Team select, reading the stored scope. A Project is one click away in its own Feed |
| OD-4 | What happens to an archived Team's or Project's Feed? | **Decided (owner, 2026-11-27):** its items stay in the global Feed, as they are today. Its own Feed follows its other pages: reachable when they are, with no new rule |
| OD-5 | A Team's one-to-one Rooms with its Agents are Team Rooms, so their items are in the Team's Feed. The Chief of Staff's are root Rooms | **Decided (owner, 2026-11-27):** keep it: a root Room is `global`, so nothing changes for the Chief of Staff |

## Not in scope

- **A scope chosen by an Agent.** The producer sets it from where the item lives; no tool takes a scope.
- **Moving old items when a Task or a Room moves.** Items keep the scope they were posted with.
- **A Feed per Agent.** The Agent filter (`/feed?agent=<Name>`) already narrows any view.
