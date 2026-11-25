# 📋 Running a Team

Part of the [Huddle user guide](../Huddle.UserGuide.md).

Once a Team is hired, these decide how it works day to day: its process and gates,
its Playbooks and Missions, the schedules that wake its manager, Requests between Teams, retrospectives, and the
Household team.

[Process and gates](#process-and-gates) · [The Process tab](#the-process-tab) · [Playbooks](#playbooks) · [Missions](#missions) · [The Needs You level](#the-needs-you-level) · [The seven gates](#the-seven-gates)

## Process and gates

A Team's **process** says how its work is done, in two files in the Team folder:

- **`AGENTS.md`** holds the prose every member reads at the start of each session: the
  steps, the `## Onboarding` section and the Definition of Done. See
  [Writing rules in `AGENTS.md`](second-brain.md#writing-rules-in-agentsmd).
- **`_team.md`** holds the settings Huddle enforces, as lines in its frontmatter:
  - `gates:` lists the gates the Team enforces, from [the seven gates](#the-seven-gates).
  - `checkCommand:` names the command whose passing Evidence the merge gate looks for.
  - `wip:` sets a limit on work in progress.
  - `retro:` and `digest:` set when a retrospective and a digest run, such as
    `retro: { every: 10, unit: 'done-tasks' }`. See
    [Digests and retrospectives on a schedule](team-schedules.md#digests-and-retrospectives-on-a-schedule).

A Team of a type gets its process when you hire it in **Build a team**. A Team that has
none, such as a Blank Team or one that began as a label, gets it from the **Process** step on
the manager's card, or by writing the files yourself. **Start blank** writes an `AGENTS.md` with a heading
outline and no settings; **Use this process** writes the type's prose to `AGENTS.md`
and its settings to `_team.md`. Neither overwrites an existing `AGENTS.md`, and a
setting `_team.md` already holds is kept. The team types ship several templates,
such as a lightweight flow, spec-driven, sprints and maintenance for a Development
Team, and household basics for a Household.

> [!NOTE]
> A `Process.md` from before the Second Brain is no longer read. Huddle logs a
> warning naming it at start-up; move its prose into `AGENTS.md` and its settings into
> `_team.md`.

## The Process tab

A Team with a `_team.md` has a **Process** tab on its page. The settings come first, and the
Team's `AGENTS.md` follows them under **Process document**, with an **Edit** button in that
heading's row that opens the file in the Library in Split.
At the top sits the Team's [Needs You level](#the-needs-you-level) with the caption "A merge into main and every push that Huddle sees in an Agent's command wait for your Accept. The level above decides which merges wait.", and below it the switch **One Task at a time in each Project** and, under **Rules Huddle enforces**, one switch for each gate `_team.md` turns on (except `accept-before-merge`, which the level replaces). Under each switch, the tab says what the rule does and what **On** and **Off** mean for the Team. Turning a rule's
switch off asks first, naming the gate and its risk (for example, "A Task can then
be marked Done with no verified Evidence."). Only **Turn off** rewrites the `gates:`
line of `_team.md`; **Cancel** leaves the file alone and the switch on. The tab only
lists gates that are on; to turn one on, edit `_team.md`.

A Team with no `AGENTS.md` shows "No process yet" under **Process document**. **Add a
process** there writes an `AGENTS.md` with the headings of a process and opens it in the
Library, ready for you to fill in. It never replaces a file that is already there.

## Playbooks

A Playbook is how the Team's Agents work, in any kind of work: how they ask you, when
they write to everyone, how a manager triages and runs a mission. There are two, an
**Agent Playbook** that every member reads (the manager too) and a **Manager
Playbook** that the manager reads as well. Agents read them in full at the start of
every session. Your Team's [Process](#the-process-tab) holds only what is special to
that kind of work.

A Team page has two tabs after **Process**, **Manager playbook** and **Agent
playbook**, one for each Playbook. Each tab shows one section: a chip, its buttons at
the top right, and the text. **Edit** opens the Team's own Playbook in the Library in
**Split**, so you type beside the preview.

- **Huddle default.** The Team reads the default that ships with Huddle. You can
  change it for every Team on the default under **Settings > Prompts**, in the
  **Playbooks** group, where the Agent Playbook is the field named **Member Playbook**.
  Running Agents hear of the edit at their next Turn.
- **Customize for this Team.** Writes the Team's own copy, starting from the default,
  and opens it in the Library, also in **Split**. The chip reads "Customized for this Team", and
  from the next Turn the Team's Agents read your file instead of the default. It needs
  the Library on.
- **Default updated.** If Huddle's default changes after you customized, a notice says
  so. **Show changes** compares the default you started from with the new one;
  **Keep my version** keeps your text and silences the notice; **Reset to default…**
  discards your file.
- **Reset to default…** asks first. **Reset** deletes the Team's own Playbook, and its
  members read the Huddle default from their next Turn.

Above each Playbook, a locked panel shows the **Huddle rules**: the mechanics Huddle
enforces. They are always sent and can't be edited. A Playbook is long text that every
Agent reads every session, so keep a customized one short: the tab warns when it is
over the limit, and Agents read only the first part. Agents can't edit a Playbook
themselves; they propose a change in a retro, or ask you.

## Missions

A mission is a Project's goal. To give one, make a Task for the goal and assign it to
the Team's manager. The manager keeps `mission.md` in the Project's Team Memory:
the goal, what done looks like and where the work stands. It reads that file when it
wakes, so the goal survives a restart. Change the mission by telling the manager, or by
editing `mission.md` yourself.

When you ask for work that is too large for a few Tasks, the manager starts a Project
for it without asking you first, tells you what it started and why, and creates the
mission Task itself. Renaming and archiving a Project stay yours.

## The Needs You level

The **Needs You level** says how much of a Team's work waits for you. There are two levels.

| Level | What waits for you |
| --- | --- |
| **Ask me** (the default) | Everything that waits today: every merge into main, every push Huddle sees in an Agent's command, every Task with an Action, every connector call. |
| **Run inside the Team** | The same, except three steps go ahead without you: a **local merge** into main of a Task's own branch (named after the Task's id) once its Proof is complete, a **Sprint** proposal (approved at once when every Task it names runs inside the Team) and new Backlog Tasks. |

Under both levels, in every Team, these still wait for your **Accept**: every `git push` Huddle sees in an Agent's command, whatever its form (a named branch, a URL, a path, `--all`; it passes
only when you accept a Task whose Action names the push, and an Agent in no Team is refused every push it is seen making), every Task with an Action (send, pay, publish,
sign, delete) or marked **Requires your acceptance**, and every connector call.

> [!WARNING]
> Huddle asks before a merge or push by reading the command an Agent runs, so it is an early warning and not enforcement. The caption under the level control says the same.

**What this cannot catch.** These get past it:

- a script, or a command built with `$(…)`, that merges or pushes (`./deploy.sh`);
- a git alias saved earlier in a git config file. A push alias set on the same command line (`-c alias.x=push`, `git config alias.x push`) is caught; a merge alias is not;
- a Task an Agent creates straight into a project (or a Team) set to **Run inside the Team**;
- the push window: one Accept on a Task whose Action names a push lets the Team push anything for up to 24 hours (one hour after the Accept took the Task to **Done**);
- the Needs Human Helper, which is a model and may still send a merge to you that it should not have;
- an Agent on the Codex Adapter, which has no hook;
- a Task with an Action: it waits in **Needs you** for your Accept, but Huddle cannot stop an Agent doing that step another way.

For a guarantee, protect the branch on your git server (branch protection). A connector call asks you first (see the known limits for its soft edges).

You set the level in three places, and the most specific one wins: **Settings › Needs You level** for everything, the **Process** tab of a Team page
for that Team, and **Needs You level…** on a project for that project. A scope you leave unset inherits from the one above, and the line under the
control says which level is in force and where it comes from. The level is kept in Huddle's own database (`team.db`), not in `_team.md` or `_project.md`,
so only you can set it: an Agent, a Helper or a retro proposal has nothing to write, and editing those files or moving a Task file changes
nothing. A Task's level is fixed where Huddle put it (or where you last moved it) and can only get stricter: an Agent that moves a Task into a
**Run inside the Team** project does not lax it, and a Task Huddle did not place is on **Ask me**.

Beside **Run inside the Team** you can enter a **Spend cap (USD)**. When the Team (or project) has spent that much running inside the Team it
falls back to **Ask me** and asks you, in the Feed under **Needs you** and under the level itself: **Let it spend another** that amount, or **No, ask me for each step**.

- **Yes** lets it spend exactly one more cap, then it asks again.
- **No** keeps it on Ask me until you change the level or the cap.
- **What it counts:** the USD spend of the Team's Agents as it happens (all Agents for the Settings level), so an Agent leaving the Team or a rename moves no count. A project's
  cap counts only the project's own spend: the Turns run in its Rooms, as its page shows.
- **What it does not stop:** a Turn in progress. Saving the same level and
  cap again restarts nothing.

A step that went ahead shows as a Timeline entry
on the Task, "proceeded under Team level Run inside the Team", and as an item in the Feed.

## The seven gates

| Gate | Refuses |
| --- | --- |
| `accept-before-merge` | A `git merge` into main by any Agent in the Team waits for your **Accept** in every Team, whatever its `gates:` line says. |
| `qa-evidence-before-done` | A Task moving to **Done** until a member whose role verifies (for example QA) has added an Evidence line with a command. When the Team's Definition of Done names no command, a note from that member is enough. |
| `checks-before-merge` | A `git merge` or `git push` by an Agent in the Team until an Evidence line shows the Team's `checkCommand` ending with exit code 0. |
| `spec-approved-before-build` | A Task moving to **In Progress** until its parent spec Task is approved. |
| `failing-test-before-fix` | A bug Task moving to **Needs you** or **Done** until its Evidence shows a failing run followed by a passing one. A Task is a bug when it has the `bug` label or is a bug Request. |
| `blockers-done-before-start` | A Task moving to **In Progress**, **Needs you** or **Done** while any Task it is blocked by is still open. |
| `one-in-progress-per-assignee` | A change that would leave one person with two Tasks **In Progress**. |

A Task in a Team with gates shows a line such as `Gates: qa-evidence-before-done`
in its panel.

**`accept-before-merge`.**

- In a Team whose process lists `accept-before-merge` (every development process) the process tells the Agent to put the merge in a Task's Action; Huddle moves the Task to **Needs you** and the merge follows your Accept. If no Agent names the merge, Huddle does so when the Task's Proof is complete, as `Merge this Task's work into main`.
- In any other Team Huddle never names the merge: the Agent must put it in a Task's Action. If a Task has nothing to merge, clear its Action, then move it to **Done**.
- Your Accept carries a merge for 24 hours (one hour when it took the Task straight to **Done**); after that the merge needs a fresh Accept. Within that time another merge by the Team is allowed too, because a command names no Task.
- As with the other gates, a refused Agent sees only that the request was denied, and the reason goes to the log.
- The gate has no switch: set the Team's or project's [Needs You level](#the-needs-you-level) instead. Under **Run inside the Team**, in a Team whose process lists this gate, a local merge of a branch named after the Task's id needs no Accept, so Huddle does not move the Task to **Needs you** for it; a push Huddle sees in the command still waits, at every level: put the push in a Task's Action.

**`blockers-done-before-start`.**

- A blocker is finished when it is Done, Cancelled, Duplicate or Rejected; one in **Needs you** still blocks, and one that no longer exists blocks nothing. The refusal names the blocker.
- Only the Team's manager or you can take a blocker off, and the gate judges the blockers as saved, so clearing them and starting in one call is refused too. You can override it with **Move anyway**.
- Every built-in process has it, so a new Team of any type starts with it on; development Teams you already had got it once, when you first started that version, and other Teams you already had keep the gates they have. Switch it off in the **Process** tab if you do not want it.
- It stops the move, not early work: the process text is what asks an Agent not to start.

**`one-in-progress-per-assignee`.**

- The change can be a move into In Progress, giving an In Progress Task to someone who already has one, or creating a Task as In Progress for them.
- It counts In Progress Tasks in every Team that are not closed; **Needs you** does not count, and an unassigned Task is never limited. It applies to every Agent and to you.
- The refusal names the Task already In Progress, and moving a Task out of In Progress is never refused. You can override it with **Move anyway**.
- Every built-in process has it, so a new Team of any type starts with it on; Teams you already had keep the gates they have. Switch it off in the **Process** tab if you do not want it.

**What you see when a move is refused.**

- In the **Task panel**, saving a status change that a gate refuses shows a
  warning that names the gate, with a **Move anyway** button. It asks you to
  confirm, saying the move skips that gate and is logged. Only you can override
  a gate, and the override shows in the Task's **Timeline** as the event `gate
  overridden by Human: <gate>`.
- On the **board**, a card you drag into a refused column snaps back and a message
  says "Could not move <Task>: " and the gate's reason. The card does not move,
  and there is no override on the board; open the Task panel instead.
- **Creating** a Task directly in **In Progress** or **Done** is
  refused in the same way when a gate would refuse it. In the Task panel you get the
  same warning with a **Move anyway** button, and confirming it creates the Task and
  logs the override. An Agent's `file_request` or create call cannot override.
- When a **Agent** is refused, the refusal comes back to it as the result of its
  `update_task` or `close_task` call, and it cannot override.
- When an Agent or you **edit a Task file by hand** to jump to a gated status,
  Huddle puts the status back, keeps the rest of your edit, and adds `outside edit
  refused by gate: <reason>` to the Timeline. Evidence-only edits are kept.

**Evidence.** Evidence is a comment tagged `evidence` on the Task's
[Timeline](tasks.md#the-timeline-and-comments): the time, the author, the command, and optionally the
exit code and a pointer to the tool-call log; an entry with no command is a note. Agents add
it with the `add_evidence` tool, and entries are only ever appended. The gates and the Proof
read only these entries, so editing the description cannot change them. The Task view shows
each one on the Timeline with an Evidence chip, its exit code and the log path in full. Older
Task files with an `## Evidence` section still count: Huddle reads those lines the same way.

<details>
<summary>How it works: checking a web page</summary>

When a Task's acceptance names a web page or a UI, a Development Team's QA Engineer verifies it in a headless browser with the built-in `browser-check` Skill. It installs Playwright in a temporary folder outside the repository, so the tree it checks stays clean, and drives the page with the Edge installed on Windows or Chrome elsewhere. The Evidence line names the command, its exit code and the browser, and lists the steps it drove. When no QA Engineer is hired, the manager does the same. Opening `localhost` only is a rule the Skill states, not a guard Huddle enforces; a governed browser is planned (#548). Agents hired before this change keep their copied role text and Skills list: to give an existing QA Engineer the Skill, add `browser-check` on its card and paste this sentence into its role text: "When the acceptance names a web page or a UI, drive it in a browser and record what you did as Evidence: read your browser-check Skill and follow it. If you cannot, say in the Evidence line that the verify is partial."

</details>

**Tool-call log.** Huddle keeps a lasting record of every tool call an Agent
makes. Arguments are not redacted
(the 200-character cap is the only limit), so treat the folder like your Transcripts.

<details>
<summary>How it works: the tool-call log</summary>

The record is one JSON line per call, in `logs/tool-calls/<Agent>/<date>.jsonl` in your data
folder. An Evidence line can point to a line of it, such as
`logs/tool-calls/Joe/2026-10-08.jsonl#L12`, so you can check that the command was run.
Each line records the call's arguments, its status and, for Huddle's own tools, what
the tool answered, so a refused call shows its refusal.

</details>

**How the merge gate works, and its limits.**

> [!WARNING]
> This is a guard against honest mistakes, not a sandbox.

The gate is an early warning, not enforcement: the
[Needs You level](#the-needs-you-level) section lists the rest of what it cannot catch (the 24-hour push window and a
Task created straight into a **Run inside the Team** project among them), and for a guarantee you protect the branch on
your git server. Your own approval of a prompt is never intercepted.

<details>
<summary>How it works: what the merge gate reads</summary>

When an Agent asks to run a shell
command, Huddle reads it. If it is a `git merge` or `git push` and the Team has
`checks-before-merge` and a `checkCommand`, Huddle refuses it until Evidence on one
of the Team's open Tasks shows the latest run of that exact command passing. The
Agent is told only that the request was denied; the reason is written to the log,
not shown to it. With the
Claude Code Adapter it also works when the Adapter would otherwise run commands
without asking (its `auto` mode), because Huddle installs a small hook that makes it
ask before a `git merge` or `git push`. A Codex Adapter has no such hook, so the gate
only works there in modes where Codex asks. It reads through a `FOO=1` prefix, `sudo`,
`env`, a command wrapped in `bash -c` or `pwsh -Command`, and redirections. It does not
catch a git alias saved earlier in a git config file, `$(…)`, a script that pushes, a rebase onto main, `gh pr merge`, a
direct commit on main, or a push from an IDE or another tool.

</details>

**Example:** The Team's process lists `failing-test-before-fix`, so a
bug Task cannot move to Needs you or Done until its Evidence shows the test failing and then
passing. The retrospective in a later section is where a rule like this is
proposed.

## See also

- [Team schedules](team-schedules.md) — the digests and retrospectives a Team's `_team.md` sets.
- [Requests between Teams](requests-between-teams.md) — how one Team asks another for work.
- [Tracking work with Tasks](tasks.md) — the Timeline where Evidence is recorded and gates show their refusals.
