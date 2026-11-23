---
status: proposed
date: 2026-11-23
---

# The Feed is the one list of what waits on the Human

**Needs you** in the Feed lists every open ask, and the Human decides there. The `/needs-you` page goes: its address
opens the Feed's Needs you list. What decides that something waits does not change: `NeedsYouTracker`, the Task files
and the other producers keep deciding, and the Feed keeps being told. The full design is
[Huddle.Feed-Specifications.md](../Huddle.Feed-Specifications.md) §13.

This amends [ADR-0063](0063-the-feed-is-a-stored-history-that-each-domain-component-posts-to.md) (the Feed sits beside
Needs You and is read-only), and where [ADR-0050](0050-needs-you-is-derived-from-room-events-and-held-in-memory.md),
[ADR-0061](0061-a-human-gated-task-waits-in-needs-you-for-the-humans-acceptance.md) and
[ADR-0088](0088-a-needs-you-level-per-scope-lets-a-teams-local-work-run-without-an-accept.md) show their entries.

## The problem

Two lists carry the name "Needs you" and neither is complete.

- **The page is partial.** It lists gated Tasks, Rooms and spend cap questions. A Task assigned to the Human, a Request
  only the Human can confirm, a refused gate move, a request held while its Room was paused and a device asking to pair
  are in the Feed only. The page can say "Nothing needs you" while the bell shows a count.
- **The Feed cannot be acted on.** A gated Task's card sends the Human to the page. A spend cap's card has no button.
- **The Feed's list has gaps and leftovers.** A gated Task the Human moved into Needs You posts nothing. Some
  Notifications have no producer that ever resolves them, so they count for ever. A dismissed Notification is deleted
  after 30 days even when the ask is still open.
- **The page is hard to reach.** Its links are drawn only while something waits. The Feed has a fixed tile.

## The decision

| | Decision |
| --- | --- |
| One list | The Feed's Needs you list is the only complete list of asks. `/needs-you` replaces its own address with `/feed?category=needs-you` |
| Who decides | Unchanged. The producers decide, post and resolve; the Feed works out nothing (ADR-0063) |
| Deciding | An expanded Feed card draws the existing `TaskDecisionCard` for a gated Task that waits, and the existing `NeedsYouCapAskCard` for an open spend cap question. The Wake buttons stay; nothing else becomes an action in the Feed |
| Every Notification ends | A source type may be a Notification only when something ends it. An **ask** ends when its producer resolves it. A **notice** has no such moment and ends when the Human dismisses it. Anything else is Activity |
| The Human's own move | A gated Task the Human moves into Needs You is posted as an ask. The rule "no Notification for the Human's own action" otherwise holds |
| Retention | Only a Notification that is both dismissed and resolved is deleted. An open ask is never deleted by age |
| A lost post | At startup, a gated Task that waits and an open spend cap question with no open Notification are posted |
| No off switch | `Team:Feed:Enabled` is removed. With one list, turning it off would hide every ask |

**Dismiss keeps its two meanings apart.** Dismissing an ask hides it from the bell's panel and leaves it in the Feed's
Needs you list, as today. Dismissing a notice also resolves it.

## Why the stored list can now be trusted as the list

ADR-0063 rejected "Replace Needs You with the Feed's Notifications", because a stored list can disagree with live state.
That is still right about state, and the state is not moved. A Feed card reads the Task or the cap when it is drawn and
offers a decision only while the live answer is "waiting", so a stale row can show an ask that is over but cannot act on
it. The opposite error, an ask with no row, is what the startup post closes. A Mention lost the same way still shows in
the Rooms view, which reads the tracker.

ADR-0063 also left Accept out because ADR-0061 binds it to a hash of what the Human saw. The card that does this is the
one that is drawn: `TaskDecisionCard` runs in the Feed exactly as on the Task panel, passes its own Task's version, and a
Task that changed under it is refused and redrawn.

## Rejected

| Alternative | Why not |
| --- | --- |
| Widen the page to list every ask | It would repeat the Feed's list, with a second count under the same name |
| Keep both, and rename one | The Human still has to look in two places to know that nothing waits |
| Derive the Feed's Needs you list from live state when read | The Feed would have to know the rules of Rooms, Tasks, Requests, gates, caps and devices, which ADR-0063 rejected |
| Move the tracker's state into the table | A second copy of what the Transcript says (ADR-0050) |
| Make every Notification without a resolver Activity | A Job of the Human's that never ran, or a rename that did not finish, would reach no badge |
| Give each notice a resolver of its own | Four more conditions to keep true. The Human's dismissal already exists |
| Keep `Team:Feed:Enabled` and hide only Activity | A third state for a switch nobody needs; `ActivityRetentionDays` already limits Activity |

## Consequences

- **The Feed is no longer read-only.** The note under its header changes. Replying into a Room, confirming a Request,
  moving a refused Task and approving a device still happen where they do today; their cards open that place.
- **The sidebar's card lists Rooms only,** and its heading opens the Feed's list. Tasks and caps leave it.
- **The Top bar's "N Tasks need you" pill opens the Feed's list** instead of My Tasks.
- **`memory-tidied` becomes Activity** (owner, 2026-11-23). This reverses decision D-17 of the
  [Memory Tidy spec](../Huddle.MemoryTidy-Specifications.md), and it leaves the bell. `team-memory-not-filed` becomes
  Activity too, which its own spec already says; the code posts it as a Notification by mistake.
- **An install that set `Team:Feed:Enabled` to false has its Feed back.** The key is ignored.
- **Rows already stored are not rewritten.** A `memory-tidied` or `team-memory-not-filed` row posted before the change
  stays an open Notification.
- **A post is still dropped when the queue is full.** The startup post repairs it, so a Task or cap ask lost that way is
  missing until the next start.
