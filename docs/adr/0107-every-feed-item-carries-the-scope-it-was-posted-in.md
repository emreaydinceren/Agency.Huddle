---
status: accepted
date: 2026-11-27
---

# Every Feed item carries the scope it was posted in

Every Feed item stores one scope: `global`, `team:<teamId>` or `project:<projectId>`. The producer that posts the item
decides it. The global Feed still shows every item, and each Team and Project gets a Feed of its own that narrows the
same list. The full design is [Huddle.Feed-Specifications.md](../Huddle.Feed-Specifications.md) §6.14.

This amends [ADR-0063](0063-the-feed-is-a-stored-history-that-each-domain-component-posts-to.md) (the Team filter read
a Name out of the payload) and builds on
[ADR-0088](0088-a-needs-you-level-per-scope-lets-a-teams-local-work-run-without-an-accept.md), whose three scope keys it
reuses, and [ADR-0104](0104-the-feed-is-the-one-list-of-what-waits-on-the-human.md), whose one list of asks it keeps
whole. The owner decided the shape on 27 November 2026.

## The problem

- **The Team filter is a guess from a Name.** It read `json_extract(payload, '$.data.team')`. A document carries no Team,
  so a note in a Team's folder never appeared under that Team (Feed OD-4), and a rename left old items under the old
  Name.
- **Nothing narrows the Feed to the work in front of the Human.** A Human working in one Team or Project sees every
  other Team's items too.

## The decision

| | Decision |
| --- | --- |
| Where it is stored | A sibling table `feed_event_scopes(event_id, scope)`, indexed on `scope`. An existing `team.db` never gains a column, so it is a table, created with `CREATE TABLE IF NOT EXISTS`. A row with no scope row reads as `global` |
| What the value is | The scope key of ADR-0088, built from the ids `ScopeIdStore` mints, never from a name. A rename keeps the history |
| Who decides | The sender, as it decides `Notify` (ADR-0063). The Feed works nothing out. A Task posts its Project or else its Team; a Room its Project, else its Team, else global; a note the folder it is in; a spend cap, a Sprint and the Team Memory Helper the scope they belong to. Helpers, connectors, devices, pairing, an Agent's own settings and every other producer are global, because an Agent can belong to several Teams |
| Kept as posted | An item keeps its scope. A Task moved to another Team leaves its old items in the old Team's Feed |
| Three views of one list | The global Feed shows every item. A Team's Feed shows the Team's items and its Projects'. A Project's Feed shows the Project's. The bell, its count and the Notifications panel stay global |
| One seen mark per view | Each view keeps its own "seen up to here" mark, keyed by scope, so reading a Team's Feed does not clear the unseen bar of the global Feed |
| The Team select | The global Feed's Team select reads the stored scope. Documents in a Team's folder now show under it (closes Feed OD-4) |

## Rejected

| Alternative | Why not |
| --- | --- |
| A `scope` column on `feed_events` | An existing `team.db` never gains a column |
| Show a Team's items only in its own Feed | The Needs you list is the one complete list of asks (ADR-0104). A Task in a Team that waits on the Human would be missing from the global Feed |
| Work the scope out when reading, from the payload's Team and the target | The Feed would have to know where every kind of target lives, which ADR-0063 rejected; a document has no Team in its payload |
| Key a scope by name | A rename would orphan the history |
| Give an Agent's own items a Team | An Agent may belong to several Teams |

## Consequences

- **Two notices leave the Team select.** `team-archived` and `team-rename-stuck` are global; they no longer show when a
  Team is chosen.
- **Rows from before scopes read as global.** Until they age out (30 days), rows from before scopes still match the
  global Team select by the payload's Team; they never appear in a Team's or Project's own Feed.
- **A producer that posts must pass a scope.** `FeedMessage` carries it; a missing one means `global`.
