---
status: accepted
date: 2026-11-27
---

# Worth knowing is a radar Agents keep

**Worth knowing** shows the Human's radar: the things Agents think the Human should keep in mind, whether coming up or
news. Agents add, list, update and close radar items with one tool, `radar`. The changes to a followed Task or note
([ADR-0108](0108-a-followed-note-or-task-posts-every-agent-change-to-worth-knowing.md)) stay in the Feed, under All. The
design is in [Huddle.Feed-Specifications.md](../Huddle.Feed-Specifications.md) §6.15.

This amends ADR-0108's Category row and builds on
[ADR-0107](0107-every-feed-item-carries-the-scope-it-was-posted-in.md) (the scope each item carries) and
[ADR-0104](0104-the-feed-is-the-one-list-of-what-waits-on-the-human.md) (what a Notification is). The owner decided it
on 27 November 2026.

## The problem

Under ADR-0108, Worth knowing listed edits to Tasks and notes. What the owner wanted was different: a view of what a
Human should have on their radar. That is often ahead ("the exam is on Friday"), sometimes news with no date ("the
teacher wrote that your son got a tardy slip"), and rarely an edit to a document.

## The decision

| | Decision |
| --- | --- |
| What an item is | A title, an optional detail, and a day or none. With a day it is coming up; without one it is a heads-up |
| Who keeps it | Agents, through the `radar` tool: `add`, `list`, `update`, `close`. Every Agent is offered it |
| How long it shows | A dated item until its day has passed. A heads-up until the Human dismisses it or an Agent closes it |
| Dismiss | Hides an item until an Agent changes it: an update shows it again |
| Edited in place | A radar item is changed, unlike a Feed item, so one thing is one item however often it changes |
| Window | Everything upcoming, however far ahead |
| Where it shows | The Worth knowing choice of the Feed Tab, the Notifications panel, and the Team and Project Feed tabs, for the view's scopes |
| Followed items | Their changes stay in the Feed, under All (Tasks and Documents) |

## Rejected

| Alternative | Why not |
| --- | --- |
| Keep Worth knowing as a list of changes | It shows the past, and what changed, not what the Human should keep in mind |
| Radar items as Feed items | A Feed item is never edited, so a moved date would be a second item, and retention would delete what is still ahead |
| Only dated items | News with no date is half of what a Human should know |
| A window (the next 7 or 30 days) | The owner chose everything upcoming; far-off items are few |
| A Feed item for each radar change | Two lists saying the same thing; not built in v1 |

## Consequences

- **Agents decide what is worth knowing.** The tool description tells them to add only what the Human would want to know
  without asking, and to list before adding so one thing is one item.
- **A past dated item is gone from view, not deleted.** It stays in `team.db`; nothing yet removes old rows.
- **No count.** Worth knowing never counts and never rings the bell: nothing on it asks the Human to act.
