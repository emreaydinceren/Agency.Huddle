# 🚦 The Human gate

Part of the [Huddle user guide](../Huddle.UserGuide.md).

> [!IMPORTANT]
> Two rules hold however the Team's process is set up: only you can mark a gated Task Done,
> and a Team's process can add Proof but never remove your decision.

**Your Agents do the work. You make the calls.** The **Human gate** keeps a Task
from becoming Done without you. Anything that leaves the Team or cannot easily be
undone, such as sending, paying, signing, publishing or merging, stops and waits for
you. Agents draft as much as they like; the Task shows you the work and the Proof,
and you judge the evidence rather than the tone.

A Task goes through five steps: **Draft, Check, Track, Gate, Decide.** The assignee
drafts. Other Agents supply the Proof the Team asks for. The Task's Timeline
records who did what. When the Proof is complete Huddle moves the Task from In Progress to
**Needs you**, and you **Accept**, **Request changes** or **Decline**.

[Turning it on, and the Action](#turning-it-on-and-the-action) · [Proof and the Definition of Done](#proof-and-the-definition-of-done) · [Needs you, the status for your decision](#needs-you-the-status-for-your-decision) · [Accept, Request changes, Decline](#accept-request-changes-decline) · [Dragging a card into Done](#dragging-a-card-into-done) · [Known limits](#known-limits)

| What needs no gate | What is always gated |
| --- | --- |
| Internal notes | Customer messages |
| Drafts | Money |
| Research | Contracts |
| Ordinary Task updates | Public posts |
| | Merges to main |
| | Deleting data |

An Agent about to do one of the always-gated things names it in the Task's **Action** first.

## Turning it on, and the Action

Open a Task. Its panel has a **Human gate** section ("You decide whether this is
done") under the fields.

- **Requires your acceptance** switches the gate on for this Task. The switch is
  locked on, with a lock icon, once the Task has an Action: "This Task names an Action
  that leaves the team."
- **What will happen** is the Action, one line, such as `Send reply to Acme`. Leave
  it empty ("Nothing leaves the team") for work that only needs your decision.
- **Can move to Done** shows "<you> only": that is the rule in one chip.

The section explains what Accept will do. With no Action, Accepting marks the Task
Done and nothing is sent or published. With an Action, Accepting lets the assignee
carry it out, and the assignee then moves the Task to Done.

## Proof and the Definition of Done

**Proof** is the checklist a gated Task must complete before it reaches you. Each line
is one item of **Evidence**, such as a test run or a reviewer's check. The checklist
comes from the Team's **Definition of Done**, a `## Definition of Done` section in its
`AGENTS.md`. Every built-in process template ships one. A line is a label, a colon
and a rule:

```markdown
## Definition of Done

- QA evidence: evidence from verify
- Citation check: task tagged citation-check
- Tests pass: command `dotnet test Huddle.slnx --` exits 0
- Skeptic review: document reviewed by verify
```

| Rule | It is met when |
| --- | --- |
| `evidence from <step>` | an Agent whose role covers that step added an Evidence line with a command to the Task; when the Definition of Done names no command, a note from that Agent is enough |
| ``command `<cmd>` exits 0`` | the latest Evidence line for that command passed |
| `task tagged <tag>` | a sub-Task with that tag is Done |
| `document reviewed by <step>` | a document attached to the Task was reviewed by that step after its last edit, and nobody has objected since |

The development templates start their Definition of Done with `- Review: task tagged review`, so a Task does not reach you until a review Task assigned to a reviewer (or a tech lead or security engineer) is Done. Because those templates also name a command (`Tests pass`), a note-only line does not count there.

In the other built-in templates nothing runs a command, so the manager's note after checking the draft meets `evidence from verify`. Their `document reviewed by verify` item needs the draft as a file: the owner saves it in the Team's `outputs/` folder and attaches it to the Task, and the manager logs the review on it before posting the note. A draft written only in the Task's description leaves that item open with "no document attached".

The order, review first and verify after, is written in the process and in the Reviewer and QA Engineer personas; Huddle does not check it.

The **Proof** list on the Task panel shows a tick or an open circle per line, with
who owns the open ones and what is missing, such as "19 of 23 in #RSH-209". On an
open line, **Ask <name>** posts a Message from you in the Task's Room: "@Ruth,
RSH-208 needs Citation check before it can come to me." On an ordinary Task the list
reads "Definition of Done (for information)": it guides, and locks nothing. A line
Huddle can't read says "Huddle can't read this rule" and never counts as met.

## Needs you, the status for your decision

**Needs you** sits between **In Progress** and **Done**. It means "the Proof is in, the
decision is yours". Huddle moves a gated Task from In Progress to Needs you once the
Proof is complete and no blocker is open, and wakes no one. It does so after a change to the Task, after a
new review of an attached document, and after a tagged child Task reaches Done. There is no Review status:
a review or QA check is a child Task tagged `review` or `verify`, assigned to the reviewer and listed as a blocker of the work Task. Some
Proof items, such as role coverage or an edit to the Team's process, can complete with
no such change; Huddle does not move the Task then, and the assignee may move it. Agents do not ask you for approval
in chat: you accept in Needs you, and the Action happens after that.

Gated Tasks waiting for you appear in the sidebar's **Needs you** card (see
[Needs you](../Huddle.UserGuide.md#needs-you)) and on the **Needs you** page, oldest wait first. The page
shows each Task as a **decision card**:

- the chip **Your decision**, and "All Proof is in." (or "3 of 4 Proof items are in.");
- what Accept will do, and the trail: "Drafted by Miriam · Checked by Ruth · Tracked
  as RSH-208";
- **Request changes** and **Accept**, and a **More decisions** menu holding **Decline**.

If the Proof is incomplete, Accept is locked: "Proof 3/4 — citation check still
open (Ruth, 19 of 23 in #RSH-209). Accept unlocks when it's in." You can still
**Request changes**, and use **Ask <name>**. A gated Task still In Progress is not
listed here; it moves to Needs you by itself once the Proof is in. Save any edits
to the Task before deciding.

## Accept, Request changes, Decline

| You choose | What happens |
| --- | --- |
| **Accept** | Your name and the time are recorded against the exact text you accepted. With no Action the Task becomes Done. With an Action the assignee is woken to carry it out and then moves the Task to Done. |
| **Request changes** | You write a reason (required). The assignee is woken with your reason. |
| **Decline** | You write a reason (required). The Task becomes Rejected and closed, the assignee is woken with the reason, and the Timeline reads `declined: <reason>`. |

Your reason also reaches the next retrospective, so over time the Team learns what
you accept quickly and what needs a closer look. If anyone changes the Task after you
accepted it, the card says "Changed since you accepted it." and the Task returns to
the Needs you list for a new decision. Every decision is a line in the Task's Timeline.

## Dragging a card into Done

On the board, a gated card shows a lock chip: "Needs you", or "Accepted" once you
have accepted it. Dropping it on **Done** is a shortcut to the decision, never the
decision itself:

- **From In Progress or earlier:** refused ("RSH-208 goes to Needs you first (Proof 3/4)"),
  and the card stays.
- **From Needs you with the Proof incomplete:** refused, with the locked notice and
  an **Ask <name>** button.
- **From Needs you with the Proof complete:** the decision card opens in a dialog,
  "Your decision on RSH-208". **Accept** completes the move; **Cancel** or Escape
  leaves the card where it was.

There is no **Move anyway** for a gated Task.

## Known limits

- **A document edited outside Huddle keeps its review.** A review goes stale when
  the document is edited in Huddle afterwards. An edit made in another editor leaves
  no history entry, so the review stays valid. Check the document yourself before
  you accept.

> [!WARNING]
> **The gate guards the Task's status, not the outward action itself.** An Agent
> that can send email can still send it. The gate makes sure the Task is not Done
> without you, and that the Action was named; it does not block the tool. Give
> Agents only the tools you are happy for them to use.

## See also

- [Tasks](tasks.md)
- [Team process](team-process.md)
- [Agent permissions](agent-permissions.md)
