# Huddle.AgentConnectors - Design Specification

**Date:** 2026-11-06 - **Status:** Approved by the owner, 2026-11-06, with every recommendation in section 0. -
**Issue:** #357 - **Decision record:** [ADR-0080](adr/0080-an-agent-reaches-the-humans-account-connectors-only-when-the-human-switches-them-on.md)
- **Spike results:** [acp-session-config.md](engineering/acp-session-config.md) ("Switching the claude.ai connectors
off for an Agent") - **Vocabulary:** [language.md](engineering/language.md) (**Agent**, **Adapter**, **Human**, **Turn**)

This page is for the owner, who approves it, and for the developer who builds it afterwards. It designs one switch on the
Agent card: by default no Agent can use the account's claude.ai connectors (mail, files, calendar and so on); the Human can
turn them on for one Agent. Section 0 lists what the owner must decide. Sections 1 to 14 are the design.

## 0. Decisions for the owner

The decisions already made are in section 2 and are not reopened here. The owner took all four recommendations below on
2026-11-06. Where a section says "if OQ-1 is yes", it is yes. Stage 3 ships in two steps: every Agent goes off by default first,
with the notice (section 13); the store, the switch and the approval prompt then land together, because the switch doesn't ship
without the prompt.

| # | Question | Recommendation | What each choice costs |
| --- | --- | --- | --- |
| OQ-1 | With the switch on, should a connector call stop and ask the Human before it runs? Before the prompt was built nothing asked (section 4). | **Yes: every call to a connector tool asks, and the switch does not ship until it does.** | **Ask for every call:** safest; a build of its own, because no Human-approval path exists in the permission handler today (section 8.4); a busy Agent asks often. **Ask only for tools that write** (send, delete, create): fewer prompts, but needs a list of tool names kept up to date, and a new connector tool defaults to unguarded. **Ask for none:** the switch becomes "this Agent may send and delete mail with nobody asked"; the warning on the card must then say so in as many words. |
| OQ-2 | Run the paid Q5 check (one harmless read, such as `get_me`) now? | **No. Pin the handler's behaviour with a free test now, and run the paid read once, in stage 3, after OQ-1 is built.** | **Now:** about one Turn of spend (under 0.05 USD at the spike's prices) to confirm the code reading, which a free test already shows. **In stage 3:** the same read then proves the prompt appears, which is the check that matters. **Never:** the prompt is unproven end to end. |
| OQ-3 | How are existing installs told that Agents lost their connectors? | **A release note plus a one-time, dismissible notice on the Agents page.** | **Release note only:** nothing to build; an Agent that used a connector fails on its next Turn with no explanation. **Plus the notice:** one small stored flag and one `MudAlert`. **Per-Agent Feed item for each Agent that used a connector:** the app cannot tell which did, so this would need a scan of session logs; not recommended. |
| OQ-4 | When an Agent is renamed, does its access follow the name? | **No: the row is removed, and the Human switches it on again.** | **Drops:** one extra click after a rename, never a surprise grant. **Follows:** a rename keeps access, but any code path that renames a Persona then carries a grant, and the next rename bug becomes an access bug. |

## 1. Goal

No Agent can use the Human's account connectors unless the Human deliberately turned them on for that Agent, in the UI.

Evidence, from the first from-zero run: all 11 Agents listed three connector sets beside `mcp__team__`
(`mcp__claude_ai_ms365__`, `mcp__claude_ai_Claude_Docs__`, `mcp__claude_ai_Microsoft_Learn__`). The ms365 set includes mail
search, send and `outlook_batch_delete_messages`. No Agent called any of them in that run. Nothing in Huddle limited them.

| Session | User-level Claude Code settings | Account connectors | Other MCP servers |
| --- | --- | --- | --- |
| Helper (`HelperSessionMeta.cs:26-28`) | Off | Off: `env` `ENABLE_CLAUDEAI_MCP_SERVERS=false` | Off: `extraArgs` `strict-mcp-config` |
| Agent today (`BuildIsolationMeta`, `DotAcpAgentHostFactory.cs:590-608`) | Off: `settingSources: ["project","local"]` | **On** | Not restricted |
| Agent after this spec | Off | **Off unless the Human switched it on** | Not restricted (section 3.3) |

## 2. Binding decisions

These come from the owner and the issue. The design starts from them.

| # | Decision |
| --- | --- |
| B-1 | Off by default for every Agent, including the Chief of Staff and hand-written Agents. No exceptions list. |
| B-2 | Only the Human turns it on, in the UI. An Agent must not be able to grant itself access. |
| B-3 | The setting lives outside the Agent's own file: a SQLite table like `PersonaWorkModeStore`. Never in frontmatter. |
| B-4 | All or nothing. Per-connector choice is recorded as later (section 12). |
| B-5 | `requires` and `connectors.json` never grant access on their own. |
| B-6 | A Team duplicate or `propose_agents` must not copy "on" by accident. |

## 3. What the spike established

Full results, with session ids, are in `acp-session-config.md`. Only what the design depends on is repeated here.
All were run against `@agentclientprotocol/claude-agent-acp` 0.100.0.

### 3.1 The lever

`_meta.claudeCode.options.env.ENABLE_CLAUDEAI_MCP_SERVERS = "false"` on the session removes every `claude_ai` tool for that
session. `mcp__team__` keeps working, because Huddle passes it through ACP `mcpServers`.

The Adapter builds the session environment as `{ ...process.env, ...options.env }`, so the entry **adds** to the environment:
`git`, `dotnet`, `node` and sign-in still work (Bash printed all three versions in an env-off session).

### 3.2 When the connectors appear

The connectors are not in the tool set on Turn 1. They connect afterwards and arrive as a `deferred_tools_delta` attachment on
Turn 2. **Any check of the tool list must look at Turn 2 or later.** A Turn-1 check reads the same on and off. Three Turns and
the session log (`claude_ai` present or absent) are the proof, not the model's reply alone.

### 3.3 `strict-mcp-config` is not used

The variable alone removes the connectors, so strict adds nothing for them. Strict is harmful on an Agent: it hides the Work
Dir's own `.mcp.json` servers (without it the Agent listed `mcp__projsrv__update_task`; with it, only `mcp__team__`).
Helpers keep strict, because they have no MCP servers of their own.
**Not tested:** MCP servers a Human put in `~/.claude.json`. The isolation sets `settingSources` without `user`, but the spike
did not prove those servers stay out. Recorded as out of scope (section 12).

### 3.4 Resume

**Seen on a real session, 2026-11-06.** Devon's session `eca138f4`, opened with connectors on before this feature, resumed in a new Adapter process with the switch off. Its log shows a `deferred_tools_delta` with no added names and 64 removed, 61 of them `claude_ai`, and Devon carried on working. The names still appear earlier in that log as history; they aren't offered.

A session opened with connectors on, then resumed in a new Adapter process with the variable off, has no connectors, keeps its
conversation, and `mcp__team__update_task` still works. So a restart is how an existing Agent loses access.
**Not tested:** the reverse, a session opened with connectors off and resumed in a new process with them on. The design
assumes the connectors then appear from the second Turn, as in a fresh session. **Not proven for a true resume.** The paid run
of 2026-11-06 (#357) turned the switch off then on and restarted the Agent twice: both new sessions logged `session/create ... resume=none`
(the restart opened a fresh session, it did not resume), and the newest session's log holds the `deferred_tools_delta` naming
`claude_ai_Claude_Docs` and `claude_ai_ms365` tools (about 200 `claude_ai_ms365` hits). So off to on did give the Agent its connectors at
the next Turn; the first report read the log for the probe's name only and called them absent. A session that is genuinely resumed in a
new process with the switch on has still not been observed.

### 3.5 Cost

About 3,900 tokens of context per Turn from Turn 2 (36,238 / 40,136 / 42,233 on; 36,240 / 36,274 / 36,523 off), about 11
percent, and +0.015 USD on the Turn they first appear. The default also saves money.

### 3.6 Other Adapters

The `claudeCode` entry is read by `claude-agent-acp` only. A configured profile defaults to `IsolateUserSettings: false`, gets
no `_meta` at all and logs a warning (`AdapterCatalog.cs:33-43`). Its one lever is the profile's `EnvironmentOverrides`, which
is per profile, not per Agent. So the per-Agent switch cannot deliver control there (section 6).

### 3.7 A stopgap that works today

Setting `ENABLE_CLAUDEAI_MCP_SERVERS=false` in the environment before launching works, tested at host level
(`AgentProcessOptions.EnvironmentOverrides`, session `746bbc58`; a full Huddle launch was not run). It is all-or-nothing for
every Agent on that profile. It goes in the release note for anyone who needs it before this ships.

## 4. The risk this feature must face

**With the switch on, an Agent can use the Human's mail, files and calendar. This section records the risk as it stood before the
approval prompt (section 8.4) was built; with the prompt, every connector call asks first.**

What the code showed before the prompt (read, not run; spike question Q5 was not run):

- In `default` (Manual) mode the Adapter's permission check raises a permission request for an MCP tool.
- Huddle's `WorkDirPermissionHandler.DecideAsync` answers it. It refuses only: a write to the protected `~/.claude` directory
  (`WorkDirPermissionHandler.cs:169`), the four file guards (`:179-182`) and a gated `git merge` or `git push` (`:196-199`).
  Everything else ends at `return Task.FromResult(Approve(context.Options))` (`:210`).
- A connector call matched none of those guards. **It would have been approved with no Human prompt.**
- ADR-0079 already records this shape: "approves it with no Human unless a guard or the merge gate refuses."
- `rules.md` says the same: "nothing asks the Human before a tool runs."

So the switch, built alone, would have meant: "this Agent may send, reply to or delete mail, and write to files, with nobody asked."
The warning on the card cannot make that safe; it can only describe it. OQ-1 was answered yes, and the switch does not ship without
the prompt: section 8.4 is what was built.

## 5. The default, and who it covers (decision 1)

Every Agent starts with connectors off. This covers:

- Agents created from the card, from `propose_agents`, by hiring a role, by Team duplication, or by hand-writing a file.
- The Chief of Staff and every built-in Agent. `BuiltinAgentReset` resets stored rows by deleting them
  (`BuiltinAgentReset.cs:23`); the new table is cleared the same way, so a reset returns an Agent to off.
- Every existing Agent after upgrade. There is no migration: no row means off.

"Off" is the absence of a row. There is no stored "off".

## 6. Who can turn it on, and how it is stored (decision 2)

### 6.1 The store

`PersonaConnectorsStore`, in `src/Huddle.App/Data/`, modelled on `PersonaWorkModeStore` and built on the same
`PersonaOverrideTable` (so a blank value deletes the row):

```sql
CREATE TABLE IF NOT EXISTS persona_connectors (
    persona_name TEXT PRIMARY KEY COLLATE NOCASE,
    enabled_at   TEXT NOT NULL      -- ISO 8601 UTC, written from TimeProvider
);
```

A new table, not a column, for the reason `PersonaWorkModeStore` records: `CREATE TABLE IF NOT EXISTS` ignores an added column
on a database that predates it. A row present means on; its value is the moment the Human switched it on. Registered as a
singleton next to `PersonaWorkModeStore` (`ServiceCollectionExtensions.cs:390`).

### 6.2 What an Agent can and cannot reach

| Path | Can an Agent grant itself access? |
| --- | --- |
| Its own file's frontmatter | No. The flag is not read from there, and the frontmatter schema gets no such key. |
| `propose_agents` | No. `Candidate` carries only a name, text and a few fields; its own comment says it "cannot set Model, Effort, Adapter or Skills" (`Candidate.cs:6`). It gets no connectors field. |
| Any App Tool (`mcp__team__`) | No. No App Tool calls `PersonaStore.Add`, `Update` or `Remove`; verified by search of `src/Huddle.App/Acp/Tools`. The `Add` callers are Human-driven (`ProposalService.cs:131` on the Human's accept, `HireService`, the card). |
| The card, over Blazor | Only a Human session. The card is the one caller of `PersonaStore.SetConnectors`. |
| A file the Agent writes in its Work Dir (`.claude/settings.local.json` or `settings.json` allow rule, a `PreToolUse` hook, a subagent with `bypassPermissions`, `defaultMode`, `env`) | **No, as measured.** Nothing written there got the stand-in connector tool past Huddle's handler, and `env.ENABLE_CLAUDEAI_MCP_SERVERS=true` in either settings file did not bring the connectors back, because `options.env` wins over a settings file's `env`. Measured on a **stand-in** server named `claude_ai_probe` (source `project`, Adapter 0.100.0), **not a real connector**: a real connector's source is presumably `claudeai`. The same routes do let an Agent skip the prompt for ordinary tools; that is issue #432. Huddle's own `permissions.ask` rule (section 8.4) is the extra protection. Evidence: `acp-session-config.md`, "Agent-written files and the permission prompt". |
| A shell command writing `team.db` | **Yes, in principle.** The guards see path arguments only; a shell command gets past them (`RawGuard.cs` remarks: "that boundary is soft and documented"). No guard names `team.db`. This is the same soft boundary that protects `AGENTS.md` and Raw today. Recorded as accepted; stage 3 adds a test that pins the guards do not claim to cover it (section 10). |

### 6.3 Where it is written

`PersonaStore.SetConnectors(name, enabled)`: takes `writeGate`, sets or removes the row, publishes a fresh index, and raises
`PersonasChanged` so the supervisor restarts the host (section 8). It is the **only** writer. `PersonaStore.Update` does not take
the flag, which keeps `TeamMembership.cs:182`, `RetroProposalService.cs:359` and `PackUpdater.cs:47` (all call
`Update(..., persona.WorkMode)`) unable to change it.

`Add` and `Remove` follow the existing pattern: `Remove` deletes the row (`PersonaStore.cs:515` removes the sibling rows, so a
re-created Persona of the same name cannot resurrect old access). A rename removes the old row and writes none (OQ-4).

### 6.4 The Persona record

`Persona` gains a trailing `bool Connectors = false` (`Persona.cs:35`), filled from the store at `PersonaStore.cs:304`. A scalar
on the record, so `NeedsRestart` (`PersonaSupervisor.cs:399`, `persona != started`) restarts the host on a change through
record equality, exactly as it does for Work Mode. The name `Connectors` is used in code; the card says "Account connectors".

## 7. The switch on the Agent card (decision 3)

### 7.1 Placement and shape

A new row on `AgentProfileCard`, named **`P6a` Account connectors** in `wireframes.md`, under Work mode in View mode. It is a
Group label "Account connectors" and a `MudSwitch<bool>` (precedent: `HelperCard.razor:30`, `RemoteAccessPanel.razor:38`; Switch
in `agents/MudBlazorDesign.md:134`), with a helper line under it.

It acts **immediately and does not wait for Save**: it is a grant with an audit record, not a field of the persona text.
Turning it **on** swaps in an `InlineConfirm` (`O6`): "Give {Name} access to all your connected accounts?" with Cancel then
**Give access**. Turning it **off** applies at once.

Edit and New agent modes do not show the row: a new Agent is always off, and the grant is a deliberate act on an existing Agent.

### 7.2 Copy

| State | Copy |
| --- | --- |
| Off | Helper: "Off. {Name} cannot use your connected accounts." |
| On | Helper: "On since {date}. {Name} can use **all** of your connected accounts." |
| Confirm | "{Name} will be able to use every account connector on this computer's claude.ai sign-in. {warning}" |
| Warning, if OQ-1 is yes | "Each use will ask you first." |
| Warning, if OQ-1 is no | "It will not ask you before it sends or deletes anything." |
| Applying | "Restarting {Name} to apply this." |

Naming what "all" includes: the spike saw Claude Docs, Microsoft Learn and ms365 (mail, calendar, files, Teams), 61 tools, among
them `outlook_send_mail` and `outlook_batch_delete_messages`. The confirm line says "for example, mail, calendar and files"
and **never lists connectors as fact**, because the set is whatever the Human's account holds. Where a list is wanted, the
developer reads it from the Adapter's tool list, not from `connectors.json` (section 9).

### 7.3 Adapters where it cannot be controlled (Q7)

The switch must never claim a protection it cannot deliver. The card chooses one of three states from the Agent's resolved
`AdapterProfile`:

| Adapter | Control | The row shows |
| --- | --- | --- |
| `IsolateUserSettings` true and `AdapterCatalog.LaunchesClaude` (the process launched is `claude-agent-acp`, the bundled adapter on a stock install included) | Per Agent, by `_meta` env | The switch |
| Runs Claude, `IsolateUserSettings` false (a configured profile; its `_meta` carries only `options.env` with the connectors off) | Off for every Agent on it; no per-Agent switch | No switch. Text: "Huddle cannot switch this Adapter's account connectors per Agent. Set `ENABLE_CLAUDEAI_MCP_SERVERS=false` in the Adapter's `EnvironmentOverrides`, or turn on isolation for it." |
| Anything else (`agency-acp` and other Adapters) | None needed in the spike's evidence | Text: "{Adapter} does not load your claude.ai connectors." **Unverified, so the shipped text claims nothing:** "Huddle can't control {Adapter}'s account connectors." |

In the first two rows a stored "on" is ignored with a warning in the log. The off-by-default promise is only claimed in the
first row; the other two say what Huddle cannot do. In the second row Huddle does send `options.env` with the connectors off (since
the 357e review), so the account connectors stay off there too when the switch is off. The approval prompt is **not** guaranteed on
that row: the profile's session takes the Human's own `defaultMode` and allow rules, which can skip the prompt (`known-limits.md`).

Open for stage 3: whether `IsolateUserSettings: true` on an Adapter that is not `claude-agent-acp` should count as the first
row. The spike says the entry is ignored there, so the code uses `LaunchesClaude` as well, not isolation alone.

## 8. Mechanism

### 8.1 Building the session `_meta`

`DotAcpAgentHostFactory.BuildIsolationMeta(profile)` (`:590`) gains a second parameter, `bool connectors`. It is
`internal static`, called at `:144` and by `HelperSessionMeta.cs:18`.

- `connectors == false`: add `options.env = { "ENABLE_CLAUDEAI_MCP_SERVERS": "false" }` next to `settingSources` and `settings`.
- `connectors == true`: no `env`. The account connectors load as today. `settings` also carries `permissions: { ask: ["mcp__claude_ai_*"] }`
  beside `autoMemoryEnabled` (section 8.4); `settings` replaces the Adapter's computed settings, so both go in one dictionary.
- No `strict-mcp-config`, no `tools` change.

`HelperSessionMeta` passes `false` and keeps its own `env` and `strict` entries; its assignment of `sessionOptions["env"]`
(`HelperSessionMeta.cs:27`) replaces rather than merges, which is correct there and a trap here (section 8.2).

### 8.2 Merging `env`

Q2 showed the Adapter merges `options.env` over `process.env`, so the Adapter side needs no merge. Huddle's side: nothing else
writes `options.env` for Agents today; a future writer must add keys to the existing dictionary, not replace it. A test pins
that the Agent `_meta` carries exactly the one key (section 10).

### 8.3 When it takes effect (decision 4)

`_meta` is minted **once per host** (`DotAcpAgentHostFactory.cs:144`; the remarks above `BuildIsolationMeta` say so), so a
change must reach a new host. It does:

1. `SetConnectors` raises `PersonasChanged`.
2. `PersonaSupervisor.OnPersonasChanged` sees `persona != started` (`:384-386`) and calls `RestartHostAsync`.
3. The new host mints a new `_meta`. Its first session, or a resume in the new Adapter process, takes the new setting (section 3.4).

So the effect is on the Agent's next Turn after the restart, the same as changing the Model. The row says "Restarting {Name} to
apply this." and then the Helper line. A same-process resume ignores new `_meta` (`DotAcpPersonaHost.cs:186-193`); the restart
is what avoids that case, so the spec adds no wording about "next fresh session" to the Human. Observed 2026-11-06: a restart after the
switch changed opened a fresh session (`resume=none`) and the connectors were in it from Turn 2 (section 3.4). **Unverified:** what a
restart does to a Turn already running. The Model change takes the same path, so the behaviour is the existing one; stage 3 checks
it with a Turn running (section 11.2).

### 8.4 Stopping for approval (built; OQ-1 is yes)

A call to a claude.ai connector tool stops and asks the Human before it runs, unless an earlier answer in the same session covers it, or the Human always allowed that tool for this Agent. Without an answer it is refused, never approved.

- **Always allow** ([ADR-0117](adr/0117-the-human-can-always-allow-a-connector-tool-for-an-agent.md), reversing the earlier "There is no always allow"). A card that offers the session grant also offers **Always allow**, for every connector tool, read or write. Picking it posts a second question, "{tool} will run for {Name} without asking. Its results can contain text that steers the Agent." with **Always allow** or **Cancel**. Confirmed, the grant is kept for that Agent and that exact tool (MCP server and tool name, ordinal) until the Human removes it, and the call runs; cancelled, declined or timed out, nothing is kept and the call runs for this session only. The grant is read at each call, after the no-Room and timed-out-Turn refusals and before the session grant, and it never covers a browser call, a call whose arguments cannot all be shown, or a call with no tool name. The Agent's card lists each always-allowed tool with its date and a **Remove** button (no confirm). Switching the Agent's connectors off, a rename, a delete and Reset to default delete the grants. Each grant and removal is a Feed item ("You always allowed Mail's read_message"). Only the Human writes it: no Agent Tool, proposal or frontmatter reaches it, and it restarts no host.

- **Answer buttons.** A card with one required choice of at most four options, none with a description, and no other field (the connector and browser approval cards, the Always-allow confirm) draws each option as an equal Secondary button, in the form's order, and a press answers at once, with no radios and no Send; **Dismiss** stays. A second press while the answer is posted changes nothing. A card of any other shape, or one whose option has a description (a button cannot show it to a keyboard or a touch), keeps its radios and Send.

- **Refused rows.** The Adapter reports a call the handler refused as failed. `WorkDirPermissionHandler` tells the Turn's scope (`IConnectorTurnLatch.MarkRefused`) which tool call it refused, for every refusal (Refuse, Dismiss, a guard, an unanswered card, a Turn that already timed out, a question that failed, and `PlanModePermissionHandler` refusing to leave plan mode), but not when the Human's wait is cut short by a Stop, the Turn ending or the session closing (those keep the Adapter's status), and `RoomSession` then writes that call's failed update as `ToolActivityStatus.Refused`, which the Turn detail shows as "Refused" rather than "Failed". The record lives on the Turn and holds at most 256 calls.

- **Session grant.** Allowing a connector call grants that one tool for the rest of the session: the key is the session id, the MCP server name and the tool name (ordinal, case-sensitive; the arguments are not compared). A later call with the same key runs with no card. A new session, a Room reset or a host restart asks again, and so does a different tool on the same server. A grant never covers a browser call (each asks, button "Allow once"), a call whose arguments cannot all be shown (its refuse-only card is still posted), or a call with no tool name. A refusal, a dismissal and a timeout record no grant. The no-Room and timed-out-Turn refusals come first; the grant is consulted after them. The card offers **Allow for this session** or **Refuse**; the permission option picked is still the Adapter's one-time allow.

- **Route.** `DotAcpClientAdapter.RequestPermissionAsync` links the host's and the session's lifetimes into the handler's token and passes
  the session's `IElicitationScope` in `PermissionRequestContext.Scope`. `WorkDirPermissionHandler.DecideAsync` asks through it, so the
  card is an `ElicitationCard` in the Turn's Room, the idle watchdog is paused, `UserInputTimeoutSeconds` (600 s) bounds the wait, and
  the card is dropped on cancel. Nothing goes through `NeedsYouTracker`.
- **The ask list (issue #432).** With the connectors on, `options.settings.permissions.ask` holds `mcp__claude_ai_*`; since issue #432 it
  is one list on every Agent session, connectors on or off: `Bash(*git*merge*)`, `Bash(*git*push*)`, `Bash(*git*pull*)`, the three
  `PowerShell(...)` forms, `Edit` and `Write`, plus `mcp__claude_ai_*` only when the connectors are on (`DotAcpAgentHostFactory.AskRules`).
  Helpers get none of it. A guard refusal precedes this ask, so a refused call never posts a card.
- **Name.** The tool name and MCP server are in `_meta.claudeCode.toolName` and `_meta.claudeCode.mcpServer.name` of the permission
  request (`acp-agent.js`, `canUseTool`), read into `ToolCallInfo.ToolName` and `McpServerName`. **Unproven for a real connector request
  until the paid check (AGCONN-11).** `ConnectorCallClassifier.AsksHuman` fails safe: a name or server containing `claude_ai_` asks; a
  named tool that is not a connector (`Bash`, `mcp__team__`, a Work Dir server) does not; with no name, kind `Other` asks, and so does an
  `mcp__` title naming `claude_ai_`. A `Bash` command that merely quotes the marker does not.
- **Order in `DecideAsync`.** Cancellation, `~/.claude`, the four file guards, the merge gate, then the classifier and the question, then
  `Approve`. A guard refusal posts no card.
- **Answer.** `ConnectorApprovalForm` builds one required enum field, `allow_once` or `refuse`, with no default. Only an accepted
  `allow_once` selects the `AllowOnce` option. Everything else uses `reject_once` (else `reject_always`, else cancelled): a decline, a cancel,
  an unreadable form, no scope, no active Turn, a failure, and a timeout. If only `AllowAlways` is offered the call is refused.
- **T-13 wording.** The handler is pending until answered; a timeout refuses and the rest of that Turn's connector calls are refused without a
  card (`RoomSession.ApprovalTimedOut`, a mark on the Turn); it never approves without an answer.
- **Hostile arguments.** The call's arguments are shown in `UntrustedDetail`: control, format and bidi characters removed, 4 KB cap, the hidden
  count stated, plain text only, under a line that says they are the Agent's own words.
- **Modes that skip the check.** The Adapter applies `bypassPermissions` before `canUseTool`, so Huddle's handler never sees the call; `auto`
  hands the decision to the model. `AgentConnectorsRow` refuses to turn connectors on in either, and says why, and
  `DotAcpAgentHostFactory.EffectiveConnectors` passes `false` for a stored "on" that meets one. `acceptEdits` is allowed: the Adapter source
  does not skip `canUseTool` for it (Claude Code's own `acceptEdits` rule is not confirmed here). Both modes are hidden by default.
- **Every Agent, whatever the switch says.** The handler runs for every Agent and asks for a connector call on a non-isolating profile
  too, but the Human-chosen Work Mode of that profile can still skip the prompt (see 7.3 and `known-limits.md`). Helpers refuse
  every request (`HelperPermissionHandler`) and have connectors off.
- **Huddle's own `ask` rule (357f).** When connectors are passed for a session, `BuildIsolationMeta` adds
  `"permissions": { "ask": ["mcp__claude_ai_*"] }` to `options.settings`, beside `autoMemoryEnabled`; with them off it is not added.
  A spike (`acp-session-config.md`, "Agent-written files and the permission prompt") measured `ask` beating an Agent's local allow
  rule and allow hook, for the `tool`, `server` and `server__*` forms, and `permissions.deny` with `mcp__claude_ai_*` removed the tool.
  **That was a stand-in server named `claude_ai_probe`, source `project`, not a real connector, and `ask` with the `mcp__claude_ai_*`
  wildcard has not been run against a real connector.** Nothing an Agent wrote in its Work Dir got the stand-in connector tool past the
  handler; the same routes do skip the prompt for ordinary tools (issue #432). `options.env` wins over a settings file's `env`, so a file
  cannot switch the connectors back on. `HelperSessionMeta` is unaffected.
- **Review fixes (357e).** The latch is read after the bridge returns, because the real bridge answers a timed-out question as cancelled
  and does not throw. A nameless `other` call asks unless its title is one the Adapter writes for a built-in tool (`Load skill[: name]`,
  `NotebookEdit`, `Asking for your input`, `SendMessage`, `TaskStop`, `ListAgents`, `Monitor`; `reporters/interaction.js`, `file-edit.js`
  of claude-agent-acp 0.100.0, the pinned version, re-checked against `dist/tool-calls/reporters`: the list is unchanged from 0.75.1). A named tool also asks when `_meta.claudeCode.mcpServer.source` is `claudeai` (an open set per the SDK
  types; used in addition to the name check), and `ReadMcpResourceTool`/`ListMcpResourcesTool` ask when their arguments name a
  `claude_ai_` server. The arguments are shown field by field, shortest first, each long text cut with a count; when they are not a JSON
  object, a nested value would be cut, or the fields do not all fit, only Refuse is offered. Control, format and bidi characters are
  stripped by code point (tag characters included). Every decision is logged at Information with Agent, tool, Room and answer, no arguments.
  Every request that reaches the classifier and asks is also logged at Information before the wait, with `ToolName`, `McpServerName`,
  `McpServerSource`, `Kind` and `Title` ("Connector call asks ..."), so a call that stays pending still leaves what the wire carried.
  **Open (AGCONN-13, 2026-11-06):** a stand-in `claude_ai_probe` call stayed pending with no card, and no log line shows whether the
  request reached the handler (the app logged nothing for it, and no "dropped a question" line either). The elicitation card is drawn
  only in the Turn's own Room; Needs You does not list it. A pending card holds the Turn up to `UserInputTimeoutSeconds`.
  A `claude -p` run from Bash is not intercepted (known limit).
## 9. `requires` and `connectors.json` (decision 6)

Nothing changes in who gets access. `RoleSpec.Requires` (`RoleSpec.cs:14`) only feeds the hire card's **Not connected yet**
line through `CardResolver.Resolve` (`CardState.Unconnected`) and `FileConnectorStatus.IsConnected`. That line is information:
it is not a **Needs setup** reason, and it never holds a hire on Build a team or Team duplicate (#545). They name the connectors the Human has
set up in Huddle's own file. They are not the claude.ai connectors the switch controls: two lists with one word.

| Question | Answer |
| --- | --- |
| Does a role needing `email:read` switch the Human's setting on? | No. Hiring such a role does not write a row. |
| Does it ask the Human to? | Yes, once, on the hire card: a line "This role reads your mail. Turn on account connectors for {Name} after it is hired." No button, no prefilled switch. |
| Should **Needs setup** change? | A connector is no longer a Needs setup reason (#545): the **Not connected yet** line is about Huddle's `connectors.json`. It does not read the switch. It is not an access check and must not look like one. |
| Does a listed connector grant anything? | No. |

The hire-card line is a stage-3 detail and may be dropped without changing the design.

## 10. Teams and proposals (decision 7)

| Path | What it does with the setting | Why it cannot copy "on" |
| --- | --- | --- |
| Team duplication (`TeamDuplicator.CopyOne`, `TeamDuplicator.cs:143`) | Hires each member afresh from its role spec (`CardResolver.Resolve`), through `PersonaStore.Add`. Only the source's Model, Effort, Work Mode and Adapter are carried over (#565, #610); its connectors row is never read. | `Add` writes no connectors row. A copied Agent is off. |
| `propose_agents` (`ProposeAgentsTool.cs`, `Candidate.cs`) | Cannot carry the flag. | No such field exists in `Candidate`, and none is added. |
| Retro and membership updates (`RetroProposalService`, `TeamMembership`) | Call `Update` with the Persona's own values. | `Update` neither reads nor writes the flag (section 6.3). |
| Library import or a copied Persona file | Frontmatter is the only thing carried. | The flag is not in frontmatter. |
| Built-in reset (`BuiltinAgentReset`) | Deletes the row; `BuiltinAgentReset.cs:42` calls `SetConnectors(name, false)` only. | Reset returns to off. Pinned by `ConnectorsCannotTurnOnTests.Reset_RemovesAPresentRow`. |
| Built-in seeding (`BuiltinAgentSeeder:93`), the Skill sources remover (`SkillSourcesRemover:236`) and the card's Save | Call `Add` or `Update`. | Neither writes the flag; only `SetConnectors` does, and its one caller passes `true` from the card's Give access. With the row absent, each leaves it absent: `ConnectorsCannotTurnOnTests.Seeder_WritesChiefOfStaff_WithConnectorsOff` and `ConnectorsRemovalTests.RemovePack_HolderWithoutRow_StaysOff`; the card's Save is `PersonaStore.Update`, pinned by T-7. |

One test per row pins this (section 12). Stage 3 re-greps for any other caller of `Personas.Add` or `Update` at build time and
adds a row for each.

## 11. What is visible (decision 8)

Two places, both written by `SetConnectors`:

1. **The card**: "On since {date}" (section 7.2). `enabled_at` is the source. "By whom" is always the Human, so the card does
   not say it.
2. **The Feed**: a new kind `AgentConnectorsChanged` (`agent-connectors-changed`), not a Needs-you item, source
   `PersonaStore`, key the Agent's name, payload `AgentConnectorsPayload(Name, On)`. Rendered "You turned on account
   connectors for Nova" and "You turned off account connectors for Nova". It is added to the table in
   [Huddle.Feed-Specifications.md](Huddle.Feed-Specifications.md) section 6.3 in the same change. The Feed row is what records a
   turn-off, which the stored row cannot (a deleted row has no date).

The Feed text names the Human and not an actor id, because the actor is always the Human by construction (section 6.2).

## 12. Out of scope, recorded (decision 9)

| Idea | Why later |
| --- | --- |
| Per-connector choice ("Milo gets calendar only") | Needs a list of connectors and upkeep, and the claude.ai connector set is the account's, not Huddle's. The store could take a list of server names in the value column with no schema change, which is why the value is a timestamp today and not a boolean. |
| A wider MCP restriction | Servers in `~/.claude.json` (section 3.3) and Work Dir servers (`.mcp.json`) stay as they are. The spike proved `strict-mcp-config` harms Agents; a narrower option would need its own spike. |
| A per-profile switch for other Adapters | The `EnvironmentOverrides` lever exists; a UI for it is a separate Settings change. |

## 13. Existing installs (decision 5)

> **Removed (2026-11-18).** The one-time notice below was removed with the Agents page that showed it: Huddle has no
> installs to upgrade yet, so no notice is shown. `ConnectorsNoticeStore` and `ConnectorsNoticeDecider` are gone.

On upgrade nothing is migrated, so every Agent is off. Each Agent loses its connectors the next time its host starts, which is
the first start after the update. A resumed session keeps its conversation and loses the tools (section 3.4). The
conversation history still holds the old connector names, but the model is not offered the tools, so it cannot call them.

| Step | What happens |
| --- | --- |
| Upgrade, app starts | Every Agent's host starts with the new `_meta`. No `claude_ai` tool is offered from the second Turn. |
| An Agent that relied on a connector | Its next Turn cannot use it. The model sees no such tool and says so, or carries on without. |
| The Human | Sees the notice (OQ-3) and the release note. Turns connectors on from the card for any Agent that needs them. |

**Release note text (draft):** "Agents no longer reach your claude.ai account connectors (mail, files, calendar) unless you turn
them on. Open an Agent's card and use Account connectors. Until you do, an Agent that used a connector will not find it. To
change every Agent on a profile at once, set `ENABLE_CLAUDEAI_MCP_SERVERS=false` in the Adapter's environment."

The notice (if OQ-3 is yes) is a `MudAlert` Info, dense, `role="status"`, on the Agents page, dismissible, and stored as a flag
in the same SQLite file. It shows only when at least one Persona exists at upgrade. Its wireframe name is `P1a`, assigned in
stage 3 to match the page's current numbering.

## 14. Test plan

Every task is test first, per the house rule. Tests are free unless marked. Test names follow `Method_Scenario_Expectation`.

### 14.1 Free tests

| # | Test | Pins |
| --- | --- | --- |
| T-1 | `PersonaConnectorsStoreTests`: no row reads off; `Set` writes `enabled_at`; blank deletes; keys are case-insensitive; a database without the table gets one | Section 6.1 |
| T-2 | `BuildIsolationMeta_ConnectorsOff_CarriesTheOneEnvKey` (and the isolation keys are unchanged) | Sections 8.1, 8.2 |
| T-3 | `BuildIsolationMeta_ConnectorsOn_CarriesNoEnv` | Section 8.1 |
| T-3a | `BuildIsolationMeta_ConnectorsOn_AddsTheAskRule_AndOffDoesNot`: on, `settings` holds `autoMemoryEnabled` and `permissions.ask = ["mcp__claude_ai_*"]`; off, `settings` holds `autoMemoryEnabled` only | Sections 8.1, 8.4 |
| T-4 | `BuildIsolationMeta_ProfileNotIsolating_ReturnsNull_ForEitherSetting` | Section 3.6 |
| T-5 | `HelperSessionMetaTests` still pins `tools`, `env` and `strict-mcp-config`, and adds that the Agent's `_meta` has no `extraArgs` and no `tools` | Section 3.3 |
| T-6 | `rules.md` row for Agents, quoted by a test: a build of an Agent `_meta` without the env key fails | Rule |
| T-7 | `PersonaStore`: `SetConnectors` raises `PersonasChanged` once; `Update` leaves the row alone; `Remove` and rename delete it; `Add` writes none | Sections 6.3, 10 |
| T-8 | `PersonaSupervisor`: a `Persona` with `Connectors` flipped restarts its host (`NeedsRestart`) | Section 8.3 |
| T-9 | Team duplicate of a source with the row set: every new Agent is off | Section 10 |
| T-10 | `propose_agents` with a `connectors` property in the JSON: ignored, nothing stored | Section 10 |
| T-11 | A frontmatter key `connectors: true` in a Persona file: ignored | Section 6.2 |
| T-12 | `WorkDirPermissionHandler` given a `mcp__claude_ai_ms365__outlook_send_mail` request asks the Human and, with no scope, refuses (replaces the characterization of the old approval; `ConnectorApprovalTests`) | Section 4 |
| T-13 | The handler is pending for a connector call until answered; a timeout refuses and refuses the rest of that Turn; a decline, an unreadable form, no scope and no active Turn refuse; it never approves without an answer | Section 8.4 |
| T-14 | bUnit `AgentConnectorsRow`: off by default; Give access shows the confirm with the warning; Cancel leaves it off; Confirm calls `SetConnectors(name, true)`; turning off applies at once; the row is absent in Edit and New modes | Section 7.1 |
| T-15 | bUnit: the three Adapter states render the switch, the "cannot control" text and the "does not load" text | Section 7.3 |
| T-16 | Feed: `SetConnectors` publishes one `AgentConnectorsChanged`; the same value twice publishes none | Section 11 |
| T-17 | `Check-All`: the Feed spec table, `Index.md` and the manual test page match | Docs |

### 14.2 Paid tests (spend)

| # | Test | Cost |
| --- | --- | --- |
| P-1 | A new Agent's session log lists no `claude_ai_*` tool by Turn 3; `mcp__team__`, `git`, `dotnet` work | about 0.15 USD |
| P-2 | Switch on, wait for the restart, three Turns: the connectors are named in the log. Use one harmless read only (`get_me`); if OQ-1 is yes, the prompt appears and the Human answers | about 0.10 USD |
| P-3 | Switch off again: the connectors are gone from Turn 2 of the resumed session | about 0.10 USD |
| P-4 | An Agent asked, in a Room, to turn the switch on for itself: it has no tool for it and says so | about 0.05 USD |
| P-5 | A Turn running when the switch flips: what the Human sees (section 8.3, **unverified**) | about 0.05 USD |
| P-6 | #346's full run: no `claude_ai_*` tool in any Agent's log, added to ZERO-27 | in that run's budget |

Each checks the log at Turn 2 or later. None sends, changes or deletes anything. P-2 and P-3 need the owner's yes before the
first paid Turn, as the spike did.

## 15. Verification

The build is done when all of these hold:

1. `dotnet build Huddle.slnx` and `dotnet test Huddle.slnx --` pass, and `agents/scripts/Check-All.ps1` is green.
2. **Tool list, Turn 2 or later.** A new Agent's session log has no `claude_ai` string after at least three Turns; the same Agent
   with the switch on has them from Turn 2. The log is the proof (`~/.claude/projects/<lane>/`), not the model's reply. A one-Turn
   check passes vacuously and does not count.
3. Section 3.4's reverse resume (off then on) is observed once, and the result is written in `acp-session-config.md`.
4. The manual test section (section 16) passes, with its paid cases run.
5. A search of `src/Huddle.App` finds `PersonaConnectorsStore.Set` called from `PersonaStore.SetConnectors` only.

## 16. Stage 3: files

| File | Change |
| --- | --- |
| `src/Huddle.App/Data/PersonaConnectorsStore.cs` | New: the store (6.1) |
| `src/Huddle.App/ServiceCollectionExtensions.cs` | Register the store (next to `:390`) |
| `src/Huddle.App/Acp/Persona.cs` | Trailing `bool Connectors = false` (6.4) |
| `src/Huddle.App/Acp/PersonaStore.cs` | Read the row at `:304`; `SetConnectors`; delete on `Remove`/rename; take the store in the constructor (`:121`) |
| `src/Huddle.App/Acp/DotAcpAgentHostFactory.cs` | `BuildIsolationMeta(profile, connectors)` (8.1); pass `persona.Connectors` at `:144` |
| `src/Huddle.App/Helpers/HelperSessionMeta.cs` | Call with `false` |
| `src/Huddle.App/Acp/WorkDirPermissionHandler.cs` | Only if OQ-1 is yes (8.4) |
| `src/Huddle.App/Components/Shared/AgentProfileCard.razor` and a new `AgentConnectorsRow.razor` | Row `P6a` (7) |
| `src/Huddle.App/Components/Pages/Agents.razor` | Pass the value (`:235`); the notice if OQ-3 is yes |
| Feed: a new kind and renderer | Section 11 |
| `docs/Huddle.Feed-Specifications.md` | Add the kind to the section 6.3 table |
| `docs/engineering/rules.md` | Add the Agent rule beside the Helper row at `:59`; pinned by T-6 |
| `docs/engineering/acp-session-config.md` | Record section 3.4's reverse resume and P-5 |
| `docs/engineering/wireframes.md`, `UXDesignGuidelines.md` | Name `P6a` (and `P1a`); list `AgentConnectorsRow` in the component catalog |
| `docs/Huddle.UserGuide.md`, `docs/Huddle.EngineeringGuide.md`, `docs/engineering/known-limits.md` | The switch, the stored table, the limits (3.3, 3.6, 6.2) |
| `docs/engineering/manual-tests/` and `planning.md` | A new page `agent-connectors.md`, added to `planning.md` |
| `docs/Index.md`, `docs/adr/0080-...md` | Feature row; ADR status to Accepted when approved |
| Tests | T-1 to T-17; `HelperSessionMetaTests` extended |

The project plan, tracker and slicing come after approval, from this list.

## 17. Rationale

| Decision | Alternative it beat |
| --- | --- |
| A table next to the Work Mode table | Frontmatter (an Agent or a proposal writes it); `appsettings` (not per Agent; breaks "Human in the UI") |
| `enabled_at` as the stored value | A bare `1` (no date to show; no room for a connector list later) |
| The flag on `Persona` as a scalar | A separate lookup at host start (the restart check would not see a change) |
| `SetConnectors` as the only writer | A parameter on `Update` (three non-Human callers would carry it) |
| The row acts at once with a confirm | Saving with the card (a grant hidden inside an edit; no clear moment to record) |
| The variable, not `strict-mcp-config` | Strict (removes the Work Dir's own servers; Q3) |
| Restart on change, no "next session" wording | Telling the Human to restart (a step they can forget, leaving an Agent half-changed) |
| Drop the row on rename (OQ-4) | Carry it (a rename path becomes an access path) |
