# Skill Sources: SKILLS.md, the AI tool, updates, the move and shared folders

Prove in a real browser and on real disks what the automated suite cannot: that a real AI tool can follow `InstallSkillPack.md` and Huddle notices its work by itself; that choosing a Skill copies it and changes an Agent; that an update is noticed and applied; that the one-time move turns a real old data folder into `SKILLS.md` without changing any Agent; and that a shared folder, an unplugged drive and a withdrawn Source behave as the [Skill Packs design](../../Huddle.SkillPacks-Specifications.md) says, less its Packs, which were removed on 2026-11-29 ([ADR-0112](../../adr/0112-packs-are-removed-and-a-role-names-its-skills.md)). Huddle itself never downloads anything in this area: the AI tool does.

**7 tests** · 6 free, 1 paid 💰 · about 2.5 hours. Written 2026-10-18 and rewritten without Packs on 2026-11-29; **not yet run by a person**.

## Run record

On 2026-10-18 an agent ran the move half of SKILLPACKS-04 on a copy of this computer's src\Huddle.App\App_Data (0.6 MB, two Agents, no imported Skills, no Packs of the user's own), starting the built app as a process with Team:SkillsRepositoryDir at E:\Repos\skills (Packs and that setting have since been removed). It wrote SKILLS.md, six catalogs holding 263 Skills (two duplicates omitted), the Sources local/skills and local/my-packs, two Packs rows for this computer and a report with no problems; no Agent file changed. The snackbar, the second start and the other six tests were not run. A person still has to run all seven, and SKILLPACKS-04 on an older data folder that has imported Skills and Packs of its own.

Read [the manual test script](../manual-tests.md) first, then [Common procedures](common.md), which defines the terminals, procedures and oracles this page names. Both are assumed below.

Background, if you need it: [the Skill Packs design](../../Huddle.SkillPacks-Specifications.md) (§6.7 `InstallSkillPack.md`, §6.9 Settings › Skills, §6.13 the move, §8.2 per-computer paths, §8.4 noticing an update, §13 the end-to-end flow) and the User Guide's "Adding Skills".

## Setup

Run [`P-BUILD`](common.md#p-build). This area adds:

1. **Use a data folder of its own**, so nothing here touches your everyday install. In `T-A`, before [`P-LAUNCH-FREE`](common.md#p-launch-free), set `$env:Team__DataDir = 'C:\seeds\huddle\skillpacks\data'`. `<data>` below means that folder, and `<ss>` means `<data>\SkillSources`, the Skill Sources folder.
2. **A Skills clone to point at.** Have a local clone of a public Skills repository, such as `git clone https://github.com/anthropics/skills C:\seeds\huddle\skillpacks\clones\anthropics-skills`. The AI tool may make its own; this one is for the tests that edit files by hand.
3. **The validator.** `huddle-packs` is built beside the app by `P-BUILD`. `InstallSkillPack.md` names the exact command; use that one.
4. **Oracles in this area** are the Settings › Skills screens, the files under `<ss>` read with [`O-FILE`](common.md#o-file), and each Source's `log.jsonl`, which says what Huddle saw and when.

## Tests

### SKILLPACKS-01 — A real AI tool adds Skills, and Huddle shows them without a reload

**Paid** 💰 · about 25 min · the AI tool's own usage, not Huddle's

*Proves the whole loop of §13 U1 with a real model: Huddle writes `InstallSkillPack.md`, the AI tool follows it, runs `huddle-packs validate`, writes `SKILLS.md` rows, and the watcher picks the result up with no restart.*

**Before you start**

- `P-LAUNCH-FREE` with Setup step 1. Huddle's own Adapters stay off; the spend is in the AI tool you use (Claude Code, Copilot or another).
- Settings › Skills has no catalog of `anthropics/skills` under **Get more** yet. If it has, name another public Skills repository.

**Steps**

1. In an editor, write this prompt with your data folder's full path: *Read `<data>\InstallSkillPack.md` and follow it to add the Skills in https://github.com/anthropics/skills.* Huddle has no button that builds this prompt for a tool outside it.
2. Open your AI tool in any folder, paste the prompt, and let it work. Answer its questions; do not edit files for it.
3. While it works, keep Settings › Skills open and do not reload the page.
4. When the AI tool says it is done, read `<ss>\SKILLS.md` and the newest lines of `<ss>\sources\github.com\anthropics\skills\log.jsonl`.

**Pass if — all of these**

- At step 1 `<data>\InstallSkillPack.md` exists, and its front matter gives the validate command.
- At step 2 the AI tool reads `InstallSkillPack.md`, runs the validate command it gives, and ends with no errors from it. Record the commands it ran, verbatim.
- At step 3, without a reload, a catalog for the repository appears under **Get more**. Any Skill the tool downloaded appears under **Your Skills** with the *New* chip, with a success snackbar *"{name} is ready"* (or *"N Skills are ready"*) with a **Show** action.
- At step 4 `SKILLS.md` has a Catalogs row the AI tool added, and `log.jsonl` has a `row-appeared` line naming this computer.

**Fail if — any of these**

- Huddle itself made a network request for the Skills (it never downloads).
- The catalog appears only after a reload or a restart.

### SKILLPACKS-02 — Choosing a Skill copies it, then changes the Agent

**Free** · about 15 min

*Proves §13 U2 for one Skill: ticking a Skill that is not yet in `Skills/` on an Agent's card copies it into `<data>\Skills\` with a `.source.json` before the Agent's file changes.*

**Before you start**

- `<ss>` holds a catalog with a downloaded Skill (SKILLPACKS-01 can leave one) that has no folder in `<data>\Skills\` yet.
- An Agent exists.

**Steps**

1. Open the Agent's card and select **Edit**. Under **Skills**, tick that Skill.
2. Select **Save**.
3. Read `<data>\Skills\` and the Agent's `.md` with `O-FILE`.

**Pass if — all of these**

- At step 1 the Skill is captioned *"Huddle copies it into Skills/ when you save."*
- At step 3 the Skill has a folder in `<data>\Skills\` holding `SKILL.md` and a `.source.json` naming the Source and `copiedFrom`.
- The Agent's frontmatter lists the Skill under `skills`.
- The Skill's row under **Your Skills** names the Agent under **Used by**.

### SKILLPACKS-03 — A changed Skill shows Update available, and Review update copies it

**Free** · about 20 min

*Proves §13 U3 and U4 and §8.4: a Skill file changed at its pointer marks the Skill **Update available** and changes nothing else; **Review update** copies the files only after you confirm.*

**Before you start**

- SKILLPACKS-02 has passed, so an Agent holds the Skill.
- Find the Skill's pointer folder: its `path` in its catalog file under `<ss>`.

**Steps**

1. In the pointer folder, add one line to the end of that Skill's `SKILL.md` body and save.
2. Wait up to ten seconds with Settings › Skills open.
3. Read the copy in `<data>\Skills\<name>\SKILL.md`.
4. In the Skill's row, open **⋯** and select **Review update**. Read the dialog, then select **Update**.
5. Read the copy again, and the Agent's `.md`.

**Pass if — all of these**

- At step 2 the row shows *Update available*. No Agent restarts.
- At step 3 the copy does **not** have the new line yet.
- At step 4 the dialog lists the Skill under *Skill files that change for everyone*, with *"Used by {Agent}. Their copy changes as soon as you update; they do not restart."*, and no checkbox.
- At step 5 the copy has the new line, the Agent's `.md` is unchanged, and the row is back to its usable state.

### SKILLPACKS-04 — The move turns a copy of a real data folder into SKILLS.md and changes no Agent

**Free** · about 30 min

*Proves §6.13 and §13 U5 against real data, which the automated tests only approximate: the old `SkillPacks/` and catalog become `SKILLS.md`, six catalogs and the Sources `local/skills` and `local/my-packs`, and no Agent file changes.*

**Before you start**

- Stop every Huddle ([`P-STOP`](common.md#p-stop)).
- Copy a **real** `App_Data` from before Skill Packs, one that has imported Skills, to `C:\seeds\huddle\skillpacks\real`. Never run this on the original.
- In `T-B`, hash every Agent file in the copy: `Get-ChildItem C:\seeds\huddle\skillpacks\real\Agents -Recurse -Filter *.md | Get-FileHash | Export-Csv C:\seeds\huddle\skillpacks\before.csv`.

**Steps**

1. In `T-A` set `$env:Team__DataDir = 'C:\seeds\huddle\skillpacks\real'`. Run `P-LAUNCH-FREE`.
2. Open Settings › Skills. Read the snackbar.
3. Read `real\SkillSources\SKILLS.md`, list `real\SkillSources\catalogs\` and `real\SkillSources\sources\`, and read `real\skill-sources-move.json`.
4. Hash the Agent files again into `after.csv` and compare: `Compare-Object (Import-Csv C:\seeds\huddle\skillpacks\before.csv) (Import-Csv C:\seeds\huddle\skillpacks\after.csv) -Property Hash,Path`.
5. `P-STOP`, start again the same way, and open Settings › Skills.

**Pass if — all of these**

- At step 2 the snackbar reads *"Skills moved to SKILLS.md"*, possibly with *"· N could not be moved"* or *"· N Skills no longer grant tools"*; it has **Show**, except when something could not be moved. Record it verbatim.
- At step 3 `SKILLS.md` exists, `catalogs\` has one `.skillcatalog.json` file for each repository (six when you had imported nothing), and `sources\` has a folder for each. Every problem in `skill-sources-move.json` names a file and a reason.
- At step 3 **Your Skills** shows no *New* chip for what the move wrote.
- At step 4 `Compare-Object` prints nothing: no Agent file changed.
- At step 5 there is no move snackbar and `SKILLS.md` is unchanged: the move ran once.

**Record** the source data folder's age and size, the snackbar text and the problem count in the tracker's Notes. The design asks for this run before release.

### SKILLPACKS-05 — Two Huddles share one Skill Sources folder, each with its own paths

**Free** · about 30 min

*Proves §8.2 and the shared-folder limit: two computers (here, two Huddles with different `Team:ComputerName`) read one `SKILLS.md`, a per-computer path resolves for each, and a path for one computer shows **Not downloaded** on the other.*

**Before you start**

- SKILLPACKS-01 or -04 has left a `<ss>` with at least one catalog row.
- Two terminals, `T-A` and `T-B`, and a second data folder `C:\seeds\huddle\skillpacks\data2`.

**Steps**

1. In `T-A`: `$env:Team__ComputerName = 'DESK-01'`, the data folder from Setup step 1, then `P-LAUNCH-FREE`.
2. In `T-B`: `$env:Team__ComputerName = 'LAPTOP'`, `$env:Team__DataDir = 'C:\seeds\huddle\skillpacks\data2'`, `$env:Team__SkillSourcesDir = '<ss>'` (the full path), then `dotnet run --project src/Huddle.App --urls http://localhost:5101` with the `P-LAUNCH-FREE` guard set.
3. In one `.skillcatalog.json` under `<ss>\catalogs\`, pick a Skill that has a `path`. On 5101, tick it on an Agent's card and **Save**, so `data2\Skills\` holds a copy. Then make its path per computer: `"path": { "DESK-01": "<the path it had>", "LAPTOP": "C:\\does\\not\\exist" }`. Save.
4. Open Settings › Skills on both, read the **Skill Sources stored at** line under **Get more**, and find that Skill under **Your Skills**.
5. On 5101, open the Skill's **⋯** and select **Copy prompt**. Paste it into an editor.
6. Read the front matter of `<data>\InstallSkillPack.md` and of `data2\InstallSkillPack.md`.

**Pass if — all of these**

- At step 4 both pages show the same downloads path, inside the same Skill Sources folder.
- On 5100 the Skill is usable; on 5101 the same Skill shows **Not downloaded**.
- At step 5 the prompt names the Skill and its catalog, and asks for "this computer's entry if the catalog is shared".
- At step 6 each install file names its own computer and the same Skill Sources folder.
- 5101 did not run the move (`data2` has no `skill-sources-move.json`), as known-limits.md says.

### SKILLPACKS-06 — A pointer on an unplugged drive shows Not downloaded, and Agents keep working

**Free** · about 15 min

*Proves §8.5 and the watcher's polling: a pointer whose drive goes away turns **Not downloaded** without an error page or a crash, Agents keep their copies, and the drive coming back restores it.*

**Before you start**

- A USB drive, or a `subst` drive in `T-B`: `subst S: C:\seeds\huddle\skillpacks\clones`.
- A catalog whose Skill pointers are on that drive, and an Agent holding one of its Skills (copied, as in SKILLPACKS-02).
- `P-LAUNCH-FREE`.

**Steps**

1. With Settings › Skills › Skills open, unplug the drive (or `subst S: /d`).
2. Wait up to thirty seconds. Select **Reload** if nothing has changed.
3. Open the Agent's card and check its Skills.
4. Plug the drive back in (or `subst S: C:\seeds\huddle\skillpacks\clones`) and wait again.

**Pass if — all of these**

- At step 2 the Skill the Agent holds shows **Not downloaded** under **Your Skills**, and the drive's other Skills leave that list; the page does not error and the log has no unhandled exception.
- At step 3 the Agent still lists the Skill, and `<data>\Skills\<name>\` is still there.
- At step 4 the Skills return to their usable state without a restart.

### SKILLPACKS-07 — A withdrawn Source blocks a new hire, and its holders keep working

**Free** · about 15 min

*Proves §13 U13: a Source marked withdrawn stops anyone new from getting a Skill of it that is not copied yet, says why, and leaves the Agents who hold its Skills with their copies and a warning.*

**Before you start**

- SKILLPACKS-02 has passed: an Agent in a Team holds a Skill from the Source.
- A role of your own (Build a team, **Add a role**) names a second Skill of that Source, downloaded but with no folder in `<data>\Skills\`.
- `P-LAUNCH-FREE`.

**Steps**

1. In `<ss>\sources\<source>\source.json`, set `"status": "withdrawn"` and `"statusReason": "Licence changed."`. Save.
2. Open Settings › Skills and read the Source's heading under **Get more**.
3. Open Build a team and add your role to the draft roster.
4. Open the Team of the existing holder and read its roster card.

**Pass if — all of these**

- At step 2 the Source's heading shows a *Withdrawn* chip and *"Withdrawn: Licence changed."*
- At step 3 the draft card's Needs setup line reads *Skill "{name}" was withdrawn by its Source: Licence changed.* with *"Edit the draft to drop it."*, and **Approve & hire** stays off while it is on the roster.
- At step 4 the holder is warned that the Skill was withdrawn by its Source, still has it, and `<data>\Skills\` is unchanged.

**Fail if — any of these**

- Any file under `<data>\Skills\` was deleted.
