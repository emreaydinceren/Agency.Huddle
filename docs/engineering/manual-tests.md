# Manual test script

This is the browser test script for **Agency.Huddle** — every check a person or an agent can
make against the running app that the automated suite cannot make for you. Follow it cold: it
assumes a terminal, a browser and no knowledge of the codebase.

Applies to the repo at the commit you are testing; it carries no date of its own. Scope is the chat surface (`src/Huddle.App`) through a web
browser at `http://localhost:5100`. It does **not** cover the automated suite — you never run
`dotnet test` from this script — and it does not cover `Huddle.Console` or the ACP library in
isolation. For why a check is here rather than in code, see [Testing](testing.md); for the
vocabulary every step uses, see [Language](language.md).

Tests that spend real money are marked 💰 everywhere they appear; [Planning](manual-tests/planning.md)
lists them together. This page keeps no totals: run `pwsh agents/scripts/Check-ManualTests.ps1 -Summary`
for the current count of tests, paid tests and hours per area.

This page is the contract every run is held to: the cost guard, the Model and Effort convention,
and the rules for concluding a result. It is short on purpose. Read it with
[Common procedures](manual-tests/common.md), which defines the terminals, states, procedures and
oracles every area names instead of restating; those two plus one area file are all you need open.

---

## 0. Read this first

### 0.1 What you need

| Requirement | Detail |
| --- | --- |
| Shell | PowerShell 7 (`pwsh`), opened at the repository root |
| Browser | Chrome or Edge, with DevTools (F12) available |
| Build | `dotnet build Huddle.slnx` succeeds with zero warnings |
| App URL | `http://localhost:5100` |
| State directory | `src\Huddle.App\App_Data` |
| Node | `node --version` prints a version (only for tests that spawn an Adapter) |
| Claude login | `claude` starts without prompting you to log in. The Adapter authenticates through that CLI login — there is no API key to set (same scope as Node: every test that spawns an Adapter, paid or not) |

Two terminals are assumed throughout. **Terminal A** runs the app and is the log oracle —
keep its output visible. **Terminal B** runs `curl.exe` and filesystem checks so they never
disturb the app.

### 0.2 The cost guard

> [!CAUTION]
> A plain `dotnet run` spends real money. `launchSettings.json` pins
> `ASPNETCORE_ENVIRONMENT=Development`, and `appsettings.Development.json` sets
> `Team:Acp:Enabled: true` — so the app starts one real `node` Adapter per Persona at startup and
> bills your Claude subscription before you type anything. This is the opposite of the shipped
> `appsettings.json` default, and it is the single easiest way to spend money by accident.

Run this in Terminal A **before every `dotnet run`** except the tests marked 💰:

```powershell
$env:Team__Acp__Enabled = 'false'
dotnet run --project src/Huddle.App --urls http://localhost:5100
```

Confirm the guard took, in Terminal B:

```powershell
Get-CimInstance Win32_Process -Filter "Name='node.exe'" |
  Where-Object { $_.CommandLine -like '*claude-agent-acp*' } |
  Measure-Object | Select-Object -ExpandProperty Count
```

```text
0
```

Anything above `0` means the guard did not take. Stop the app, set the variable in the same
window, and relaunch. The variable lives only in that terminal session — reopen the terminal and
you must set it again.

> [!NOTE]
> Opening a Model or Effort picker — the New/Edit agent form — spawns one short-lived probe
> Adapter even with the guard on. That is by design: the probe never starts a Turn, so it spends
> nothing, and gating it on `Acp:Enabled` would leave the picker empty in the default
> configuration (`docs/engineering/rules.md` has the reasoning). Expect that row to appear and
> disappear within seconds — it is not a guard failure. A row that persists is.

Three more rules that cost money when broken:

| Rule | Why |
| --- | --- |
| Never set `TEAM_E2E`. | It switches on eight tests that drive a real Adapter. This script never runs the suite, so leave it unset. |
| Set `Team__AgentMessageBudget` low before any paid test. | The default is 40 agent Messages between Human Messages. A test hunting a loop should cap at 2. |
| Unset `ANTHROPIC_API_KEY` before paid tests. | Nothing in this script ever sets it, and it is never needed — the check is against one you inherited from a shell profile or a machine-wide variable. If one is set it silently overrides the `claude` CLI login and bills that key's account instead of your subscription. The Appendix A pre-flight block clears it. |

> [!WARNING]
> `Team:Acp:TraceWire` prints the tool server's bearer token to the console. Enable it only in a
> throwaway terminal that is not shared or recorded, clear the scrollback afterwards, and unset it
> with `Remove-Item Env:Team__Acp__TraceWire` before any other test.

### 0.3 The Model and Effort convention

These are the app's own per-Persona settings on the Agent card, not your own tooling. They
decide what every paid test costs, so treat them as binding.

| Situation | Model | Effort |
| --- | --- | --- |
| **Every test, unless it says otherwise** | **Sonnet** | **low** |
| A test that exercises *switching the Model* | Sonnet **→ Haiku**, for that test only | leave at low |
| A test that exercises *switching the Effort* | leave on Sonnet | low **→ medium** |

**Sonnet is the minimum for live tests, solution-wide** (the owner's rule, 2026-11-06). Haiku was too weak to judge a Team by: it
left a reviewer's approval in chat and held back Evidence over an optional field, and those failures read as product bugs. A
script written before the rule says Haiku: read that as Sonnet, unless the step is about the Model list or a switch. Its cost
estimate assumes Haiku, so expect to spend more. The one place Haiku stays is the second model in a switch test, because the only
other choice is Opus, and nothing there is judged on what Haiku says.

Three rules follow from that table:

- **Never select Opus**, anywhere, including when a test says "walk every entry in the list".
  Skip any entry whose label contains Opus.
- **Never raise Effort above `medium`.** `high`, `xhigh` and `max` are out of scope.
- **Restore afterwards.** A test that switches the Model or to `medium` ends by switching back to
  Sonnet and `low`. Later tests state that as a precondition.

If the Model list offers no Sonnet entry, that is an **inconclusive** result — record it and move on
rather than substituting Opus.

### 0.4 Rollback

Many tests delete or edit files under `App_Data`. Take a copy before you start, and restore it
between areas:

```powershell
# Back up before the first test.
Copy-Item src\Huddle.App\App_Data "$env:TEMP\App_Data.bak" -Recurse -Force

# Restore: stop the app first, or SQLite will hold team.db open.
Remove-Item src\Huddle.App\App_Data -Recurse -Force
Copy-Item "$env:TEMP\App_Data.bak" src\Huddle.App\App_Data -Recurse -Force
```

> [!NOTE]
> `App_Data` is not tracked by git, so nothing there is recoverable from the repository. The copy
> above is the only rollback you have.

Two files are **absent on a clean install and that is correct**: `App_Data\prompts.json` appears
only on the first save from Settings, and `App_Data\appearance.json` only on the first Theme
change. Finding neither is a pass, not a defect.

### 0.5 How to conclude a result

Every test records exactly one of four outcomes. Choose by this order — the first row that
applies wins.

| Outcome | Choose it when | What to do |
| --- | --- | --- |
| **Blocked** | A precondition could not be met, or an earlier test this one depends on failed. | Record the blocking test id. Do not guess the result. |
| **Inconclusive** | You ran the steps but the environment cannot answer — no Adapter installed, no Sonnet in the list, `curl.exe` missing. | Record which condition was absent. Not a defect. |
| **Fail** | Any line under *Fail if* was observed, **or** any line under *Pass if* was not. | Record what you saw, verbatim, plus the implication the *Fail if* line gives, then open a Gitea issue and link it from the [Tracker](manual-tests/tracker.md). |
| **Pass** | Every line under *Pass if* held, and no *Fail if* line was observed. | Record it and move on. |

Four rules make results comparable between testers:

1. **Pass requires all of the pass conditions**, not most. A partial pass is a Fail.
2. **Quote what you saw.** "the tile read `Degraded: the last Turn ended without a reply`" is a
   result; "the tile looked wrong" is not.
3. **A silent failure is still a failure.** Several tests in this script exist because the defect
   they hunt produces no error message anywhere. Absence of an error is never evidence of a pass —
   only the stated pass condition is.
4. **Check section 0.6 before filing a defect.** Some behaviour that looks broken is a documented
   decision.
5. **A Fail is tracked as a Gitea issue**, one per failing test, titled with the test id first —
   `SHELLNAV-01: app.css href has no fingerprint and 404s`. The
   [Tracker](manual-tests/tracker.md) is the index of which tests have one; the issue holds what
   you saw. Blocked and Inconclusive get no issue: nothing is known to be wrong yet.

### 0.6 Not a defect

These are documented decisions in [Known limits](known-limits.md). Observing one is a pass.

| You will see | Why it is correct |
| --- | --- |
| An Agent answering in one Room does not know what was said in another Room | There is one session per Persona per Room ([ADR-0024](../adr/0024-an-agent-holds-one-session-per-room.md)), so context does not cross Rooms. A new session's first Turn carries the last 20 Messages of its Room. |
| A restart un-pauses a Room that had spent its Budget | The Budget counter is in memory and per Room, by decision. |
| A restart loses a Turn that was mid-stream | A Draft is in memory only and is never written to the Transcript. |
| The application does not follow the OS switching to dark | Deliberate since 2026-09-21: a Theme *is* a light one or a dark one, and there is no System option any more. Pick a Theme from the Dark group. See [ADR-0017](../adr/0017-a-theme-is-a-palette-not-a-pair.md). |
| Changing the Theme repaints with no page load | `MudThemeProvider` lives in the render tree, so a Theme change is an ordinary re-render. The full reload the CSS-based system needed is gone. |
| Every Theme is half of a light and dark pair | A Theme is one palette in one mode, so each design ships as two Themes — `Huddle Light` and `Huddle Dark`, `Lumen Light` and `Lumen Dark`, and so on. There is no High contrast group. |
| The same Theme appears in a second browser and a private window | The choice lives in `appearance.json`, per installation, not in `localStorage`. |
| Renaming an Agent leaves its old Rooms and Transcripts behind | Removing or renaming a Persona does not cascade into the chat surface. Only its Model and Effort follow. |
| Stopping an Agent stops it in one Room only | Stop ends that Persona's session in that Room (one session per Persona per Room, ADR-0024); its sessions in other Rooms keep running. |
| Tool activity never appears in scrollback | It belongs to the Draft and goes when the Draft does. |
| An editing Prompt does not restart a running Agent | A `Next session` Prompt is deliberately inert until that Agent restarts. The badge says so. |
| The Model picker is stale after upgrading the Adapter | The catalog is probed once per app run and cached. Restart the app. |
| A `node` row appears in `O-ADAPTERS` right after New/Edit, in a lane the guard says spends nothing | The Model/Effort probe runs even with `Acp:Enabled` false — it never starts a Turn, so it costs nothing. Only a row that persists is a real Adapter. |
| `mcp__team__` appears in tool names | Deliberate. The `Team:` config root and the `mcp__team__` prefix are the two identifiers that keep the old code name. |

### 0.7 Recording results

Results go in the [Tracker](manual-tests/tracker.md) — one row per test,
carrying a status and the issue number of anything that failed. Each run also gets a row in the
[Run log](manual-tests/run-log.md), under that test's section, so the history of every test stays
in one file after the tracker row moves on.

Set a row to **Testing** when you pick a test up, so a second tester does not start the same
one, then to **Pass** or **Fail** when you conclude. A Blocked or Inconclusive run leaves the
row **Active** with the reason in Notes, because the test is still unanswered. The Tracker's
own header carries the full status vocabulary and how it maps onto the four outcomes above.

---

## 1. Choosing what to run

The tests live one file per area under [`manual-tests/`](manual-tests/) — a single file holding
all of them would be too large for a git web UI to render. Each area file carries only what is
true of that area alone and names [Common procedures](manual-tests/common.md) for the rest.
Counts, paid tests and hours are not kept on this page; run
`pwsh agents/scripts/Check-ManualTests.ps1 -Summary` for the current figures. Run status lives in
the [Tracker](manual-tests/tracker.md), never here.

### Areas

- [Adapter commands](manual-tests/adapter-commands.md): `@Nova /compact` end to end, a bare slash staying Huddle's own, a disallowed command, the Agent card's command line.
- [Adapters](manual-tests/adapters.md): choosing an Adapter per Persona and running two at once.
- [App Tools](manual-tests/app-tools.md): the Tools a real model calls through progressive discovery.
- [Appearance and Themes](manual-tests/appearance-theme.md): the Appearance tab, the Theme list and the accent colour.
- [Avatar library](manual-tests/avatar-library.md): choosing a face from the library, its picker and filters.
- [Document history](manual-tests/doc-history.md): the byline, the History and the History panel, and how often Agents log.
- [Human gate](manual-tests/human-gate.md): the Proof list, the decision card, Accept and Decline, the board drag and the Feed's Needs you list for gated Tasks.
- [Helpers](manual-tests/helpers.md): the Helpers tab, Save and Reset, the Needs Human judgement on an Agent's Task, the Human's override, the daily cap with Continue, and a failing Adapter.
- [File Changes, Watched Folders and Memory](manual-tests/file-changes.md): the paid File Changes checks.
- [Creating Rooms and inviting Agents](manual-tests/invite-rooms.md): Room creation, invitations and Room naming.
- [Library explorer and editor](manual-tests/library.md): the Library tree, document view and editor.
- [Model and Effort](manual-tests/model-effort.md): the pickers, the catalog probe and the runner restart.
- [Needs You](manual-tests/needs-you.md): the sidebar card of Rooms waiting on the Human.
- [Jobs](manual-tests/jobs.md): scheduled Jobs, their Rooms, Needs You for the Human, `schedule.md` and restarts.
- [Feed](manual-tests/feed.md): the Notifications bell and panel, the Feed Tab, cards, filters, the new-items pill and the restart.
- [Remote access](manual-tests/remote-access.md): the connect page, pairing, Tailscale Serve and Funnel, the LAN bind, revocation and the Open action.
- [Account connectors](manual-tests/agent-connectors.md): the default off, the confirm before turning on, the switch and its Feed item, the text on an Adapter Huddle cannot control and the paid log checks.
- [Account connectors](manual-tests/agent-connectors.md): the default off, the confirm before turning on, the switch and its Feed item, the text on an Adapter Huddle cannot control and the paid log checks.
- [Agent browser](manual-tests/agent-browser.md): the browser on by default and off per Agent, a JavaScript page, a sign-in the Human types, every click and type asking, Team duplicate and reset, Work Modes, the tool-call log and two Rooms at once (paid, Sonnet minimum).
- [Memory Tidy](manual-tests/memory-tidy.md): the reported file an Agent keeps, the one-line "no change since", the age rule and the Chief of Staff reading a manager's file (paid, Sonnet minimum).
- [Turn Queue](manual-tests/turn-queue.md): a Turn cut off by a close or a kill runs again once, no reply twice, a waiting Question kept, a stopped Turn stays stopped, a Restart keeps what waits, the age limit, Don't answer and the held Mention (paid, Sonnet minimum).
- [Right sidebar](manual-tests/right-sidebar.md): the panels by Subject, Outline scrolling, collapse and focus.
- [Persona lifecycle](manual-tests/persona-lifecycle.md): supervisor, work folders, health and restarts.
- [The named pipe](manual-tests/pipe-external.md): external agents and the wire.
- [Prompt blocks](manual-tests/prompt-blocks.md): images in a Prompt, the cap, the size limit and Adapter Profiles.
- [Settings Prompts](manual-tests/prompts-settings.md): editing, per-field reset and Save.
- [Goldfish mode](manual-tests/goldfish.md): a clean copy of an Agent takes one Room, the stamp and chip, **Call Ruth back**, the restart, the deny list and the spec review Task (paid, Sonnet minimum).
- [Questions](manual-tests/questions.md): `ask_human`, the elicitation bridge and its cards.
- [Reply Gate and Budget](manual-tests/reply-gate-budget.md): the Reply Gate, Mentions and the Room Budget.
- [Room messaging](manual-tests/room-messaging.md): the Room view, posting Messages and Transcript rendering.
- [Room Sessions](manual-tests/room-sessions.md): per-Room context, resume and Stop (ADR-0024).
- [Shell and navigation](manual-tests/shell-nav.md): the application shell, navigation and layout.
- [Skills](manual-tests/skills.md): the Chief of Staff, team-building and the Family Health Advisor.
- [Skill Packs](manual-tests/skill-packs.md): SKILLS.md, adding with a real AI tool, choosing a Pack, updates, the move, shared folders, an unplugged drive and a withdrawn Source.
- [Startup and configuration](manual-tests/startup-config.md): start-up, configuration and first-run state.
- [Turn streaming](manual-tests/streaming-turn.md): Drafts, Stop and failure surfacing.
- [Tasks](manual-tests/tasks.md): creating, moving, viewing and referencing a Task.
- [Chat uploads](manual-tests/uploads.md): the paperclip, paste and drop in the composer, the chips, the Message's path lines, the Library's Uploads root and Room delete.
- [Chat images](manual-tests/chat-images.md): a linked image in a Message, the grid, the click-to-preview dialog, the pane beside the chat and its toggle, and their keys, a narrow window, Dark, a missing file, scroll stability, lazy loading and an https image.
- [Welcome page](manual-tests/welcome.md): the Welcome Tab on start, its switch, the checklist items and their ticks, opening it again from Settings and the bundled, read-only user guide.
- [Team chats](manual-tests/team-chats.md): the Team Room, Team chats in the sidebar, the Agents-tab Message, archiving and Task wakes and digests in a Team's Room.
- [Team rename](manual-tests/team-rename.md): renaming a Team or a Project: the name dialog, the confirmation, the folder and Rooms, old links, the Agent notice, case-only, refusals, recovery from a stopped rename, and the paid checks of V-1 and V-2.
- [Teams](manual-tests/team-pages.md): the sidebar, Members, Files, Tasks and Shared Memory.
- [Team Playbooks](manual-tests/team-playbooks.md): the Playbooks tab, Customize, Default updated and Reset, delivery and the Turn notice, an Agent in two Teams, the file guard, Project missions, and the live paid checks.
- [Agent card](manual-tests/agent-profile-card.md): view, edit, create and delete.
- [Global Search](manual-tests/global-search.md): the search box, the dropdown and the jump to a Message.
- [References](manual-tests/at-tagging.md): the `@` picker, what a pick writes, the Room and Team links, Copy link and the Referenced items header.
- [Agent files](manual-tests/agents-library.md): loading, rejected files, the watcher, the status badge and the card.
- [Turn detail and Spend](manual-tests/turn-detail.md): the live preview, Spend and phone width.
- [Work Mode](manual-tests/work-mode.md): the picker, hidden modes and the permission behaviour.
- [Instructions and Memory](manual-tests/instructions-memory.md): the Instructions files, the memory tool, Team Memory and the Memory protocol.
- [Long-running Rooms](manual-tests/long-running-rooms.md): the §9.1 experiment on the Chief of Staff's Room — recall after a fresh start, repeats after `/compact` and after a fresh start, and the memory flush played by hand.
- [AGENTS.md changes](manual-tests/agents-md-changes.md): a running Agent hears an edit at its next Turn in each Room, the skipped typo in the Feed, the notice's wording, `/compact`, the Helper off, a real restart and resume, and a save loop.
- [Team Memory Helper](manual-tests/team-memory-helper.md): proposals filed by a Helper into Team Memory, the History, the Feed record, the membership check and the daily cap.
- [Long-running Rooms](manual-tests/long-running-rooms.md): the experiment on a real Room that decides whether phase 2b and phase 4 are built.
- [Second Brain](manual-tests/second-brain.md): the Second Brain use cases as a Human's checklist: raw uploads, Team Memory, AGENTS.md, prompt sources, chat rules, archive and unarchive, an old data folder and a protected raw file.
- [Second Brain from zero](manual-tests/second-brain-zero.md): an empty data folder to three hand-built Teams (family, small business, development), with copy-paste chat texts, test documents ingested into memory, and a Development Team building an app.

Two pages exist for the run around the run, and neither is needed while executing:
[**Planning**](manual-tests/planning.md) to pick what to run — the areas with their estimates,
the smoke pass, the paid-test register and the known gaps — and the
[**Tracker**](manual-tests/tracker.md) to record what came of it, one row per test
with its status and any issue. Open them at either end of a run and close them in
between; this page, Common procedures and one area file are what you keep open.

> [!TIP]
> If you are running the smoke pass, start with `SHELLNAV-01`. It catches the one
> defect in this application that produces no error anywhere: `@Assets["..."]`
> returns an unresolved key verbatim instead of throwing, so a stale stylesheet
> name renders as an ordinary-looking `href` that 404s silently. That exact
> failure shipped live for a month.
