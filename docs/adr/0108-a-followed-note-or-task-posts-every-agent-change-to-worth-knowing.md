---
status: accepted
date: 2026-11-27
---

# A followed note or Task posts every Agent change to Worth knowing

A Library note or a Task can be **followed**, with `feed: true`. Every save or comment an Agent or a Helper makes on a followed
item posts one Feed item, in a third Category, **Worth knowing**, so the Human learns of the change without opening the
item. The Human's own edits are never posted. The design is in
[Huddle.Feed-Specifications.md](../Huddle.Feed-Specifications.md) §6.15.

This builds on [ADR-0104](0104-the-feed-is-the-one-list-of-what-waits-on-the-human.md) (the Feed's lists and what a
Notification is), [ADR-0088](0088-a-needs-you-level-per-scope-lets-a-teams-local-work-run-without-an-accept.md) (the
scope each item carries, see [ADR-0107](0107-every-feed-item-carries-the-scope-it-was-posted-in.md)),
[ADR-0060](0060-a-documents-history-is-what-its-editors-report.md) (a note's History is what its editors report) and
[ADR-0063](0063-the-feed-is-a-stored-history-that-each-domain-component-posts-to.md). The owner decided it on
27 November 2026.

## The problem

A meeting moved, a deadline slipped or a notice arrived, and an Agent changed a note or a Task to say so. The Human
learns of it only by opening the item, or never. Everything an Agent does shows as Activity, so what the Human wants to
hear about is lost in what they do not.

## The decision

| | Decision |
| --- | --- |
| Following | A Task has a `feed` flag (a **Show changes in the Feed** checkbox, and a `feed` argument on `create_task` and `update_task`). A note has `feed: true` in its front matter. Turning it on or off posts nothing and wakes no Agent |
| What posts | An Agent's or a Helper's save to a followed Task posts `task-changed`, naming the exact change in words Huddle writes, with no model call. An Agent's or a Helper's comment on it posts `task-commented`, its first line cut at 200 characters. A followed note's change posts `note-changed` in place of `document-changed`: one change is still one item |
| One item per save | However many fields a save changed, it posts one item |
| Who is not posted | The Human's own edits, and Huddle's own writes |
| What the note item says | The Agent's one-line summary from `log_change`, and up to five `sources`, each a label and a link, kept in the note's History |
| Never edited | A Feed item is never edited. Each change is a new item |
| Category | **Worth knowing** is a third segment beside All and Needs you. Its items are Activity: no count, not on the bell, not in the Notifications count |
| Agents are told | One paragraph in the system prompt ("Following items") and a sentence in each tool's description. Without it an Agent would not know when to set `feed: true` or how to report a change |

## Rejected

| Alternative | Why not |
| --- | --- |
| Make a followed item's change a Notification | It is not an ask: nothing ends it, so it would count for ever (ADR-0104) |
| A Helper writes the text of every item | Cost and delay for what the change record already says exactly |
| Post every change, followed or not | The Feed would fill with the Team's own working notes |
| Follow by a list kept in the app | A second place to keep true. The flag lives on the item, so a file edited by hand follows too |
| Post a followed Task's changes as an Agent's own words | Nothing checks them. Huddle writes the Task text; only the first line of a comment is the Agent's |

## Consequences

- **A followed note needs a good summary.** A step Huddle already has sends the Agent back once if it changed a note and
  logged nothing. How often a note change arrives without sources is to be measured in the first real use.
- **An Agent can follow an item the Human did not want.** The prompt tells it to leave the Team's own notes alone and
  never to clear a flag the Human set.
- **A Task moved to another Team** keeps its earlier items where they were posted (ADR-0107).
