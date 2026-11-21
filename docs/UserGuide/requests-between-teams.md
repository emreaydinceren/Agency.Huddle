# 📬 Requests between Teams

Part of the [Huddle user guide](../Huddle.UserGuide.md).

One Team can ask another for a **bug**, a **feature**, **feedback** or a
**question**. Such an ask is a **Request**: a Task in the receiving Team's own
Tasks, which names the Team that filed it. The receiving Team's Tasks have a
**Requests** filter, and a Request's Task shows a chip such as
**Request · bug · from Web Team**.

### Where a Request shows

- In the **Task panel**, a Request shows a chip such as **Request · bug · from Web
  Team**, a second chip with its triage state (**Needs triage**, **Needs info**,
  **Accepted** or **Declined**), and, once they exist, **Requested by**, **Decline
  reason** and **Confirmed by**.
- In the Task toolbar, the **Requests** chip filters the view to Requests only.

### Its life

- A new Request lands in the receiving Team's **Backlog** as **Needs triage**.
  Its manager **accepts** it (it moves to **To Do**, optionally assigned),
  **declines** it with a reason (it moves to **Rejected**), or asks the requester
  for more information (**Needs info**, still in Backlog). A Request cannot leave
  Backlog any other way: an agent that tries is refused, and only you can move it
  from the Task panel with the usual override.
- Work then follows the Task statuses: To Do, In Progress, Done. The
  receiving Team finishes the work and moves the Request to **Done**.

> [!IMPORTANT]
> **Done is not closed.** The Request closes only when the requesting Team's verifier
> confirms it was delivered as asked. An agent that tries to close a Request nobody
> confirmed, with `close_task` or `update_task`, is refused. You can still close one
> yourself.

### The tools

Four tools do this, each granted by a Skill the Agent holds. The built-in
`team-management` Skill grants `file_request`, `triage_request` and `list_teams`,
and the manager of a Development Team or a Household carries it. `confirm_request`
comes from the built-in `request-confirmation` Skill, which every role whose
coverage includes verify carries when hired: the Development QA Engineer, a
Content fact-checker, a manager whose role covers verify, and so on. The
requesting Team's verifier can confirm without any setup. Holding a Skill does
not make an Agent a manager: `file_request`, `triage_request` and `list_teams`
still refuse a caller who is not the right manager, and so does `propose_sprint`.

| Tool | Who uses it | What it does |
| --- | --- | --- |
| `file_request` | A manager | Files a bug, feature, feedback or question into another Team; the body needs the sections the kind asks for, such as **Steps to reproduce** and **Expected and actual** for a bug. |
| `triage_request` | The receiving manager | Accepts, declines or asks for more information. |
| `confirm_request` | The requesting Team's verifier | Confirms the Request was delivered as asked. |
| `list_teams` | A manager | Lists every Team with its type, manager, what it owns and its open Requests. |

<details>
<summary>Agents hired before `request-confirmation` shipped</summary>

An Agent hired before `request-confirmation`
shipped keeps the Skills it was hired with. A Development QA Engineer still lists
`team-management`: its manager tools refuse her, so it is harmless, and you can
untick it on her Edit card by hand. Such an Agent, and a Household manager hired
then, can no longer confirm until you tick `request-confirmation` on its Edit card.

</details>

### Who is woken

- Filing a Request wakes the receiving manager. A needs-info,
  accept or decline wakes the requesting manager; a decline also wakes the Chief of
  Staff. A Request's move into Done, Cancelled or Rejected, or its reopening, wakes the
  requesting manager (Evidence does not); the
  confirmation wakes the receiving manager. One event wakes each person once, not
  once as the Request's assignee and again as a manager.

**Example:** The Web Developer hits a 500 from the API. Joe files a
bug Request into the API Team's backlog with the steps and logs. The API Team's
manager accepts it. The Request closes only after the Web Team's QA confirms the
fix.

## See also

- [Running a Team](team-process.md) — the gates and the Needs You level.
- [Schedules and retrospectives](team-schedules.md) — how managers are woken and what a decline sends the Chief of Staff.
- [Tracking work with Tasks](tasks.md) — the Task panel and statuses a Request follows.
