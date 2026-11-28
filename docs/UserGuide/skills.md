# 🧩 Giving Agents Skills

Part of the [Huddle user guide](../Huddle.UserGuide.md).

A **Skill** is a folder of Markdown instructions that an Agent reads only when
it needs them, such as how to build a team or how to write a release note. It
keeps the Agent's main instructions short.

[Assigning a Skill](#assigning-a-skill) · [Writing your own Skill](#writing-your-own-skill) · [Changing a built-in Skill](#changing-a-built-in-skill) · [Adding Skills with your AI tool](#adding-skills-with-your-ai-tool) · [The Recommended tab](#the-recommended-tab) · [The Skills tab](#the-skills-tab) · [The Packs tab](#the-packs-tab) · [The Sources tab](#the-sources-tab)

## Assigning a Skill

On an Agent's Edit card, pick Skills in the **Skills** list and save.

**In the background:** Huddle writes `skills: ['a', 'b']` into the Agent's
`<Name>.md` and restarts it. The Agent's system prompt then lists each Skill's
name and description, and it gets the `read_skill` tool to read them.

## Writing your own Skill

Skills have no editor in the app. Create a folder under `Skills/` in the data
root:

```text
App_Data/Skills/release-notes/
├── SKILL.md
└── examples.md
```

```markdown
---
name: release-notes
description: How to write release notes for the Business team's product updates.
---
Start with what the user can now do. One bullet per change. ...
```

| Rule | Detail |
| --- | --- |
| `name` | Lower-case words joined by `-`, equal to the folder name. |
| `description` | Required. Keep it under 300 characters; over 500 is an error. |
| Files | Only `.md` files directly in the folder count, up to 64 KB each. Sub-folders are ignored. |

Huddle watches `Skills/` and picks up a new or changed Skill within a second.
Editing a Skill does not restart anyone. Agents read the current text the
next time they call `read_skill`. Check the **Skills** tab of **Settings › Skills**
for problems: an invalid Skill is listed under **Problems** with the reason.

## Changing a built-in Skill

Huddle ships eleven Skills:

- `team-building` and `team-rollup`, used by the Chief of Staff;
- `huddle-guide`, used by the Chief of Staff to answer your questions about Huddle itself.
  Its pages are this user guide, so a change to the guide changes what the Chief of Staff reads;
- `install-skill`, used by the Chief of Staff to fetch a Skill when you ask for one;
- `team-management`, used by Team managers to see other Teams, file and triage Requests,
  answer and close a Task that only asks a question, and propose Sprints;
- `request-confirmation`, used by whoever verifies on a Team to confirm a Request their Team filed;
- `retrospective`, used by the Retro agent;
- `ingest`, `wrap-up` and `brain-check`, which keep a [Second Brain](second-brain.md#keeping-it-tidy) tidy;
- `browser-check`, used by a Development Team's QA Engineer (and its manager when no QA is hired) to drive a web page with Playwright when the acceptance names a UI.

To change one,
create `Skills/<name>/` (for example `Skills/team-building/`) and put a file of the
same name in it, for example `onboarding.md`. Your file replaces that one file; the
others still come from the built-in version. On the **Skills** tab, **Restore default** in the
Skill's **⋯** menu deletes your whole `Skills/<name>/` folder,
including any extra files you added. It asks **Restore default?** first; the
dialog's **Restore default** button confirms.

## Adding Skills with your AI tool

Huddle does not download Skills; your AI tool does, for example Claude Code or Codex. It signs in where it needs to, fetches the Skills wherever it likes, and adds a pointer to a list called SKILLS.md in Huddle's Skill Sources folder. Huddle reads that list, checks every file it points to, and shows the result in **Settings › Skills**. Whatever passes the checks is ready to use at once; there is no approval step.

For a Skill that a catalog already lists, your Chief of Staff can be that tool: see [The Recommended tab](#the-recommended-tab). It is told to say what it would download and to wait for your yes first.

To add Skills, open **Settings › Skills**, select **Add with your AI tool** on the **Packs** tab, say where the Skills are, and select **Copy prompt**. Paste the prompt into your AI tool. When it finishes, a message says what is ready, and **Show** takes you to it. **Import skill** on the **Skills** tab does the same for a single Skill from a link or folder.

When you give an Agent a Skill, Huddle copies it into `Skills/` and the Agent uses that copy. Later changes to the AI tool's files reach the Agent only when you apply an update.

| You see | It means | What to do |
| --- | --- | --- |
| **Not downloaded** | A catalog or Pack lists the Skill, but it has no folder on this computer. | Select **Copy prompt** and paste it into your AI tool. |
| **Update available** | The files your AI tool has now differ from the copies Agents use. | Select **Review update** to see what changed and apply it. |
| **Needs setup** | A hire card or draft names a Pack or Skill that is not ready. | Select **Copy prompt** on the card. The card turns ready by itself when the AI tool finishes. |
| **Broken** | A check failed or a pointer leads nowhere. | Select **Copy fix prompt** and paste it into your AI tool. |

An installed Skill keeps a `.source.json` file in its folder, which records where it came from. Wherever the Skill appears, its provenance line shows the Source, repository, commit and licence. If the folder has changed since the copy, the line also shows a **modified locally** chip. A Skill you wrote yourself shows "Yours", and a shipped one shows "Built in".

**Example:** Emre adds the MSBuild Authoring pack to Jane's card. The
pack's Skills join hers, and the card's warnings, described under
[Packs, setup warnings and the Process step](agents.md#packs-setup-warnings-and-the-process-step),
show whether the set now crowds or overlaps.

## The Recommended tab

A recommended Skill is one that a catalog lists, shown here under the Source it comes from. Open a catalog to see its Skills, and point at a name to read what it does. Ask Chief of Staff to Install sends your request to your Chief of Staff, who is told to say what it would download and wait for your yes. Once a Source has a downloaded Skill, you can also ask it to check that Source for updates. Huddle itself never downloads Skills; the Chief of Staff does, with its own tools.

Each catalog is a panel under its Source. A Skill already on this computer says **Downloaded** instead of showing the button, one from a withdrawn Source says **Withdrawn**, and a Skill you hid is left out. Installing a Skill does not give it to any Agent: you do that on the Agent's Edit card.

Selecting **Ask Chief of Staff to Install** opens your Room with the Chief of Staff and posts the request there as your own message. Reply in that Room to say yes or no. Downloaded Skills go in the `downloads` folder inside the Skill Sources folder. With no Chief of Staff, the buttons are off.

A Source with a downloaded Skill has **Ask Chief of Staff to check for updates** on its heading. It posts that Source's downloaded Skills in your Room with the Chief of Staff, who is told to compare them with the latest and to change nothing yet. If something changed, it is to say which Skills, the new commit and any licence change, and wait for your yes. After the update, a Skill that an Agent already has shows **Update available** on [the Skills tab](#the-skills-tab); select **Review update** in its menu to give the Agents the new files.

## The Skills tab

A Skill is a folder of instructions that an Agent reads when its work calls for it. This list shows every Skill Huddle knows about: built in, fetched by your AI tool, or listed in a catalog but not on this computer yet. A Skill marked Not downloaded has no folder here; Copy prompt gives your AI tool what it needs to fetch it. Huddle never downloads Skills itself. Giving an Agent a Skill copies it to that Agent, so later changes reach it only when you apply an update.

Each row shows the Skill's name and description, where it came from, its state and the Agents that use it. Search by name, narrow the list with the **State** filter, or turn on **Show hidden** to see what you hid. The **⋯** menu on a row offers **Copy prompt**, **Hide** or **Unhide**, **Show catalog in Library** and, for a built-in Skill you changed, **Restore default**.

**Reload** reads SKILLS.md and every file it points to again, right now. **Problems** at the bottom lists what failed a check, with the file and the fix.

## The Packs tab

A Pack is a named set of Skills for some roles, such as MSBuild Authoring. Choosing a Pack on an Agent gives it all the Pack's Skills at once and tells its manager when to use them. Packs come from SKILLS.md, a list your AI tool keeps; Huddle never fetches one itself. To add one, select Add with your AI tool, say where it is, and paste the prompt into Claude Code, Codex or a similar tool. Whatever passes Huddle's checks is ready to use at once; there is no approval step.

Each card shows the Pack's title, version and state, its Source, how many Skills it holds, when it was last updated and the roles it is for. A line under the title says what is wrong when something is. **Details** shows where the Pack came from, each Skill with its licence and warnings, and the notes your AI tool kept.

A card marked **New** appeared since you last left this tab. **Check for updates** opens a prompt that asks your AI tool to look for newer versions. **Hide** leaves a Pack out of lists; Agents who have it keep it.

## The Sources tab

A Source is one place Skills come from: a GitHub repository, another Git server or a folder on this computer. Your AI tool keeps notes for each Source on how it found and fetched it, so the next update starts from what it learned. Everything here lives in the Skill Sources folder, which you can share with another Huddle. Removing a Source removes its notes and rows, but never the clone itself. Your AI tool reads the install file first; Copy path copies its location.

The tab shows the install file and this computer's name, the Skill Sources folder with **Change…** to choose another, one row per Source and one row per catalog. A Source its owner deprecated, withdrew or moved says so on its row, in words. Withdrawn Skills cannot be given to new hires; Agents who already have them keep working and are flagged.

## See also

- [Agents](agents.md): giving a Skill or a Pack on an Agent's card.
- [Second Brain](second-brain.md): the Skills that keep it tidy.
- [Settings](settings.md): the **Skills** tab among the other Settings tabs.
