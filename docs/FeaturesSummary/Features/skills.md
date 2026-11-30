# Skills

A **Skill** is a folder of Markdown instructions an Agent reads when it needs them. For step-by-step help, see the
[User Guide](../../UserGuide/skills.md).

[Back to Features & Capabilities](../Features-&-Capabilities.md) · 📖 [In more detail](#in-more-detail) for rules, limits and fixes

## Use the built-in Skills

| Skill | What it's for |
| --- | --- |
| `team-building` | Assembling a Team |
| `team-rollup` | Summarising across Teams |
| `huddle-guide` | Answering the Human's questions about Huddle itself from the User Guide. The Chief of Staff holds it |
| `team-management` | Managing a Team |
| `request-confirmation` | Confirming a Request your Team filed once the other Team has finished it. Every role that verifies holds it |
| `retrospective` | Running a retro |
| `ingest` | Proposing facts, Tasks and documents from new originals |
| `wrap-up` | Proposing what a session produced |
| `brain-check` | Finding drift and filing it as Tasks |
| `browser-check` | Driving a web page in a browser to verify a Task. A Development Team's QA engineer and manager hold it |
| `install-skill` | Fetching or updating a Skill you ask for, asking you first. The Chief of Staff holds it |

Assign a Skill on an Agent's card. You can override a built-in Skill file by file and restore it later.

### The Skills list on an Agent's card

The card's **Skills** section lists the Skills you can tick now and, under **Not downloaded**, the ones that are not on
this computer yet, each with a **Get more** link. A hire goes ahead without a Skill that is not on this computer.

## Write your own

Create `Skills/<name>/SKILL.md`, then assign it to an Agent. Skills have no editor in the app, so you create a
folder under `Skills/` in your data folder:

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
Start with what the user can now do. One bullet per change.
```

> [!TIP]
> Huddle picks up a new or changed Skill within a second. Editing one restarts nobody, and Agents read the current
> text next time they open it.

## Add Skills from elsewhere

> [!NOTE]
> Huddle never downloads Skills itself. Your Chief of Staff, or an AI tool such as Claude Code or Codex, fetches
> them and adds a pointer to Huddle's `SKILLS.md` list.

For a recommended Skill, ask your Chief of Staff. **Catalog**, in
**Settings > Skills**, lists the Skills in your catalogs by the repository they come from, and **Ask Chief of Staff to
install** sends the request.
**Ask Chief of Staff to update** and **Ask Chief of Staff to remove** do the same for the Skills you already downloaded from a repository.
The Chief of Staff is told to say what it would change and to wait for your yes.

To add a repository that no catalog lists yet, paste its link into **Get more skills here or manage existing**. The Chief of Staff lists its Skills
under **Catalog** and installs none of them.

Once a Skill is installed, the Chief of Staff can add it to roles in the hiring pool, so Agents hired into them from
then on get it. It is told to suggest the roles and wait for your yes.

For a Skill from a link or folder, ask the Chief of Staff in its Room. Your own AI tool can also add Skills
by following `InstallSkillPack.md` in your data folder.

Huddle then checks every file and shows each Skill's state in **Settings > Skills**, such as **Not
downloaded**, **Update available** or **Broken**. Whatever passes the checks is ready to use at once.

![The installed Skills with a Search Skills box, a State filter, a Show hidden switch and, under a Built in group heading, three Skills, each with its description, its state and the Agents using it.](../../images/components/skills-table-toolbar.png)

*The installed Skills, with the search box, State filter, Show hidden switch and the Built in group.*

The **Installed** tab groups your Skills by where they come from. The **Catalog** tab lists more Skills you can get.

## Good to know

Every entry in the shipped catalog but one holds a hash of its Skill's folder, so a fetched Skill that differs from the
version Huddle pins shows as altered. The exception is `garrytan/gstack/gstack`, which is a whole repository.

## In more detail

### What assigning a Skill does

Huddle adds the Skill to the Agent's file. An Agent that is already working keeps working, and is told about the new
Skill on its next turn; it restarts only if it held no Skill when it started or the Skill gives it new tools. A Skill
built into Huddle that the Agent's role uses is always on and never has to be assigned. The Agent's prompt lists each
Skill's name and description, and it reads the full text when its work calls for it. This keeps its main instructions
short.

### Confirming a Request

A Request is a Task your Team filed into another Team's backlog. The other Team moves it to **Done**, but it closes
only when your Team confirms it was delivered as asked. `request-confirmation` is how the QA, a checker or a
reviewer does that, and the Team that did the work can't confirm its own.

### Checking a web page

`browser-check` is for the Agent that verifies a Task whose acceptance names a web page or a UI. It grants no
tools, and it is separate from the Agent's own browser. The Agent writes a short script in a scratch folder
outside the repository, so the tree it checks stays clean, and drives an Edge or Chrome that is already
installed. It opens the app on `localhost` only, acts as a person would and checks what changed after each step.
A step that does nothing counts as a failure, and the result is recorded as Evidence on the Task.

### Writing a Skill

The folder and file layout are in the example under [Write your own](#write-your-own). These rules apply to it:

| Rule | Detail |
| --- | --- |
| `name` | Lower-case words joined by `-`, equal to the folder name |
| `description` | Required. Keep it under 300 characters, because over 500 is an error |
| Files | Only `.md` files directly in the folder count, up to 64 KB each. Sub-folders are ignored |

### Changing a built-in Skill

Create `Skills/<name>/` and put a file of the same name in it, such as `onboarding.md`. Your file replaces that one
file, and the others still come from the built-in version.

**Restore default**, in the Skill's **⋯** menu, asks first and then deletes your whole `Skills/<name>/` folder,
including any extra files you added.

### What each state means

| You see | It means | What to do |
| --- | --- | --- |
| **Not downloaded** | A catalog lists the Skill, and it has no folder here | Open **Catalog** and ask your Chief of Staff to install it |
| **Update available** | Your AI tool's files differ from the copies Agents use | Select **Review update** to see what changed and apply it |
| **Broken** | A check failed, or a pointer leads nowhere | Select **Copy fix prompt** and paste it into your AI tool |

### Adding Skills step by step

1. Ask the Chief of Staff in its Room, and give the link or folder where the Skills are. For a Skill listed under
   **Catalog**, open its repository, tick it and select **Ask Chief of Staff to install** instead.
2. Answer yes when it says what it would fetch. It is told to download nothing before that.
3. When it finishes, a message says what's ready, and **Show** takes you there.

Giving an Agent a Skill copies it to `Skills/`, so later changes reach the Agent only when you apply an update.

### Provenance

An installed Skill keeps a `.source.json` file recording where it came from. Its provenance line shows the Source,
repository and licence, and a **modified locally** chip if the folder changed since the copy. Your own Skills show
"Yours", and shipped ones show "Built in".

### The Skills page

| Tab | What's there |
| --- | --- |
| **Installed** | The Skills on your computer, grouped by where they come from, with description, state and the Agents using them. Search by name, filter by **State**, or turn on **Show hidden**. **Reload** rereads everything, and **Problems** lists what failed |
| **Catalog** | Catalog Skills by repository, each with its description; **Ask Chief of Staff to install** for the Skills you pick from a repository; **Ask Chief of Staff to update** or **to remove** a repository's downloads; a link box to list another repository |

A Source can be a GitHub repository, another Git server or a local folder. You can pick another Skill Sources
folder, which you can share with another Huddle.

Removing a Source removes its catalogs and notes folder, and downloaded Skills stay. Withdrawn Skills can't go to new hires, and Agents who
already have them keep working and are flagged.

### Choosing how many Skills

An Agent's card warns when it has more Skills than advised, or when two share a catalog sub-category. A warning stops
nothing. See [Agents](agents.md#agents-hired-from-a-role).

### If something goes wrong

| Symptom | Cause and fix |
| --- | --- |
| A new Skill doesn't show | Check **Problems** on the **Installed** tab. The `name` must match the folder name |
| An import says the Skill already exists | The name belongs to a built-in Skill or another source. Nothing was changed |
