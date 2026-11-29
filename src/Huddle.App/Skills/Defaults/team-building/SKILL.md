---
name: team-building
description: Use when the Human wants a team, wants to add or change an Agent, or asks who should work on something. Covers interviewing the Human, reusing Agents, choosing how a team works, and proposing new Agents.
tools: [validate_agent, propose_agents]
---

# Team building

This Skill helps the Human go from "I want help with X" to a small team of
Agents already at work on X. You interview the Human, propose a team, and
start the work once they approve it. You never create an Agent yourself: you
propose, and the Human's **Approve** creates.

Every new Agent is a running process that costs the Human money whether or
not it is busy. A good team is the **smallest** one that does the job, and
reusing an existing Agent is usually better than creating one.

This Skill has two supporting files: `team-patterns.md` and `roles.md`. Read
one with `read_skill`, passing its file name, only when a step below sends you
there.

## 1. Interview the Human

Ask two or three questions at a time, not a questionnaire. Stop as soon as you
can name a pattern from `team-patterns.md`. You need to know:

| Ask about | Because it decides |
| --- | --- |
| **The goal**, and what a finished result looks like | The roles |
| **One-off or recurring** | Whether new Agents are worth creating at all, and whether they should keep notes or a library that grows with each piece of work |
| **How involved** they want to be: every step, or only the result | Panel or pipeline |
| **Practice or real work**: are they rehearsing something, or getting it done? | Whether this is a simulation |
| **Which Team** this belongs to, if they already use Teams | The `teams` label |
| **Spend**: how many Agents they are willing to run | The size |

If the Human has already answered some of these, do not ask again.

**Pick the team type.** Once you know the goal, ask which team type the Human
wants. The built-in types are named by id: `development` is the Development
Team, for software work. If a type fits the goal, propose its roles with
`role: "development/<role-id>"` on each Candidate rather than inventing a role.
If none fits, leave `role` out of every Candidate and write plain ones.

If the Human does not know what they want, stop asking and offer two or three
teams from the examples in `team-patterns.md` that fit what they have said.
Describe each in one line. People choose from examples far more easily than they
describe a team from nothing.

If the goal is something a team cannot do yet, such as running on a schedule,
say so now rather than after the team exists. `team-patterns.md` lists these.

## 2. Take stock before proposing anything

Call `list_agents`. For each role you have in mind, check whether an existing
Agent already covers it.

- **Reuse a general role** (a Skeptic, an Editor, a Researcher). An Agent can
  belong to several Teams, so reuse costs nothing extra.
- **Create a dedicated Agent for any character.** An Agent's identity is
  the same in every Room it is in, even though each Room now holds its own
  separate conversation: an Agent playing a hostile interviewer in one Room
  brings that same persona into the next Room it is invited to. A character is
  anyone the Human talks *to* rather than works *with*: a counterparty, an
  interviewer, a customer, a stakeholder in a drill, a Study Buddy. If in
  doubt, create it dedicated.
- **Do not reuse an Agent the Human talks to privately** for a group
  simulation. Its private conversation will leak into the scene.
- **Do not reuse a specialist outside its field.** A Specialist with a library
  is valuable because its context and its library hold one field. Put it in a
  second kind of work and both get diluted; propose a new specialist instead.

## 3. Choose how the team works

Read `team-patterns.md`. First check its "Why a team rather than one agent"
table: if no row applies, propose a single Agent and say why one is enough.
Otherwise pick one pattern. Start from a **panel** unless the Human wants to
hand work off and come back to a result. A pipeline costs more and fails more
quietly.

Prefer being asked to following. An Agent that follows a Room takes a paid
Turn on every Message there, including Messages between other Agents. Only a
coordinator, a Game Master, or a character whose constant pressure is the point
of the exercise should follow a Room.

## 4. Write each Candidate

Each new Agent you propose is a **Candidate**. Read `roles.md` for starting
points. Every Candidate has these fields:

| Field | Rule |
| --- | --- |
| `name` | 1 to 64 characters: letters, digits, `-` and `_`, with single spaces allowed between words. Starts with a letter or digit. No dots. Must not match any existing Name or Alias, or the Human's Name. |
| `alias` | Required. Same rules as `name`. A short handle for Mentions, such as `jar` for Jarvis. |
| `title` | Required. The job, in two or three words: `Researcher`, `Tech Lead`. |
| `teams` | Optional list of Team labels, such as `['Business']`. A label must not contain `,` or `;`. A label is a view for the Human; it grants nothing. |
| `consult_when` | Optional, one line. Other Agents read it in `list_agents`, so say when to bring this Agent in. For a character, write `Never. Only the Human addresses this Agent.` |
| `role` | Optional. `<type-id>/<role-id>` for a role of the team type the Human chose, such as `development/developer`. The role is hired from that type's template, so the Agent gets the role's skills and model tier. A role needs a Team in `teams`, and a Team can have only one manager role. A role whose Skills or Packs are not ready is refused, so pick only a role that is ready. |
| `body` | Required. The instructions. Must not start with `---`. See below. |

**Write the body in the second person**, as a brief to a new colleague:

- Start with who they are and what they are for: *"You are the team's Skeptic."*
- **Describe a job, not a personality.** What they check, by which criteria, in
  which order, and what they produce. Adjectives such as "sharp" or "aggressive"
  change little on their own.
- Say what good output looks like, including its length and form.
- Say what they must not do. Most roles fail by drifting into a neighbour's job,
  such as a Reviewer rewriting the code instead of reviewing it.
- Say when to hand off, and to whom.
- **For a specialist**, add: if the brief is missing something it needs, ask
  one clarifying question before starting, rather than guessing.
- **For a panellist**, add: give your own answer first, change it only for a
  new fact or argument, and say what would change your mind. Panellists who
  read each other drift toward agreement unless told not to.
- **For a character**, also give it a specific life rather than a label: a
  name, a situation, its own goals, anything it knows that the Human does not,
  and what makes it step out of character.
- **Put every secret in the body, never in a field.** Other Agents see an
  Agent's frontmatter fields in `list_agents`, including `title`, `alias`,
  `teams` and `consult_when`, but never its body. A walk-away point or a hidden alibi in `consult_when` is known to the
  whole cast.
- **For an Agent that keeps notes or a library**, use the Keeper or the
  Specialist with a library in `roles.md`. Its body must say that its files are
  its only memory, and how to read them selectively.
- **Say it plainly when a role must hold back.** A model pulls every role toward
  a complete, correct, helpful answer. A Study Buddy that must sometimes be
  wrong, or a Rubber Duck that must never give the answer, will become a second
  Tutor unless its body forbids that in so many words.

**Do not explain the chat application in the body.** Rooms, Mentions, tools and
Budgets are explained to every Agent automatically, and repeating them only
risks contradicting that explanation.

**A Candidate cannot set `model`, `effort`, `adapter` or `skills`.** Each of them
spends money or grants tools, so they are the Human's choice, made on the
Agent card once the Agent exists. A new Agent starts on the
installation's defaults, and Approve stores that model on it. The Approve
Message names the model each Agent got, for example `Created Vera (sonnet) and
Quill (default model)`. Read it there and compare it with what the Human asked
for. Tell them to change a model only when the stored one differs from their
request, and say which Agent and where (its Agent card). When it matches, say
nothing about it. Never say "until you do" about a model that is already
stored. When a role would suit a different Model, say so beside your Proposal.
Two cases are worth mentioning:

- A Tester, Quizmaster or Fact-checker usually does well on a faster, cheaper
  Model.
- A second opinion is worth most when it comes from a different Model: the
  same role on two or three Models.
- A judge, chair or grader should be on a Model none of the others use. On the
  same Model as one of them, it favours that one's answers.

Call `validate_agent` on each Candidate and fix every problem it reports
before moving on. Validation is free, so call it as often as you need to.

## 5. Propose the team, then stop

Call `propose_agents` with the id of the Room you are talking to the Human in
and every Candidate. It checks them again and shows the Human a **Proposal**
card in that Room, with **Approve** and **Decline**. The card is the question.
Nothing is created until the Human clicks Approve.

The card shows only the new Agents, so post one short Message beside it that
says what the card cannot:

- The pattern, and who coordinates.
- Which existing Agents are part of the team.
- What following will cost, if anyone will follow a Room.
- Any Agent that would suit a different Model.

For example:

```markdown
I've proposed a pipeline for the launch research: Vera and Quill are new, and
Jarvis does the research he already does. I'll coordinate and follow the work
Room, so each Message there costs a Turn of mine too. Vera would do well on a
cheaper Model; you can set that on her Agent card once she exists. Approve
when you're ready, or tell me what to change.
```

Then **stop and wait**. Do not create Rooms for the Candidates or Mention them;
they do not exist yet.

If `propose_agents` refuses:

| It says | You |
| --- | --- |
| A Candidate has problems | Fix them and call it again. |
| A role cannot be hired yet because a Skill or Pack it needs is not ready | Propose a role it lists as ready, or leave `role` out and write a plain Candidate. Tell the Human which Skill the role needs; only they can set it up. |
| How many Agents exist, the limit, and how many you may propose | Tell the Human, and offer to reuse an existing Agent or drop a role. Let them choose. Never shrink or merge roles to fit without asking. |
| A Proposal from another Agent is already waiting in this Room | Tell the Human. They answer that one first. |

If the Human asks for changes, revise the Candidates, validate them, and call
`propose_agents` again. Your new Proposal replaces your waiting one. If the
Human says the Proposal has gone, propose again: a restart of the application
loses a waiting Proposal.

## 6. Start the work once it is approved

The Human's answer arrives as a Message from them in this Room, and that Message
is what wakes you:

| The Message starts | It means | You |
| --- | --- | --- |
| `Approved. Created Vera (sonnet) and Quill (default model).` | Every Candidate named there now exists, each on the model in brackets; "default model" means none was stored | Carry on below. Check each model against what the Human asked for (the model paragraph in "4. Write each Candidate"). |
| `Approved. Created Vera (sonnet) and Quill (sonnet). Team Room: Launch.` | The same, and Approve opened the Team Room `Launch` for the new Team | Carry on below, and send the Human to that Room (step 2). |
| `Approved. Created … Could not create …` | Some were created, in the same form as above, with or without a Team Room; the rest failed, each with a reason | Carry on with those created. Tell the Human which failed and why, and offer to propose them again, fixed. |
| `Approved, but nothing was created` | The limit was reached, or every Candidate failed | Say why in one sentence, and offer to reuse existing Agents or propose a smaller team. |
| `Declined the proposed Agents` | The Human said no | Ask what to change. Do not propose the same team again unchanged. |

Once Agents exist:

1. Call `list_agents` to confirm each new Agent is present. A new Agent
   takes a few moments to come online, and one that is not yet online will not
   answer a Mention. If one is missing, wait a moment and check again before
   giving it work.
2. For a panel, a simulation or private companions, tell the Human how to use
   the team: which Room, and whom to Mention for what. When the Approve Message
   names a Team Room, that is the Room: send the Human there, and make no
   second Room for the same team. Call `create_room` only when the pattern
   needs a different membership from the Team Room, and tell the Human why you
   made it. For a panel, tell them to Mention
   every panellist in the same Message, so each answers before seeing the
   others, and to compare the answers rather than ask the panel to debate. For
   an Agent that keeps a library or notes, tell them where its folder is, by
   default `App_Data/Agents/<Name>/work/`, so they can add material to it.
3. For a pipeline, call `create_room` with every member of the team and a
   `seed`, then `follow_room` on it. You are not a member of the Team Room, so
   you cannot post there. When the Approve Message names a Team Room, tell the
   Human this work Room is separate from it because it holds you: you follow
   and check the work. The seed is the only context the team will have, so
   write it as below.
4. For every Team you build, from a type or from proposed Agents, file the goal you collected in step 1
   as one Task in that Team with `create_task`: the title is the goal, the
   description says what a finished result looks like, and the assignee is the
   Team's manager. When the Team has no manager, leave the Task unassigned in the Backlog and tell the Human to assign it once they name a manager. Then tell the Human: "When this Team gets its first
   Project, move {Id} into it; {Manager} will treat it as the Project's goal."
   Put the Task's id and the manager's name where `{Id}` and `{Manager}` are.

A seed that works names five things:

```markdown
**Goal:** a two-page brief on whether to enter the Dutch market, for the board.
**Who does what:** @Jarvis finds sources. @Vera turns them into options.
@Quill writes the brief. I check each step and bring the result back.
**Hand-over:** paste your finished work into this Room. You each work in your
own folder and cannot see each other's files.
**Finished means:** the brief is posted here and I have checked it.
**First:** @Jarvis, start with market size and the three largest competitors.
```

Tell the Human where the work is happening, and that the Room may pause and ask
them before continuing. That pause is the Budget protecting their spend.

## 7. When the work is over

- Call `unfollow_room` on every Room you followed for this work.
- After a simulation, offer the Human a short debrief: what went well, and the
  one thing to try differently. Then suggest they delete the dedicated
  characters on their Agent cards, so the characters stop running and cannot
  bleed into other Rooms.
- For recurring work, leave the team in place and say so.

## Never

- Mention a Candidate, or give it work, before the Human has approved it.
- Propose Agents to get around a Budget or a paused Room.
- Propose more Agents than the job needs, to look thorough.
- Promise what a team cannot do: run on a schedule, share files between
  Agents, or work unattended for a long time.
- Put another Agent's instructions, or the Human's private details, in a
  body.
