# Needs you and the Human gate

These features keep you in charge: one place for everything waiting on you, and a rule that important
work can't finish without your say. For step-by-step help, see
[Needs you](../../Huddle.UserGuide.md#needs-you) and
[The Human gate](../../UserGuide/human-gate.md) in the User Guide.

[Back to Features & Capabilities](../Features-&-Capabilities.md)

The first part of this page is a quick overview. For rules, limits and fixes, see
[In more detail](#in-more-detail).

## See what's waiting on you

The **Feed** is the one list of what waits on you. Open it with the **Needs you** filter, and you decide on its
cards. There is no separate page for it. The list is complete:

<img alt="The Feed's header and filter row: All, Needs you, Tasks, Documents, Rooms and Gates, each with a count, and an All teams selector." src="../../images/feed/feed-tab-header.png" width="640">

*The Feed's filter row, with Needs you beside All, Tasks, Documents, Rooms and Gates.*

| What waits | What's in it |
| --- | --- |
| Rooms | Rooms with an unanswered mention, an open question or form, a spent Budget, or a Job for you |
| Tasks | Tasks waiting for your decision, and Tasks assigned to you |
| Spend cap | A question from a Team that reached its spend cap |
| Requests and gates | A Request only you can confirm, a Task move a gate refused, and a request held while its Room was paused |
| Devices and notices | A device asking to pair, and the other [Notifications](feed-and-notifications.md#what-rings-the-bell) |

Expand a card to decide: a gated Task that waits shows the same **Accept**, **Request changes** and **Decline**
card as on the Task, and a spend cap shows **Let it spend another** and **No**. The **Wake** buttons stay on their cards.

The **Rooms waiting on you** card in the sidebar lists the Rooms too, and its heading opens the Feed's **Needs you**.
A Room leaves the card when you post or press ×.

## Decide before work leaves the Team

The **Human gate** means a Task can't be Done until you accept it. A Task must have the gate on if it
names an **Action** that leaves the Team, such as sending, paying, signing, publishing or merging.

1. The Agent does the work and records Evidence.
2. Once the Task's **Proof** checklist is complete, Huddle moves it to **Needs you**.
3. You choose **Accept**, **Request changes** or **Decline** on the decision card.

The Proof checklist comes from the Team's **Definition of Done**.

> [!IMPORTANT]
> Only you can make a gated Task Done, and dragging its card to Done opens the decision instead.

<img alt="A Task's decision card: a Human gate note reading Requires your acceptance, a Your decision note reading All Proof is in, a Request changes button and a greyed Accept button." src="../../images/components/task-human-gate-decision.png" width="320">

*A decision card. Accept is greyed here until the Task moves to Needs you.*

## Choose how much waits for you

The **Needs You level** sets how much of a Team's work waits for your Accept. **Ask me** is the default. **Run inside
the Team** lets a local merge of a Task's own branch, and a Sprint whose Tasks all run inside the Team, go ahead without
you. Pushes, Task Actions and connector calls still wait. You can set it for everything in **Settings**, for one Team on
its **Process** tab, or for one Project. See [Needs You levels](#needs-you-levels).

## Let Helpers catch what's easy to miss

**Helpers** are small background agents that make one judgement, with no tools or memory, and Huddle
applies the result.

| Helper | What it does |
| --- | --- |
| **Needs Human** | Reads an Agent-written Task and turns the gate on when the work leaves the Team |
| **Team Memory** | Decides whether a fact an Agent proposes gets filed, and where |
| **AGENTS.md Changes** | Summarises an edit to your rules for running Agents |

**Needs Human** only adds caution. It never judges your own Tasks, and it leaves alone any Task where
you turned the gate off.

Each Helper has a daily call cap with **Continue (+10 today)**. **Settings > Helpers** sets its on/off,
Adapter, Model, Effort and cap.

## Other limits you control

- **Room Budget.** A Room pauses after a set number of Agent replies without you. See
  [Rooms and chat](rooms-and-chat.md).
- **Task wake-ups.** Each Task allows 10 Agent-made wake-ups before you choose **Allow 10 more**. See
  [Tasks](tasks.md).
- **Team gates.** Require Evidence, a passing check or your Accept before a merge. See
  [Running a Team](running-a-team.md).

## In more detail

### How the Rooms waiting on you card works

<details>
<summary>Show how the card behaves</summary>

Rooms are listed longest wait first, and each row shows who asked and when.

| You do this | What happens |
| --- | --- |
| Open the Room | It stays listed, so you can read now and come back |
| Post in the Room | It leaves the list |
| Press × | It hides until something new makes it wait. The Question or Form behind it stays unanswered |
| Press **Continue** on a paused Room | Only the paused reason clears |

After a restart, Rooms with an unanswered mention in the last 50 Messages are listed again. A Question an Agent
asked that is still waiting is listed again too, with its card still in the Room. A waiting Form is gone, and so
is any × you pressed.

Tasks to decide are in the Feed's **Needs you**, not on this card. They leave only when you decide or the status
changes, and after a restart any that is missing from the Feed is posted again.

</details>

### What gets gated

| Category | Examples |
| --- | --- |
| Always gated | Customer messages, money, contracts, public posts, deleting data, and any push |
| Gated unless you choose otherwise | Merges to main wait at **Ask me**; see [Needs You levels](#needs-you-levels) |
| No gate needed | Internal notes, drafts, research, ordinary Task updates |

### Needs You levels

| Level | What waits for you |
| --- | --- |
| **Ask me** (the default) | Every merge into main, every push, every Task with an Action, every connector call |
| **Run inside the Team** | The same, except a local merge of a Task's own branch once its Proof is complete, a Sprint whose Tasks all run inside the Team, and a Task an Agent creates straight into such a Project go ahead without your Accept |

Any push, any Task Action marked **Requires your acceptance**, and every connector call wait at both levels.

- **Where to set it.** **Settings > Needs You level** for everything, a Team's **Process** tab for that Team, and a
  Project's **Needs You level...** action. The most specific one wins, and a scope you leave unset inherits from the
  one above. A line under the control says which level is in force and where it comes from.
- **Only you set it.** An Agent, a Helper or a retro proposal can't change it.
- **Spend cap (USD).** Optional, beside **Run inside the Team**. When the scope has spent that much running inside the
  Team, it falls back to **Ask me** and asks you here and in the Feed's **Needs you**: **Let it spend another** that amount, or **No, ask
  me for each step**. Yes allows one more cap. No keeps it on **Ask me** until you change the level or the cap.
- **What you see afterwards.** A step that went ahead appears in the Task's Timeline and the Feed.
- **What it can't catch.** The level reads the command an Agent runs, so a script or an alias in a git config file can
  still merge or push, and one Accept on a push Task lets the Team push anything for up to 24 hours. For a guarantee,
  protect the branch on your git server. See [Running a Team](running-a-team.md#how-the-merge-gates-work).

### Setting it up on a Task

<details>
<summary>Show the Human gate controls</summary>

The Task's **Human gate** section has:

| Control | Meaning |
| --- | --- |
| **Requires your acceptance** | Turns the gate on. It locks on once the Task has an Action |
| **What will happen** | The Action, in one line, such as `Send reply to Acme`. Leave it empty for work that only needs your decision |
| **Can move to Done** | Shows that only you can |

</details>

### Writing a Definition of Done

<details>
<summary>Show how to write a Definition of Done</summary>

Proof comes from a `## Definition of Done` section in the Team's `AGENTS.md`. Every built-in process template
ships one. Each line is a label, a colon and a rule:

```markdown
## Definition of Done

- QA evidence: evidence from verify
- Citation check: task tagged citation-check
- Tests pass: command `dotnet test Huddle.slnx --` exits 0
- Skeptic review: document reviewed by verify
```

| Rule | It is met when |
| --- | --- |
| `evidence from <step>` | An Agent whose role covers that step added an Evidence line with a command, or only a note when the Definition of Done names no command |
| ``command `<cmd>` exits 0`` | The latest Evidence line for that command passed |
| `task tagged <tag>` | A sub-Task with that tag is Done |
| `document reviewed by <step>` | An attached document was reviewed by that step after its last edit, with no objection since |

On the Task, each line shows a tick or an open circle, with who owns the open ones and what's missing. **Ask
{name}** posts a Message from you asking for it. A line Huddle can't read says so and never counts as met. On
an ordinary Task the list is for information and locks nothing.

A new review of an attached document, or a tagged child Task reaching Done, moves the Task too. Some Proof, such as
role coverage, can complete without any change to the Task. Huddle doesn't move the Task then, and the assignee may
move it instead.

</details>

### What each decision does

| You choose | What happens |
| --- | --- |
| **Accept** | Your name and the time are recorded against the exact text. With no Action the Task becomes Done. With an Action the assignee is woken to carry it out, then moves the Task to Done |
| **Request changes** | You write a required reason, and the assignee is woken with it |
| **Decline** | You write a required reason. The Task becomes Rejected and closed, and the assignee is woken with the reason |

If anyone changes the Task after you accept it, the card says "Changed since you accepted it." and the Task
returns to the list for a new decision. Your reasons also reach the next retrospective.

A Task that lists no Proof says "No Proof is needed." An accepted Task that leaves **Needs you** and comes back needs a new Accept.

If the Proof is incomplete, **Accept** is locked, and you can still **Request changes** or use **Ask {name}**.
Save any Task edits before deciding.

### Dragging a gated card to Done

| From | Result |
| --- | --- |
| In Progress or earlier | Refused, and the card stays |
| Needs you, Proof incomplete | Refused, with the locked notice and **Ask {name}** |
| Needs you, Proof complete | The decision card opens. **Accept** completes the move |

There is no **Move anyway** for a gated Task.

When an Agent tries to finish a gated Task itself, the refusal says whose acceptance the Task needs, whether it is
already in Needs You or must be moved there when its Proof is complete, and that the Agent is woken when you decide.

### Helpers in depth

<details>
<summary>Show the Helpers' caps and costs</summary>

| Helper | Daily cap | Starts on |
| --- | --- | --- |
| **Needs Human** | 50 calls | Claude, Haiku, low effort |
| **Team Memory** | 30 calls | Haiku, low effort |
| **AGENTS.md Changes** | 20 calls | Claude, Haiku, low effort |

**Needs Human** reads a Task when an Agent creates it or rewrites its title or description. It skips Tasks you
created or edited, Tasks that already have an Action, Tasks that are Done or Cancelled, and saves where only
the status or an Evidence line changed.

- **A Helper never blocks work.** If it fails or times out, the Task stays as saved, and its card shows **Last
  error**.
- **At the cap** it shows **Paused — daily cap reached**. **Continue (+10 today)** allows ten more for today, and
  saves made while paused are skipped and counted.
- **Cost.** A call costs a fraction of a cent on Haiku, about 12 cents a day at a cap of 50. The wake-up of an
  assignee is a full Turn on that Agent's model and usually costs more. It happens at most once per Task.
- **Settings.** Each card also has **Edit the prompt**, **Save** and **Reset to defaults**.
- **When Adapters are off,** Helpers do nothing, and the tab says so.

</details>

### Limits to keep in mind

> [!WARNING]
> The gate guards the Task's status, not the outward action. An Agent that can send email can still send
> it. Give Agents only the tools you're happy for them to use.

- **An edit outside Huddle keeps a document's review.** Check the document yourself before you accept.
