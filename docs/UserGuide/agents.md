# 🤖 Working with Agents

Part of the [Huddle user guide](../Huddle.UserGuide.md).

Find, add, edit, rename, remove and restart Agents, and read their status badge.

[Status at a glance](#status-at-a-glance) · [Adding an Agent](#adding-an-agent) · [Editing an Agent](#editing-an-agent) · [Renaming an Agent](#renaming-an-agent) · [Removing an Agent](#removing-an-agent) · [Restarting an Agent](#restarting-an-agent) · [Editing the file by hand](#editing-the-file-by-hand) · [Packs, setup warnings and the Process step](#packs-setup-warnings-and-the-process-step)

Agents live in Teams. Open a Team and its **Agents** tab to see who is on it, each
with their status as a badge on the avatar. An Agent in two Teams is on both
Teams' rosters. **Add an Agent** → **From other teams** lists every Agent that is
not on the Team, grouped by Team, with the Agents in no Team under **No team**. To
find one Agent anywhere, search for its Name with Ctrl K.

## Status at a glance

The same badge sits on an Agent's avatar everywhere: a Team's Agents tab, a Room, the
Board and the Right sidebar. Hover it to see the reason.

| Badge | Means |
| --- | --- |
| Green circle with a check | Online: ready to work |
| Amber circle that pulses | Starting up |
| Blue circle that pulses | Working on something now, such as a Turn in a Room or a Task |
| Red circle with a dash | Something is wrong; open the Agent to see why |
| Hollow grey ring | Offline, or asleep with nothing to do |

Amber always means something wants your attention: an Agent starting, a **High**
priority, an overdue date or a Room that needs you. Working is blue.

![Two roster cards, each with a status badge on the avatar and Edit and Message actions](../images/components/roster-agent-card.png)

<details>
<summary>All the status badges and chips</summary>

![The status badges, the four chip looks, the text sizes and a Board card](../images/visual-reference.svg)

</details>

Each Agent has its own card with **Message**, **Edit**, **Open**,
**Restart** and **Remove**. Open it with **Edit** on its roster card, from its
avatar in a Room, or from search.

## Adding an Agent

An Agent is added to a Team, from the Team's **Agents** tab (see
[Adding and removing members](teams-and-projects.md#adding-and-removing-members)). To write one from
nothing:

1. Point at **Add an Agent** and select **From scratch**.
2. **Name** starts with a random first name that no Agent has yet. Keep it,
   edit it, or select the reset button (the circular arrow at the right of the
   box) for another one. Then fill in **Title**; the Agent's Alias will be its
   Name in lower case. Optionally select **Skills**, **Model**, **Effort**,
   **Work mode** and an avatar.
3. Write the Agent's instructions in the text area.
4. Select **Save draft**. The Agent is on the roster as a draft.
5. Select **Save changes** to hire it into the Team.

**In the background:**

- Huddle composes the frontmatter and writes
  `Agents/<Name>/<Name>.md`.
- Model, Effort and Work mode are written to `team.db`.
- The Agent starts as an Agent and appears in chat. Its `work/` and
  `work/memory/` folders are created.
- Its `teams:` line names the Team it was hired into.

Names and aliases are at most 64 characters, start with a letter or digit, and
may contain letters, digits, `_`, `-` and single spaces. No dots. Names and
aliases must be unique across all Agents. How many Agents a Team may hold,
and how many run at once, is limited; see [Hire limits](hiring.md#hire-limits).

The built-in **Chief of Staff** is the first Agent you meet. It helps you put
a team together: it proposes Agents, and nothing is created until you select
**Approve**. It has **Reset to default** instead of **Remove**; the card asks
**Reset to default?** in place, and **Reset** confirms it.

## Editing an Agent

Select **Edit** on the card, change the fields or the instructions, and select
**Save**.

**In the background:** Huddle rewrites `<Name>.md` in place. Its Rooms and
their transcripts stay. On its next turn in each Room it catches up by reading
up to the last 20 messages of that Room. Its personal memory files in
`work/memory/` are kept.

> [!IMPORTANT]
> **Saving restarts the Agent and clears what it remembers of every conversation.**

A restart also happens when you change Model, Effort, Work mode, Adapter, Skills
or Teams. Changing the avatar does not restart anything.

The Edit card has no **Teams** field. To take an Agent off a Team, use
**Remove from Team** on the Team page's **Agents** tab; to add it to a Team,
use **Add an Agent** → **From other teams** on that Team's **Agents** tab.

## Renaming an Agent

Change **Name** on the Edit card and save. Huddle warns you first:
messages already posted keep the old name, because the transcript records what
was said at the time.

**In the background:**

- The folder `Agents/<Old>/` moves to `Agents/<New>/` and the definition
  file is renamed with it.
- The avatar, `file-state/`, `room-sessions/` entries and the `team.db` row are
  renamed.
- Every Task whose `creator:` or `assignee:` was the old name is rewritten, open
  and closed, and saved Task Views that filtered on it are updated. No Change
  log line is added to those Tasks.
- Rooms that were auto-named after the Agent are renamed. Rooms you named
  yourself are left alone.
- The Agent hears its new name on its next Turn in each Room, and so does every
  other Agent in a Room with it. Nothing is posted in the Room. A conversation
  that was last used before Huddle had this notice is not told; select
  **Restart** on the Agent if it still uses the old name.

## Removing an Agent

Select **Remove**. The card asks **Remove {name}?** in place; select **Remove**
again to confirm, or **Cancel** to keep the Agent.

**In the background:** only `<Name>.md` is deleted, along with its Model, Effort,
Work mode, avatar and resume entries. The Agent goes offline. Its Rooms, their
transcripts and its `work/` folder stay on disk. Tasks still assigned to it keep
the name and no longer wake anyone.

## Restarting an Agent

**Restart** deletes `room-sessions/<Name>.json` and restarts the Agent. Every
Room then starts a fresh conversation, with catch-up from the transcript. Use it
when an Agent seems confused. A Turn the Agent was in the middle of stops; the
Messages waiting behind it are answered by the restarted Agent.

## Editing the file by hand

You can open an Agent's file with **Open** or through the Library and edit it
in any editor. Huddle watches the `Agents/` folder and picks up a saved change
within half a second. It behaves exactly like an in-app edit, including the
restart. A file that fails validation is listed under **Files that didn't load**
at the top of every Team's **Agents** tab, with the reason.

## Packs, setup warnings and the Process step

An Agent who was hired from a team type's role has a **Complete setup** panel on
its card. It shows:

- **Role:** the role and version the Agent was hired as.
- **Total spent:** the lasting cost of the Agent, one line per currency, kept
  across restarts. It shows on every Agent card once anything is stored, not
  only on an Agent with this panel. This is different from **Spent since start**,
  which counts only the current run.
- **Packs:** named groups of Skills, such as **MSBuild Authoring**. Select a
  pack's chip to add its Skills to that Agent, or select it again to take
  them off. A Skill the role itself carries stays when you remove a pack. Adding
  a pack also adds a short phrase to the Agent's `consult_when` line, so the
  manager knows to route that kind of work to it.
- Each Skill's provenance line (see [Adding Skills with your AI tool](skills.md#adding-skills-with-your-ai-tool)).

The panel shows a warning, as a full sentence, in two places:

| Where it shows | Example sentence |
| --- | --- |
| Beside the **Model** choice, when the Agent runs on the same vendor as a member whose role it must differ from (the Reviewer and QA, for example, against the Developer) | "Reviewer Jane runs on the same vendor as Developer Joe." |
| Beneath the packs, when the Agent has more Skills than is advised, or when two or more of its Skills come from the same catalog sub-category | "msbuild-a and msbuild-b are both in Build tooling." |

A warning does not stop anything. It tells you where the Team's setup may be
weaker than you meant. An Agent you added by hand, with no role, shows none of
this.

A manager's card also has a **Process** step, with **Use this process** for the
process its team type offers, or **Start blank**. Either one writes the Team's
`AGENTS.md` once and says "AGENTS.md created."; the process's settings go into
`_team.md`. An existing `AGENTS.md` is never overwritten: the step says
"This Team already has a process. Edit it on the Process tab." See
[Process and gates](team-process.md#process-and-gates).

**Example:** Emre hires a second Developer, Jane, and selects the
MSBuild Authoring chip on her card. Her card now lists the pack's Skills, and
if two of them share a sub-category, the card says so.

## See also

- [Agent permissions](agent-permissions.md): Work mode, account connectors and the browser.
- [Agent avatars](agent-avatars.md): changing an Agent's picture.
- [Hiring Agents and Teams](hiring.md): building a Team and the hire limits.
