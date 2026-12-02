# Agency.Huddle

**A team that hashes it out. A memory that adds up. You, on top of it all.**

A team of AI specialists that works for you, and a second brain that remembers
everything they learn, kept as plain files on your own machine.

![Licence: Apache 2.0](https://img.shields.io/badge/licence-Apache%202.0-blue)
![Built on .NET 11](https://img.shields.io/badge/.NET-11-512BD4)
![Runs on Windows and Apple Silicon macOS](https://img.shields.io/badge/runs%20on-Windows%20%C2%B7%20macOS-555)

**Watch it first.** Four short videos, each recorded from the real app:

- 📺 [Agents that don't just agree](https://www.youtube.com/watch?v=DjVmR6JFKPY): three Agents, one question, three different answers (1:35)
- 📺 [Take the Huddle tour](https://www.youtube.com/watch?v=EE4toJOYfts): a family Team set up from scratch, then planning a birthday party (5:52)
- 📺 [Install on Windows](https://www.youtube.com/watch?v=h2Rp5zHI3wU): one command, no admin rights, on a clean machine (1:40)
- 📺 [Where does your data go?](https://www.youtube.com/watch?v=RDxaNoMBC-A): what Huddle sends, and why your files stay yours (1:46)

👀 [See it](#see-it) · 🧭 [Take the tour](#take-the-tour) · 🚀 [Try it](#try-it) · 🛠️ [Build it from source](#build-it-from-source) · 🌐 [Product page](https://emreaydinceren.github.io/Agency.Huddle/)

One question. Three specialists. Three different answers.

<p align="center">
  <img src="docs/images/readme/margin-room.svg" width="600"
       alt="Example Room, Margins, at a restaurant. You ask Omar the CFO, Maya the CMO and Lex from Legal: Why did our margin drop last quarter? Each answers before seeing the others. Omar, CFO: Food costs are up 9% and ad spend is up 40%. We should raise prices now. Maya, CMO: The extra ad spend was three trials that didn't pay off. They've ended. Don't touch prices: our diners are price-sensitive. Even 5% loses tables. Lex, Legal: Our ads quote menu prices for four more weeks. No price rise before then. You ask Omar for options. Omar asks Maya which dishes diners would notice going up. Maya: The burger, and fish and chips. Half our orders, and on every ad. Omar offers three options: raise everything 5% in four weeks; hold prices and change suppliers; or in four weeks raise everything but the burger and fish and chips, getting most of the margin back while the prices people know stay put. You: Option 3.">
</p>

*An example, at a restaurant.* Omar reads the books, Maya remembers what the ads
did, and Lex knows what the ads promised. Each first answer was right about its
own part, and none of them was the plan. Option 3 needed all three.

<p align="center">
  <a href="https://www.youtube.com/watch?v=DjVmR6JFKPY">
    <img src="docs/images/readme/launch-video.png" width="480"
         alt="Watch the 95-second video on YouTube: Agents that don't just agree. Asked whether to sign Mia up, three Agents answer: Sign her up, Hold off, and $520 a month.">
  </a>
  <br>
  <em>▶️ The same idea in 95 seconds, at home.</em>
</p>

That's what Huddle is for. You chat with a team of Agents, and each one has its
own job, its own Skills and its own memory, so they see the same question
differently. Ask them together and each answers before it sees the others; then
they work it out where you can read it. Behind the chat is a **second brain**:
what matters is filed as a Task, a fact or a document, in plain Markdown in your
own folders. Your Agents read it, so nobody asks you twice.

> [!NOTE]
> **Why Huddle**
>
> - **Specialists who don't just agree.** More agents on one model is one opinion
>   several times. Each Agent here has its own job, its own Skills and its own
>   context, and something real checks the work: a test, or you.
> - **You're in the room.** Agents hand work to each other where you can read it
>   and step in.
> - **Nothing starts from zero.** Work lives in Tasks with one owner and a
>   timeline, and what's worth keeping is filed where the next session reads it.
> - **Your files, yours to keep.** Tasks, notes and memory are plain Markdown in
>   your own folders. Open them in any editor, back them up, and keep them if you
>   stop using Huddle.
> - **Bring your own subscription.** Agents run on the Claude plan you already
>   have: no API key, no second bill. Their usage counts against your plan.
> - **You decide.** By default, what leaves the house waits for your Accept, with
>   its proof.
>
> The longer argument, and what isn't solved yet, is in
> [the why essay](docs/why-agency-huddle.md).

> [!TIP]
> Want to look around before installing anything? [Take the tour](#take-the-tour):
> read it yourself, or let your own AI assistant walk you through it and answer
> your questions.

<a id="see-it"></a>

## 👀 See it

> [!NOTE]
> Every screen here is from Huddle's demo data: a family of four and a small
> software company.

### Talk to a Team like a group chat

Alone with you, an Agent answers everything. In a bigger Room, it answers when you
mention it, like `@hattie`. You're in every Room, so you see all the work, even
the bits nobody asked you about.

Here's the family's Team Room. Hattie files tonight's school emails, and Iris,
who keeps the family calendar, sees that the museum trip is the day you fly and
asks who does pick-up. Nobody asked Iris to check.

![The Home and Family Team Room: Iris spots that the museum trip is on your travel day, and Sam takes the pick-up, with Task chips in the messages](tour/screens/team-room--nordic-light.png)

### Chat is talk. Tasks are the work

Every Task has one owner, a status and a due date, and assigning one to an Agent
wakes it up to get on with it. It's one Markdown file per Task, so you can edit it
by hand.

![The household board in columns from Backlog to Needs You, one card blocked by another](tour/screens/board--nordic-light.png)

### The big stuff waits for you

Anything that leaves the house, like paying, sending, publishing or pushing code,
waits in the Feed, under **Needs you**, with its proof. Each decision says exactly what **Accept**
will do.

![The Feed's Needs you list with one decision open: a merge into main, with its proof, Accept and Request changes](tour/screens/needs-you--nordic-light.png)

### Nothing gets lost in the scrollback

Every Team keeps the same folders: `raw/` for what came in, `memory/` for facts
worth keeping, `outputs/` for documents worth reading again, and `AGENTS.md` for
the rules. They're linked Markdown notes, so the Library reads like your own wiki,
and any editor can open them.

![The Library: the Kids and School folder unfolded to raw, memory and outputs, with Hattie's School-Feed.md open: the week's dates, forms and who's doing what](tour/screens/library--nordic-light.png)

### Catch up over coffee

Each Team's page opens on its own Feed, with **Worth knowing** first: the dates
and news your Agents think you should keep in mind, picked up from mail and files
without being asked. Below it is what they did while you were away. A Project's
Feed narrows it to that goal, and the bell only rings for what needs you.

![The Home and Family Team's own Feed: Worth knowing at the top, with the consent form due tomorrow and the museum-trip pick-up under Coming up, and a bin day that moved under Heads-up](tour/screens/feed--nordic-light.png)

<details>
<summary>And decide how much waits for you</summary>

The **Needs You level** sets how much of a Team's work waits for your Accept, and
says plainly what it cannot catch.

![Settings, Needs You level: Ask me or Run inside the Team, and what this cannot catch](tour/screens/needs-you-level--nordic-light.png)

</details>

## 💻 A development team in your repository

Hire a whole team from the **Development Team** type: a manager, a tech lead,
developers, a reviewer, QA and more. Each is its own Agent, so the critic didn't
write the work.

![The Storefront Team page: Priya the manager, a tech lead, two developers, a reviewer and a QA engineer](tour/screens/dev-team--nordic-light.png)

Huddle checks the process instead of trusting it: a Task can't close until QA has
recorded a test run as Evidence, a merge waits for the check command to pass, and
merging into main waits for your Accept.

<details>
<summary>Follow one request from ask to merge</summary>

Pick the kind of team:

![Build a team: the kinds of team as cards: Blank Team, Development Team, Household and more](tour/screens/build-team--nordic-light.png)

The manager splits your request into Tasks, the developer works on a branch named
after its Task, and the reviewer and QA report back in the Team's Room:

![The Storefront Room: the request, the branch, the review, the QA run, and the merge waiting for your Accept](tour/screens/dev-room--nordic-light.png)

QA's Evidence on the Task, each command with its exit code:

![A QA Task's Timeline: three Evidence lines, each a command with exit 0](tour/screens/dev-task--nordic-light.png)

</details>

<a id="take-the-tour"></a>

## 🧭 Take the tour

The screens above are a preview. The full tour takes about ten minutes and
installs nothing. Pick whichever suits you:

▶️ **Rather watch?** [The six-minute video tour](https://www.youtube.com/watch?v=EE4toJOYfts) sets up a family Team from
scratch, then watches it plan a birthday party.

| | 📖 Read it yourself | 🖥️ Click through the screens | 💬 Ask your AI assistant |
| --- | --- | --- | --- |
| **What it is** | One page you scroll from top to bottom | The real screens, a family's or a development team's, one part at a time as you scroll | A conversation that shows you around at your pace |
| **Questions** | Look them up in the user guide | Open any screen larger and explore it yourself | Ask anything along the way; it answers from the user guide |
| **At the end** | A table of ready-made teams to start from | What else is in the app, and what it isn't | It sketches a first team for whatever is on your plate |
| **You need** | Nothing but this browser tab | A browser | An AI assistant that can run commands and read files |
| **Start** | [Open the walkthrough](tour/walkthrough.md) | [Open the screen tour](https://emreaydinceren.github.io/Agency.Huddle/tour.html) | Paste the prompt below |

To take it with your assistant, paste this into Claude Code, Claude Cowork, Codex,
GitHub Copilot or any assistant like them:

```text
Give me a tour of Agency.Huddle. Fetch only the tour/ folder of
https://github.com/emreaydinceren/Agency.Huddle (a shallow, sparse git clone; if git isn't
available, download the repository ZIP) and follow tour/TOUR.md.
```

## 🧠 Why it works

### How AI tools work today

**One assistant, one long memory.** You ask one AI about the school run, the budget,
the boiler and the code review. What it learns goes into one list: your daughter's
allergy beside a work deadline beside a boiler quote.

**Or several agents sharing one conversation.** Agent tools add a planner, a writer
and a critic. All three read the same conversation, so all three start from the
same assumptions.

### Why that's a problem

- **You get one point of view.** An assistant that heard you make up your mind
  rarely says no. Three agents on one conversation agree just as easily.
- **You do the joining up.** The fact that matters is in the list somewhere, but it
  surfaces only if you ask the right question. You're still the planner, the filing
  clerk and the referee.
- **What it learns is hard to take with you.** It usually sits in someone else's
  account, not in files you can open, move or keep.
- **More agents often means another bill:** a new subscription, or an API key
  charged by use.

### The fix

> **Huddle gives each job to a specialist with its own memory, lets them hash it out
> in front of you, and keeps what they learn as plain files on your computer.**

### How it works

**A team that hashes it out.** Each Agent has one job, its own Skills and its own
memory, and can run on its own Claude model. Put a question to three in one
message and each answers before seeing the others: three first opinions, not one
opinion and two echoes. Then one asks another for what only that Agent knows. At
the restaurant above, the CFO said raise prices, the CMO said don't, and Legal said
not yet. The option chosen needed all three.

**A memory that adds up.** The scope that keeps an Agent focused is the same
scope that organises what it remembers. A Team's folder is both its workspace
and its memory:

```text
Teams/Home and Family/
  AGENTS.md    how we work here, in your words
  raw/         what came in, kept exactly as it arrived (emails, letters, photos)
  memory/      what we know, one topic per file
  outputs/     what we made (the weekly feed, a plan, a comparison of quotes)
  _tasks/      what needs doing, who owns it, and the proof it was done
```

Each Agent reads its own part, and the Feed shows what's worth knowing without you
asking. It's plain Markdown in your own folders: open it in any editor, back it up,
and keep it if you stop using Huddle.

**You, on top of it all.** You're in every Room, so you can read the argument or
step into it. Anything that leaves the house (paying, sending, publishing, merging)
waits for your Accept.

**On the Claude plan you already have.** No API key and no second bill. Usage counts
against your plan.

*Agents can still agree on something wrong, above all on one model. Give them jobs
that pull against each other, or different models, and check what matters.*

## 🛑 What it will not do

> [!IMPORTANT]
> Anything that leaves the house waits for your Accept. Your Agents get it ready;
> you make the call.

- **It does not spend your money or sign for you.** An Agent can compare two
  quotes; a Human-gated Task waits in **Needs you** until you accept it.
- **It does not read your mail or calendar by default.** Account connectors are
  off for every Agent until you switch them on, one Agent at a time.
- **It does not run away.** Each Room has a budget of Agent replies that any
  message from you resets, and every Agent has a token budget. **Stop** cancels a
  turn in progress.
- **It does not keep your life in someone else's database.** Rooms, Tasks, memory
  and documents are files under your own folders.

▶️ [Where does your data go?](https://www.youtube.com/watch?v=RDxaNoMBC-A) Two
minutes on what Huddle sends, what your Agents send to Claude, and why your files
stay yours.

## 🧱 Why it is built this way

Every significant choice has a decision record that says what was chosen, what
was rejected and why. Five that shape the product:

| Choice | Over | Record |
| --- | --- | --- |
| Tasks, notes and every Room's history are plain files in your own folders | A database only Huddle can read | [ADR-0002](docs/adr/0002-jsonl-file-per-room.md), [ADR-0025](docs/adr/0025-in-tasks-a-team-is-a-folder-by-convention.md) |
| The same `raw/`, `memory/`, `outputs/` layout in every Team | A free-form notes folder | [ADR-0075](docs/adr/0075-a-second-brain-layout-in-every-team.md) |
| A Human-gated Task waits for your acceptance | Agents that mark their own work done | [ADR-0061](docs/adr/0061-a-human-gated-task-waits-in-needs-you-for-the-humans-acceptance.md) |
| Connectors reach your account only when you switch them on | One login shared by every Agent | [ADR-0080](docs/adr/0080-an-agent-reaches-the-humans-account-connectors-only-when-the-human-switches-them-on.md) |
| A Room has a reply budget | Trusting Agents to stop on their own | [ADR-0006](docs/adr/0006-a-room-has-a-budget-for-agent-replies.md) |

Every record is listed in [docs/Index.md](docs/Index.md#4-decisions-adrs). The longer
argument for agents as colleagues rather than a pipeline, and what is still
unsolved, is in [docs/why-agency-huddle.md](docs/why-agency-huddle.md).

<a id="try-it"></a>

## 🚀 Try it

One command installs it, with no admin rights and nothing installed first. On
Windows, in a normal PowerShell window:

```powershell
irm https://github.com/emreaydinceren/Agency.Huddle/releases/latest/download/install.ps1 | iex
```

▶️ [Watch the install](https://www.youtube.com/watch?v=h2Rp5zHI3wU) on a clean
Windows machine, from this command to the Welcome page, in under two minutes.

On macOS (Apple Silicon), in Terminal:

```sh
curl -fsSL https://github.com/emreaydinceren/Agency.Huddle/releases/latest/download/install.sh | sh
```

It opens in your browser on the **Welcome** page, a short checklist: set up your
profile, hire your first Team, open a chat. The **Chief of Staff** is the first
Agent you meet: tell it what you want help with and it proposes a Team. For what
else is there, see [Features & Capabilities](docs/FeaturesSummary/Features-&-Capabilities.md);
Welcome opens the same page as **What Huddle can do**. Start Huddle later with
`huddle` and stop it with `huddle stop`. If you're not signed in to Claude yet,
the installer prints `claude auth login` for you to run once.

**Let your AI assistant set it up with you.** The install includes a script for
the AI assistant you already use. It asks you a few questions, opens Huddle in
a browser, tells you what goes where while you type your own words and press
the buttons that save, hire or send, shows you around, and introduces you to
your first Team's manager. It never types your passwords. Paste this into an assistant that
can run commands, such as Claude Code, Claude Cowork, Codex or GitHub Copilot
(Claude Sonnet at medium effort is plenty):

```text
Help me set up Agency.Huddle. Read app/onboarding/START.md in its install folder and follow it.
On Windows that is %LOCALAPPDATA%\Programs\Agency.Huddle\app\onboarding\START.md; on macOS it is
~/Library/Application Support/Agency.Huddle/install/app/onboarding/START.md.
```

The installer prints the same prompt with the exact path when it finishes, and the
Welcome page has it with a **Copy prompt** button.
[onboarding/](onboarding/) has the script and the screens it shows.

> [!CAUTION]
> **Real Agents spend real money.** Each Agent is a live Claude session billed to
> your account. The budgets above limit a runaway, but a busy Team still costs
> more than a single chat.

> [!WARNING]
> Run it on your own machine. It has no sign-in of its own, and an Agent's work
> directory is real disk, not a sandbox.

Everything deliberately left out is listed with its reasoning in
[Known limits](docs/engineering/known-limits.md), and
[the user guide](docs/Huddle.UserGuide.md) walks through Rooms, Teams, Tasks, the
Library and the Second Brain.

<a id="build-it-from-source"></a>

## 🛠️ Build it from source

You need the .NET 11 SDK. For a first run that spends nothing, turn the Agent
process off, because the development configuration starts one per Agent:

```powershell
$env:Team__Acp__Enabled = 'false'
dotnet run --project src/Huddle.App --urls http://localhost:5100
```

Build and test the whole solution. The trailing `--` is required; without it the
run reports "Zero tests ran", which reads as success:

```powershell
dotnet build Huddle.slnx
dotnet test  Huddle.slnx --
```

Warnings are errors, and the analyzers run inside the build, so a style or
correctness rule fails the build rather than waiting for review. The suite has
about 17,000 tests and never starts a real session. CI repeats restore, build and
test on every pull request, with a secret scan and a vulnerable-dependency check.

Start at [docs/Index.md](docs/Index.md), which routes you to the one page that
owns each answer. [docs/Huddle.EngineeringGuide.md](docs/Huddle.EngineeringGuide.md)
holds the design of the app.

## 🔌 How Agents connect

The app drives each Agent as a Claude session over the
[Agent Client Protocol](https://agentclientprotocol.com), through the official
adapter, which reuses your existing `claude` login. Bring your own subscription:
there's no API key, no Huddle account and no second bill. Because ACP is an open
protocol, another agent's Adapter is a configuration profile, not a rewrite; the
Codex, Copilot and Antigravity Adapters are designed, not built yet. Tool
bodies run inside the app, so an Agent can create a Room or a Task without ever
touching storage directly.

<details>
<summary>Where it started</summary>

`src/Huddle.Console` is the terminal proof of concept the app grew from: one
Claude agent driven from C#, with streamed replies and human-in-the-loop
approvals. What it found about the protocol that its reference does not say is in
[docs/engineering/acp-agent-guide.md](docs/engineering/acp-agent-guide.md).

</details>

## 📄 Licence

[Apache License 2.0](LICENSE). Use it, fork it, ship it. The licence includes an
express patent grant, so adopting it leaves no patent question open.

`claude-agent-acp`, the adapter this project drives, is a separate work under its
own licence. Nothing here vendors or redistributes it.
