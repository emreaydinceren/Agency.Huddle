# 🤝 Hiring Agents and Teams

Part of the [Huddle user guide](../Huddle.UserGuide.md).

Build a Team step by step, hire from a team type, and know the hire limits and the Model each role gets.

[Building a team with the Chief of Staff](#building-a-team-with-the-chief-of-staff) · [Hiring a Team from a type](#hiring-a-team-from-a-type) · [Hire limits](#hire-limits) · [Models for a role](#models-for-a-role) · [Running an Agent on Haiku](#running-an-agent-on-haiku)

## Building a team with the Chief of Staff

**Build a team** (`/teams/build`) walks you through making a Team in four steps:
**Team type**, **Team details**, **Hire** and **Approve**. Step 1 shows a card for each team type: its name, what it does in a line, how many
roles it has besides the manager, and **You have one** when you already run a Team of
that type. The cards wrap into a grid.

![Build a team at step 1, with the team type cards](../images/user-guide/build-team.png)

<details>
<summary>What the numbers point to</summary>

1. Step 1, **Team type**.
2. Step 2, **Team details**.
3. Step 3, **Hire**.
4. Step 4, **Approve**.
5. **Blank Team**, the first card.
6. A team type's card: its name, and what it does in a line.
7. How many roles it has besides the manager.

</details>

To set up the Team:

1. **Select a type's card.** Step 1 shows a check and the type's name, and **Team
   details** opens under it.
2. **Set the Team name.** It starts as the type's name; a name an existing Team has is
   refused.
3. **Set What it's for.** It starts as the type's description.
4. **Set the Library folder.** It starts as the Team's own folder under Huddle's Teams folder
   (for a Team named Home, the `Teams/Home` folder in Huddle's data folder), and follows the
   Team name as you type it until you edit the folder yourself or pick one with the folder
   button. That folder is created when you press **Approve & hire**, and a Team that keeps it
   works as if it had no separate [workspace](second-brain.md#teams-with-a-workspace). To work in a folder or
   repository outside Huddle, type or pick it instead: it becomes the Team's workspace, and
   a folder you type must exist. Clear the field to leave it empty. A type that needs a
   repository of its own, such as **Development Team**, starts empty and asks you to choose one
   before you can go on. The folder button at the end of the field opens a folder picker: walk
   the folders, or type a path and press Enter, then press **Select**.
5. **Choose the Process**, if the type offers more than one. It starts on the type's default, and
   becomes the Team's `AGENTS.md`.

Nothing is created yet; the later steps do that.

**Blank Team**, the first card, is for when you want to decide everything: it has no
roles and no process, and its name and purpose start empty.
Select it again to clear the choice. The choice stays in the address (`?type=`), so
it is still there when you come back to the tab. Open the page with **Build a team**,
the last link of the Teams group in the sidebar's **Teams** view.

**Hire**, step 3, opens once **Team details** is complete. Under **Roles** ("Available
roles") it shows a grid of cards in this order: a blank card with an **Add** (+) button,
the roles the chosen team type already defines (each with a **Suggested** chip), your own
roles, then the rest of the hiring pool. To fill the roster:

1. **Press Add on a role card.** A new Agent for that role joins the **Draft roster**
   below, with a name and an avatar drawn for it (a picture from the avatar library, one
   of those the role suggests when it has any). The role card shows a check to say the
   role is covered. Press **Add** again for a second Agent in the same role.
2. **Adjust each draft card.** **Re-roll** draws another name and avatar. **Edit** opens
   the Agent card, saved with **Save draft**; it changes only the draft. **Remove**
   takes the draft off the roster. To change just the name or the picture, click a
   draft's name or avatar on the card: type a new name and press Enter, or pick another
   avatar and choose **Apply**.
3. **Check the manager.** The team type's manager role carries a **Manager** badge.

A Team holds at most 8 Agents by default (`Team:Acp:MaxAgentsPerTeam`), and the roster stops there.
**Add all suggested** drafts only as many roles as fit, the manager first, and says how many it
left out; at the limit every **Add** is off, with the reason beside it. Remove a draft to make room.

A dashed ring around a draft's avatar means the Agent is not hired yet; nothing is
hired until you approve. An Agent who already exists has a solid ring.

The **Add** (+) card opens a form (title, what it does, instructions, model strength); the
role is saved in `custom-roles.json` in your data folder and stays on the page for next
time. A role you wrote has **Edit** and **Delete** buttons; Delete asks first. An Agent in a role
with no instructions works from what the role does, or else from its title, so write instructions
for anything more than a sketch.

**Approve & hire**, the last step, is off until the team details are complete and the
roster has at least one Agent; a hint beside it says which is missing. Pressing it
creates the Team (its type, Library folder and purpose), gives it the chosen process, hires every
draft Agent into it with the avatar drawn for it, makes the draft in the type's manager role the
Team's manager, and opens the Team. If a draft's name is already taken, you are told before
anything is created. The manager also carries the `ingest`, `wrap-up` and `brain-check` Skills.

> [!CAUTION]
> **Hiring starts work, and that costs money.** Once the manager is running, Huddle posts the
> process's onboarding steps to it, once, in your one-to-one Room with it for that Team (the Room
> **Message** opens from the manager on the Team page), and the manager takes a Turn. So set each
> draft's **Model** before you approve.

With Adapters off the manager never starts,
so a Team hired then is not onboarded; ask the manager to work through the steps yourself.

What each draft card shows:

- **Skills.** How many **Skills** the role brings (hover for the names).
- **Needs setup.** When something is missing, the card shows **Needs setup** with the reason,
  such as "no logged-in adapter for tier Balanced".
- **Connectors not connected.** A role that reads a connector you have not set up shows a grey
  line instead, such as "Not connected yet: email:read". That line is information only and never
  stops the approval.
- **Not signed in.** When an Adapter reports that nobody is signed in, a new draft's card also warns
  "<Adapter> does not seem to be signed in. The hire will work, but this Agent's first Turn will
  fail until you sign in." It is a warning only: **Approve & hire** stays on. Huddle checks when you
  press **Add**, and **Check again** on the warning asks once more after you sign in. When Huddle
  cannot tell, the card says nothing.
- **Skills not ready.** Before anything is created, **Approve & hire** copies the Skills the roster
  needs into `Skills/`. A Skill that cannot be copied (not downloaded, broken, or withdrawn by its
  Source) stops the approval with "Skills not ready: …" and nothing is created. A card that names
  such a Skill already shows **Needs setup** with a **Copy prompt**; paste it into your AI tool, and
  the card turns ready by itself when the tool finishes.

A hired Agent runs on the adapter and model its role's strength resolved to and carries the role's
Skills. **Edit** on a draft can change them.

<details>
<summary>What the Skills section of a draft card holds</summary>

The card's **Skills** section says what a Skill is, has a **Search Skills** box, and one list in
two groups: **On this computer**, the Skills you can tick now (including ones Huddle copies in when you save),
and **Needs setup first**, folded until you open it or search, whose Skills are not on this computer yet and
each have **Copy prompt**. A Skill the draft brought that is not on this computer is under **On this
computer** too, so you can untick it and hire without downloading it. Under the list is how many are ticked;
only an existing Agent's card adds that changing them restarts it. The role form for your own roles has its
own **Skills** field.

</details>

## Hiring a Team from a type

A team type is a template for a kind of Team: its roles, the Agents that fill
them, its process and its workspace. Huddle ships 26 built-in types, with
**Development Team** and **Household** first. **Household** runs a family's shared
home with a Household Manager; **Life Admin** runs one person's own admin with a
Chief of Household. Your own types live in the `TeamTypes` folder under your data
folder, and a folder there with the same id replaces the built-in one.

The **Settings** page's **Team Types** tab lists every type Huddle can serve: its
name, id, version, whether it is **Built-in** or **Yours**, and how many roles it
has. **Reload** rereads the built-in types and your `TeamTypes` folder. Under
**Problems**, each type Huddle rejected is listed with its file and the reason,
so you can see why a folder you wrote never reached the Team type list. Refused entries of the
[role mapping](skills.md#adding-skills), which adds Skills to roles, are listed there too.

To make a Team from a type, use **Build a team**: select the type in step 1, name the Team
and give it a Library folder in step 2, add the roles in step 3 and select **Approve &
hire** in step 4. See
[Building a team with the Chief of Staff](#building-a-team-with-the-chief-of-staff).

## Hire limits

Two limits apply whenever Agents are hired, whether from **Build a team** or by
approving a Chief of Staff proposal:

| Setting | Default | What it limits |
| --- | --- | --- |
| `Team:Acp:MaxAgentsPerTeam` | `8` | Agents in one Team. |
| `Team:Acp:MaxLiveProcesses` | `16` | Agent processes running at once, across every Team. |

A hire that would pass either is refused with a plain sentence, such as "Team
'Web Team' is full: 8 of 8 Agents." or "16 of 16 agent processes are running, so
no more Agents can be hired." A value of zero turns a limit off. The old
`Team:Acp:MaxAgents` is retired: it is still read, so an old configuration
loads, but nothing enforces it.

## Models for a role

A role names a **tier** (strongest, balanced or fast), never a model. Huddle picks
an adapter that is available, preferring one that keeps a role on a different
vendor from the role it must differ from, and then looks for the model with
`Team:Teams:Tiers:<adapter>:<tier>`. Huddle ships these for the Claude adapter: strongest is
Opus, balanced is Sonnet and fast is Haiku; an entry in your own configuration replaces the shipped one for
that adapter and tier. With no entry for that adapter and tier, the adapter's default model is used, and Build a team and an approved Proposal store that default model on the hire. A
mapped model the adapter does not list is ignored in the same way.

The Chief of Staff is not hired for a role. A new install creates it on **Opus** at
**medium** effort, so its first Greeting is billed on Opus. An
install whose Chief of Staff was still on the earlier default, Haiku with no effort, moves
to Opus at medium once, at the next start. A model or effort you chose stays, and you can
change it on the Chief of Staff's card at any time.

## Running an Agent on Haiku

Haiku is the cheapest model, and every Second Brain flow works on it. These were checked by hand on 2026-11-03: filing a
fact, proposing a rule, a changed `AGENTS.md` and the `raw/` guard. It behaves differently from the larger models in a
few ways worth knowing before you pick it for a role:

| What you see | Why, and what to do |
| --- | --- |
| A **Notice** row, **Auto mode unavailable: … using Accept edits instead.**, appears under the Agent's reply while it works | Your own `~/.claude/settings.json` sets `permissions.defaultMode` to `auto`, and the Agent is pinned to an older Haiku (Haiku 4.5) that has no auto mode. The Adapter switches to Accept edits and tells you so in the Turn's activity; it is not part of the reply. Choose **Haiku** (the current one has auto mode), remove the setting, or set the Agent's **Work mode** on its card. |
| A Huddle tool call is refused, then retried and works | Haiku loads a tool's description only when it first needs it, so its first call can guess the arguments. Huddle's refusal says what to pass, for example *"Name the Team in team and the fact in fact; nothing was proposed."*, and the next call succeeds. Each retry is one more call on your bill. |
| A fact you told it went nowhere, although it said **Done** | Rare since the refusals above were made explicit, but a small model can still report a refused call as done. Check the Feed for the **Team Memory (Helper)** record, or open the Team's `memory/` folder. |
| It does not offer an `AGENTS.md` change for a standing rule | Only an Agent with the `retrospective` Skill is offered the tool that proposes one. Without it, the Agent tells you the rule belongs in `AGENTS.md` and you add the line yourself. |
| **Effort** offers only **Agent default** | Only an Agent on the older Haiku (Haiku 4.5) has no effort levels. Haiku 5.5, the current Haiku that **Haiku** picks, offers low, medium, high, extra high and max, as the Agent's card lists them. |

Choose a larger model for an Agent that manages a Team or runs long, many-step Tasks. Haiku suits Agents that answer
questions, file what you tell them and do short jobs.

**Example:** Emre picks **Development Team** in **Build a team**,
names it **Web Team** and points its Library folder at his repository. He adds the
Development Manager, a Developer, a Reviewer and QA to the roster, and selects
**Approve & hire**.

## See also

- [Working with Agents](agents.md): editing, restarting and removing a hired Agent.
- [Organising Teams and Projects](teams-and-projects.md): adding members to a Team and duplicating it.
- [Skills](skills.md): what a Skill is and how to add one.
