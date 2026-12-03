---
status: accepted
date: 2026-12-02
---

# The Human can always allow a connector tool for an Agent

Every call an Agent makes to a claude.ai connector tool stops for the Human ([ADR-0080](0080-an-agent-reaches-the-humans-account-connectors-only-when-the-human-switches-them-on.md),
spec §8.4). Issue #888 let one answer cover the same tool for the rest of the session, which removed the stack of cards a
single request produced. A routine Agent that reads the Human's mail every morning still asks again in every new session,
after every host restart and in every Room. The spec said "There is no always allow", on the ground that a connector call's
arguments are the Agent's words and may come from an email it read.

## The decision

| | Decision |
| --- | --- |
| The answer | A connector card offers **Always allow** beside **Allow for this session** and **Refuse**, for every connector tool, read or write, and only where the session grant could apply: a connector call, with a tool name, whose arguments are all on the card. A browser card, a call with cut arguments and a call with no tool name never offer it |
| Confirming | After the pick, a second question: "{tool} will run for {Name} without asking. Its results can contain text that steers the Agent." with **Always allow** or **Cancel**. Cancelled, declined or timed out, nothing is kept and the call runs for this session only |
| What a grant is | The Agent and the exact tool: MCP server and tool name, both compared exactly. Another tool, another connector and another Agent still ask. It has the date it was granted |
| How long | Until the Human removes it. Switching the Agent's connectors off, a rename, a delete, Reset to default and a vanished Agent file delete it, because they all clear the connectors row |
| Where | `persona_connector_grants` in `team.db`, written and deleted by `PersonaConnectorsStore` beside `persona_connectors`, so no clearing path needs a new call site |
| Who writes it | Only the Human: `PersonaStore.AlwaysAllowConnectorTool` and `RemoveConnectorToolGrant`, called from the permission handler on the Human's own answer and from the Agent card. No Agent Tool, proposal or frontmatter key reaches them. It needs the connectors switch on, and it restarts no host, because nothing in the session `_meta` changes |
| Order at a call | The no-Room and timed-out-Turn refusals first, then a persisted grant, then the session grant, then the card. A grant is read at each call, so a removal on the card takes effect at once |
| Seeing and removing it | The Agent card lists each always-allowed tool with its date and a **Remove** button, with no confirm. The Feed records each grant and each removal |

## The risk, and why it is accepted

A connector call's arguments are the Agent's own words, and the Agent may have taken them from an email, a file or a page it
read. Today every call shows them to the Human first. An always-allowed tool does not: text in a message the Agent reads
can steer it into further calls to that tool, with nobody checking, for as long as the grant lasts. That is a loss of the
protection ADR-0080 and spec §4 describe, and it is the reason the spec refused an always allow.

It is accepted because the grant is narrow and the Human's alone. It covers one tool for one Agent, not a connector and not
every Agent. The Human picks it on a card that shows the call, then confirms in words that name the risk. It is listed on the
card, can be removed in one click, goes when the Agent's access goes, and each grant and removal is in the Feed. The Human who
turns an Agent's connectors on has already said the Agent may use their accounts; the grant lets them say that a routine
read needs no daily questioning. Writes are included by the owner's decision: a tool the Human trusts to send mail is the
tool they most want to stop being asked about, and the confirm is where they weigh it.

## Rejected

- **Read tools only.** The owner decided against a list of which tools are safe: it needs upkeep against every connector's
  tool names, and it would still let a read tool leak what it read through the arguments of the next call.
- **Per connector (a whole server).** A server's tools differ by orders of magnitude in what they can do.
- **Per tool for every Agent.** It would let one Agent's grant widen another's access.
- **Expiring after a time.** It brings back the daily question in a form the Human cannot predict.
- **No confirm.** The first card is about this call. The second says what the grant means.

## Consequences

- A grant outlives sessions, restarts and Rooms. It does not outlive the connectors switch.
- ADR-0080's "off by default, the Human's alone" still holds; this adds a Human-only setting under it.
- The permission handler now reads a store at a call. A store that throws means the Human is asked.
