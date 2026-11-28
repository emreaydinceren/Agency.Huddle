# Seeding Huddle with test data

## Contents

- What the `software-co` seed contains for the newer features
- The rules
- Overview
- Phase 1: Plan the scenario
- Phase 2: Prepare
- Phase 3: First start on an empty folder
- Phase 4: Write the files
- Phase 5: Bring the Agents online
- Phase 6: Web UI steps
- Phase 7: Write the chat history
- Phase 8: Verify
- Troubleshooting

This guide is for an AI agent that turns a written **scenario**, such as "a
two-person business with a website project running late", into a complete,
testable Huddle data folder. It covers Agents and their personalities, Teams,
Projects, Tasks, Views, Library notes, memory, Skills and chat Rooms. Follow the
phases in order; each one depends on the one before.

The procedure was run end to end on 2026-09-29 against `main`. For what each
entity means to a user, read [the user guide](../docs/Huddle.UserGuide.md).

> [!TIP]
> **The repeatable route is `src/Huddle.Seeder`.** It is a console app (`huddle-seed`) that
> wipes a seed root and rebuilds the whole `software-co` scenario in one command, with no
> browser and no running Huddle:
>
> ```powershell
> dotnet run --project src\Huddle.Seeder
> ```
>
> It writes the files described below and creates `team.db` and the Room transcripts through
> Huddle's own `ITeamDirectory` and `IChatStore`, so the phases that need the web UI (3, 5 and 6)
> disappear. The default scenario is `school-feed`: only Home and Family and Storefront, the two Teams
> the marketing brief uses. `--scenario software-co` (or `./run.ps1 -Seed -Scenario software-co`) builds
> the full company described below, which is what the tests seed. The root defaults to
> `C:\seeds\huddle\<scenario>` and is deleted first, including
> `team.db`; it is refused unless it is empty, absent or holds the `.huddle-seed` marker, and drive
> roots, the repository and the user profile are always refused. Dates are offsets from the run
> date (`--today yyyy-MM-dd` pins them). It also writes `manifest.md` and prints the launch command.
> To browse the result, run `./run.ps1 -Seed` (add `-Port 1111` for another port; an agent always adds `-NoBrowser`): it builds, then
> starts Huddle on the seed data and changes nothing else, so Agents use whatever adapter your
> normal configuration names (add `-NoAcp` to keep paid models from running). `-SeedRoot` points it
> at a different seed root.
> `tests/Huddle.Tests.Teams/Seeder/` loads the result through Huddle's own loaders, so it goes red when
> this guide and the app drift apart. A second scenario, `--scenario uat`, builds only two mock-adapter
> Agents (Ada and Bo) with an empty Room each; the manual-test lane `P-LAUNCH-UAT` uses it, and it exists only
> when someone asks for it. Use the manual procedure below for a scenario the tool
> does not have yet; adding one is a new `IScenario` in `src/Huddle.Seeder/Scenarios/`.

## What the `software-co` seed contains for the newer features

Beyond Agents, Teams, Tasks, Views and notes, the seed exercises Team Rooms, Message
References, Uploads, Task attachments, document History, Sprints, Requests, the Right sidebar panels,
avatar pictures and the Needs you card. `manifest.md` in the seed root lists every one with its ids and paths.

| Feature | What is seeded | Where to look |
| --- | --- | --- |
| Team Rooms and Team chats | One Team Room each for Platform, Growth, Support and Home and Family (members are the Human plus the Team's Agents, as the app's own reconciler creates them); two Team chats (`Pagination design`, `Pricing launch copy`) and a Team one-to-one with Dana. The six root Rooms are unchanged. | `SeedRoom.Team` and `IsTeamRoom`; the manifest's Rooms table has a Scope column |
| Message References | Every Message that names a Task id, a Library file, a Room or a Team carries `References`, built the way the app's send path builds them. `PLAT-0004` was renamed, so its chip reads "changed" (`SeedTask.FormerTitle`). One cited document, `Customer-Update-Draft.md` in the incident Room, does not exist, so the Documents panel shows "not found". The archived `Q2 retro` Room stores no References, which keeps the reader's text-scan fallback covered. | `Writing/MessageReferences.cs` |
| Documents in this chat | `Platform standup`, `Launch crew` and `Incident 0412 war room` each cite two to four documents; `Pagination.md` and `Incident-0412.md` are cited more than once. | the Right sidebar |
| Uploads | A PNG and a text file in the root Room `Owen` (`Uploads/<roomId>/`) and in the Platform Team Room (`Teams/Platform/Uploads/<roomId>/`), each cited by a Message in the composer's format: a blank line, then the path in backticks. | `SoftwareCoLibrary.Uploads`; manifest Uploads table |
| Task attachments | `GROW-0002` and `SUPP-0008` each link a Library file and carry an upload; the closed `SUPP-0006` carries one upload. Uploads sit in `Uploads/Tasks/<ID>/`, and each attachment is a code-span line with the absolute path after the description, as the Task's attach buttons write it (`TaskAttachmentText`). | `SeedTask.Attachments`, `SoftwareCoLibrary.TaskUploads`; manifest Task attachments table |
| Document history | `doc-history/<root>/<path>.jsonl` for five notes: the Engineering handbook has eight entries (every kind, both Agents and the Human, two Human saves three minutes apart that group into one row), `Pricing-Brief.md` has an objection, `Incident-0412.md` a review, Alan's private postmortem draft a create, and `Email-Ideas.md` a Human create. Every other note shows "No edits logged." | `SoftwareCoLibrary.DocHistory`, `Writing/DocHistoryWriter.cs`; manifest Document history table |
| Sprints | `sprints.md` with `S1 Foundations` and `S2 Launch prep` (the highest number is `@current`), `sprint:` on ten Tasks, and the saved View `Current sprint`. | `SoftwareCoTasks.Sprints` |
| Requests | Five Tasks with the Request fields: untriaged (`PLAT-0016`), needs-info (`PLAT-0017`), accepted (`SUPP-0011`), declined (`GROW-0016`) and one Done but not confirmed (`PLAT-0018`, still open). | `SoftwareCoRequests.cs`; manifest Requests table |
| Outline and Linked documents | `Teams/Platform/Engineering-Handbook.md` has headings at levels 1 to 4 and links in every wikilink form: `[[Note]]`, `[[Note#Heading]]`, `[[Note\|alias]]` and `[[folder/Note]]`. `[[Legal-Checklist]]` is still the one unresolved link. A PNG sits in a Team folder and a `.txt` note in `Observability`. | `SoftwareCoLibrary.cs` |
| Tags | Ordinary notes carry tags in every form the Tags panel reads, so each feature is shown by realistic content. Frontmatter: a comma string (`Meeting-Notes-2026-10-14`), a quoted flow list (`Deprecation-Plan`), a block list with a non-Latin tag (`Interview-Notes`), a `...` closer (`Release-Notes-Draft`) and a malformed `tags: #draft` that shows as plain text (`Welcome-Email-Draft`). Inline: nested tags, an emoji tag, tags in headings (`Competitor-Teardown`), a numeric parent `2026/q4` whose parent has no notes of its own, and casing variants that merge (`#feedback/Bug`, `#Reports`/`#reports`, `Launch`/`launch`). Left out on purpose: helpdesk ticket numbers, Task ids, code spans, URL anchors and comments. `support/incident` is shared by four notes, so the panel shows a count and a drill-in. `Style-Guide.md` has no tags, for "This note has no tags." | `SoftwareCoLibrary.cs`; pinned by `SoftwareCoScenarioTests` |
| Avatars | Every Agent has a picture from the bundled Avatar Library whose gender matches its name (`SeedAgent.Gender`, `AvatarFile`), copied into `avatars/` and named in `avatars.json` with its own palette background; You keep the `ME` label. Every Team has a `_team.md` (blank type, no manager) with its own `avatarBackground`. | `SoftwareCoAgents.cs`, `Writing/AvatarWriter.cs`; [Seeder spec §6.1](../docs/Huddle.Seeder-Specifications.md#61-avatars) |
| Documents and memory | At least four documents in every Team root and Project (Sandbox stays empty), three Team memory facts per staffed Team, one per Project and two per Agent. | `SoftwareCoNotes.cs`; Seeder spec SEED-SC-13 to -15 |
| Home and Family | A household Team beside the work Teams, set up as if hired from the built-in `household@1.2.0` type: `_team.md` names the type and Hattie as manager, `Process.md` is the type's default process, and every member has a `_role` (Hattie household manager, Theo meal planner, Ravi home keeper, Iris schedule keeper, Nia finance tracker). Five Agents (Hattie, Theo, Ravi, Iris, Nia), five Projects, Tasks `HOME-0001` to `-0020` covering every status, six Rooms, three Views (`Home this week`, `Who owns what`, `Home board`) and eleven Feed items. Hattie owns school mail: three school emails and a PDF consent form sit in `Kids and School/raw/`, and her summary is `Kids and School/outputs/School-Feed.md`. Mia's allergy is tree nuts, a Team memory fact. Family members are characters, never users; Sam's cards carry the tag `owner/sam`. | `SoftwareCoHome.cs`, `SoftwareCoHomeNotes.cs`; [Seeder spec §9](../docs/Huddle.Seeder-Specifications.md#9-the-home-and-family-team) |
| Archived page | Every tab of `/archived` has something to restore. **Teams:** Legacy Site, archived with its Projects Checkout v1 and Old Marketing Site under `Archive/Legacy Site/`, its roster (Lena, Owen, Sofia) and Room ids in `_team.md`, and no Agent still labelled with it. **Projects:** Growth / Spring Promo under `Archive/Growth/`. **Chats:** the root `Q2 retro` plus four Team chats: Legacy Site's Team Room, `Checkout v1 sunset` (Legacy Site / Checkout v1), `Log shipping spike` (Platform / Observability) and `Spring promo wrap-up` (Growth / Spring Promo). Restoring Legacy Site brings back its folder, labels and Rooms. No Tasks sit in the archive. | `SoftwareCoArchive.cs`; Seeder spec SEED-SC-16 to -18 |
| Jobs | The Scheduled view has thirteen Jobs, so Show all appears, and two sections to fix: Dana's `fortnightly` timetable and Theo's unknown `remind:` field. The Jobs cover every preset (Owen's one-off five days after the run date, Ben's month-end on the 31st, Ravi's on the 1st, Marcus every 4 hours). Two are the Human's: a daily plan, and a weekly review the Chief of Staff scheduled. Hattie scheduled Theo's grocery list as his manager. Dana's sweep is paused, and Jobs run in `UTC`, `Europe/London` and `America/New_York`. Four Jobs have Job Rooms (`⏰ <title>`) with past runs. Alan's on-call handover has three. Marcus's error-rate check ends on *Budget spent*, with no post for that run. Dana's Room is archived, so Run now brings it back. The Human's daily plan is answered, so Needs You is unchanged. The `Job` reason on Needs You lives in memory only, so no seed can set it: press Run now on a Human Job to see it. On a pinned `--today` the stored next runs are stale, and Huddle skips each to its next time, so nothing fires on start-up. | `SoftwareCoJobs.cs`, `Writing/JobSeeder.cs`; manifest Jobs table; [Seeder spec SEED-SC-19](../docs/Huddle.Seeder-Specifications.md) |
| Needs you | `Launch crew` ends with an Owen Message that mentions `@You` and has no reply, and `Grandma's 70th` ends with a Hattie Message asking `@You` to choose a venue, so Needs you has two Room rows. Three Tasks wait on the Human's gate (`status: Needs You`, `human_gate: true`): `GROW-0017`, `SUPP-0012` and `HOME-0004`, and two Storefront merges wait on their Action alone (`STOR-0001`, `STOR-0005`). Each names an Action (`GROW-0017`: "Publish the pricing page"; `SUPP-0012`: "Email the apology to the 212 affected customers"; `HOME-0004`: "Approve the £340 quote for the pressure valve"), so an Accept records the approval and the Task stays in Needs You for its assignee to run, as it would for a real one (SEED-INV-16). The Feed holds an open `task-needs-you` ask for each, seeded in `SoftwareCoFeed.cs`: start-up posts one for any waiting Task that lacks it (Feed spec §13.2), which would add items to the seeded Feed. | `SoftwareCoRooms.cs`, `SoftwareCoHome.cs` |
| Feed | 56 items (33 in the core seed, 11 Home and Family, 12 Storefront), the core ones across the last ten hours ([Feed spec](../docs/Huddle.Feed-Specifications.md) §2): five Tasks Owen created (drawn as one grouped card), two Tasks assigned to you (`PLAT-0012`, `GROW-0013`), two Needs You asks for the gated Tasks `GROW-0017` and `SUPP-0012`, the unanswered `Launch crew` Mention, a Helper's gate-on for `SUPP-0008` (the Task is gated and its timeline carries the Helper's reason), the Needs Human Helper paused at its cap and failing, and asks that came and went (a Needs You, a gate refusal, a Room Budget, a Request, an earlier Helper failure) dimmed as resolved. Room and document items fill in the rest; thirteen Notifications wait (three of them Home and Family, two Storefront), so the bell shows 13. Every unresolved Notification is true of the rest of the seed, because Huddle resolves the others at start-up. The Helper's usage (50 calls, 2 skipped) and status (3 failures) are written to `team.db`. Times are minutes before the run (or before 15:00 UTC on a pinned `--today`). Worth knowing's radar holds seven items (Feed spec §6.15): four dated from today to five days on (`Quarterly planning`, `Museum trip consent form due`, `Pricing page review`, `API v2 freeze`) and three heads-ups, across Growth, Platform, Support, Home and Family and the Human's own scope. | `SoftwareCoFeed.cs` (`All`, `Radar`), `SoftwareCoHome.Feed`, `Writing/FeedSeeder.cs`; `SeedFeedTests` |

### Tokens in seed Message text

The data folder is only known when the seeder runs, so a Message's text holds tokens that the
seeder expands as it writes the transcript. It also builds the `References` list from them and from
the Task ids in the text.

| Token | Becomes | Reference stored |
| --- | --- | --- |
| `{{lib:Teams/Platform/API v2/Pagination.md}}` | A link `[Pagination.md](?library=teams/Platform/API%20v2/Pagination.md)`: the file name, linked to its Library address, so the body never prints the machine path and the link survives a copied data folder | `LibraryFile`, key the absolute path (the data folder plus the segments; the app resolves references only by it), label the file name |
| `{{upload:name.png}}` | A code span with the path in the Message's own Room's upload folder | `LibraryFile`, as above |
| `{{room:platform-standup}}` | `[label](/rooms/<id>)`, the label saying the Room's Scope | `Room`, key the Room id |
| `{{team:Growth}}` | `[Growth](/teams/Growth)` | `Team`, key the Team name |

The formats are mirrored from the app's `ReferenceText`, `ReferenceSnapshotter` and
`ChatUploadService`. `tests/Huddle.Tests.Teams/Seeder/SeedRefreshTests.cs` compares them with the app's own
functions and with its snapshotter, so a change in the app turns those tests red.

## The rules

1. **Write only Markdown (`.md`) and JSON (`.json`, `.jsonl`) files by hand.**
   Everything that lives in SQLite (`team.db`) is created through the web UI:
   Agents coming online, chat Rooms and their members, Room names, archiving,
   Model and Effort. Never open `team.db` for writing, and do not read it either.
   Get the IDs you need from the UI and from transcript files, as described
   below.
2. **Never seed into the user's own data folder.** Always run Huddle against a
   fresh, absolute `Team:DataDir` of your own.
3. **Write files while Huddle is stopped**, except where a step says otherwise.
   Huddle watches its folders. A file written while it runs is treated as an
   edit made outside Huddle: Tasks get a log line and a new Updated date, and
   Agents restart.
4. **Do not spend money.** Agents run on the free mock adapter
   (`mock-acp`), never on a paid model.
5. **If the scenario needs another file type**, such as images, `.txt` or `.csv`
   files in the Library, or uploaded avatars, ask the user before adding it.

## Overview

| Phase | Huddle | What you do |
| --- | --- | --- |
| 1. Plan | — | Turn the scenario into a seed manifest |
| 2. Prepare | Stopped | Build, choose folders, write the launch config |
| 3. First start | Running, then stopped | Let Huddle create its database and folders |
| 4. Write files | Stopped | Agents, Skills, Tasks, notes, memory, Views, settings |
| 5. Bring online | Running | Agents connect; check the load |
| 6. Web UI steps | Running | Rooms, empty Teams and Projects, Model and Effort, sender IDs |
| 7. Write chat history | Stopped | Append messages to Room transcripts |
| 8. Verify | Running | Walk the checklist; finish the manifest |

## Phase 1: Plan the scenario

Before writing anything, turn the scenario into a **seed manifest**: a Markdown
file that lists every entity you will create and the facts a tester will assert.
Save it as `<seed-root>/manifest.md`, next to the data folder, not inside it.

The manifest has one table per entity type:

| Table | Columns |
| --- | --- |
| Agents | Name, alias, title, Teams, Skills, one-line personality |
| Teams | Name, members, Projects, has memory? |
| Tasks | ID, Team/Project, title, status, priority, assignee, closed?, due, blocked by, parent, notes |
| Rooms | Name, members, message count, archived? |
| Views | Name, kind, filters, expected Task IDs |
| Library notes | Path, links to, expected backlinks |

Fix every value in advance: names, IDs, dates, timestamps. Deterministic data
lets tests assert exact counts, and you can regenerate the same seed later.

### Cover the cases a tester needs

A seed is "fully testable" when every visible state appears at least once.
Unless the scenario forbids it, include:

| Area | Include |
| --- | --- |
| Agents | One in **two or more Teams**; one in **no Team**; one holding a **Skill**; distinct personalities |
| Teams | One with Projects; one with **no members**; one with **no Projects**; a Project with **no Tasks** |
| Tasks | Each of the eight statuses; at least one **closed**; one **overdue** (due date past, status not finished); one **blocked** by an open Task; one blocked by a **finished** Task (it is not shown as blocked); a **sub-task**; a **Duplicate**; one **unassigned**; one **assigned to the Human**; Tasks at the Team root and inside a Project; tags; a long Markdown description |
| Timelines | `event` entries by the Human and by Agents; a `status:` change; a `moved:` entry; a closed Task with a `closed` entry |
| Views | A List and a Board; a filter by Team, by assignee and by status; one grouped by Project |
| Library | Notes linking with `[[wikilinks]]`; one note with several **backlinks**; one **unresolved** link; a note in an Agent's `work/` folder |
| Memory | Team Memory facts; a Project memory fact; an Agent's personal memory |
| Rooms | A one-to-one Room; a group Room with mentions; an **archived** Room; a Room with a custom name; messages that mention Task IDs |

Negative cases, such as a Task file that fails to load, belong in a
separate seed. Mixing them in makes the "didn't load" lists noisy for every other
test.

## Phase 2: Prepare

### Build and choose the folders

Build the solution once. The build produces the mock adapter.

```powershell
dotnet build Huddle.slnx
Test-Path src\Huddle.MockAdapter\bin\Debug\net11.0\mock-acp.exe
```

```text
True
```

Pick a **seed root** outside the repository, with the data folder inside it:

```text
<seed-root>/
├── manifest.md       your seed manifest (Phase 1)
├── data/             Team:DataDir: Huddle's data folder, empty at first
└── pinned/           optional: a folder to pin in the Library
```

Do not name the data folder `data` if it sits inside the repository, and do not
put the seed root inside `src/`.

### Write the launch configuration

Run Huddle with these settings. Every one of them matters:

| Setting | Why |
| --- | --- |
| `--Team:DataDir=<absolute path>` | Isolates your data. A relative path resolves against the process working directory. |
| `--urls http://localhost:5199` | A port that does not clash with the user's instance on 5100. |
| `--Team:PipeName=huddle-seed` | Instances sharing a pipe name cross-connect their agents. |
| `--Team:DemoAgent:Enabled=false` | Keeps the `echo` and `alpha` demo agents out of Rooms and pickers. Off by default now; keep passing it so the launch does not depend on the default. |
| `--Team:Tasks:WakeEnabled=false` | Stops Task changes from posting wake-up messages. |
| `--Team:Acp:Enabled=true` plus the four `Adapters:0` keys | Runs every Agent on the free mock adapter. Set it explicitly: `appsettings.Development.json` changes the default. |

In Claude Code's desktop app, add an entry to `.claude/launch.json` and start it
with `preview_start`. Remove the entry when you are done, because that file is
committed.

```json
{
  "name": "huddle-seed",
  "runtimeExecutable": "dotnet",
  "runtimeArgs": [
    "run", "--project", "src/Huddle.App", "--",
    "--urls", "http://localhost:5199",
    "--Team:DataDir=C:\\seeds\\website-late\\data",
    "--Team:PipeName=huddle-seed",
    "--Team:DemoAgent:Enabled=false",
    "--Team:Tasks:WakeEnabled=false",
    "--Team:Acp:Enabled=true",
    "--Team:Acp:Adapters:0:Id=mock",
    "--Team:Acp:Adapters:0:Command=E:\\Repos\\Huddle\\src\\Huddle.MockAdapter\\bin\\Debug\\net11.0\\mock-acp.exe",
    "--Team:Acp:Adapters:0:Args:0=--mock",
    "--Team:Acp:Adapters:0:UsesToolNamePrefix=false"
  ],
  "port": 5199
}
```

`Args:0` must be present even though the mock ignores it. Without it Huddle
reports that no adapter is installed. Because `mock` is the only adapter, every
Agent uses it, and the Agent files need no `adapter:` line.

If the scenario names the Human, add `--Team:HumanName=<name>` and use the same
name as `creator` in Task files and as `senderName` in transcripts. The default
is `You`.

## Phase 3: First start on an empty folder

Start Huddle once with the empty data folder. Wait until the Agents page
loads, then stop it.

> [!WARNING]
> Do not write any files before this first start. On a folder without the
> marker `Agents/.layout-migrated`, Huddle runs a one-time layout migration
> that moves every `.md` file it finds under `Teams/`, other than Task files,
> into `Agents/_unsorted/`. Your notes and memory end up in the wrong place.

The first start creates:

| Item | Notes |
| --- | --- |
| `team.db` | The database, with the Human's row |
| `Agents/.layout-migrated` | The marker that stops the migration running again |
| `Agents/Chief of Staff/Chief of Staff.md` | The built-in Agent, always present |
| `Teams/`, `Skills/`, `avatars/`, `logs/` | Empty folders |
| A Room for the Chief of Staff, and `rooms/<id>.jsonl` | Holds its first "greeting". On the mock adapter the greeting is the prompt echoed back; you replace it in Phase 7 |

## Phase 4: Write the files

Stop Huddle first. Write UTF-8 files without a byte-order mark. Either LF or
CRLF line endings work.

### Agents and their personalities

Each Agent is `Agents/<Name>/<Name>.md`. The folder, the file name and
`name:` must be identical.

```markdown
---
name: 'Nova'
title: 'Finance Analyst'
alias: 'nova'
teams: ['Business', 'Household']
skills: ['month-end-close']
specialty: 'VAT, invoicing, cash-flow forecasts'
---
You are Nova, the finance analyst for a two-person design studio.

Voice: precise and calm. You answer in short paragraphs and always give numbers
with their currency. You never guess a figure; you say what you would need to
check.

How you work:
- You own anything to do with invoices, VAT and bank reconciliation.
- When work is agreed, you create a Task for it in the Business team and assign
  it to whoever will do it.
- You record lasting facts about the business as Team Memory, one fact per file.

Boundaries: you do not give legal advice. You hand design questions to Kai.
```

| Rule | Detail |
| --- | --- |
| Required | `name`, `title`, `alias`, all non-blank |
| Name and alias | 1–64 characters; start with a letter or digit; then letters, digits, `_`, `-` and single spaces; no dots |
| Uniqueness | Names are unique, aliases are unique, and no alias may equal another Agent's name. Case is ignored |
| `teams`, `skills`, `watches` | `['A', 'B']`, a block list, or `A, B` all work |
| Extra keys | Any other key, such as `specialty:`, is shown to other Agents as part of this Agent's job description |
| `model:` / `effort:` keys | Have no effect. Model and Effort live in `team.db`; set them in Phase 6 |
| Folder contents | Only the definition file at the top level. Anything else goes in `work/` |
| Chief of Staff | Leave its file alone. Huddle writes a new one at every start if none is marked `_builtin: 'chief-of-staff'` |

**Writing a good personality.** The body is the Agent's private system
prompt; other Agents never see it. Make each Agent recognisably different
so a tester can tell replies apart on a real adapter:

- **Open with identity and role** in one sentence.
- **Give a voice**: sentence length, tone, habits ("always ends with one
  question").
- **Say what it owns** and how it uses Tasks and memory, so tool behaviour is
  predictable.
- **Set boundaries and hand-offs** to named colleagues. This exercises
  mentions in group Rooms.
- Keep it under about 300 words. Put procedures in a Skill instead.

An Agent's `teams:` labels are enough to create its Teams. Huddle creates
`Teams/<label>/` for each one when the Agent loads.

### Skills

A Skill is `Skills/<skill-name>/SKILL.md`, plus any extra `.md` files beside it.

```markdown
---
name: month-end-close
description: The steps Nova follows to close the books at the end of each month.
---
1. Reconcile the bank account against the invoices list.
2. Create a Task for every unmatched payment.
```

`name` is lower-case words joined by `-`, identical to the folder name.
`description` is required and at most 500 characters; keep it under 300. Files
over 64 KB are skipped, and sub-folders are ignored.

### Teams, Projects and Library notes

A Project is any folder directly inside a Team folder. Creating a file inside it
creates the Project.

```text
data/Teams/Business/
├── memory/
│   ├── invoice-day.md              Team Memory
│   └── studio-hours.md
├── Clients.md                      a Team note
└── Website/                        a Project
    ├── memory/
    │   └── launch-date.md          Project memory
    ├── Brief.md
    └── Research/
        └── Competitors.md
```

- **Memory files** hold one fact each. The first non-blank line is the fact,
  and it is the only line Agents see in their index.
- **Wikilinks**: `[[Brief]]`, `[[Research/Competitors]]`, `[[Brief#Goals]]`,
  `[[Brief|the brief]]`. Links resolve within one Library root, by file name,
  case-insensitively. Add one link to a note that does not exist to test the
  unresolved state.
- **Reserved names**: never create `memory` as a Project, or any folder starting
  with `_` or `.` under `Teams/`. Those are not Projects.
- A Team with no members, or a Project with no files, is created in the UI
  (Phase 6), not by making an empty folder.

**Personal memory and working files** go in `Agents/<Name>/work/`, for
example `Agents/Nova/work/memory/prefers-euros.md`, or
`Agents/Nova/work/Cash-flow.md`.

### Tasks

Each Task is `Teams/<Team>/[<Project>/]_tasks/<ID>.md`. Closed Tasks go in the
`_closed/` folder inside `_tasks/`. The folder decides the Team and Project.

```markdown
---
id: BUSI-0001
title: Send the quarterly VAT return
status: In Progress
priority: High
creator: You
assignee: Nova
tags:
  - finance
  - tax
start_date: 2026-09-01
due_date: 2026-09-15
---
Collect the Q3 invoices and send them to the accountant.

## Timeline
- 2026-09-01T09:00:00Z | You | event | created
- 2026-09-01T09:05:00Z | You | event | assignee: — → Nova
- 2026-09-02T10:30:00Z | Nova | event | status: To Do → In Progress
```

| Key | Rule |
| --- | --- |
| `id` | `<PREFIX>-<number>`, 4-digit padded. Unique across **all** Teams, including closed Tasks. A duplicate rejects both files |
| `title` | Required, one line, 1–200 characters |
| `status` | `Backlog`, `To Do`, `In Progress`, `Needs You`, `Done`, `Cancelled`, `Duplicate` or `Rejected` |
| `priority` | `Low`, `Medium`, `High` or `Urgent` |
| `creator` | Required. The Human's name or an Agent's name |
| `assignee` | Optional. An Agent's exact `name`, or the Human's name |
| `origin` | Optional. A Room ID, which links the Task to that Room |
| `parent` | Optional. One Task ID, which makes this a sub-task |
| `blocked_by` | Optional list of Task IDs: `[BUSI-0001, BUSI-0005]` or a block list |
| `duplicate_of` | Required when status is `Duplicate`, and forbidden otherwise |
| `tags` | Optional list. Each 1–40 characters, no `,` or `;` |
| `start_date`, `due_date` | Optional, `yyyy-MM-dd` |

**Choose the ID prefix the app would choose.** Huddle derives a Team's prefix
from its name: the first four letters or digits, upper-cased, skipping leading
digits. `Business` gives `BUSI`, `Household` gives `HOUS`. When you use the
same prefix, the next Task created in the UI continues after your highest
number. Give Teams names whose first four letters differ; two Teams starting
`MARK` get `MARK` and `MARK2` in whatever order they are first used.

**Write the timeline carefully.** It drives the Created, Updated and Closed
dates. Write it in the current format (ADR-0086): the description, a blank line,
then `## Timeline`. The seeder takes the line format from the app's
`TaskFileFormat`, so it cannot drift.

- Each line is `- yyyy-MM-ddTHH:mm:ssZ | Actor | kind | text`, oldest first, in
  UTC, with no fractions of a second. The kind is `event`, `comment` or
  `evidence`; the seeder writes `event` lines only. Lines that do not match are
  ignored.
- **Created** is the first `event`, and **Updated** is the last timeline entry
  of any kind.
- **Closed** is the last `event` whose text is exactly `closed`. Give every
  Task in `_closed/` one.
- Use the app's wording so the timeline looks real: `created`,
  `status: To Do → In Progress`, `priority: Medium → High`,
  `assignee: — → Nova` (`—` means empty), `tags: +finance`,
  `moved: Business → Business/Website`, `closed`, `reopened`,
  `description edited`.
- **A Task in `Needs You` carries the move into it.** Huddle reads an Accept
  as valid only after an entry `status: In Progress → Needs You` (the
  Human gate, ADR-0061), so a gated Task that has only `status: Needs You` in its
  front matter shows an **Accept** button that the app refuses. Write
  `status: To Do → In Progress`, the `human gate on` line and then
  `status: In Progress → Needs You`, by the assignee, in that order
  (Seeder spec SEED-INV-15).

**Set each Task file's modified time to its last timeline entry.** When
Huddle starts, it compares the two. If the file is more than two seconds newer,
it appends `edited outside Huddle` with the current time, and your backdated
Updated date is lost.

```powershell
$task = Get-Item 'C:\seeds\website-late\data\Teams\Business\_tasks\BUSI-0001.md'
$task.LastWriteTimeUtc = [datetime]::Parse('2026-09-02T10:30:00Z').ToUniversalTime()
```

**Derived states** need no field:

| State | How to produce it |
| --- | --- |
| Overdue | `due_date` before today and status not Done, Cancelled, Duplicate or Rejected |
| Blocked | A `blocked_by` Task that exists and is not finished |
| Closed | File in `_tasks/_closed/`. Status can be anything; `Done` is typical |

### Views

Saved Task Views go in `views.json` at the data folder root. `all-tasks` and
`my-tasks` are built in; do not redefine them.

```json
{
  "version": 1,
  "views": [
    {
      "id": "business-urgent",
      "name": "Business urgent",
      "kind": "list",
      "scope": "active",
      "fields": ["status", "priority", "assignee", "due_date", "updated"],
      "filter": {
        "teams": ["Business"],
        "priorities": ["High", "Urgent"],
        "blocked": "unblocked"
      },
      "grouping": ["assignee"],
      "sort": [{ "field": "due_date", "direction": "ascending" }],
      "columns": []
    },
    {
      "id": "business-board",
      "name": "Business board",
      "kind": "kanban",
      "scope": "active",
      "fields": ["priority", "assignee", "due_date"],
      "filter": { "teams": ["Business"] },
      "grouping": ["project"],
      "sort": [],
      "columns": [
        { "label": "Backlog", "states": ["Backlog"] },
        { "label": "To Do", "states": ["To Do"] },
        { "label": "In Progress", "states": ["In Progress"] },
        { "label": "Needs You", "states": ["Needs You"] },
        { "label": "Done", "states": ["Done"] },
        { "label": "Won't do", "states": ["Cancelled", "Duplicate", "Rejected"] }
      ]
    }
  ]
}
```

| Property | Rule |
| --- | --- |
| `id` | Unique, URL-safe; the View opens at `/tasks/<id>` |
| `name` | 1–60 characters, unique |
| `kind` / `scope` | `list` or `kanban` (the old `board` still reads) / `active` or `closed`. A Kanban must be `active` |
| `fields` | From: `id`, `title`, `status`, `priority`, `assignee`, `creator`, `team`, `project`, `parent`, `blocked_by`, `tags`, `start_date`, `due_date`, `created`, `updated`, `closed`, `origin` |
| `filter` | `teams`, `projects` (`[{ "team": "Business", "project": "Website" }]`, with `null` for no Project), `assignees` (names, `@me`, `@unassigned`), `states`, `priorities`, `blocked` (`all`, `blocked`, `unblocked`) |
| `grouping` | Any of `team`, `project`, `assignee`, `state`. A Board cannot group by `state` |
| `sort` | `[{ "field": ..., "direction": "ascending" or "descending" }]`; not `tags` or `blocked_by` |
| `columns` | Boards only: every one of the eight statuses in exactly one column; labels up to 30 characters |

### Other settings files

All of these sit at the data folder root and are optional.

```json
{ "Nova": { "label": "NV", "background": "#2e7d6b" }, "You": { "label": "ME", "background": "#d46002" } }
```

That is `avatars.json`: initials and a colour per name. Pictures need an upload
through the Agent card, so leave them out unless the user agrees.

```json
{ "theme": "huddle", "accentColor": "#e2762d" }
```

That is `appearance.json`.

```json
{ "pinned": [{ "name": "Studio archive", "path": "C:\\seeds\\website-late\\pinned" }], "hidden": [] }
```

That is `library-roots.json`, which pins extra Library folders. It is read only
at startup.

`prompts.json` overrides prompt texts. Leave it out unless the scenario is about
prompts.

## Phase 5: Bring the Agents online

Start Huddle. Open `/agents` and check:

- Every Agent appears, under each of its Teams, marked **Online**.
- There is **no "Files that didn't load"** box. If there is, fix the file it
  names while Huddle runs; it reloads within a second.
- Each Agent has a one-to-one Room in the **Chats** group. Huddle creates it
  when the Agent first connects.

An Agent becomes selectable in chat pickers only after it has connected once.
That is why the mock adapter is needed. With `Team:Acp:Enabled=false`, no
seeded Agent can join a Room.

## Phase 6: Web UI steps

Do these in the browser at `http://localhost:5199`.

### Collect each Agent's sender ID

Transcript lines identify an Agent by an internal sender ID, which lives in
`team.db`. Collect each one from the transcripts instead:

1. Open the Agent's one-to-one Room from **Chats**.
2. Type `ping` in the message box and press Enter. The mock replies in about a
   second.
3. Read the Room ID from the address bar (`/rooms/<roomId>`), then open
   `data/rooms/<roomId>.jsonl`. The reply line's `senderId` is the Agent's
   ID. The Chief of Staff's ID is already on its greeting line.
4. Record every ID in the manifest.

You remove these `ping` lines in Phase 7.

### Create the Rooms

| Goal | Steps |
| --- | --- |
| Group Room | Select **New chat**, tick two or more Agents, select **Start chat**. It is named after its members, for example "Nova, Kai" |
| One-to-one Room | Already exists. Selecting a single Agent in **New chat** reopens it |
| Add an Agent | In the Room, select **Add agent** at the top right and choose one |
| Custom name | Select the pencil beside the Room name, type the name, press Enter |
| Archive | Hover the Room in **Chats**, open its `⋯` **Room actions** menu, select **Archive** |

Record each Room's ID from the address bar.

> [!CAUTION]
> Do not type messages that mention an Agent (`@nova`) in the web UI. The
> mock replies to every mention, and its reply is the full prompt echoed back.
> In a Room with several Agents, echoed mentions can set off a chain of
> replies until the Room's budget pauses them. Write conversations in Phase 7
> instead.

### Create empty Teams and Projects

| Goal | Steps |
| --- | --- |
| Team with no members | Create the folder `<data>\Teams\<name>` and reload the page |
| Project with no files | Open `⋯` on the Team row in the sidebar, select **New project**, type the name, select **Create** |

### Set Model and Effort (only if the scenario needs them)

Open **Agents**, select **Edit** on the card, choose **Model** and
**Effort**, and select **Save**. The list shows the mock adapter's models, which
may not exist on the adapter the tests later use. Skip this step unless the
scenario is about models.

### Add memberships the files did not set

Normally `teams:` in the Agent files covers membership. To exercise the UI
path instead, open the Team page, **Agents** tab, **Add member**.

## Phase 7: Write the chat history

Stop Huddle. Each Room's transcript is `data/rooms/<roomId>.jsonl`: one JSON
object per line, displayed in file order.

```json
{"id":"7eb91183b33f4ea19b57ada1f2bc6f77","timestamp":"2026-09-29T18:53:00.0000000+00:00","senderId":"01a0ee81131673b6b1fc132454e7bc86","senderName":"Nova","text":"@kai I'll finish BUSI-0001 first; it blocks your landing page."}
```

| Field | Rule |
| --- | --- |
| `id` | Unique 32-character hex string, for example a GUID without dashes |
| `timestamp` | ISO 8601 with offset. Keep lines in ascending time order |
| `senderId` | `human` for the Human; otherwise the ID collected in Phase 6 |
| `senderName` | The Human's name (`You` by default), or the Agent's current `name` |
| `text` | Markdown. Task IDs such as `BUSI-0002` become links; `@alias` shows as a mention |

Then:

1. **Clean up.** Delete the `ping` and mock-reply lines from the one-to-one
   Rooms. Replace the `text` of the Chief of Staff's greeting line with a
   realistic greeting, or delete the line.
2. **Append the conversations** for each Room from the manifest. A Room with no
   messages yet has no file; create `<roomId>.jsonl`.
3. **End every file with a newline.** Huddle appends without adding one, so a
   missing final newline corrupts the next real message.
4. Only use sender IDs of the Room's members.
5. To link a Task to a conversation, set the Task's `origin:` to that Room's ID
   and reset the file's modified time as in Phase 4.

Seeded messages are history only. Loading them never makes an Agent reply.

## Phase 8: Verify

Start Huddle and walk this checklist. Record the results in the manifest.

| Check | Where | Expect |
| --- | --- | --- |
| Agents load | `/agents` | Every Agent, correct Teams; no "Files that didn't load" |
| Teams and Projects | Sidebar **Teams** | Every Team and Project; empty Teams show **No members** |
| Tasks load | `/tasks/all-tasks` | Every open Task; no "Tasks that didn't load" |
| No outside edits | Each Task's **timeline** | No `edited outside Huddle` line you did not write |
| Board states | A Team page, **Tasks** tab | Correct columns and lanes; overdue icon; blocked Tasks |
| Closed Tasks | A View with scope Closed | Every Task from `_closed/` |
| Views | Sidebar **Tasks** | Every View from `views.json`; each shows its expected Task IDs |
| Library | Team page, **Files** tab | Notes present; wikilinks resolve; **Backlinks** listed; unresolved link offers creation |
| Skills | `/settings/skills` | Each Skill listed; no **Problems** |
| Rooms | Each Room | Messages in order, from the right senders; Task IDs are links |
| Server log | Console or `data/logs/` | No errors or warnings about your files |

Finally, stop Huddle and remove your entry from `.claude/launch.json`. The seed
is the whole `<seed-root>` folder: copy it to reuse the scenario, and point
`Team:DataDir` at a copy for each test run so tests never change the original.

## Troubleshooting

| Symptom | Cause | Fix |
| --- | --- | --- |
| Notes appear in `Agents/_unsorted/` | Files were written before the first start | Move them back to `Teams/`; the marker now exists |
| A Task shows `edited outside Huddle` | The file's modified time is later than its last log entry | Reset the time in the file and remove the line |
| A Task is missing | It is under **Tasks that didn't load** | Read the reason: duplicate ID, bad status, `duplicate_of` rules |
| An Agent is missing or Offline | Bad frontmatter, or `Acp:Enabled` is off | Check "Files that didn't load" and the launch settings |
| "No ACP adapter is installed" | `Adapters:0:Args:0` is missing | Add `--Team:Acp:Adapters:0:Args:0=--mock` |
| An Agent is not in **New chat** | It has never connected | Start with the mock adapter and wait for Online |
| `echo` and `alpha` appear | Demo agents are on | Add `--Team:DemoAgent:Enabled=false` |
| Replies are long prompt text | That is the mock adapter | Replace them in Phase 7 |
| A seeded message does not show | Invalid JSON on that line, or no final newline on the line before | Fix the line; bad lines are skipped with a warning in the log |
| First UI-created Task gets `-0001` | Your files use a different prefix from the one the app derives | Use the Team's derived prefix |
