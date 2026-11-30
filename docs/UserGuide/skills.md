# 🧩 Giving Agents Skills

Part of the [Huddle user guide](../Huddle.UserGuide.md).

A **Skill** is a folder of Markdown instructions that an Agent reads only when
it needs them, such as how to build a team or how to write a release note. It
keeps the Agent's main instructions short.

[Assigning a Skill](#assigning-a-skill) · [Writing your own Skill](#writing-your-own-skill) · [Changing a built-in Skill](#changing-a-built-in-skill) · [Adding Skills](#adding-skills) · [The Skills page](#the-skills-page)

## Assigning a Skill

On an Agent's Edit card, pick Skills in the **Skills** list and save.

**In the background:** Huddle writes `skills: ['a', 'b']` into the Agent's
`<Name>.md`. An Agent that already holds a Skill keeps working and keeps what it remembers: on its next Turn in each
Room it is told which Skills it gained or lost, with their descriptions, and it reads them with the `read_skill` tool.
Huddle restarts the Agent instead when it held no Skill before, or when a Skill gives it new tools, because both change
the tools it started with. After a restart its system prompt lists each Skill's name and description. The same holds
whether the change comes from the Edit card, your Chief of Staff or an editor.

If a Skill the Agent names does not exist when the Agent starts, the Agent starts without it and shows **Degraded**
with the Skill's name. Adding the Skill changes the message to say that it now exists, but the Agent stays
**Degraded** until you click **Restart** on the Agent's card. If it holds another Skill, it is told about the new one on
its next Turn and can read it before then.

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
next time they call `read_skill`. Check the **Installed** tab of **Settings › Skills**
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
others still come from the built-in version. On the **Installed** tab, **Restore default** in the
Skill's **⋯** menu deletes your whole `Skills/<name>/` folder,
including any extra files you added. It asks **Restore default?** first; the
dialog's **Restore default** button confirms.

## Adding Skills

Huddle does not download Skills; your Chief of Staff or another AI tool does. Whoever fetches them adds a pointer to a list called SKILLS.md in Huddle's Skill Sources folder. Huddle reads that list, checks every file it points to, and shows the result in **Settings › Skills**. Whatever passes the checks is ready to use at once; there is no approval step.

To add a Skill, ask your Chief of Staff in your Room with it and name the link or folder, or tick what a catalog already lists under [Catalog](#catalog). It is told to say what it would download and to wait for your yes first. When it has finished, a message says what is ready, and **Show** takes you to it.

Another AI tool, such as Claude Code or Codex, can do the same: ask it to follow `InstallSkillPack.md` in Huddle's data folder.

Whoever fetches is told to clone into a new temporary folder outside Huddle's data folder, to put the Skills in
`downloads` inside the Skill Sources folder unless you name another folder, and to remove its temporary files when done,
deleting only the folder it created, never by a wildcard.

After the Skills are installed, whoever fetched them can also add them to roles in the hiring pool. The Chief of Staff
is told to say which roles each Skill fits, or that none does, and to change nothing until you say yes, which is a
separate yes from the one to download. Every Agent hired into that role from then on gets the Skill.

Agents you already have get a Skill only on your yes. When the Chief of Staff asks to download Skills, it also names the
Agents you already have whose role names each one, and says which of them would restart. Say yes to all, some or none;
it gives each Agent only what you agreed to, and only Skills its own role names. An Agent hired by hand, outside a role,
gets Skills only on its Edit card.
The additions are kept in `HiringPool/rolemapping.json` in Huddle's data folder. The file only adds: it cannot take
away a Skill a role ships with or add a role. It can name one of Huddle's built-in Skills, which come with their App
Tools. It cannot give App Tools from any other Skill: a new hire goes without an added Skill that grants any, even one
you wrote yourself. A new hire also goes without an added Skill that is
neither in `Skills/` nor downloaded, and the hire is not held up for it. A role's Skills are matched by name, so the
Source written beside an addition does not choose between two Skills of one name. To undo an addition, ask the Chief of
Staff, or edit the file. What Huddle refuses or skips is listed under **Problems** on **Settings › Team Types**.

Many roles already name Skills from the Sources under **Catalog**: a Meal Planner names the Cooklang recipe Skills, for
example, and a Bookkeeper the month-end Skills from Anthropic's knowledge-work plugins. Huddle does not include those
Skills. A new hire gets one only once it is installed, and goes without it until then. An Agent already
hired is not given a Skill you install later: its card on the Team's **Agents** tab lists the recommended
Skills it lacks as one comma-separated line, each as `source:name`, with one **Get missing…** button that opens **Catalog**. Your Chief of
Staff can give an installed one to the Agent, or you can tick it on the Agent's **Edit** card.

The Skills built into Huddle are different. When an Agent's role uses one, such as confirming a request for a role
that verifies work, or the Second Brain Skills for a manager, the Agent always has it. You do not add it, it never
shows as a recommended Skill to add, and it cannot be taken away.

When you give an Agent a Skill, Huddle copies it into `Skills/` and the Agent uses that copy. Later changes to the AI tool's files reach the Agent only when you apply an update.

| You see | It means | What to do |
| --- | --- | --- |
| **Not downloaded** | A catalog lists the Skill, but it has no folder on this computer. A new hire goes without it. | Open [Catalog](#catalog), or select **Go to Catalog** in the row's **⋯** menu, and ask your Chief of Staff to install it. |
| **Update available** | The files your AI tool has now differ from the copies Agents use. | Select **Review update** to see what changed and apply it. |
| **Broken** | A check failed or a pointer leads nowhere. | Select **Copy fix prompt** and paste it into your AI tool. |

An installed Skill keeps a `.source.json` file in its folder, which records where it came from. Wherever the Skill appears, its provenance line shows the Source, repository, commit and licence. If the folder has changed since the copy, the line also shows a **modified locally** chip. A Skill you wrote yourself shows "Yours", and a shipped one shows "Built in".

**Example:** Emre gives Jane the `target-authoring` Skill on her Edit card. The
Skill joins hers, and the card's warnings, described under
[Setup warnings and the Process step](agents.md#setup-warnings-and-the-process-step),
show whether the set now crowds or overlaps.

## The Skills page

A Skill is a folder of instructions that an Agent reads when its work calls for it. Installed lists those on this computer; giving one to an Agent copies it, so later changes reach it only when you apply an update. Catalog lists what you can get: tick what you want and ask your Chief of Staff, who is told to say what it would download and wait for your yes. Huddle itself never downloads Skills.

**Installed** groups rows by source, showing each Skill's name, description, state and Agents; hover or focus a name for publisher, commit and licence. Search by name, filter by **State**, or turn on **Show hidden**. A row's **⋯** menu offers what applies, such as **Review update** or **Hide**. **Reload** reads the files again; **Problems** lists what failed a check.

On **Catalog**, each repository is one row; open it for its Skills. An installed one says **Installed**; a hidden one is left out. The others start ticked for **Ask Chief of Staff to install**. **Add** asks the Chief of Staff to list a linked repository's Skills. Installing gives a Skill to no Agent: use the Agent's Edit card.

An open row with downloads has **Ask Chief of Staff to update** and **Ask Chief of Staff to remove**, which keeps the listing and Agents' copies. A row's **⋯** menu has **Show notes** and **Remove**, which deletes its catalogs and notes. **Change…** beside **Skill Sources stored at** picks another folder, moving no files.

### Installed

The page has two tabs, **Installed** and **Catalog**. It opens on **Installed**, and a tab's label counts what is new on it. The list there is grouped by source: one group for each repository, then **Yours** for the Skills you wrote, then **Built in**. Each heading shows how many rows it holds; select it to close or open the group. The search, the **State** filter and **Show hidden** apply inside the groups, and a group with no matching row is left out. A Skill you got from a repository shows its publisher, commit and licence when you hover or focus its name.

### Catalog

Each repository the Skills come from has one row, with a line saying what it holds, the number of Skills it lists, how many you have installed, and a **New** chip when something arrived in it. The repository's name is a link: select it to see the repository on the web, in a new browser tab. Open the row to see its Skills. Point at a line to read the whole description. An open row starts with a tick-all box, how many are ticked, and the **Ask Chief of Staff to install** button with that number. Every Skill that can be installed starts ticked; the button is off when none is ticked. Selecting it opens your Room with the Chief of Staff and posts one request for those Skills there as your own message. Reply in that Room to say yes or no, for all of them or only some. Downloaded Skills go in the `downloads` folder inside the Skill Sources folder. With no Chief of Staff, the buttons are off.

Once a repository has an installed Skill, its open row has **Ask Chief of Staff to update**. It posts that repository's downloaded Skills in your Room with the Chief of Staff, who is told to compare them with the latest and to change nothing yet. If something changed, it is to say which Skills, the new commit and any licence change, and wait for your yes. After the update, a Skill that an Agent already has shows **Update available** on **Installed**; select **Review update** in its menu to give the Agents the new files.

The open row also has **Ask Chief of Staff to remove** when Skills from that repository are in the `downloads` folder. It posts those Skills in the same Room, and the Chief is told to say which folders it would delete and to wait for your yes. The repository stays listed, so you can install them again. An Agent that has one of them keeps its copy, and that Skill still shows as installed. A Skill kept anywhere else, such as in a clone of your own, is never listed for removal.

To list the Skills of another repository, paste its link into **Get more skills here or manage existing**, at the top of **Catalog**, and select **Add**, or press Enter. A page about the repository will do too. Huddle posts one request in your Room with the Chief of Staff, as your own message. The Chief finds the repository, adds a catalog for it, and tells you how many Skills it added and what it left out. It installs nothing: the new catalog appears under **Catalog**, and you choose from it as from any other.

A row's **⋯** menu acts on that repository, which Huddle also calls a Source: **Show notes** opens what your AI tool recorded, and **Remove** removes the whole Source. It first lists what it deletes: the Source's catalogs (their rows in SKILLS.md, and their files in the Skill Sources folder) and your AI tool's notes. Downloaded Skills, Agents' copies and any file outside the Skill Sources folder stay. A downloaded Skill that sits inside the Source's folder stays where it is, and the list names it. A clone you keep, named in the Source's `source.json`, stays too, unless it sits inside that Source's folder, and then the list says it goes. A Source with nothing to list keeps its row, which cannot be opened, so you can still remove it. A deprecated, withdrawn or moved Source has a chip on its row and says why inside it; a moved one has **Ask Chief of Staff to add the new place**, which asks your Chief of Staff to list the Skills of that place, when Huddle can make a web link from it. Withdrawn Skills cannot be given to new hires; Agents who already have them keep working and are flagged. A broken catalog is listed under **Problems**, with **Copy fix prompt**.

At the bottom of **Catalog**, beside **Skill Sources stored at**, **Change…** picks another Skill Sources folder, for example a synced one that another Huddle shares. It moves no files. **Use default** goes back to the folder from configuration.

## See also

- [Agents](agents.md): giving a Skill on an Agent's card.
- [Second Brain](second-brain.md): the Skills that keep it tidy.
- [Settings](settings.md): the **Skills** page among the other Settings tabs.
