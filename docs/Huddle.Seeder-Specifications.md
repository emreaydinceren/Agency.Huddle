# Huddle.Seeder — Specification

**Date:** 2026-10-30 · **Status:** §1–§8 describe the seeder as built on `main` at `f092ecd0`;
§9 (the Home and Family Team) was built the same day · **Owner:** chat · **Code:** `src/Huddle.Seeder` (`huddle-seed`)
· **Tests:** `tests/Huddle.Tests.Domain/Seeder/`

This page says what `huddle-seed` builds and what every seed it builds must guarantee. It is
written for whoever changes the seeder next, whether a person or an agent. Change the
requirement here first, then the test that pins it, then the code.

This page covers what the seeder produces and why. It does not cover how to seed a data folder by
hand, or the on-disk formats of Agents, Tasks, Views and transcripts. Those are in
[DataSeeding.md](../agents/DataSeeding.md), which also lists, feature by feature, what
`software-co` holds.

> [!IMPORTANT]
> The seeder is C#. [agents/CSharpPrinciples.md](../agents/CSharpPrinciples.md) applies to every
> file in it, and `dotnet build Huddle.slnx` must stay green.

---

## 1. Changing the seeder

Every requirement on this page has an id (`SEED-…`) and names the test that pins it. A change
goes through four steps, in this order:

1. **Edit the requirement row here.** Add a row, change its wording, or mark it *Removed*,
   with the reason in the [change log](#11-change-log).
2. **Change or add the test** named in *Pinned by*, and watch it fail.
3. **Change the scenario or writer code** until it passes.
4. **Update [DataSeeding.md](../agents/DataSeeding.md)** if what a tester finds in the seed
   changed, such as its feature table or the manifest.

A row whose *Pinned by* is `—` has no test yet. Treat it as a gap to close, not as permission
to drift.

**Links run both ways.** The spec names its tests and files, and the code names the spec:

- Every seeder type's `<summary>` ends with `Seeder spec §N` and the requirement ids it serves,
  for example `Seeder spec §4 (SEED-SAFE-1 to -5).` on `SeedRootGuard`.
- Every test that pins a requirement starts its `<summary>` with the ids, for example
  `SEED-SC-9: Six root Rooms…`.

When you add or move a requirement, update both ends in the same commit. To find a
requirement's code, search for its id with `rg "SEED-SC-9" src tests`.

> [!TIP]
> This page changes often, so it carries its own map. Before you open the seeder's code, read
> [Appendix A](#appendix-a-where-to-change-what). It names the file for each kind of edit, the
> tests that edit trips, and the traps already hit. Keep it current: an edit that taught you
> something about the code adds a line there in the same commit.

## 2. Goal and non-goals

**Goal.** One command turns an empty folder into a complete, realistic Huddle data folder.
"Overdue", "due soon" and "five minutes ago" stay true whatever day it runs. It costs nothing
to run and nothing to browse.

**Non-goals.**

- **It does not start Huddle.** It writes files and calls Huddle's own data API in-process.
- **It does not define file formats.** It reuses the app's writers wherever it can, and the
  tests compare every format it has to copy with the app's own reader.
- **A scenario is not a fixture for unit tests.** Tests read a seed back through the app's
  loaders. They do not assert on prose.
- **It does not seed real people or real data** (see [SEED-INV-12](#6-invariants-every-scenario-holds)).

## 3. Command line

```powershell
dotnet run --project src\Huddle.Seeder -- --scenario software-co --today 2026-10-30
```

| Id | Requirement | Pinned by |
| --- | --- | --- |
| SEED-CLI-1 | Options are `--scenario <name>` (case-insensitive; default `school-feed`), `--root <folder>` (default `<system drive>\seeds\huddle\<scenario>`) and `--today yyyy-MM-dd` (default: today's UTC date). | `SeedCliTests.Parse_NoArguments_UsesDefaults`, `Parse_AllOptions_AreApplied` |
| SEED-CLI-2 | Exit codes: `0` success or help, `1` refused or failed run, `2` bad arguments: an unknown option, an unknown scenario, a missing value, or a malformed date. | `Parse_BadInput_ReturnsExitCodeTwo`, `Run_RefusedRoot_ExitsOneAndLeavesTheFolderAlone` |
| SEED-CLI-3 | `-h`, `--help` and `/?` print usage. Usage says the root is wiped and lists every scenario with its one-line description. | `Parse_Help_ExitsZeroAndMentionsTheWipe` |
| SEED-CLI-4 | A successful run prints the counts it seeded, the path of `manifest.md`, and a launch command that runs Huddle on the mock adapter. | `Run_FreshRoot_SeedsAndPrintsTheLaunchCommand` |

## 4. Safety of the seed root

The seeder deletes its root before writing. These rules make sure that root can never be
something that matters.

| Id | Requirement | Pinned by |
| --- | --- | --- |
| SEED-SAFE-1 | The root is wiped only when it is absent, empty, or holds the `.huddle-seed` marker the seeder writes. | `SeedRootGuardTests.Check_AbsentFolder_IsAllowed`, `Check_EmptyFolder_IsAllowed`, `Check_NonEmptyFolderWithMarker_IsAllowed`, `Check_NonEmptyFolderWithoutMarker_IsRefused` |
| SEED-SAFE-2 | A drive root and a folder one level below it are always refused. | `Check_DriveRoot_IsRefused`, `Check_OneLevelBelowDriveRoot_IsRefused` |
| SEED-SAFE-3 | A root inside a protected tree (the repository, the user profile), or one that contains a protected folder, is refused. | `Check_InsideProtectedTree_IsRefused`, `Check_ContainingProtectedFolder_IsRefused`, `Check_InsideProtectedAncestorOnlyFolder_IsAllowed` |
| SEED-SAFE-4 | A link inside a marked root is refused rather than followed. | `Check_LinkInsideMarkedRoot_IsRefused` |
| SEED-SAFE-5 | A refused root is left untouched, and the run exits `1`. | `Wipe_UnmarkedNonEmptyRoot_ThrowsAndKeepsTheFiles`, `SeedCliTests.Run_RefusedRoot_ExitsOneAndLeavesTheFolderAlone` |
| SEED-SAFE-6 | A rerun starts from a clean slate, `team.db` included. | `SeedRoundTripTests.Rerun_StartsFromACleanSlate` |

## 5. What a run writes

`SeedRunner.RunAsync` takes these steps in order. The order matters: Tasks need Room ids from
the database, and Feed items need both.

| Step | Writes | Notes |
| --- | --- | --- |
| 1. Wipe and mark | `<root>/.huddle-seed`, `<root>/data/` | [§4](#4-safety-of-the-seed-root) |
| 2. Layout marker | `data/Agents/.layout-migrated` | Without it, Huddle's one-time migration moves every non-Task note under `Teams/` into `Agents/_unsorted/` |
| 3. Database | `team.db`, `profile.json`, Room transcripts; then each Job's `job_state` row, and for a Job that has run its Job Room, `room_jobs` row and transcript | Through `SqliteTeamDirectory` and `FileChatStore`, never through raw SQL; Jobs through `JobSeeder` and the app's `JobStateStore` and `JobRoomStore` |
| 4. Feed | Feed items, Helper usage and status in `team.db` | `FeedSeeder` |
| 5. Folders | `Teams/<Team>/<Project>/`, `Archive/<Team>/…` | Projects with no Tasks still get their folder. An archived Team's `_team.md` needs the Room ids from step 3 |
| 6. Agents, Skills and schedules | `Agents/<Name>/<Name>.md`, `Skills/<name>/SKILL.md`, `Agents/<Name>/schedule.md`, `Human/schedule.md` | `AgentFileWriter`; each `schedule.md` through the app's `JobDocument` (`JobSeeder.WriteFiles`) |
| 7. Tasks | Task files, with their modified time set to the last timeline entry | Otherwise Huddle logs them as "edited outside Huddle" |
| 8. Notes and binaries | Library notes, memory, images, chat uploads, Task uploads | |
| 9. Sprints, history, settings | `sprints.md`, `doc-history/`, `views.json`, `avatars.json` | `sprints.md` only when a scenario has Sprints |
| 10. Manifest | `<root>/manifest.md` | Every entity with its ids and paths |

### The plan a scenario returns

A scenario is an `IScenario` (`Name`, `Description`, `Build(DateOnly today)`) listed in
`ScenarioCatalog.All`. `Build` returns a `SeedPlan`. Each property maps to one model record:

| `SeedPlan` property | Record | Becomes |
| --- | --- | --- |
| `Agents` | `SeedAgent(Name, Title, Specialty, Teams, Skills, Personality) { Gender, AvatarFile, Role? }` | An Agent file, an Agent user in `team.db`, and an avatar copied from the bundled Avatar Library ([§6.1](#61-avatars)). The alias is the lower-cased name |
| `Skills` | `SeedSkill(Name, Description, Body)` | A Skill folder |
| `Teams` | `SeedTeam(Name, Projects) { TeamType?, Manager?, Owns?, ArchivedProjects }` | Team and Project folders, a `_team.md` holding the Team's avatar colour ([§6.1](#61-avatars)), and for a typed Team its manager and `Process.md` (SEED-HOME-8). Team membership lives on the Agents; `Role` writes a persona's `_role`. Each of `ArchivedProjects` is a folder at `Archive/<Team>/<Project>/` (SEED-SC-17) |
| `ArchivedTeams` | `SeedArchivedTeam(Name, Projects, Members)` | A Team as `ArchiveService` leaves it (SEED-SC-16): `Archive/<Team>/` with its Projects, and a `_team.md` with `archivedMembers` and `archivedRooms` (the ids of every Room scoped to it) and no manager. Its colour follows the live Teams'. No Agent lists it in `Teams` |
| `Tasks` | `SeedTask` | A Task file under `Teams/<Team>[/<Project>][/_closed]/` |
| `Files` | `SeedFile(RelativePath, Content)` | Library notes and memory facts |
| `Rooms` | `SeedRoom(Key, Name, Members, Archived, Messages, Team, IsTeamRoom, WithReferences, Project)` | A Room in `team.db`, plus its transcript. `Project` needs `Team` |
| `BinaryFiles`, `Uploads`, `TaskUploads` | `SeedBinaryFile`, `SeedUpload`, `SeedTaskUpload` | Images and files in the Library, in chat upload folders, and in `Uploads/Tasks/<ID>/` |
| `DocHistory` | `SeedDocEdit` | `doc-history/…jsonl` entries |
| `Sprints` | `SeedSprint(Number, Name)` | `sprints.md`. The highest number is `@current` |
| `Feed` | `SeedFeedItem` | Feed items and Notifications |
| `Jobs` | `SeedJob(Id, Owner, Title, When, Instruction) { TimeZone?, By?, Paused, Runs, LastOutcome, RoomArchived }`, each run a `SeedJobRun(DaysAgo, Time, Replies)` | A section of the owner's `schedule.md` (`Owner` null is the Human), a `job_state` row, and once it has run a Job Room holding Huddle's post for each run and then the replies. A last run whose outcome is not `Delivered` posts nothing |
| `JobProblems` | `SeedJobProblem(Owner, Raw)` | A `schedule.md` section Huddle cannot read, written after the owner's Jobs as it stands |
| `ViewsJson` | raw JSON | `views.json` |
| `HumanAvatar` | the app's `Avatar` | The Human's entry in `avatars.json`. The Agents' entries come from `Agents` |

Message text can hold `{{lib:…}}`, `{{upload:…}}`, `{{room:…}}` and `{{team:…}}` tokens. The
seeder expands them and builds each Message's `References`. The token table is in
[DataSeeding.md](../agents/DataSeeding.md#tokens-in-seed-message-text).

## 6. Invariants every scenario holds

These hold for **every** scenario, including new ones. A new scenario gets a
`<Name>ScenarioTests` class with a test for each row the scenario can break, and a run of the
round-trip tests in [§7](#7-round-trip-the-seed-loads-in-the-real-app).

| Id | Requirement | Pinned by (in `software-co`) |
| --- | --- | --- |
| SEED-INV-1 | **Dates are offsets from the run date.** Days come from `--today`; Feed minutes count back from the run time, or from 15:00 UTC when `--today` is pinned. No scenario holds a literal calendar date in data the app compares with today. | — |
| SEED-INV-2 | **Overdue means at least two days late**, so a time-zone shift never turns it into "due today". | `Plan_OverdueTasksAreAtLeastTwoDaysLate` |
| SEED-INV-3 | **Task ids are unique**, use a 4-digit number, and carry the prefix the app derives from the Team name: its first four letters or digits, upper-cased. | `Plan_TaskIdsAreUniqueAndUseTheDerivedPrefix` |
| SEED-INV-4 | **Closed means finished.** A Task is in `_closed` exactly when its status is finished. The one exception is a Request that is Done but not yet confirmed, which stays open. | `Plan_ClosedMeansFinished` |
| SEED-INV-5 | **Timelines run forward and end in the past.** `LastTouchedDaysAgo` is at least 1. | `Plan_TimelinesRunForwardAndEndInThePast` |
| SEED-INV-6 | **References resolve.** Parents, `BlockedBy`, `DuplicateOf`, origin Rooms, Task ids in Messages, and attachment paths all exist in the plan. | `Plan_ReferencesResolve`, `Plan_RoomTranscriptsAreConsistent` |
| SEED-INV-7 | **Agent names and aliases are unique**, and none is `Chief of Staff`, `chief` or `cos`, or the seeded Chief of Staff's own name (SEED-CHIEF-1). | `Plan_AgentNamesAndAliasesAreUnique` (the built-in name: —) |
| SEED-INV-8 | **Transcripts are consistent.** Only the Human or a member sends, and Messages run forward in time. The one other sender is Huddle itself, and only in a Job Room (ADR-0065). | `Plan_RoomTranscriptsAreConsistent`, `Plan_JobRunsAreConsistent` |
| SEED-INV-9 | **No token survives** into a written transcript. | `SeedRefreshTests.Tokens_NeverSurviveIntoATranscript_AndNamedRoomsCiteDocuments` |
| SEED-INV-10 | **Agents run on the mock adapter.** The printed launch command names `mock-acp`, so browsing a seed costs nothing. | `SeedCliTests.Run_FreshRoot_SeedsAndPrintsTheLaunchCommand` |
| SEED-INV-11 | **The app owns the formats.** Wherever a writer copies an app format (references, uploads, attachments, Sprints, Requests, doc history), a test compares it with the app's own function or reader. | The `SeedRefreshTests` class |
| SEED-INV-12 | **Nothing is real.** People, addresses, phone numbers and accounts are invented. Phone numbers come from ranges reserved for fiction (UK `01632 960000`–`960999`, US `555-0100`–`555-0199`). No government, bank or card number appears, real or fake-looking. | — |
| SEED-INV-13 | **Every Notification that waits is true** of the rest of the seed, and every ask the seed makes true has its Notification. Huddle resolves the false ones at start-up, so a false one silently disappears; it also posts a `task-needs-you` for each Task waiting on the Human that lacks one (Feed spec §13.2), so a missing one adds an item to the seeded Feed. | `SeedFeedTests.WaitingTaskNotifications_HoldAgainstTheSeededTasks`, `EveryTaskWaitingOnTheHuman_HasAnOpenNeedsYouItem`, `HelperState_MatchesItsWaitingFeedItems` |
| SEED-INV-14 | **Sprint names hold no dates**, because the run date moves and a name like "Week of 26 Oct" would be wrong on every other run. | — |
| SEED-INV-15 | **A gated Task that waits in Needs You can be accepted.** Huddle counts an Accept only after the latest logged move into or out of Needs You (ADR-0061), so every seeded Task with `Status = "Needs You"` and a gate carries `status: In Progress → Needs You` by its assignee, after the `human gate on` entry. The rule holds for every scenario in the catalog. | `SeedGatedAcceptTests.EverySeededGatedNeedsYouTask_Accepts` |
| SEED-INV-16 | **A seeded Task that leaves the Team names its Action.** `GROW-0017` (publishes the pricing page) and `SUPP-0012` (emails 212 customers) set an Action, logged as `action set: <text>` before the move into Needs You, so Accept does not move them to Done: it approves, and they stay in Needs You with a valid acceptance for the assignee to act on. | `SeedGatedAcceptTests.SeededTasksThatLeaveTheTeam_NameTheirAction_AndStayInNeedsYouAfterAccept` |

### 6.1 Avatars

Added 2026-10-30. Every Agent has a face, and every Team has its own colour, so a seed never opens
on a page of identical monograms.

| Id | Requirement | Pinned by `SeedAvatarTests.` |
| --- | --- | --- |
| SEED-AV-1 | **Every Agent has a picture from the bundled Avatar Library** (`src/Huddle.App/AvatarLibrary`, read through the app's `AvatarLibraryLoader`). The scenario names the file in `SeedAgent.AvatarFile`, choosing one whose gender matches the Agent's and that no other Agent in the scenario uses. | `Plan_EveryAgentNamesALibraryPicture` |
| SEED-AV-2 | **The picture's gender matches the name.** `SeedAgent.Gender` (`Man` or `Woman`) is the scenario's reading of the name, and the picture's `gender_presentation` in `master.json` must equal it. A mismatch fails the run, not just the test. | `Plan_EveryPictureMatchesItsAgentsGender` |
| SEED-AV-3 | **No two Agents in a scenario share a picture.** | `Plan_NoTwoAgentsSharePicture` |
| SEED-AV-4 | **The pick is a copy.** The seeder copies the bytes into `avatars/` under a stable name derived from the Agent and the picture's bytes (the same file on every run while the picture is unchanged, a new name when the library redraws it, because the app caches `/agent-avatars` as immutable) and writes the `avatars.json` entry through the app's `AvatarStore`, as the picker's Save does. Each Agent's background is a different colour of the app's `AvatarPalette`, chosen by the same `AvatarWriter.Spread` as the Team colours (SEED-AV-5): the named colour families first, in the same order, then the computed spread. | `SeedRoundTripTests.Avatars_EveryAgentsImageIsTheLibraryPicture`, `SeedRefreshTests.Avatars_ImageEntryResolvesToAFileOnDisk` |
| SEED-AV-5 | **Every Team has its own avatar colour.** Each Team gets a `_team.md` composed by the app's `TeamFile`, with an `avatarBackground` taken from `AvatarPalette`. No two Teams in a scenario share a colour, and Team colours are **spread so no two look alike**: the seeder hands out one palette colour per colour family first (`AvatarWriter.Families`: crimson, dodger blue, lime green, purple, olive gold and slate, no two closer than ΔE 50), and only past those the colour farthest from every chosen one in CIE L*a*b*. In `software-co` no two Teams are closer than ΔE 49, so neighbouring shortcuts never read as the same colour: the six families are 50 apart, and the seventh Team (Storefront, 2026-11-20) takes the palette's farthest remaining colour, ΔE 49.3 from its nearest. A Team with no `SeedTeam.TeamType` is type `blank`, has no manager and is `onboarded: true`, so nothing in the app reacts to it. A typed Team follows SEED-HOME-8. | `SeedRoundTripTests.Teams_EachHasItsOwnAvatarColour`, `SeedAvatarTests.Spread_KeepsTeamColoursApartAsTheEyeSeesThem`, `SeedAvatarTests.Families_AreAllPaletteColours` |
| SEED-AV-7 | **Every Project has its own avatar colour within its Team.** Each Project folder gets a `_project.md` composed by the app's `ProjectFile`, holding an `avatarBackground` and no label, so it still draws its initials. The colours come from `AvatarWriter.Spread`, counted per Team, so no two Projects of a Team share one and a Project added to one Team never repaints another's. Archived Projects of a live Team take the colours after its live ones. | `SeedRoundTripTests.Projects_EachHasItsOwnAvatarColourWithinItsTeam` |
| SEED-AV-6 | **The Human keeps a label avatar** (`ME` on `#d46002` unless the scenario sets `HumanAvatar`). | `SeedRoundTripTests.Avatars_EveryAgentsImageIsTheLibraryPicture` |

## 7. Round trip: the seed loads in the real app

These tests build a seed into a temporary root and load it back through Huddle's own loaders.
They are what turns the seeder red when the app changes underneath it.

| Id | Requirement | Pinned by `SeedRoundTripTests.` |
| --- | --- | --- |
| SEED-RT-1 | Every Agent loads without a rejection. | `Agents_AllLoadWithoutRejections` |
| SEED-CHIEF-1 | **The built-in Chief of Staff is seeded under a personal name with a library picture** (`SeedPlan.ChiefOfStaff`, default Evelyn / `evelyn`, `pixel-avatar_dark_f_14.png`, in every scenario). Its file is the app's `BuiltinAgent.DefaultText` with only `name` and `alias` replaced, so `BuiltinAgentSeeder` finds the marker, adopts it and counts it as the shipped version (the version hash ignores those two lines): no second Chief, no "update available" notice. It is stored on `opus` at `medium`, as the app's own seeding does, and its picture follows SEED-AV-1 to SEED-AV-4. Added 2026-11-29. | `ChiefOfStaff_IsAdoptedAsTheCurrentBuiltin` |
| SEED-RT-2 | Every Task loads and keeps its backdated Created and Updated dates. | `Tasks_AllLoadAndKeepTheirBackdatedDates` |
| SEED-RT-3 | A Task's `origin` points at its seeded Room. | `Tasks_OriginPointsAtTheSeededRoom` |
| SEED-RT-4 | Every Skill and every View loads without an issue. | `Skills_LoadWithoutIssues`, `Views_AllLoadWithoutErrors` |
| SEED-RT-5 | `team.db` holds every user and Room. Transcripts read back in order, from members only. | `Database_HoldsUsersAndRooms`, `Transcripts_ReadBackInOrderFromTheRoomMembers` |
| SEED-RT-6 | The layout marker is written, and notes stay under `Teams/`. | `Layout_MarkerIsWrittenAndNotesStayUnderTeams` |
| SEED-RT-7 | The manifest lists every seeded entity. | `Manifest_ListsTheSeededEntities` |
| SEED-RT-8 | **Jobs load as Huddle keeps them.** The app's `JobStore` reads every seeded Job as planned and lists each unreadable section as a problem. Each Job's `job_state` row holds the scheduler's own timetable key (`JobScheduler.KeyOf`), the next run worked out from the seed time, and, if it has run, its last run and outcome. A Job that has run has its own Room, named and peopled as `JobRunner` makes one and linked in `room_jobs`, holding Huddle's posts in `JobRunner.TextOf`'s words; it is never returned as the Agent's one-to-one. Added 2026-11-12. | `SeedJobsTests.Jobs_LoadThroughTheAppsJobStore`, `JobState_IsWhatTheSchedulerWouldHaveStored`, `JobRooms_HoldHuddlesPostsAndAreNotOneToOnes` |

> [!NOTE]
> The round-trip tests build `software-co` today. Making them run against every scenario in
> `ScenarioCatalog.All` is decision [D-3](#10-decisions).

## 8. Scenarios built today

| Name | Default | What it is for |
| --- | --- | --- |
| `school-feed` | Yes | **The demo.** Only the two Teams the school-feed brief tells its stories with, Home and Family (§9) and Storefront (§9A), so the sidebar, the Feed and every screenshot show nothing else. Default since 2026-11-27. |
| `software-co` | No | **Feature coverage.** A small software company that exercises every seeded feature, so a manual tester finds each one with realistic content. The tests seed it (`SeededFolder.CreateAsync`). |
| `uat` | No | **Manual-test cast.** Agents Ada and Bo on the mock adapter, each with an empty one-to-one Room. Used by the manual-test lane `P-LAUNCH-UAT`. |

### `school-feed`

It reuses the two Teams' parts of `software-co` as they are (`SoftwareCoHome`, `SoftwareCoHomeNotes`,
`SoftwareCoStorefront`, `SoftwareCoStorefrontNotes`), so a change to either Team shows in both scenarios.

| Id | Requirement | Pinned by `SchoolFeedScenarioTests.` |
| --- | --- | --- |
| SEED-SF-1 | It is the default and the first scenario help lists; `software-co` stays reachable by name. `run.ps1 -Seed` builds it into `<system drive>\seeds\huddle\school-feed`, and `-Scenario software-co` picks the other. | `Catalog_DefaultsToSchoolFeed`, `SeedCliTests.Parse_NoArguments_UsesDefaults` |
| SEED-SF-2 | The live Teams are exactly Home and Family and Storefront, nothing is archived, and the twelve Agents, every Task, Room and radar item belong to one of them. | `Plan_HoldsOnlyTheTwoTeams` |
| SEED-SF-3 | Every name it uses, as a Room Member or sender, a Feed actor, a radar Agent or a Job owner, is one of its Agents or the Human. Its Jobs are the household's four from SEED-SC-19; its radar is the five Home and Family and Storefront items of `software-co`'s: two of Home and Family's three in the Kids and School Project, and Storefront's two in its own Projects (SEED-DEV-10); its Views are the two Teams' Views plus `My open work` and `Waiting on you`. | `Plan_NamesOnlyItsOwnCast` |
| SEED-SF-4 | No Feed item is about the Needs Human Helper, so the seeder leaves the Helper with no usage and no status; only a plan whose Feed names it gets the failing day `software-co` describes. | `Seed_LeavesTheHelperClean` |

### `software-co`

| Id | Requirement | Pinned by `SoftwareCoScenarioTests.` |
| --- | --- | --- |
| SEED-SC-1 | Exactly five Teams with two or more Projects (Platform: API v2 and Observability; Growth: Onboarding Revamp, Pricing Page and Lifecycle Emails; Support: Help Center and Incident Tooling; Home and Family: five Projects, §9; Storefront: Checkout and Accessibility, §9A), and exactly three Agents span two or more of them. | `Plan_HasFourWorkingTeamsAndSharedAgents` |
| SEED-SC-2 | Two edge Teams: Sandbox (nobody in it) and Records (people, no Projects). Records was named Archive until 2026-11-12, when the app's special "Archive" Team folder was retired. | `Plan_HasTheEdgeTeams` |
| SEED-SC-3 | Twenty-one Agents: Grace, Marcus, Lena, Owen, Sofia, Dana, Alan, Maya and Ben, then Hattie, Theo, Ravi, Iris, Nia and Rosa (§9.4), then Priya, Jonas, Kenji, Amara, Rhys and Noor (§9A). Alan holds the `incident-postmortem` Skill. | `Plan_HasTheAgreedCast` |
| SEED-SC-4 | Every one of the eight Task statuses, and the derived states: overdue, blocked, a blocker that is already finished, a sub-task, a Duplicate, unassigned, assigned to the Human, at the Team root and in a Project, tagged, and a description over 600 characters. | `Plan_CoversEveryTaskStatus`, `Plan_CoversTheDerivedTaskStates` |
| SEED-SC-5 | One Project with no Tasks. | `Plan_HasAProjectWithNoTasks` |
| SEED-SC-6 | Three kinds of memory: Team, Project and Agent work memory. | `Plan_HasThreeKindsOfMemory` |
| SEED-SC-7 | Library backlinks, every wikilink form, and exactly one unresolved link (`[[Legal-Checklist]]`). | `Plan_LibraryHasBacklinksAndOneUnresolvedLink`, `SeedRefreshTests.Library_OffersOutlineHeadings_AndEveryWikilinkForm` |
| SEED-SC-8 | Tags in every form the Tags panel reads, including nested tags shared across Teams. | `Plan_TaggedNotes_HaveTheExpectedTags`, `Plan_Library_HasNestedSharedTagsAcrossTeams` |
| SEED-SC-9 | Six root Rooms (two one-to-one, three groups, one archived, one custom-named) and twenty Team-scoped Rooms (five live Team Rooms and the archived Team's, twelve Team chats, two Team one-to-ones; four of them archived, SEED-SC-18). Each transcript has 5 to 17 Messages. | `Plan_HasTheAgreedRooms` |
| SEED-SC-10 | Views cover list, Kanban and closed scope. | `Plan_ViewsCoverListKanbanAndClosed` |
| SEED-SC-11 | Team Rooms, Message References, uploads, Task attachments, doc history, Sprints, Requests, avatars, Needs You and the Feed, as listed in [DataSeeding.md](../agents/DataSeeding.md#what-the-software-co-seed-contains-for-the-newer-features). | The `SeedRefreshTests` and `SeedFeedTests` classes |
| SEED-SC-12 | The description names the features it covers. | `Description_NamesTheCoveredFeatures` |
| SEED-SC-13 | **At least four documents** sit directly in every live Team root and every live Project folder, Sandbox excepted (it stays empty on purpose). A document is a `.md` or `.txt` Library note: not memory, not an image, not an upload, and not a note in a subfolder. Added 2026-10-30. | `Plan_EveryTeamAndProjectHasFourDocuments` |
| SEED-SC-14 | **Memory is plentiful.** Every live Team with members has at least three Team memory facts, every live Project at least one Project memory fact, and every Agent at least two facts in `Agents/<Name>/work/memory/`. Each fact is one line. Added 2026-10-30. | `Plan_MemoryCoversEveryTeamProjectAndAgent` |
| SEED-SC-15 | Documents added since 2026-10-30 never use a pinned tag (`support/incident`, `growth/research`) and link only to notes that exist, so the Tags panel counts (SEED-SC-8) and the single unresolved link (SEED-SC-7) stay as pinned. Other tags, such as `home/…`, are welcome. | `Plan_LibraryHasBacklinksAndOneUnresolvedLink`, `Plan_Library_HasNestedSharedTagsAcrossTeams` |
| SEED-SC-16 | **An archived Team**, Legacy Site, as `ArchiveService` leaves one: `Archive/Legacy Site/` holds two notes and a memory fact at its root, and its Projects Checkout v1 (two notes, a memory fact) and Old Marketing Site (two notes); `_team.md` records the roster in ordinal order (Lena, Owen, Sofia), as the app writes it, and the ids of its two Rooms; no Agent carries its label; it is not a live Team; both its Rooms, its Team Room included, are archived. The app's own `ArchiveService` lists it and restores it: the folder, the labels and the Rooms come back. Added 2026-11-12. | `Plan_HasAnArchivedTeam_AsTheArchiveLeavesIt`, `SeedRoundTripTests.Archive_IsWhatTheArchiveServiceLeaves`, `SeedRoundTripTests.Archive_RestoresThroughTheAppsArchiveService` |
| SEED-SC-17 | **An archived Project**, Growth's Spring Promo, at `Archive/Growth/Spring Promo/` with two notes and a memory fact, and no `_team.md` in `Archive/Growth/` (Growth itself is live). The app lists it under Growth and restores it to `Teams/Growth/`. Added 2026-11-12. | `Plan_GrowthHasAnArchivedProject`, `SeedRoundTripTests.Archive_IsWhatTheArchiveServiceLeaves`, `SeedRoundTripTests.Archive_RestoresThroughTheAppsArchiveService` |
| SEED-SC-18 | **Archived Team chats** in every kind of scope: the archived Team's Team Room, a chat in one of its Projects (Checkout v1 sunset), a chat in a live Project (Platform / Observability, Log shipping spike) and a chat whose Project is archived (Growth / Spring Promo, Spring promo wrap-up). Added 2026-11-12. | `Plan_HasArchivedTeamChatsInEveryKindOfScope` |
| SEED-SC-19 | **Jobs in every shape** ([Jobs spec](Huddle.Jobs-Specifications.md)). Thirteen Jobs: every timetable preset (a one-off still ahead of the run date, daily, weekdays, chosen days, a monthly on the 31st and on the 1st, every 4 hours); two for the Human, the rest for Agents; scheduled by the Human, by the owner, by a manager for a member of its Team (Hattie for Theo) and by the Chief of Staff; one paused; time zones `UTC`, `Europe/London` and `America/New_York`. Four have run and have Job Rooms: Alan's on-call handover (three runs), Marcus's error-rate check (last run *Budget spent*, so no post), Dana's paused SLA sweep (Room archived) and the Human's daily plan (answered, so it waits on nobody). Two sections cannot be read: a `fortnightly` timetable in Dana's file and an unknown `remind:` field in Theo's. Runs are before the run date, run forward, and are answered only by the owner or the Human. Added 2026-11-12. | `Plan_HasJobsInEveryShape`, `Plan_JobRunsAreConsistent` |

No Task sits in an archived folder, because a Task restored with its Team or Project would carry an id
the live allocator never counted. No Feed item reports an archive, because the Feed's counts are pinned.
The Archived page shows every archived chat as "Archived today": the app stamps the time when the
seeder archives the Room, and the seeder writes `team.db` only through the app's API.

### `uat`

| Id | Requirement | Pinned by `UatScenarioTests.` |
| --- | --- | --- |
| SEED-UAT-1 | The cast is Ada and Bo only. | `Plan_IsAdaAndBoOnly` |
| SEED-UAT-2 | Each Agent has one empty direct Room. | `Plan_HasOneEmptyDirectRoomPerAgent` |
| SEED-UAT-3 | The catalog lists `uat` but never defaults to it. | `Catalog_ListsUatButDoesNotDefaultToIt` |

### What no scenario seeds yet

Each item below is a feature the app has that a fresh seed shows only in its empty state. A
`grep` of `src/Huddle.Seeder` on 2026-10-30 found none of them. Adding one is a new row in the
scenario that owns feature coverage, which is `software-co`.

| Feature | Its file | Why a tester would want it |
| --- | --- | --- |
| Team details (type, "What it's for", Library folder) | `Teams/<Team>/_team.md` | The Team page's Details tab opens empty |
| A gate refusal on a Task's timeline | The Task file | The two typed Teams have their type's `Process.md` and gates (SEED-HOME-8, SEED-DEV-1), but a refusal, such as the one on `STOR-0005`, is seeded only as a Feed item |
| Retrospectives | Cadence and retro register | The retro proposals flow has nothing to show |

---

## 9. The Home and Family Team

**Status:** Built 2026-10-30 in `software-co` ([D-1](#10-decisions)). Rows use the `SEED-HOME-` prefix.

### 9.1 Goal

**Show Huddle running a household as well as a company, in the same demo.** One Human opens
the seed and finds work Teams and a Home and Family Team side by side in one sidebar. Agents
carry the family's mental load: what is due this week, who owns what, what is waiting on
someone, and what the house needs next.

The Team is set up **as if it had been hired from the built-in `household` team type**. The
demo therefore also shows a typed Team: the type on the Team page and in search, a manager, a
`Process.md`, and a `_role` on every member's persona. The other Teams stay blank.

### 9.2 What it is based on

Research on 2026-10-30 into how people run a home and family "second brain" found five things
that shape this section:

- **Mental load is the problem.** The hard part is noticing, planning and remembering, not
  doing. Families reach for one shared place, a clear owner per task, a quick brain-dump
  inbox, and a weekly check-in.
- **Fair Play (Eve Rodsky)** splits household work into about 100 "cards". Each card has one
  owner, who handles it from noticing the need, through planning, to doing it. Splitting the
  planning from the doing is what fails. In Huddle, that is a Task with one assignee.
- **Home binders and Notion hubs** keep the same reference sections: emergency contacts,
  doctors and insurance, an index of where documents are, a maintenance schedule and
  contractors, a storage inventory, cleaning rotations, meal plans with a pantry and shopping
  list, and a family calendar.
- **A family chief of staff** reads school emails into a daily plan and sends a morning or
  Sunday briefing. That is an Agent posting in a Team Room.
- **Upkeep kills systems.** People drop a second brain that costs more time than it saves. The
  seeded Agents should be seen doing the filing.

### 9.3 Shape

| Id | Requirement | Pinned by `SoftwareCoScenarioTests.` unless named |
| --- | --- | --- |
| SEED-HOME-1 | One Team, **`Home and Family`** (folder `Teams/Home and Family/`; Task prefix `HOME`), with five Projects: `Kids and School`, `Meals`, `Home Maintenance`, `Family Admin` and `Holidays and Events`. | `Plan_HomeAndFamily_HasItsProjectsAndCast` |
| SEED-HOME-2 | Six Agents, Hattie, Theo, Ravi, Iris, Nia and Rosa, in `Home and Family` only. None is named Chief of Staff ([SEED-INV-7](#6-invariants-every-scenario-holds)). | `Plan_HomeAndFamily_HasItsProjectsAndCast` |
| SEED-HOME-3 | The family members (Sam the partner, Mia and Leo the children, Grandma Rose) are **characters, not users**. Huddle has one Human. Sam's cards (`HOME-0013` and the museum-trip pick-up `HOME-0019`) carry the Task tag `owner/sam` and stay unassigned. | `Plan_HomeAndFamily_FamilyAreCharactersNotUsers` |
| SEED-HOME-4 | The Team's Tasks use all eight statuses, and include an overdue Task, a Task due tomorrow assigned to You, a blocked Task, a parent with sub-tasks, an unassigned Task and a Human-gated Task. | `Plan_HomeAndFamily_TasksCoverEveryState` |
| SEED-HOME-5 | One Team Room, five Team chats and a Team one-to-one with Theo. The `Grandma's 70th` chat ends with an unanswered `@You` Mention, so Needs You has a household row beside `Launch crew`. The two chats added on 2026-11-27, `Meals this week` and `Weekend away`, end on an Agent's answer, so they add no Needs You row; so does `Mia's skating` (SEED-HOME-11). | `Plan_HasTheAgreedRooms`, `SeedRefreshTests.NeedsYou_OneRoomHoldsAnUnansweredMention` |
| SEED-HOME-6 | A household fact in memory is quoted by an Agent in a transcript: Theo cites Mia's tree-nut allergy, a Team fact, when he plans the week. No seeded file or Message says "peanut": the allergy was peanuts until 2026-11-27. | `Plan_HomeAndFamily_AgentQuotesItsMemory` |
| SEED-HOME-7 | Every contact, number and address follows [SEED-INV-12](#6-invariants-every-scenario-holds). The documents index says **where** a document is kept, never its number. | — |
| SEED-HOME-8 | **Set up like a hire from the `household` type, version 1.2.0.** `_team.md` has `teamType: household@1.2.0`, `manager: Hattie`, an `owns` line and `onboarded: true` (so no onboarding post). `Process.md` is the type's default process, read through the app's `TeamTypeCatalog`. Every member carries a `_role` of that version: Hattie `household-manager`, Theo `meal-planner`, Ravi `home-keeper`, Iris `schedule-keeper`, Nia `finance-tracker`, Rosa `health-admin` (titled Wellness Advisor). The other roles (`school-liaison`, `retro-agent`) are left unhired, which the process allows; with no Retro Agent the 14-day retro goes to Hattie. | `SeedRoundTripTests.Teams_HomeAndFamilyIsSetUpFromTheHouseholdType` |
| SEED-HOME-9 | The Team meets the same document and memory floors as every other Team (SEED-SC-13, -14), with no special case. | `Plan_EveryTeamAndProjectHasFourDocuments`, `Plan_MemoryCoversEveryTeamProjectAndAgent` |
| SEED-HOME-10 | **School mail becomes the School Feed.** `Kids and School/raw/` holds three school emails (`museum-trip.md`, `newsletter.md`, `swimming.md`, from an `example.com` school address, dated two days before the run) and `museum-trip-consent.pdf`, a one-page PDF the seeder writes itself (`Writing/SeedPdfs.cs`). Hattie owns school mail: she turned the emails into `HOME-0001` (which attaches the form and the `museum-trip` fact), `HOME-0019` and `HOME-0013`'s move to Tuesday, and into `Kids and School/outputs/School-Feed.md`. Added 2026-11-27. | `Plan_HomeAndFamily_SchoolMailBecomesTheSchoolFeed` |
| SEED-HOME-11 | **Agents who disagree on judgement.** A Team chat, `Mia's skating`, with Rosa, Hattie and Nia. You ask all three whether Mia should take ice skating lessons on Tuesdays and Thursdays at 7pm, $60 a session, and each answers from its own job: Rosa says yes (Mia has been flat since swimming stopped), Hattie says hold off (three of the last five homeworks were late), Nia gives only the cost. Rosa asks Hattie which homework is late (Tuesday's maths), offers three options, and You pick Thursdays only. It ends on You, so it adds no Needs You row. Added 2026-11-30. | `Plan_JudgementChats_AskThreeAndEndOnTheHumansChoice` |

### 9.4 Cast

| Agent | Title | Picture | Role and ownership |
| --- | --- | --- | --- |
| **Hattie** (woman) | Household Coordinator | `pixel-avatar_tan_f_11.png` | Manager (`household-manager`). Owns `Kids and School`, school mail and the School Feed, the Sunday preview and the "who owns what" list |
| **Theo** (man) | Meal Planner | `pixel-avatar_tan_m_14.png` | `meal-planner`. Owns `Meals`: menus, the pantry, the grocery list, allergies |
| **Ravi** (man) | Home Keeper | `pixel-avatar_tan_m_20.png` | `home-keeper`. Owns `Home Maintenance`: the maintenance calendar, contractors, warranties |
| **Iris** (woman) | Family Admin | `pixel-avatar_dark_f_01.png` | `schedule-keeper`. Owns `Family Admin` and `Holidays and Events`: renewals, insurance, appointments, where documents are kept |
| **Nia** (woman) | Finance Tracker | `pixel-avatar_dark_f_05.png` | `finance-tracker`. Owns the trip budget and price comparisons: what each plan costs, bags included. Never books, pays or moves money |
| **Rosa** (woman) | Wellness Advisor | `pixel-avatar_tan_f_15.png` | `health-admin`. Keeps an eye on how each of the family is doing: sleep, exercise, mood, what they enjoy. Never diagnoses or interprets symptoms |

Personalities follow the `software-co` pattern: a voice line, then *How you work*, then
*Boundaries*. Each Agent turns agreed work into a Task with one owner and records lasting
household facts as Team memory. Iris and Nia never give financial advice: Iris tracks dates and
paperwork, Nia compares costs, and every spend goes to the Human through a Human-gated Task.

### 9.5 Library

Four or more documents sit in the Team root and in each Project. Some carry `home/…` tags so
the Tags panel has a household branch. None uses a pinned tag (`support/incident`,
`growth/research`) or an unresolved link.

| Folder | Documents |
| --- | --- |
| Team root | `Household-Manual.md`, `Emergency-Contacts.md`, `Who-Owns-What.md`, `Family-Calendar.md` |
| `Kids and School` | `School-Term-Dates.md`, `Clubs-and-Activities.md`, `School-Contacts.md`, `Homework-Routine.md` |
| `Meals` | `Weekly-Meal-Plan.md`, `Pantry.md`, `Family-Recipes.md`, `Grocery-List.md` |
| `Home Maintenance` | `Maintenance-Calendar.md`, `Contractors.md`, `Appliance-Warranties.md`, `Home-Inventory.md` |
| `Family Admin` | `Renewals.md`, `Documents-Index.md`, `Health-Appointments.md`, `Household-Budget-Dates.md` |
| `Holidays and Events` | `Grandma-70th-Plan.md`, `Birthdays.md`, `Summer-Holiday.md`, `Gift-Ideas.md`, `Trip-Budget.md` (Nia's two flights home against the £900 cap) |
| `Home Maintenance`, also | `Boiler-Repair-Quotes.md`: the two quotes behind `HOME-0004` |
| `Kids and School/raw/`, `outputs/` | The three school emails and the consent PDF (SEED-HOME-10); `School-Feed.md`, Hattie's summary of the week |

Memory: five Team facts (bin night, the Sunday check-in, the quiet hours, Mia's tree-nut allergy,
your work offsite next Thursday to Friday), at least one per Project (`Kids and School` adds
`museum-trip` and `maths-test`; `Meals` has `thursday-sam-cooks`), and two per Agent.

The weekday names in the emails and Messages (the trip "next Thursday", the form due "Saturday")
read true when the seed is run on a Friday. On other days the dates still run forward, but a
weekday name can drift from the calendar, because the seed's days are offsets from the run date.

### 9.6 Tasks

Huddle has no recurring Tasks, so a recurring job is **one Task per occurrence**: last year's
boiler service is closed, this year's is overdue. `Maintenance-Calendar.md` holds the rhythm.

| Id | Title | State it shows |
| --- | --- | --- |
| `HOME-0001` | Sign the school-trip consent form | To Do, due tomorrow, assigned to You; made by Hattie from the museum-trip email, attaches the PDF form |
| `HOME-0002` | Book this year's boiler service | To Do, overdue by three days; Ravi |
| `HOME-0003` | Boiler service, last year | Done |
| `HOME-0004` | Approve the boiler repair quote | Needs You, Human-gated, Action `Approve the £340 quote for the pressure valve`; Ravi. Its Proof is complete: Hattie's Evidence line on the Task and her review in `Boiler-Repair-Quotes.md`'s History, so Accept is open |
| `HOME-0005` | Renew the car insurance | To Do, blocked by `HOME-0006`; Iris |
| `HOME-0006` | Get two car insurance quotes | In Progress; Iris |
| `HOME-0007` | Plan Grandma's 70th | In Progress, parent of `HOME-0008` to `-0010`; Iris |
| `HOME-0008` | Book the venue | To Do; You |
| `HOME-0009` | Send the invitations | Backlog, blocked by `HOME-0008`; Hattie |
| `HOME-0010` | Order the cake | Backlog; Theo |
| `HOME-0011` | Plan next week's meals | In Progress; Theo. The grocery list is ready for You to order |
| `HOME-0012` | Clear out the loft | Backlog, unassigned, at the Team root |
| `HOME-0013` | Swimming kit for Leo | To Do, unassigned, tag `owner/sam`; swimming moved to Tuesday |
| `HOME-0014` | Swimming kit (second copy) | Duplicate of `HOME-0013` |
| `HOME-0015` | Repaint the fence | Cancelled |
| `HOME-0016` | Switch to a meal-kit subscription | Rejected |
| `HOME-0017` | Fix the dripping kitchen tap | Done |
| `HOME-0018` | Book a parents' evening slot | To Do; Hattie |
| `HOME-0019` | Collect Mia from the museum trip, Thursday 15:30 | To Do, unassigned, tag `owner/sam`; created by Iris from the clash in the Team Room |
| `HOME-0020` | Compare the flights home for the weekend away | Done; Nia, attaches `Trip-Budget.md` |

### 9.7 Rooms, Views and Feed

| Item | Contents |
| --- | --- |
| **Team Room** `Home and Family` | All six Agents. Hattie posts the Sunday preview: this week's dates, what is overdue, and who owns what. Then Hattie files three school emails, and the clash: the museum-trip pick-up falls on your offsite day, You say Sam can do it, and Iris makes `HOME-0019`. |
| **Team chat** `Sunday planning` | Hattie, Theo and Iris agree the week and turn it into Tasks. Theo quotes the allergy memory. |
| **Team chat** `Grandma's 70th` | Iris and Hattie. Ends with Hattie asking `@You` to choose the venue, unanswered. |
| **Team chat** `Meals this week` | Theo, Hattie and Iris. Hattie catches a walnut pesto against the tree-nut fact, Theo swaps it for lasagne, Iris asks for an easy Thursday because Sam cooks, and the grocery list is ready for You to order. |
| **Team chat** `Weekend away` | Nia, Iris and Hattie. You ask about the cheaper flight; Nia says yes, Iris and Hattie say no because of Mia's Monday test, and Nia changes her answer. |
| **Team chat** `Mia's skating` | Rosa, Hattie and Nia (SEED-HOME-11). Skating lessons: Rosa says yes, Hattie says hold off, Nia gives the cost, and the plan is Thursdays only, with Tuesday back if the late homework stops. |
| **Team one-to-one** `Theo` | "What's for dinner?", answered from `Weekly-Meal-Plan.md`. |
| **Views** | `Home this week` (active, sorted by due date), `Who owns what` (grouped by assignee, `tags` shown) and `Home board` (Kanban grouped by Project). |
| **Sprints** | None of its own. Sprints are global, so a household Sprint would become `@current` for every Team. |
| **Feed** | Three Tasks Hattie created from a school email (one grouped card), Ravi's edit to the maintenance calendar, the consent form assigned to You, the venue Mention, and the boiler quote waiting in Needs You. From this week's school emails: Hattie's `School-Feed.md`, Theo's grocery list edit, Iris's `HOME-0019` and Nia's `Trip-Budget.md`. |

### 9.8 Findings for the app, not the seeder

Writing this section turned up two gaps. Neither belongs in the seeder. They go to
[roadmap.md](engineering/roadmap.md) only if the Human wants them:

- **A View cannot filter by tag**, so "Sam's cards" is a column you read, not a View
  (`filter` has no `tags`, per [DataSeeding.md](../agents/DataSeeding.md#views)).
- **Tasks do not recur.** A household is mostly recurring work.

## 9A. The Storefront development Team

**Status:** Built 2026-11-20 in `software-co`, for the product tour's screenshots. Rows use the `SEED-DEV-` prefix.

**Goal.** Show a real agent development Team: one Human asks for a feature, a manager breaks it into Tasks, a developer reports
a branch, a reviewer comments, QA runs the tests, and the merge waits for the Human's Accept. The Team is set up **as if hired
from the built-in `development` team type, version 1.0.0** (default process: `lightweight-flow`), the way §9 sets up the household
from `household`. It is named `Storefront` (Task prefix `STOR`) because the prefix is the first four letters of the name, and
`Web App` would give `WEBA`.

| Id | Requirement | Pinned by |
| --- | --- | --- |
| SEED-DEV-1 | One Team, **`Storefront`** (folder `Teams/Storefront/`), typed `development@1.0.0`, with two Projects, `Checkout` and `Accessibility`. `_team.md` has `teamType`, `manager: Priya`, an `owns` line, `onboarded: true` and the type's default process settings: the five gates `qa-evidence-before-done`, `checks-before-merge`, `accept-before-merge`, `blockers-done-before-start` and `one-in-progress-per-assignee`, and the check command `dotnet test`. `AGENTS.md` is the process prose, whose Definition of Done has three items (review, QA evidence, tests pass). | `SeedRoundTripTests.Teams_StorefrontIsSetUpFromTheDevelopmentType`, `SoftwareCoScenarioTests.Plan_Storefront_HasItsProjectsWorkspaceAndCast` |
| SEED-DEV-2 | Six Agents in `Storefront` only, one in each role: Priya `development-manager` (the manager), Jonas `tech-lead`, Kenji and Amara `developer`, Rhys `reviewer`, Noor `qa-engineer`, each with `_role: development/<role>@1.0.0` and a pixel avatar from the library (SEED-AV-1 to -3). The seeder writes no model, so the type's `differentVendorFrom` rules raise no warning. `retro-agent`, `security-engineer` and `release-engineer` are unhired, which the process allows. | `Teams_StorefrontIsSetUpFromTheDevelopmentType`, `Plan_Storefront_HasItsProjectsWorkspaceAndCast` |
| SEED-DEV-3 | Eighteen Tasks, `STOR-0001` to `STOR-0018`, in the Backlog, To Do, In Progress, Needs You, Done and Cancelled columns. **`STOR-0001`** (Kenji) is in Needs You with the Action `Merge feat/STOR-0001-coupon-field into main` and no gate flag, so its Proof is complete (a Done child tagged `review`, a Done child tagged `verify`, and `dotnet test` with exit code 0 in its own Evidence) and it waits for the Human's Accept. Its children **`STOR-0002`** (review, Rhys) and **`STOR-0003`** (QA, Noor) are in its `blocked_by` and Done. **`STOR-0005`** is the second merge, shaped the same way (SEED-DEV-9). **`STOR-0015`** is blocked by `STOR-0014`, which is In Progress. The ids were renumbered on 2026-11-27 so the gift-card Tasks sit at `STOR-0004` to `-0008`. No assignee has two Tasks In Progress. `STOR-0009` is assigned to the Human. | `Plan_Storefront_TasksShowTheFlow`, `SeedRoundTripTests.Tasks_StorefrontMergeWaitsOnTheHumanWithItsEvidence` |
| SEED-DEV-4 | **Evidence and comments are timeline entries**, written in the app's own format: `STOR-0001` has `dotnet test \| exit 0`; `STOR-0002` has Rhys's `dotnet test` run and an approving comment that Mentions Kenji; `STOR-0003` has three Evidence lines, all exit code 0: the QA test command (`dotnet test --filter Category=Checkout`), a browser check of `/checkout` and the check command `dotnet test`. They sit before the move to Done. A `SeedTimelineEvent` has a `Kind` (event, comment or Evidence) and may set `BeforeLastStatus`; `SeedTask.Action` writes the `action:` line. | `Plan_Storefront_TasksShowTheFlow`, `Tasks_StorefrontMergeWaitsOnTheHumanWithItsEvidence`, `SeedRoundTripTests.Tasks_FilesAreInTheTimelineFormat` |
| SEED-DEV-5 | **One Team Room**, `Storefront`, with all six Agents and ten Messages: the Human asks for a coupon field, Priya breaks it into Tasks and asks Jonas to check the approach, Kenji reports the branch, Rhys reviews, Noor reports the QA run, and Priya says the merge waits for the Human's Accept. It ends on the Human's reply, so no `@You` waits (Needs You rooms stay `launch-crew` and `chat-home-grandma-70th`). Task ids in the Messages become Task chips. | `Plan_Storefront_TeamRoomTellsTheStory`, `SeedRefreshTests.TeamRooms_AreScopedAsSeeded` |
| SEED-DEV-6 | **The workspace is a repository inside the seed root.** The type requires a `repo` workspace. `_team.md` names `<root>/workspaces/storefront`, which holds a minimal empty git repository (`.git/HEAD` on `main`, `config`, `objects/`, `refs/`) and four small files. The app calls a folder with a `.git` entry a repository (`WorkspaceProbe.StateOf`), and warns only when the path is missing or unreadable, so the Team page, the Agent cards and Build a team show no warning. It needs no network and no `git` program, and a rerun wipes it with the root (SEED-SAFE-6). The workspace is also a Library root (`workspace-storefront`). It has no commits, so no branch such as `feat/STOR-0001-coupon-field` exists: the Task's Action names it as text. | `Teams_StorefrontIsSetUpFromTheDevelopmentType` |
| SEED-DEV-7 | The Team meets the same document and memory floors as every other (SEED-SC-13, -14): four documents in the Team root and in each Project, plus `outputs/Gift-card-release-notes.md`; four Team facts (the fourth, `Payments.md`, says a gift card's balance is checked and spent in one step), one fact per Project, two per Agent. Every document links only to existing notes and uses no pinned tag. | `Plan_EveryTeamAndProjectHasFourDocuments`, `Plan_MemoryCoversEveryTeamProjectAndAgent` |
| SEED-DEV-8 | **Feed and View.** Two waiting Needs You Notifications, for `STOR-0001` and `STOR-0005` (proof 3 of 3, true of each Task: Needs You, gated by its Action, not accepted); `TaskCreated` items by Priya for `STOR-0004` to `-0008`, `-0014` and `-0016`; one document edit by Jonas; Priya's new release notes; and a resolved gate refusal (`qa-evidence-before-done`, by Kenji) on `STOR-0005`, from when he moved it before QA had run. The saved View `storefront-board` is a Kanban of the Team with a Needs You column. | `SeedFeedTests`, `SeedRoundTripTests.Views_AllLoadWithoutErrors` |
| SEED-DEV-9 | **Gift cards, the second merge.** `STOR-0005` (Kenji) waits in Needs You with the Action `Merge feat/STOR-0005-gift-cards into main`, blocked only by its review `STOR-0006` (Rhys found a double spend; fixed, then approved) and its test `STOR-0007` (Noor's three Evidence lines), both Done. The Team chat `Gift cards` holds all six Agents and thirteen Messages: the Human attaches `Gift-card-spec.pdf` (a one-page PDF upload) and the Team builds, reviews, tests and writes the release notes. `STOR-0008` (refunds to a gift card) is the follow-up. Added 2026-11-27. | `SoftwareCoScenarioTests.Plan_Storefront_GiftCardsWaitOnTheMerge` |
| SEED-DEV-10 | **A radar in its Projects.** Worth knowing holds two Storefront items, so the Team's Feed opens on its own radar as Home and Family's does: in `Checkout`, Priya's "Next release from main" in six days (the coupon field and gift cards go out with it if their merges are accepted), and in `Accessibility`, Jonas's heads-up that Checkout has not had its contrast audit yet (`STOR-0010`, the `Contrast-Audit` note). Added 2026-11-28. | `SoftwareCoScenarioTests.Plan_Storefront_HasARadarInItsProjects`, `SeedFeedTests.Radar_StoresEveryItem_UnderItsScope` |
| SEED-DEV-11 | **Agents who disagree on judgement.** A Team chat, `Product page speed`, with Kenji, Rhys and Noor. You say the product page is slow on phones, and each answers from its own job: Kenji would cache the whole page (4.8 seconds to 1.2 in its tests), Rhys warns a cached page can show old prices and stock, Noor wants a number before it can be Done (2.5 seconds on a mid-range phone). Kenji asks Rhys what is safe to cache, offers three options, and You pick the one that is Done when Noor's test passes. Added 2026-11-30. | `SoftwareCoScenarioTests.Plan_JudgementChats_AskThreeAndEndOnTheHumansChoice` |

Task ids to look for in the app: `STOR-0001` and `STOR-0005` (Needs You, merge Action), `STOR-0003` and `STOR-0007` (the
Evidence lines), `STOR-0015` (blocked), `STOR-0009` (assigned to You). The Team Room key is `team-storefront`; the gift-card
chat's is `chat-storefront-gift-cards`.

## 10. Decisions

| Id | Question | Recommendation | Alternative | State |
| --- | --- | --- | --- | --- |
| D-1 | Where does the Home and Family Team live? | A new scenario, `home-family`, would leave `software-co`'s pinned counts alone. | Add it to `software-co`, so one demo shows work and home side by side. | **Decided 2026-10-30:** in `software-co`, "all in one", so the one demo gets the most eyeballs. SEED-SC-1, -3 and -9 changed to match. |
| D-2 | The Team's name | **`Home and Family`**: the Human's own words. Spaces are legal in a Team name, and the prefix is still `HOME`. | `Home` (shorter, same prefix); `Home & Family` (would also exercise `&` in Team URLs and folder names). | **Decided 2026-10-30:** `Home and Family` |
| D-3 | Should the round-trip tests ([§7](#7-round-trip-the-seed-loads-in-the-real-app)) run against every scenario? | **Yes**, as a `[Theory]` over `ScenarioCatalog.All`, so a new scenario cannot ship without loading cleanly. | Keep one round-trip class per scenario. | **Open** |
| D-4 | Should the seeder check SEED-INV-7 and SEED-INV-12 itself? | **Yes**, a shared test over every scenario in the catalog. | Review them by eye. | **Open** |

## Appendix A. Where to change what

Notes for the next edit, so it starts from here instead of from a search of the code. Paths
are relative to `src/Huddle.Seeder/` unless they start with `tests/`. Checked against the code on
2026-10-30.

### A.1 File map

| File | Owns |
| --- | --- |
| `SeedCli.cs`, `SeederProgram.cs`, `LaunchCommand.cs` | Arguments, help text, exit codes, the printed launch command |
| `SeedRootGuard.cs`, `ProtectedFolder.cs` | What may be wiped ([§4](#4-safety-of-the-seed-root)) |
| `SeedRunner.cs` | The write order ([§5](#5-what-a-run-writes)). `WriteFolders` calls `TeamFileWriter` for each Team |
| `Model/*.cs` | One record per kind of seeded thing; `SeedPlan` gathers them |
| `Scenarios/ScenarioCatalog.cs` | The registered scenarios and the default |
| `Scenarios/SchoolFeedScenario.cs` | The default scenario: Home and Family and Storefront only, from their `software-co` parts |
| `Scenarios/SoftwareCoScenario.cs` | `software-co`: its description, `ViewsJson`, and how the parts below join into one `SeedPlan` |
| `Scenarios/SoftwareCoAgents.cs` | The nine Agents (with `Gender` and `AvatarFile`) and the one Skill |
| `Scenarios/SoftwareCoLibrary.cs` | Teams and Projects, the original notes and memory, images, uploads, Task uploads, doc history |
| `Scenarios/SoftwareCoNotes.cs` | Documents and memory added for SEED-SC-13 and -14. **Put new notes and memory here** |
| `Scenarios/SoftwareCoTasks.cs` | `Core` (41 Tasks), `Sprints`, the Sprint and former-title maps, and `All`, which appends the Requests |
| `Scenarios/SoftwareCoRequests.cs` | The five Request Tasks |
| `Scenarios/SoftwareCoArchive.cs` | What is already archived (SEED-SC-16 to -18): Legacy Site, Spring Promo's notes, and the four archived Team chats |
| `Scenarios/SoftwareCoHome.cs` | The Home and Family Team (§9): its `SeedTeam`, five Agents, 20 Tasks, six Rooms and Feed items. The Library, memory, school emails and the consent PDF are in `SoftwareCoHomeNotes.cs` |
| `Scenarios/SoftwareCoStorefront.cs` | The Storefront Team (§9A): its `SeedTeam` (typed `development@1.0.0`, with a workspace), six Agents, 18 Tasks, the Team Room, the gift-card chat and its PDF upload, and Feed items. The Library, memory and workspace files are in `SoftwareCoStorefrontNotes.cs` |
| `Writing/WorkspaceWriter.cs` | A Team's workspace: `<root>/workspaces/<folder>`, a minimal empty git repository plus the Team's files. `TeamFileWriter` writes its full path as `workspace:` |
| `Writing/TeamFileWriter.cs` | Each Team's `_team.md` (blank, or typed with a manager), a typed Team's `Process.md`, and the archived Teams' and Projects' folders |
| `Scenarios/SoftwareCoRooms.cs` | Room keys (constants) and every transcript |
| `Scenarios/SoftwareCoFeed.cs` | Feed items, and the Helper's id and name |
| `Scenarios/SoftwareCoJobs.cs` | The thirteen Jobs (SEED-SC-19), built from the run date so the one-off stays ahead, and the two unreadable sections |
| `Writing/JobSeeder.cs` | `schedule.md` files, `job_state`, Job Rooms and their transcripts, through the app's `JobDocument`, `JobStateStore`, `JobRoomStore` and `JobRunner` |
| `Scenarios/UatScenario.cs` | `uat`: Ada, Bo and their empty Rooms, with their own `ViewsJson` |
| `Writing/DatabaseSeeder.cs` | `team.db`, `profile.json`, Rooms and transcripts, through the app's `SqliteTeamDirectory` and `FileChatStore` |
| `Writing/AvatarWriter.cs` | Library pictures, `avatars.json`, and `Spread` (palette colours) |
| `Writing/MessageReferences.cs` | Expands `{{…}}` tokens and builds `References` |
| `Writing/TaskFileWriter.cs` | Task files and their timeline, in the app's own `TaskFileFormat` (`- time \| author \| event \| summary`) |
| `Writing/FeedSeeder.cs`, `DocHistoryWriter.cs`, `AgentFileWriter.cs` | Feed rows, `doc-history/`, and Agent and Skill files |
| `Writing/ManifestWriter.cs` | `manifest.md`, plus the helpers tests use: `Overdue`, `Blocked`, `LinksByNote`, `IsFinished` |
| `Writing/SeedIo.cs` | Text writes (UTF-8, LF, final newline) and `Resolve` for `/` paths |
| `Writing/SeedPdfs.cs` | `OnePage(title, lines)`: a valid one-page A4 PDF with no library, for a seeded form or upload |
| `tests/Huddle.Tests.Common/Seeder/SeededFolder.cs` | Seeds `software-co` (or a named scenario) into a temp folder on the fixed date 2026-09-29 |
| `tests/Huddle.Tests.Domain/Seeder/` | Every test this page names |

### A.2 Recipes

Each row lists the files to touch and the tests that will go red until you update them. *Exact*
means the test pins a literal list or count ([A.3](#a3-values-tests-pin-exactly)).

| To… | Touch | Tests it trips |
| --- | --- | --- |
| **Add or rename an Agent** | `SoftwareCoAgents.All`: the positional fields, then `{ Gender = …, AvatarFile = "…" }`. Pick the file from `src/Huddle.App/AvatarLibrary/master.json`: same `gender_presentation`, unused in the scenario, and different from the cast in top colour, hair and glasses where it can be (the library's low numbers in each group all wear black, so do not just take the next number). Add the Agent to Rooms and Feed actors by name. The background colour is assigned for you. | `Plan_HasTheAgreedCast` (exact), `SeedAvatarTests`, `Plan_RoomTranscriptsAreConsistent` |
| **Add a Team or Project** | `SoftwareCoLibrary.Teams`; Agents join through their `Teams` list. The colour and `_team.md` are automatic. A new folder must also get four documents and its memory (SEED-SC-13, -14). | `Plan_HasFourWorkingTeamsAndSharedAgents` (exact), `Plan_HasTheEdgeTeams`, `Plan_EveryTeamAndProjectHasFourDocuments`, `Plan_MemoryCoversEveryTeamProjectAndAgent` |
| **Add a document** | `SoftwareCoNotes.Documents`: `new("Teams/<Team>[/<Project>]/<Name>.md", """…""")`. No `#word` anywhere: a heading `# Title` is fine, `#tag` is not. A `[[Link]]` must match an existing file stem. Stems are global, so pick a new one. | `Plan_LibraryHasBacklinksAndOneUnresolvedLink`, `Plan_Library_HasNestedSharedTagsAcrossTeams` |
| **Add memory** | `SoftwareCoNotes.Memory`: one line ending `\n`, at `Teams/<T>/memory/`, `Teams/<T>/<P>/memory/` or `Agents/<N>/work/memory/`. | `Plan_MemoryCoversEveryTeamProjectAndAgent`, `Plan_HasThreeKindsOfMemory` |
| **Add a Task** | `SoftwareCoTasks.Core`. The id prefix is the Team's first four letters (`PLAT`, `GROW`, `SUPP`, `RECO`, `HOME`), and the next number is free. Dates are offsets; overdue is `DueOffset <= -2`. `Closed = true` only for a finished status. For a Sprint, add it to `SprintByTask`. | `Plan_CoversEveryTaskStatus` (exact count, 46), `Plan_TaskIdsAreUniqueAndUseTheDerivedPrefix`, `Plan_ClosedMeansFinished`, `Plan_ReferencesResolve` |
| **Add a Request** | `SoftwareCoRequests.All` (it joins `SoftwareCoTasks.All`). | `Plan_CoversEveryTaskStatus` (64), `Requests_ParseWithTheAppsRequestFields` |
| **Add a Room or Messages** | A key constant plus an entry in `SoftwareCoRooms.All`. Keep 5 to 17 Messages, sent only by members or the Human, running forward in time. Cite with `{{lib:…}}`, `{{room:key}}`, `{{team:Name}}`, `{{upload:file}}`. An unanswered `@You` outside `Launch crew` breaks Needs You. | `Plan_HasTheAgreedRooms` (exact), `Plan_RoomTranscriptsAreConsistent`, `NeedsYou_OneRoomHoldsAnUnansweredMention` (exact), `Tokens_NeverSurviveIntoATranscript_AndNamedRoomsCiteDocuments` |
| **Add a Job** | `SoftwareCoJobs`: a `new(id, owner, title, when, instruction) { … }` in `Work` or `Later` (or in `All` when it needs the run date). The id is `job-` and six fresh hex digits. Write `when` exactly as `schedule.md` does; give a Job with runs a time zone when its run times must match its timetable, since run times are UTC. A one-off never has runs: one that ran would have left its file. | `Plan_HasJobsInEveryShape` (exact count, 13), `Plan_JobRunsAreConsistent`, `SeedJobsTests`, `Database_HoldsUsersAndRooms` (Job Rooms count) |
| **Add a Feed item** | `SoftwareCoFeed.All`. A waiting Notification (`Notify: true` and no `ResolvedMinutesAgo`) must be true of the seed, or Huddle drops it at start-up. A Task that waits on the Human (gated, in Needs You) needs its own `TaskNeedsYou` item, or start-up posts one. | `SeedFeedTests` (five grouped TaskCreated items from Owen, exact) |
| **Add a saved View** | `ViewsJson` in `SoftwareCoScenario.cs`, using the fields allowed in [DataSeeding.md](../agents/DataSeeding.md#views). | `SeedRoundTripTests.SavedViewIds` (exact list), `Plan_ViewsCoverListKanbanAndClosed` |
| **Add an image, upload or doc history** | `SoftwareCoLibrary.BinaryFiles`, `Uploads`, `TaskUploads` or `DocHistory`. | `SeedRefreshTests` (the matching test) |
| **Seed a new kind of thing** | A record in `Model/`, a `SeedPlan` property defaulting to `[]` (so other scenarios still compile), a writer in `Writing/` reusing the app's own writer, its call in `SeedRunner` in the right order, a `ManifestWriter` section, a round-trip test, and a row in [DataSeeding.md](../agents/DataSeeding.md). | A new round-trip test |
| **Add a scenario** | A class implementing `IScenario`, listed in `ScenarioCatalog.All`, plus `<Name>ScenarioTests`. `SeedAvatarTests` covers it automatically. | `SeedAvatarTests` (every scenario), `Catalog_ListsUatButDoesNotDefaultToIt` |

### A.3 Values tests pin exactly

When you change one of these on purpose, change the test in the same commit.

| Test | Pins |
| --- | --- |
| `SoftwareCoScenarioTests.Description_NamesTheCoveredFeatures` | The full description string |
| `Plan_HasTheAgreedCast` | The twenty-one names in order, the Teams of Lena, Maya, Dana and Ben, and Alan's Skill |
| `Plan_HasFourWorkingTeamsAndSharedAgents` | Exactly Platform, Growth, Support, Home and Family and Storefront have two or more Projects, and exactly three Agents span two or more of them |
| `Plan_HasTheEdgeTeams` | Records' members are exactly Grace and Dana |
| `Plan_CoversEveryTaskStatus` | 86 Tasks (43 core, 5 Requests, 20 Home and Family, 18 Storefront); three are gated on the Human in Needs You, and two more wait on their Action |
| `Plan_HasTheAgreedRooms` | The six root Room names in order, the six Team Rooms (Legacy Site's last), fourteen other Team-scoped Rooms, two root one-to-ones, and the five archived Rooms in order |
| `Plan_HasArchivedTeamChatsInEveryKindOfScope` | The four archived Team chats' keys, Teams and Projects in order |
| `Plan_LibraryHasBacklinksAndOneUnresolvedLink` | The only unresolved links are `Legal-Checklist`, `Nobody` and `Plan`. A memory fact is not a Library note, so link to one with `{{lib:…}}` in a Message, never `[[fact]]` in a document |
| `Plan_Library_HasNestedSharedTagsAcrossTeams`, `Plan_TaggedNotes_HaveTheExpectedTags` | Which notes carry `support/incident` and `growth/research`, and the exact tags of named notes |
| `SeedRoundTripTests.SavedViewIds` | The thirteen View ids |
| `SeedRefreshTests.NeedsYou_OneRoomHoldsAnUnansweredMention` | Exactly `launch-crew` and `chat-home-grandma-70th` wait on You |
| `SeedRefreshTests.TeamRooms_AreScopedAsSeeded` | Five live Team Rooms and Legacy Site's archived one |
| `SeedCliTests.Run_FreshRoot_SeedsAndPrintsTheLaunchCommand` | The printed summary of the default scenario, "Seeded 12 Agents, 2 Teams, 38 Tasks" |
| `SeedRefreshTests.Sprints_ParseWithTheAppsParser_AndTasksHoldThem` | Two Sprints |
| `SeedFeedTests` | Five TaskCreated items by Owen; the Helper has three consecutive failures; every Task waiting on the Human has an open `task-needs-you` item |
| `Plan_HasJobsInEveryShape` | Thirteen Jobs, two for the Human, one paused, the time zones `America/New_York`, `Europe/London` and `UTC`, and the unreadable sections' titles in order |
| `Plan_JobRunsAreConsistent`, `Manifest_ListsTheSeededEntities` | The Budget-spent Job and the archived-Room Job by id; the manifest's line of unreadable sections |
| `UatScenarioTests` | Ada and Bo, and their two Rooms |

### A.4 Commands

```powershell
dotnet build Huddle.slnx
dotnet test tests/Huddle.Tests.Domain --no-build -- --filter-namespace "Agency.Huddle.Tests.Seeder"
dotnet test Huddle.slnx --no-build --
pwsh agents/scripts/Check-All.ps1
dotnet run --project src\Huddle.Seeder -- --today 2026-10-30
```

The seeder tests take a few seconds; the whole suite takes several minutes. Build the
**solution** before testing: test projects carry analyzers that a single-project build misses.

### A.5 Traps already hit

- **Line endings.** The repo stores LF and checks out CRLF, and `Check-Eol` wants CRLF. A file
  rewritten by a script often comes back LF. Run `pwsh agents/scripts/Check-Eol.ps1 -Fix` before
  committing. Prefer the Edit tool to scripted rewrites: Python's `re.sub` turns a `\n` in the
  replacement into a real newline, which once split a C# character literal.
- **`HAA0601` (boxing) is on in `src/`.** `new ArgumentOutOfRangeException(name, value, message)`
  boxes an enum and fails the build. Use the `(name, message)` overload.
- **`Check-Diff` refuses a string `Assert.Contains`** in a new test (`Assert.Contains("x", text)`).
  Assert the whole string with `Assert.Equal`. Collection membership is only a hint.
- **`Check-Visibility` is red on `main`** because of `src/Huddle.App/Components/Tasks/TaskDetailHeaderParts.cs`
  (commit `761b9ae6`), not because of the seeder. Do not chase it from here.
- **Editor diagnostics go stale** while the seeder's types change. Trust `dotnet build`, not the
  squiggles.
- **Huddle watches its folders.** Never seed into a data folder Huddle is running on: a write
  becomes an outside edit, Tasks log it, and Agents restart.
- **A Task file's modified time** is set to its last timeline entry (of any kind). Without that, Huddle logs
  it as edited outside Huddle and the backdated Updated date is lost.
- **`Agents/.layout-migrated`** must exist, or Huddle's one-time migration moves notes out of
  `Teams/`.
- **`_team.md` needs a `teamType`** or the app ignores the whole file. The seeder writes
  `blank@1.0.0`, `onboarded: true` and no manager, so there is no onboarding post and no retro
  role. Adding a `manager:` line, together with a `Process.md` that has onboarding steps, makes
  Huddle post the onboarding prompt to that manager (`TeamOnboarding`) unless `onboarded` stays
  `true`.
- **The Avatar Library is read from `AppContext.BaseDirectory/AvatarLibrary`.** `Huddle.App`
  copies it to the seeder's and the tests' output folders as content. If it is missing, the run
  fails with "The Avatar Library at … could not be read."
- **The Human is one user.** Family members, customers and other people in a scenario are
  characters in text, never assignees or Room members.
- **`AvatarPalette.Colours` is ordered in runs of one hue** (tints of crimson, then blues, then purples)
  and repeats a few colours. `AvatarWriter.Spread` de-duplicates, hands out `AvatarWriter.Families`
  (one colour per family the eye names apart) in order, and only then picks each next colour as far as
  possible in CIE L*a*b* from those already chosen. Taking every n-th colour gave Platform and Growth
  two shades of crimson, and spreading by hue let violet beside magenta and teal beside lime through.
  A colour added to `Families` must stay at least ΔE 50 from every other one
  (`SeedAvatarTests.Families_AreAllAtLeastDeltaE50Apart`).
- **`Chief of Staff` / `chief` (`cos` before 2026-11-26) and the seeded Chief's own name are taken**
  by the built-in Agent (SEED-CHIEF-1). Naming it in a Job's `by:` is fine; use `SeedChiefOfStaff.Default.Name`,
  never the literal.
- **Raw strings carry the checkout's line endings.** A `"""…"""` literal in a CRLF checkout holds
  `\r\n`, and on Linux it holds `\n`. Split a seeded section with `ReplaceLineEndings("\n")` first
  (`SeedJobProblem.Title`). A bare `Split('\n')` leaves a `\r` that only Windows shows.
- **A seeded next run is stale on a pinned `--today`.** The scheduler then skips to the next time
  after now, so no Job fires on start-up. A seed for today keeps the stored next runs, and the
  first one fires on schedule.

## 11. Change log

| Date | Change |
| --- | --- |
| 2026-10-30 | Created. §1–§8 describe the seeder as built at `f092ecd0`. §9 proposes the Home Team, from research into home and family second brains. |
| 2026-10-30 | Added §6.1 Avatars (SEED-AV-1 to -6): library pictures matched to each Agent's gender, and a colour per Team. Added SEED-SC-13 to -15: four documents per Team root and Project, and more Team, Project and Agent memory. `SeedPlan.AvatarsJson` became `HumanAvatar`. |
| 2026-10-30 | SEED-AV-5: Team and Agent colours are spread by hue, so no two Teams look alike (Platform and Growth were both crimson, Sandbox and Archive both purple). |
| 2026-10-30 | Moved Home and Family to `household@1.1.0` (PR #281) and gave Theo, Ravi and Iris their roles (SEED-HOME-8). |
| 2026-10-30 | Decided D-1: the Home and Family Team goes into `software-co`. Rewrote §9 as built, set up from the `household` team type (SEED-HOME-1 to -9); SEED-SC-1, -3, -9, -15 and SEED-AV-5 changed to match. |
| 2026-10-30 | Decided D-2: the Team is named `Home and Family` (prefix `HOME`); §9 updated to match. |
| 2026-10-30 | Added back-links from code to spec: `Seeder spec §N` on every seeder type and test class, and the requirement ids at the start of every pinning test's summary (§1). |
| 2026-10-30 | Added Appendix A, the maintainer's map: a file map, edit recipes with the tests each trips, the values tests pin exactly, commands, and traps already hit. |
| 2026-11-12 | SEED-AV-4: the copied picture's name now includes its bytes, so a redrawn library picture gets a new URL; with a name from the Agent alone, browsers kept showing the old art from their immutable cache. Pinned by `SeedAvatarTests.Write_RedrawnPicture_GetsNewFileName`. |
| 2026-11-12 | Added SEED-SC-16 to -18: an archived Team (Legacy Site), an archived Project (Growth / Spring Promo) and four archived Team chats, written as `ArchiveService` leaves them. `SeedPlan.ArchivedTeams`, `SeedTeam.ArchivedProjects` and `SeedRoom.Project` are new; SEED-SC-9 counts fourteen Team-scoped Rooms; SEED-SC-13 and -14 now say "live". A defensive fix rode along: `ArchiveService.ArchivedProjects`, documented as working for archived Teams too, listed an archived Team's `raw`, `memory` and `outputs` folders as Projects. No caller asks it about an archived Team today (the Archived page asks about live Teams only), so nothing visible changed; it now skips the same names a live Project may not take. |
| 2026-11-12 | Added SEED-SC-19 and SEED-RT-8: thirteen Jobs in every shape, four Job Rooms and two unreadable `schedule.md` sections, written through the app's `JobDocument`, `JobStateStore` and `JobRoomStore` (`Writing/JobSeeder.cs`, `Scenarios/SoftwareCoJobs.cs`). `SeedPlan.Jobs` and `JobProblems` are new, and so is `DatabaseResult.JobRoomIds`. SEED-INV-8 names Huddle as the one sender outside the Members. `JobScheduler.KeyOf` became `internal` so the seeder stores the scheduler's own key. |
| 2026-11-12 | SEED-AV-5: Team colours come from named colour families before any computed spread. Spreading by hue still let violet and magenta, and teal and lime, through as one colour each (closest pair ΔE 26); the families keep the closest pair at ΔE 56. |
| 2026-11-15 | Task files are written in the timeline format (ADR-0086, #611): `## Timeline` and `- time \| author \| event \| summary` lines, formatted by the app's own `TaskFileFormat.FormatTimelineEntry`. Created is the first event, Updated the last timeline entry, Closed the last `closed` event. `SeedLogNote` became `SeedTimelineEvent`, `SeedTask.ExtraLog` became `ExtraEvents`, `TaskFileWriter.BuildLog` became `BuildTimeline`, and `TaskLogLine` is gone. Pinned by `SeedRoundTripTests.Tasks_FilesAreInTheTimelineFormat`. |
| 2026-11-20 | Added §9A, the Storefront development Team (SEED-DEV-1 to -8), for the product tour: a Team set up from `development@1.0.0` with six role Agents, a repository workspace in `<root>/workspaces/`, 13 Tasks (a merge Action waiting in Needs You, Evidence and a comment on the timeline, a blocked Task), a Team Room and Feed items. New: `SeedTeam.Workspace` and `WorkspaceFiles`, `SeedTask.Action`, `SeedTimelineEvent.Kind` and `BeforeLastStatus`, `WorkspaceWriter`; a Needs You Feed item takes its proof counts from `Extra` (`3/3`). SEED-SC-1, -3, -9 and SEED-AV-5 changed to match: the seventh Team colour is the palette's farthest, ΔE 49.3, so the floor in `Spread_KeepsTeamColoursApartAsTheEyeSeesThem` is 49 (the six families stay 50). |
| 2026-11-23 | SEED-INV-13 also requires an open `task-needs-you` item for every Task waiting on the Human (Feed spec 13.2, ADR-0104): added them for `GROW-0017` and `SUPP-0012`, and `SeedFeedTests.EveryTaskWaitingOnTheHuman_HasAnOpenNeedsYouItem`. |
| 2026-11-23 | Added SEED-INV-15 (#780): `GROW-0017` and `SUPP-0012` waited in Needs You with no entry that moved them there, so their Accept was refused. Each now carries `To Do → In Progress`, the gate line and `In Progress → Needs You` by its assignee. `SeedGatedAcceptTests` accepts every such Task through `TaskService`. |
| 2026-11-24 | Added SEED-INV-16: `GROW-0017` and `SUPP-0012` now name an Action ("Publish the pricing page", "Email the apology to the 212 affected customers"), logged as `action set: ...` before the move into Needs You, because both leave the Team and an Accept with no Action moved them to Done as if nothing more were to happen. SEED-INV-15 now reads "the latest move into or out of Needs You" (ADR-0061 amendment). |
| 2026-11-27 | The school-feed brief. Home and Family: Nia joins as `finance-tracker` and Hattie owns school mail (SEED-HOME-2, -8, §9.4); three school emails and a consent PDF in `Kids and School/raw/` and Hattie's `School-Feed.md` (SEED-HOME-10, new `Writing/SeedPdfs.cs`); Mia's allergy is tree nuts, a Team fact (SEED-HOME-6); `HOME-0004` waits in Needs You on its Action; new `HOME-0019`, `HOME-0020`, `Trip-Budget.md`, `Boiler-Repair-Quotes.md`, and the chats `Meals this week` and `Weekend away` (SEED-HOME-5). Storefront: the gift-card merge `STOR-0005` with review `-0006`, test `-0007` and follow-ups `-0004`, `-0008`; the old `STOR-0004` to `-0008` became `-0014` to `-0018`; a `Gift cards` chat with a PDF upload, a `Payments` fact and release notes in `outputs/` (SEED-DEV-3, -7, -8, new SEED-DEV-9). SEED-SC-3, -9 and the "What no scenario seeds yet" Process row changed to match; a transcript may now hold 5 to 17 Messages. |
| 2026-11-27 | Added the `school-feed` scenario (SEED-SF-1 to -4) and made it the default: Home and Family and Storefront only, reusing their `software-co` parts. `SeededFolder.CreateAsync` now names `software-co`, which the tests keep seeding; `run.ps1` gained `-Scenario` and its default seed root follows it. The Helper's failing day is written only when the Feed names the Helper. |
| 2026-11-27 | `HOME-0004` reaches Needs You with its Proof complete, as the household process asks: Hattie's Evidence line on the Task and her review of `Boiler-Repair-Quotes.md`, after Ravi wrote it, in the note's History (`SoftwareCoHome.DocHistory`, seeded in both scenarios). Before, Accept was locked at 0 of 2. |
| 2026-11-27 | A radar item can belong to a Project (`SeedRadarItem.Project`), stored under that Project's scope key. Hattie's consent-form item moved into Kids and School, and a second one joined it: "Museum trip: Mia is back at 15:30, Sam collects" (+6 days, `HOME-0019`). The Kids and School Project's Feed now has a radar, and the Team's Feed shows both with Ravi's heads-up. SEED-SF-3 changed to match. |
| 2026-11-28 | Added SEED-AV-7: every Project now has its own avatar colour in `_project.md`. Without one, all Projects drew the same Theme accent in the Teams sidebar. |
| 2026-11-28 | Added SEED-DEV-10: Storefront gets two radar items, Priya's "Next release from main" in Checkout (+6 days) and Jonas's heads-up in Accessibility that Checkout has not had its contrast audit yet, so a development Team's Feed opens on Worth knowing too. `SoftwareCoStorefront.Checkout` and `Accessibility` became internal for it. SEED-SF-3 changed to match. |
| 2026-11-30 | Added SEED-HOME-11 and SEED-DEV-11: two Team chats where three Agents disagree on judgement rather than facts, `Mia's skating` in Home and Family and `Product page speed` in Storefront. Rosa joins Home and Family as `health-admin`, titled Wellness Advisor (SEED-HOME-2, -8, SEED-SC-3, §9.4), so `school-feed` seeds twelve Agents (SEED-SF-2) and `software-co` twenty-one, with fourteen Team chats besides the Team Rooms (SEED-SC-9). A.3's printed summary now names the default scenario's. |
