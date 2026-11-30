# 👥 Organising Teams and Projects

Part of the [Huddle user guide](../Huddle.UserGuide.md).

Create, edit, duplicate, rename and archive Teams and Projects, and add or remove a Team's members.

[Creating a Team](#creating-a-team) · [Adding and removing members](#adding-and-removing-members) · [Creating a Project](#creating-a-project) · [Renaming, archiving and deleting Teams and Projects](#renaming-archiving-and-deleting-teams-and-projects) · [The Team and Project pages](#the-team-and-project-pages)

## Creating a Team

Select **Teams** in the Activity bar, then **Build a team** at the bottom of the Teams group, and follow its four steps;
see [Building a team with the Chief of Staff](hiring.md#building-a-team-with-the-chief-of-staff).
Approving the last step creates the Team folder and hires the Agents you drafted.

**In the background:** Huddle creates the folder `Teams/<Team>/`, with `raw/`,
`memory/` and `outputs/`, and writes the Team's `_team.md`. A Team of a type also
gets the type's process as `AGENTS.md`, and its gates and schedules in `_team.md`.
No other Agent restarts.

Team names cannot contain `,` `;` `[` `]`, cannot start with `_` or `.`, and
must follow the Library file-name rules (no `/ \ : < > " | ? *`, no trailing dot
or space, no Windows device names like `CON`). Names are unique regardless of
case.

## Adding and removing members

Open the Team, then the **Agents** tab. It shows the **Roster**: an **Add an Agent**
tile first, then the Team's Agents (each with the presence badge on its avatar and the words
**On the Team**) and any new drafts after them.

- **Add an Agent** turns into three choices when you point at it, tab to it or tap it:
  - **From roles catalog** opens a window of **Roles**, the role cards you hire from, as
    in Build a team's **Hire** step, with the **Team types** filter. **Add** on a role
    closes the window and puts a new draft Agent for it on the roster.
  - **From other teams** opens a window of every Agent not on this Team, under the Teams
    they are in, with the Agents in no Team last. Pick one and it goes on the roster as
    **New**; on save it joins this Team and stays in its other Teams too. **Remove**
    takes it off again before you save.
  - **From scratch** opens a blank **New agent** card. **Save draft** puts that Agent on
    the roster as a draft, hired into this Team when you save.

  Close any of these windows to add nobody.
- **Edit** on a member opens their Agent card, which saves at once.
- **Recommended missing skills:** shows on a member's card when its role recommends a Skill the
  Agent does not hold; a Skill never stops a hire, and one installed later is not given to Agents
  already hired. Skills built into Huddle (the ones for confirming a request or running a Second Brain, for
  example) are never listed: an Agent whose role uses one always has it. A line above the roster says how
  many Agents are missing recommended skills. The Skills follow the label on one line, separated
  by commas, in the role's order, each as `source:name` such as `cooklang/cooklang-skills:meal-planning`
  so you can see where to get it; one followed by **(not available)** is broken or withdrawn. Under
  them, **Get missing…** opens [Skills › Get more](skills.md#get-more). Nothing on the card gives the
  Agent a Skill: ask your Chief of Staff, or tick the Skill in the list on the Agent's **Edit** card
  (which restarts that Agent). The warning goes once the Agent holds the Skill.
- **Message** opens this Team's own one-to-one Room with that member. It shows once the
  member has connected at least once.
- **Remove** opens a menu: **Remove from team** takes the member off this Team and keeps
  the Agent; **Delete agent** deletes them. Either marks the card until you save,
  and **Undo** clears the mark.
- **Manager** picks who manages the Team, from the members and drafts in a manager role.

Nothing changes until **Save changes**, which is off until something did and while the
manager is marked to go with nobody chosen instead. It asks first when anyone will be
deleted, then hires the new drafts, adds the Agents from other Teams, makes the chosen
member the manager, takes the leaving members off the Team, deletes the marked Agents,
and redraws the tab.

**In the background:** removing from a Team rewrites only the `teams:` line in that
Agent's `<Name>.md`, then saves. The Agent restarts and loses its
conversation memory. Removing the last member does **not** delete the Team folder. The
Team stays, marked **No Agents**.

> [!CAUTION]
> Close any open Agent Edit card before adding or removing members. A card
> saves its whole text, so saving a card that was open during the membership
> change puts the old `teams:` line back.

## Creating a Project

On a Team row in the sidebar's **Teams** view, open More (⋮) and select **New project**. Or, in the
Team's **Library** tab, open a Team folder's menu and select **New project**.

**In the background:** Huddle creates `Teams/<Team>/<Project>/`. `memory` is
reserved, and so are names starting with `_` or `.`.

Any folder you create directly inside a Team folder, from the Library or your
file manager, becomes a Project too. There is no separate Project record.

The Team's manager, and the Chief of Staff in any Team, can also create a Project, for
work too large for a few Tasks. They don't ask you first, but they tell you what they
started and why. Renaming and archiving a Project stay yours.

## Renaming, archiving and deleting Teams and Projects

Huddle renames and archives Teams and Projects; it does not delete them.

- **Rename (Beta).** Renaming is experimental: it isn't entirely stable yet, and it
  isn't recommended. Choose **Rename** on a Team's **Details** tab, or
  from the More (⋮) menu on its row in the sidebar; a Project has the same item on
  its row and page. Huddle lists every consequence beside the button and in the confirmation before it
  changes anything, rewrites every stored copy of the name, and posts one line in
  the Team Room. The old name keeps working for reads and links (ADR-0084). A folder
  you rename by hand in Explorer is not a rename: Huddle reads it as one Team gone
  and another new.
- **Archive.** To retire a Team or a Project, see
  [Archiving a Team or a Project](second-brain.md#archiving-a-team-or-a-project). Nothing is
  deleted, and **Restore** on the [Archived page](second-brain.md#the-archived-page) brings it back.
- **Delete.** The Library still refuses to move or delete Team and Project folders.

## The Team and Project pages

Select **Teams** in the Activity bar, then a Team or Project in the sidebar.

| Tab | On a Team page | On a Project page |
| --- | --- | --- |
| **Agents** | The role cards and the roster of members, with status, Edit, Message and Remove, and **Save changes**. See [Adding and removing members](#adding-and-removing-members). | Not shown. Projects are worked by the Team. |
| **Library** | The Library, scoped to `Teams/<Team>/`, with **New note** and a file-name search. | Not shown. See below. |
| **Process** | The Team's `AGENTS.md` with an **Edit** button and a switch for each gate. | The Project's **One Task at a time** setting. |
| **Manager playbook**, **Agent playbook** | One tab for each Playbook. See [Playbooks](team-process.md#playbooks). | Not shown. |
| **Details** | Last. The Team's type, name, **What it's for** and **Library folder**, and **Save changes**. See [Editing a team](#editing-a-team). | Not shown. |

A Project's files and Tasks are in the sidebar. With the Project selected, choose
**Files** under **LIBRARY** to see `Teams/<Team>/<Project>/` under the Project's
header, or a Task View under **TASKS** to see the Project's Tasks. A Team's Tasks
are in its Task Views too.

**One Task at a time.** To have only one Task In Progress at a time in each Project, switch on **One Task at a time in each Project** on the Team's **Process** tab. A Project can differ: open the Project's page and its **Process** tab, where **One Task at a time** offers **Inherit** (follow the Team), **One at a time** or **Parallel** (several at once, whatever the Team sets). A line under the choice shows what **Inherit** means today, and a Project that has never been changed keeps no file.

The Library tab is hidden when the Library is turned off (`Team:Library:Enabled`).

Only a Team with a `_team.md` has a **Process** tab, on its own page and on its Projects'
pages. It is the only tab a Project page has, so a Project of a Team without
`_team.md` shows its header and what it has spent. See
[Process and gates](team-process.md#process-and-gates).

Under a Team's title (not a Project's), the header has two more things:

- **Duplicate** copies the Team's roster into a new Team. A small dialog asks for
  the **New team name** and a **Workspace folder** (left blank, it means none,
  which is refused when the type requires one).
  - The new Team has the same team type, and each member is hired afresh under a new
    name, on the same Model, Effort, Work Mode and Adapter as the member it copies (a
    member left on the default stays on the default).
  - No memory, Library file or Task is copied, and account connectors start off.
  - A member whose role no longer exists in the type, or who was added without a role,
    is listed as skipped before you select **Open Team**.
  - A title that is taken, or a workspace folder that does not exist, is refused in
    the dialog.
- **Spent** shows what the Team's members have cost in total, one amount per
  currency. It stays blank until something was spent, and it survives restarts.

Under a Project's title, **Spent** shows what the Project's own work has cost, one
amount per currency, with the note "Counts Turns run in this Project's Rooms." It adds
up the Turns that ran in the Project's Rooms (a Task of the Project wakes its Agent in
one of them), whoever ran them, and it updates as Turns finish. A Turn in a Room outside
the Project, or in an Agent's shared session (an Adapter that keeps one session for
every Room), counts toward no Project. Deleting one of the Project's Rooms keeps what
it spent in the total. It stays blank until something was spent there; spend from before this
was recorded is not shown.

### Editing a team

A Team page's last tab, **Details**, holds the first two steps of Build a team for that
Team: **Team type** and **Team details**, then **Save changes**. The type and name can't be
changed; **What it's for** and the **Library folder** can. **Save changes** is off until a
detail changed; it writes them to the Team file and the tab stays open. The Team's members
are edited on its **Agents** tab (see
[Adding and removing members](#adding-and-removing-members)).

## See also

- [Working with Agents](agents.md): editing, renaming and removing one Agent.
- [Hiring Agents and Teams](hiring.md): Build a team, team types and hire limits.
- [Process and gates](team-process.md): a Team's `AGENTS.md` and its gate switches.
