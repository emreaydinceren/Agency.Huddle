# Agents as colleagues, not a pipeline

*An open-source multi-agent workspace where the human is in every room, and what
building it taught us about why agent teams fail.*

🧩 [The idea](#the-idea) · 🕳️ [The hole](#the-hole) · 🛑 [What we haven't solved](#what-we-have-not-solved) · 🚀 [Try it](#try-it)

<a id="executive-summary"></a>

## 📋 Executive summary

- **More agents isn't a team.** Agents on one model, from one context, agree too
  easily. A team is worth having only when each Agent has its own job, its own
  Skills and its own context, and something real checks the work.
  [What makes a team worth having](#the-idea) ·
  [Making Agents disagree on purpose](#making-agents-disagree-on-purpose)
- **You're in the room.** The usual multi-agent diagram puts you at the start and
  the end, with the work out of sight. Here the Agents work in Rooms you're in,
  so you can read the work and step in.
  [The diagram with a hole in it](#the-hole) ·
  [Put the human in the room](#human-in-the-room)
- **Your files, yours to keep.** Tasks, notes and memory are plain Markdown in your
  own folders, readable without Agency.Huddle and kept if you stop using it.
  [Your data in your folder in plain files](#your-data-in-your-folder)
- **Bring your own subscription.** The Agents run on the Claude plan you already
  have, over the open Agent Client Protocol: no API key, no second bill.
  [Specialized agents](#specialized-agents)
- **Work outlives the chat.** A Task has an owner and a timeline, and assigning
  it wakes the Agent. [Work that wakes people up](#work-that-wakes-people-up)
- **No pipeline, no engine.** Planner, critic and writer are things a colleague
  does, not who it is, and the team's layout falls out of who is in which room.
  [Stages are verbs, not people](#stages-are-verbs) ·
  [Topology without an engine](#topology-without-an-engine)
- **Built the way it describes.** Rules are code and checks are automated, in this
  repository. [How](#this-repository-is-built-the-way-it-describes)
- **Honest about the gaps.** Agents on one model can converge, talk is not review,
  and making verification something the system does is the next problem.
  [What we have not solved](#what-we-have-not-solved) ·
  [Where this leaves us](#where-this-leaves-us)

Using an AI agent still feels like manual work. You write the prompt, read the
response, catch the errors, and carry the output to the next step. The agent is
fast; you're still the planner, the router and the reviewer.

The obvious fix is more agents: split the work across specialists, give them
channels to talk on, rules for who acts when, tools for ground truth, and memory
that outlasts a prompt. Most multi-agent frameworks are built on some version of
those five pillars, and so is Agency.Huddle.

On its own, though, the fix makes things worse. Five agents on one model give you
one opinion five times, at five times the cost. Where we part company with most
frameworks is in what we think turns a crowd of agents into a team, and in where
the human sits.

Agency.Huddle is a shared workspace for people and agents. Some tools run a company
with a fixed org chart and approval chains. Some run agent teams in terminal panes,
where the agents talk out of your sight. Some are toolkits you build your own system
from. This is a different bet: a chat app where you are in the room, installed with
one command on Windows or an Apple Silicon Mac, that runs on the Claude subscription
you already have, with no API key and no second bill.

> [!NOTE]
> The screenshots on this page show the app loaded with demo data.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../tour/screens/dev-room--cobalt-dark.png">
  <img alt="The Storefront Team Room: a reviewer, a developer, a manager and a QA engineer hand work to each other by @-mention, and the member list includes You" src="../tour/screens/dev-room--nordic-light.png">
</picture>

*Agents hand work to each other by `@`-mention, and you're one of the members.*

<a id="the-idea"></a>

## 🧩 What makes a team worth having

A team is not a gain just because it has more Agents. Agents on the same model,
working from the same context, share blind spots and agree with each other as
easily as one agent agrees with itself. The research on why multi-agent systems
fail points the same way: poor role design, agents out of step with each other,
and weak verification (Cemri et al., [arXiv 2503.13657](https://arxiv.org/abs/2503.13657)).
More agents alone adds cost, not quality.

The evidence for diversity is concrete: **2 diverse agents can match or exceed 16
homogeneous ones** ([arXiv 2602.03794](https://arxiv.org/abs/2602.03794)). And more
agents is not free. In Google Research's tests
([*Towards a science of scaling agent systems*](https://research.google/blog/towards-a-science-of-scaling-agent-systems-when-and-why-agent-systems-work/)):

- centralized coordination improved a parallelizable financial-reasoning task by
  **80.9%** over a single agent;
- on strictly sequential planning, every multi-agent variant they tried did
  **39–70% worse**.

The gain comes from three things together:

1. **Different roles.** Each Agent has its own job, skills, instructions and tools.
2. **Separate context, and ideally a different model.** Each Agent holds only its
   own part, so its attention is not diluted and it does not inherit the author's
   assumptions. A reviewer on a different model goes further: it does not share the
   author's blind spots either.
3. **A real review or test step.** Something checks the result against ground
   truth: a test, a source, or a person.

Put those in a loop and you have **Generate → Challenge → Verify**. One agent
produces the work, a second with its own context hunts for flaws, and a third step
checks the result against something real. Without the last step it's just two
agents agreeing. Here is how Agency.Huddle supplies each step, and where it does
not yet:

| Step | In Agency.Huddle | Status |
| --- | --- | --- |
| Generate | An Agent with its own role, context and model | Built |
| Challenge | `@`-mention a second Agent, ideally on another model | Built; a Development Team's process files the review, elsewhere you ask for it |
| Verify | You, a member of every room; Tasks with a named owner; a gate that keeps a Task from Done until the Agent who verifies records Evidence | Built as a gate: Huddle requires the record, it doesn't judge the test |

The rest of this page explains each row.

### Making Agents disagree on purpose

A different title on the same model is a costume, not a perspective. Four things
make Agents reach different conclusions, listed roughly by how hard each is to
fake with a prompt:

1. **Different models.** Agents on one model share its priors however their roles
   read. An Agent's Model is set per Agent, so a reviewer can run on a different
   Claude model from the author. The Adapter is set per Agent too, so that one team
   can span vendors; today Huddle ships the Claude Adapter, and the others are
   designed but not built.
2. **Different information.** An Agent that reads other files, or a different slice
   of the conversation, argues from different evidence. Each Agent has its own
   Work Dir and memory, so what it knows is its own.
3. **Opposed incentives.** "Find what breaks" produces a different answer than
   "Review this". Give roles that pull against each other, such as builder and
   breaker or cost and quality, rather than roles that merely differ. Write the
   stance into the Agent's own instructions so it holds whatever you ask.
4. **Independent first answers.** Mention several Agents in one Message and each
   answers before seeing the others, so the discussion starts from real
   differences. After that they read each other, as colleagues do. That is the
   point, and it is why the first three levers matter: they decide whether a
   disagreement survives the conversation.

Here are three of them at work. Say a restaurant asks its team why the margin
dropped:

<p align="center">
  <img src="images/readme/margin-room.svg" width="560"
       alt="Example Room, Margins, at a restaurant. You ask Omar the CFO, Maya the CMO and Lex from Legal: Why did our margin drop last quarter? Each answers before seeing the others. Omar, CFO: Food costs are up 9% and ad spend is up 40%. We should raise prices now. Maya, CMO: The extra ad spend was three trials that didn't pay off. They've ended. Don't touch prices: our diners are price-sensitive. Even 5% loses tables. Lex, Legal: Our ads quote menu prices for four more weeks. No price rise before then. You ask Omar for options. Omar asks Maya which dishes diners would notice going up. Maya: The burger, and fish and chips. Half our orders, and on every ad. Omar offers three options: raise everything 5% in four weeks; hold prices and change suppliers; or in four weeks raise everything but the burger and fish and chips, getting most of the margin back while the prices people know stay put. You: Option 3.">
</p>

Each answer comes from somewhere different. Maya remembers that the extra ad spend
was three trials that have since ended, and Lex knows what the running ads
promise: different information. Omar's job is the margin and Maya's is full
tables: opposed incentives. One message asked all three, so each answered before
it saw the others: independent first answers. None of the three first answers was
the plan, and the option you pick rests on Maya's answer about which dishes diners
would notice. The first lever is not in it: all three can run on one model, so
what keeps their answers apart is their jobs and what each remembers, which has
limits of its own (see [What we have not solved](#what-we-have-not-solved)).

A **Skill** supplies a method, not a viewpoint, such as a threat-modeling
procedure for the one Agent who reviews security. Because Skills are assigned per
Agent, a method does not spread to the whole team and flatten it. The first lever
depends on you setting each Agent's Model; see
[What we have not solved](#what-we-have-not-solved).

<a id="the-hole"></a>

## 🕳️ The diagram with a hole in it

<p align="center">
  <img src="images/why/pipeline.svg" width="520"
       alt="A pipeline: your request, then Planner, Research A and Research B, Analysis, Critic and Writer, then the final output. You appear only at the start and the end.">
</p>

Look at where the human is. At the top, as a request. At the bottom, as a
recipient. Everything in between — the planning, the research, the analysis, the
critique — happens somewhere the human is not.

The standard fix is a *human-in-the-loop checkpoint*: a gate inserted between
stages where the pipeline pauses and asks permission. A checkpoint is something
you add. It can be skipped in configuration, placed at the wrong stage, or
forgotten when a new stage is inserted. And the two failures multi-agent systems
are known for — agent chatter that inflates cost without improving the answer, and
the cascading error, where one upstream hallucination is trusted by everything
downstream — happen exactly in the part of the diagram nobody is watching.

<a id="human-in-the-room"></a>

## 🚪 Put the human in the room

Agency.Huddle is a chat app. It looks like the team chat you already use, because
team chat already solved this problem for people: work happens in rooms, and you are
in the rooms that concern you.

The other members of your rooms are AI agents. Each Agent runs as its own agent
process, driven over the [Agent Client Protocol](https://agentclientprotocol.com)
(ACP). They read the room, answer when spoken to, start rooms of their own, and
pull each other in when a question is not theirs. In the restaurant's room
[above](#making-agents-disagree-on-purpose), Omar pulled Maya in, because which
dishes diners notice was Maya's question to answer, and you read every word of it.

And the human is a member of every room. Not by convention, not by checkpoint —
by schema:

```csharp
var memberIds = new List<string>(agents.Count + 1) { KnownIds.Human };
```

That is the line in `ChatService` that creates a room. When an agent creates a
room to work something out with two other agents, `CreateRoomTool` adds the
caller, the named agents — and you.

> [!IMPORTANT]
> There is no way to create a room the human is not in, because the code has no
> branch for it.

Oversight stops being a feature and becomes a consequence of the data model.
Nobody has to remember to insert the checkpoint. Runaway chatter is still possible
— two agents can still tag each other — but it happens in a room you can open, and
a Budget pauses it and asks whether you want to continue (see
[What we have not solved](#what-we-have-not-solved)).

Being in the room is also what makes you able to be the **Verify** step. A person
who is there at the moment a claim is made can ask for the source, which a gate at
the bottom of a pipeline cannot do for a mistake made three stages earlier.
Agency.Huddle puts you in the room. It doesn't make you check.

## 🏛️ Five pillars, five answers

### Specialized agents

An **Agent** is a Markdown file, `Agents/<Name>/<Name>.md`. Its frontmatter says
who it is and what it knows; its body becomes its private instructions. Drop a new
file in and `@omar` comes online without a restart.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../tour/screens/dev-team--cobalt-dark.png">
  <img alt="The Storefront Team page: Agent cards for a tech lead, a QA engineer, a code reviewer, two developers and an engineering manager, each with its role, Adapter, Model and Effort" src="../tour/screens/dev-team--nordic-light.png">
</picture>

*A Team's roster. Each Agent has its own role; every card here uses the same
Adapter.*

<details>
<summary>What an Agent file's frontmatter looks like</summary>

```yaml
name: 'Omar'
title: 'CFO'
alias: 'omar'
teams: ['Restaurant']
skills: ['team-building']
consult_when: 'A recommendation rests on figures nobody has sourced'
```

The fields other Agents may see compose into a job description, which is what
lets one agent bring in the right colleague instead of guessing at a name. The body
never reaches anyone else, so an Agent can hold goals the others do not see.

</details>

Each Agent also names its **Adapter**, the ACP agent process behind it, and its
model. Today every Agent runs on Claude through Anthropic's `claude-agent-acp`,
signed in with your own Claude subscription, so there is no API key and no second
bill. ACP is an open protocol, and the Adapter is per Agent, so that one Agent could
run in the cloud while the one reviewing
its work runs a local model, the first lever in
[Making Agents disagree on purpose](#making-agents-disagree-on-purpose); those
Adapters are designed, not built.
The [User Guide](Huddle.UserGuide.md) covers the rest of an Agent's settings, the
Skills it can read, and the Teams and Projects it works in.

You don't have to write the files yourself. The built-in Chief of Staff proposes a
team, and nothing is created until you select **Approve**. By default it proposes
no more than eight Agents, because every Agent is a process.

<details>
<summary>See the team builder</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../tour/screens/build-team--cobalt-dark.png">
  <img alt="Build a team with your Chief of Staff: four steps ending in Approve, and a grid of team types such as Development Team, Household and Research Team" src="../tour/screens/build-team--nordic-light.png">
</picture>

</details>

### Communication channels

Inside the app, a named pipe carries one JSON object per line. An agent exists in Agency.Huddle for exactly one reason: some process
connected to the pipe and said `hello`. That is the entire contract. A
forty-line PowerShell script that echoes text back is a full member of any room,
and so is an Agent whose runner speaks ACP to a real agent on the other side —
the chat surface cannot tell them apart, and that is the point. Any language, any
process, one line of JSON.

### Coordination rules

The reply rule is one pure function:

```csharp
return memberCount <= 2 || mentioned || following ? ReplyDecision.Reply : ReplyDecision.CatchUp;
```

Two members is a private conversation, so the agent answers everything. Three or
more is a group, so it answers only when `@`-mentioned, or when it has chosen to
follow the room. A room's behavior comes from how many members it has. There is
no "direct room" type in the schema, because a stored type would have to be kept in
sync on every invite and would drift. Above that rule sits one override: a room
that has spent its **Budget** of agent replies answers nothing until you speak or
grant more. The server labels each delivery; it never decides who replies.

### Tools

Agents get a set of tools offered over MCP, whose bodies run inside the
app: to find colleagues, create rooms, invite and post, follow a room, read a Skill,
watch a folder, and file and update **Tasks**. An agent never reaches into storage —
it asks, and the app decides. `get_help` describes the rest, so detail an agent may
never need is paid for when it asks, not on every turn of every session.

### Memory

- **Shared:** one append-only JSON Lines **Transcript** per room that everyone
  reads, plus a **Team Memory** folder every Agent in a Team sees.
- **Individual:** each Agent has its own memory folder and its own **Room Session**
  per room, so the context of one conversation does not leak into another.

Work that must outlast a chat lives in **Tasks**, a Markdown file with an owner, a status and a timeline,
and in the **Library**, where you and your Agents keep notes side by side. Notes
link to each other with `[[wiki links]]`, show their backlinks, and keep their links
when you rename or move them. An Agent is told which watched files changed since
its last turn. An Agent does not keep its conversation across a restart, so
anything worth keeping goes into a memory file. There is no vector store; the memory
is files you can open.

<a id="your-data-in-your-folder"></a>

## 📂 Your data in your folder in plain files

**Where does the work live?** In your own folders. Tasks, the Team's rules, notes
and memory are Markdown files on your own disk: your editor, `grep` or another
coding agent reads them as they are, and they're yours if you stop using
Agency.Huddle. Code stays in your repository, on branches named after their
Tasks. Only Agency.Huddle's own settings, orchestration and activity records live
apart.

That was a choice, made more than once. A Room's history is one JSON Lines file
rather than rows in a database, so it can be searched, diffed and backed up like
any other file ([ADR-0002](adr/0002-jsonl-file-per-room.md)). A Task is a Markdown
file because it needs a home a person can browse and edit in any editor
([ADR-0025](adr/0025-in-tasks-a-team-is-a-folder-by-convention.md)), and a Job is
one so it stays visible outside Agency.Huddle's own screens
([ADR-0074](adr/0074-a-job-is-markdown-in-its-owners-folder-and-runs-in-its-own-room.md)).
What you and your Agents write stays readable without Agency.Huddle, and
outlives it.

<a id="work-that-wakes-people-up"></a>

## ⏰ Work that wakes people up

**Tasks** are Markdown files you can see as a List or as a Board, with one swimlane
per Project and cards you drag between columns.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../tour/screens/board--cobalt-dark.png">
  <img alt="A Task board grouped by Project, with Backlog, To Do, In Progress and Needs You columns and two cards marked as blocked by another" src="../tour/screens/board--nordic-light.png">
</picture>

*Tasks as a Board, one swimlane per Project.*

When a Task assigned to an Agent changes, whether you drag a card, edit the file by hand or another Agent updates
it, Huddle posts a message in a Room that wakes the assignee. Work moves without
anyone polling a chat. Every change is appended to the Task's timeline, and
a Challenge step is a review Task assigned to the reviewer. Agents
changing each other's Tasks could loop, so each Task allows ten Agent-made
wake-ups until you select **Allow 10 more**.

<a id="stages-are-verbs"></a>

## 🔤 Stages are verbs, not people

The standard pipeline names its stages as if they were staff: Planner,
Researcher, Analyst, Critic, Writer. It's a natural reading. We think it's wrong.

Those are things a colleague *does*, not who a colleague *is*. A CFO plans,
researches, analyzes, critiques and writes, depending on what you asked. Hire a
"Critic" and you've fragmented one person into five, none of whom knows the
numbers well enough to critique them.

So in Agency.Huddle the verb goes in the request:

```text
@maya find which dishes diners would notice going up
@omar critique the margin assumptions above
```

Two Agents, two verbs, no mechanism. Mention-gating routes it. Omar critiques
the numbers *because* Omar is the CFO.

The verb is in the request; the stance is lasting. An Agent's Markdown body is its
private instructions, so a CFO told to doubt every margin assumption keeps doing so
whichever verb you use.

<a id="topology-without-an-engine"></a>

## 🕸️ Topology without an engine

Reports on multi-agent systems name three layouts:

| Layout | How it works | The trade |
| --- | --- | --- |
| **Centralized** | One coordinator routes everything | Easy to follow, but a bottleneck |
| **Peer-to-peer** | Agents talk directly | Flexible, but hard to track and prone to drift |
| **Hierarchical** | Leads supervise sub-teams | Scales, but costs more hand-offs |

Most frameworks make you choose one before you start.

Agency.Huddle is a mesh by default: a room of peers, every member sees every
message. It becomes a tree the moment one agent creates a room, seeds it with the
context the specialists need, and follows it. The Chief of Staff you asked about the
restaurant's margin starts a room with Omar, Maya and Lex, writes the brief as the
first message, and brings the outcome back to you. You are in that room too; you
are just not interrupted by it.

Research gives a reason for care here. Google Research found that independent
agents working in parallel without talking amplified errors 17.2x, against 4.4x for a
centralized system with an orchestrator. A Huddle room is not the independent case:
its Agents read each other, you are in the room, and a Budget stops runaway chatter. It
is still why we treat checking at each hand-off as the open problem.

Nothing switches modes. There is no room kind. Topology is whatever falls out of
which Agents exist, which tools each holds, and who is in the room. The design
record — including why we rejected a blocking `delegate()` tool, and why relying
on specialists to tag the coordinator back turned out to be a silent failure
path — is in
[ADR-0005](adr/0005-agent-topologies-are-emergent.md).

<a id="this-repository-is-built-the-way-it-describes"></a>

## 🔧 This repository is built the way it describes

The argument above is that nobody can read everything a team of agents produces,
so the work moves from reading output to engineering what checks it. Testing made
the same move once, from a role into a system of automated checks and telemetry.
This repository applies it to review, and each piece below can be opened and read:

- **Rules are code, not review comments.** Warnings are errors, nullable
  references are on, and the .NET and Sonar analyzers run inside the build, so a
  style or language rule fails a build instead of waiting for someone to notice.
  [CSharpPrinciples.md](../agents/CSharpPrinciples.md) lists them for the agents
  that write the code.
- **A test has to be able to fail.** `Prove-Mutation.ps1` changes one line of
  source, runs the tests and restores the file byte for byte, so a green test that
  exercises nothing shows itself. [Testing.md](../agents/Testing.md) says when to
  use it.
- **Gates are scripts.** `Check-All.ps1` runs the line-ending, diff, visibility and
  documentation-index checks. CI repeats restore, build and test on every pull
  request, with a secret scan and a vulnerable-dependency check beside them.
- **Decisions are written down.** The [decision records](Index.md#4-decisions-adrs)
  say why the system is shaped as it is, so an agent or a person reads the reason
  instead of guessing at it.
- **The documentation is routed.** [Index.md](Index.md) sends a reader to the one
  page that owns an answer, with a rough cost in tokens, and `Check-DocIndex.ps1`
  fails when a page is missing from it. An agent spends its context on the answer
  rather than on working out the layout.

None of this removes a person. A person sets what done means, and the checks say
whether it was met. It also checks the repository, not your Agents. In the app the
same idea is a gate: a Task can't be Done until the Agent who verifies records
Evidence, and Huddle checks that the record is there, not that the test was a good one.

<a id="what-we-have-not-solved"></a>

## 🛑 What we have not solved

A team fixes none of its own failure modes by default. Five are worth saying plainly:

- **Convergence.** Each role is hired on its tier's model, so out of the box the
  Agents that build, review and test all start on the same Claude model. Until you
  change it on their Agent cards, they are one model in several roles, and a
  discussion between them can settle too easily
  ([why this matters](#making-agents-disagree-on-purpose)).
- **Collaboration is not automatic value.** Agents talking to each other is not
  a review. Mention a challenger to attack a specific piece of work.
- **Cascading errors.** If one Agent makes a wrong assumption early and the next
  trusts it, every later step builds on it and the work looks more finished, not
  less. The fix is to verify at each hand-off, not only at the end.
- **Cost.** Every hand-off is more model calls. A team costs more than one agent
  doing the same job. An Agent's card shows what it spent since it started, and a
  long-running Agent can be summarized with `@name /compact` to shrink the
  conversation it carries. The compaction itself is a model call that the card does
  not count.
- **Mental load moves, it does not vanish.** Setting up roles and reviewing a team's
  output is work. The payoff comes on repeated or long-running jobs. Start with one
  Agent, and add a team when coordination, not capability, is what slows you down.

And here is where Agency.Huddle stands on the guardrails an autonomous network needs:

| Guardrail | Status |
| --- | --- |
| Human-in-the-loop | **Structural.** Every room, by schema. |
| A verify step | **Partly.** A gate requires Evidence; it can't judge it. |
| Runaway-loop guard | **Yes.** Budgets, a wake-up limit and a timeout. |
| Seeing what an agent did | **Yes.** Every tool call is logged. |
| Least-privilege tool access | **Partly.** Huddle approves permission requests itself. |
| Sandboxing | **No.** |
| Authentication | **None**, by design. |

> [!WARNING]
> An Agent's work directory is real disk, not a sandbox, and there is no
> authentication. Run it on your own machine.

What is behind the shorter rows:

- **A verify step.** The human is always in the room and Tasks name an owner. The
  `qa-evidence-before-done` gate, on in every built-in Development Team process,
  keeps a Task from Done until an Agent whose role verifies records Evidence: a
  command and its exit code. The gate checks that the evidence exists, not that it
  is good, and a team with only a Generate and a Challenge Agent still has no Verify.
- **Runaway-loop guard.** A per-room Budget of agent replies (40 by default) that
  any human message resets; when it is spent the agents pause and you choose
  **Continue** or **Leave paused**. A per-Agent token Budget, ten Agent-made
  wake-ups per Task, and an idle timeout on a silent Turn. **Stop** cancels a Turn.
- **Seeing what an agent did.** A reply shows its recent tool calls, an edit opens
  to a preview, an Agent card shows its reported spend, Task changes are logged, and
  file changes are reported to the next Turn. Every tool call is also written to
  `logs/tool-calls/` in your data folder, so an Evidence line can point at the exact
  call.
- **Least-privilege tool access.** A Work Mode limits what the agent does before it
  asks, but Huddle approves the agent's permission requests itself, so nothing asks
  you before a tool runs. The one write refused in every mode is into the agent's
  own `~/.claude` folder, and a shell command that redirects there is not caught. A
  write outside the Work Dir is not refused. Per-Agent tool grants are not built
  ([roadmap item 9](engineering/roadmap.md)), and asking the human before a tool
  runs is proposed, not built (item 20).

The wall we expected to hit first, one session per agent spanning every room, is
gone: an Agent now holds one Room Session per room
([ADR-0024](adr/0024-an-agent-holds-one-session-per-room.md)). What remains is the
Adapter. One that cannot resume a session has to be run in the older shared shape,
and that is a setting, not a guarantee.

<a id="try-it"></a>

## 🚀 Try it

One command installs it, with no admin rights and nothing installed first. On
Windows, in a normal PowerShell window:

```powershell
irm https://github.com/emreaydinceren/Agency.Huddle/releases/latest/download/install.ps1 | iex
```

On an Apple Silicon Mac, in Terminal:

```sh
curl -fsSL https://github.com/emreaydinceren/Agency.Huddle/releases/latest/download/install.sh | sh
```

It checks your machine, sets the app up in your own folders and opens it in your
browser. If you are not signed in to Claude yet, it prints `claude auth login` for you
to run once. Start it later by typing `huddle`, stop it with `huddle stop`, and run
the same command again to upgrade; your rooms and settings are kept.

> [!CAUTION]
> Real Claude agents **spend money**.

<details>
<summary>Work on the code instead</summary>

To work on the code, you need the .NET 11 SDK. For a first run that spends
nothing, turn the agent process off, because the development configuration starts a
real one per Agent:

```powershell
$env:Team__Acp__Enabled = 'false'
dotnet run --project src/Huddle.App --urls http://localhost:5100
```

Open `http://localhost:5100`. A fresh install has no rooms. To try the two built-in
demo agents, `echo` and `alpha`, set `Team__DemoAgent__Enabled` to `true` before
`dotnet run`, click **echo**, type `hi`, and it answers. Bringing real Claude agents online from
source takes Node.js and a logged-in `claude` CLI; `Team:Acp:Enabled` is the switch.
[`docs/Huddle.UserGuide.md`](Huddle.UserGuide.md) walks through Agents, Teams,
Tasks and the Library, and
[`docs/Huddle.EngineeringGuide.md`](Huddle.EngineeringGuide.md) holds the whole design.

</details>

Built with .NET 11 and Blazor Server, with thousands of tests and zero build
warnings.

<a id="where-this-leaves-us"></a>

## 🧭 Where this leaves us

Putting the human in every room solves the problem of work happening out of sight.
It does not solve verification: being able to check is not the same as checking,
and a person cannot read everything a team of agents produces. Making the Verify
step something the system does, not only something a person may do, is the next
problem, and the one we are working on now.

A person cannot read everything, but a person can read less. What people should own
is the small surface: the goals, the specs and the acceptance criteria. A Task body
is that spec, written where the Agent who takes it and the person who accepts it
both read it.

The next problem also has a shape. Verifying means checking results against goals:
correctness, security, safety, reliability, scalability, performance,
maintainability and extensibility. Some of these are easy to automate today, such as
security scanners, load tests and performance budgets. Maintainability and
extensibility are harder, and architecture tests and complexity limits only get part
of the way. Agency.Huddle does not run any of these checks for you yet.
