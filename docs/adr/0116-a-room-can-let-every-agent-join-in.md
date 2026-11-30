---
status: accepted
date: 2026-11-30
---

# A Room can let every Agent join in

In a group Room an Agent answers only when it is Mentioned or follows the Room
([ADR-0005](0005-agent-topologies-are-emergent.md)). So when the Human asks `@all` a question, each Agent answers once,
and none of them reads the others' answers until the Human mentions it again. An Agent cannot change its mind after
hearing something it did not know.

Following is the Agent's own choice. The Human had no way to say "in this Room, listen to each other".

## The decision

| | Decision |
| --- | --- |
| The switch | A Room has a **Let Agents join in** setting, off by default. The Room header shows it for a Room of three or more Members; a Room of two answers every Message already |
| What on means | Every Agent Member counts as following the Room. The Reply Gate is unchanged: the three places that ask it (post time, delivery, the quiet note) get their `following` input from `RoomListeners` |
| Passing | A Turn that exists only because of the switch ends with the `turn.joinIn` Prompt: answer only if it concerns your job, otherwise reply with the silent token. It is sent with the Turn, because a resumed Room Session keeps the system prompt it started with |
| Who changes it | The Human, in the UI. There is no App Tool for it, because it decides what the Room costs |
| Cost | No new cap. The Room Budget counts posted Messages as before, and a pass posts nothing |
| Storage | `room_join_in` in `team.db`, a row per switched-on Room, removed with the Room |

## Rejected

- **"Agents reply freely".** "Freely" reads as "free of charge", on the option that costs more.
- **"Mentions only" as the label.** Turning it on would then mean fewer replies.
- **A two-option control** ("when mentioned" / "when relevant") in place of a switch.
- **At most one join-in wake per Agent per Human Message.** It breaks the case the switch is for: an Agent woken by the
  first reply would pass, and then miss the second one, which is the one that changes its mind.

The cost of the silent Turns has not been measured yet
([REPLYGATEBUDGET-39](../engineering/manual-tests/reply-gate-budget.md#replygatebudget-39--paid-with-let-agents-join-in-on-agents-answer-each-other-without-a-mention)).
If it is more than is acceptable, the rejected cap is the decision to reopen.

## Consequences

- The first answers to one Message are still given without seeing each other. Agents react to each other on the Turns
  after that.
- A pass is a paid Turn that the Room Budget does not count. The number of them is bounded by the posted Messages the
  Budget allows times the other Agents in the Room, and by `Team:Acp:TokenBudget`, which is per Persona across its Room
  Sessions and is reset by a Human Message.
- The switch applies from the next posted Message. Turns already owed are not decided again. A Turn re-sent after the
  switch was turned off carries no pass instruction.
- While the switch is on, every Agent is a listener, so the Room never says that no Agent was Mentioned. If all of them
  pass, it says nothing.
- The Demo Agents do not honour it: they never reply with the silent token, so they would echo each other until the
  Budget ran out.
- Reconnecting an Agent clears what it follows and leaves the switch alone, because they are held apart.
