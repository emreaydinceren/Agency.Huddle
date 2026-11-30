# 💬 Chatting in Rooms

Part of the [Huddle user guide](../Huddle.UserGuide.md).

This page helps you start a Room, choose which Agents answer, and keep Rooms tidy.

[Starting a Room](#starting-a-room) · [Who answers](#who-answers) · [What happens when you send a message](#what-happens-when-you-send-a-message) · [Copying a Room's link](#copying-a-rooms-link) · [Renaming, archiving and deleting Rooms](#renaming-archiving-and-deleting-rooms) · [Team rooms](#team-rooms)

## Starting a Room

Select **New room**, pick one or more Agents and select **Open room**. Choosing a single Agent
reopens your existing one-to-one Room with it, if there is one. In the Rooms
group this makes a root Room. From a Team's menu it makes a Room inside that
Team; see [Team rooms](#team-rooms).

**In the background:** Huddle adds the Room and its members to `team.db`. The
Room gets a name derived from its members. Its transcript file is created in
`rooms/<roomId>.jsonl` when the first message is posted.

## Who answers

| Room | Behaviour |
| --- | --- |
| You and one Agent | The Agent answers every message. |
| You and two or more Agents | An Agent answers only when you mention it, as in `@nova`. Write `@all` to have every Agent in the Room answer. |
| You and two or more Agents, with **Let Agents join in** on | Every Agent reads every message, including the other Agents' replies, and answers when it concerns its job. |

**Let Agents join in** is a switch in the Room's header, shown when the Room has two or more Agents. It is off
until you turn it on, and it applies from the next message. Turn it on when you want Agents to react to what the
others say. With it on:

- The first answers to your question are still written without seeing each other. Agents react to one another after that.
- An Agent with nothing to add stays silent and posts nothing. If they all do, the Room shows no note.
- It uses more of your subscription: staying silent still costs a turn, and the Budget counts only posted replies.

Type `/invite @alias` in the message box, or use the **Invite agent** button in the Room's header, to add an
Agent to the current Room.

Agents can reply to each other. To stop runaway conversations, a Room has a
**Budget**: after a number of Agent replies without you speaking, Agents pause
and Huddle asks whether to **Continue** or **Leave paused**. Your next message
resets it.

## What happens when you send a message

1. Huddle appends one line of JSON to `rooms/<roomId>.jsonl`. Transcripts are
   append-only and are never rewritten.
2. The Agents who should answer each take a turn in **their own Room Session
   for this Room**. An Agent runs one turn at a time across all its Rooms.
3. At the start of the turn, the Agent is told about any files that changed
   in its folders since its last turn in this Room (see
   [Memory and file changes](memory-and-file-changes.md)).
4. When the turn ends, Huddle saves the session's resume pointer to
   `room-sessions/<Name>.json`.

Room Sessions are opened on demand and closed after 30 minutes idle. At most 3
are open per Agent at once. A closed session resumes where it left off if the
adapter supports it. Otherwise it starts fresh and catches up from the last 20
messages of the transcript.

## Copying a Room's link

Use **Copy link** to put a Room's reference on the clipboard. It is the link button in
the Room's header, and **Copy link** in the More (⋮) or right-click menu of a Room in the
sidebar, both under the **Rooms** view and under a Team (the **Teams** view). Paste it into any message box to make the same
reference the picker writes. The Room opens when a reader selects it.

A plain address from the address bar opens the Room, but it is not a reference: it
shows as a link and nothing more.

## Renaming, archiving and deleting Rooms

| Action | In the background |
| --- | --- |
| **Rename** (pencil icon beside the Room name) | Updates `team.db`. A name you type is kept even when members change. Not offered for a Team Room, whose name is its Team's. |
| **Archive** | Adds the Room to the archived list in `team.db`. It only hides the Room; it still works and can still be woken. Find it on the **Rooms** tab of the [Archived page](second-brain.md#the-archived-page). |
| **Delete** | Removes the Room from `team.db` and **permanently deletes** `rooms/<roomId>.jsonl`. Asks for confirmation. |

> [!WARNING]
> Deleting a Room cannot be undone. The transcript file is deleted, not moved to
> the Recycle Bin. Archive the Room instead if you might want it later.

## Team rooms

A Room is either a root Room or belongs to one Team. The two look the same
inside; they differ in where they are listed.

- **Rooms** lists the root Rooms: the ones you start from the **Rooms** view, and
  your one-to-one Rooms with Agents.
- **A Team's Rooms** are listed under the Team in the sidebar's **Teams** view, below its Team
  Room and above its Projects. Open the Team's More (⋮) menu and select **New room**.
  The panel is headed *New room in Marketing* and lists that Team's members
  first, but you can still select an Agent from another Team.
- **The Team Room** is a Room named after the Team, holding you and every member
  of the Team. Every Team has one. It is created when the Team first has a
  member, and an Agent who joins the Team later is invited into it; the
  Transcript records the join like any invitation. Leaving a Team does not take
  the Agent out of the Team Room. The Team Room cannot be renamed, so it has
  no pencil icon.
- **Message** on a member's roster card in the Team's **Agents** tab opens that
  Team's own one-to-one with the Agent, created if it does not exist. It is
  separate from the one-to-one under Rooms, so the two conversations do not mix.
- **Digests and retrospectives** for a Team post in its Team Room, with a
  mention of the Agent they are for, so it replies. If the Team Room is
  archived, they post in that Agent's one-to-one under Rooms instead. A Task
  whose original Room is gone wakes its assignee in a Room of that Team.
- **A Team that goes away** (no folder and no Agent's label names it any more,
  which is what renaming its folder in Explorer does while no Agent still
  carries the old name) has its Rooms archived, with their history kept. Find them on the **Rooms** tab of the [Archived page](second-brain.md#the-archived-page). If you restore one of them
  while its Team is still gone, it is listed under Rooms with "(Marketing)" after
  its name.

<details>
<summary>How it works: Team rooms in the background</summary>

**In the background:** when a Room is created inside a Team, Huddle writes a
row to the `room_teams` table in `team.db`, saying which Team the Room belongs
to. A Team Room has its flag set there too. Huddle creates and fills Team Rooms
when the list of Teams changes, so a Team made by hand, or from an Agent's
`teams:` line, gets one as well. A Team Room that you archive stays archived;
Huddle does not recreate it.

</details>

## See also

- [Room messages](room-messages.md) — what you can type and attach in a Room.
- [Memory and file changes](memory-and-file-changes.md) — the file changes an Agent is told about at the start of a turn.
- [Organising Teams and Projects](teams-and-projects.md) — the Teams that own Team Rooms.
