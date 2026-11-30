# Guided onboarding: the decisions

After installing Huddle, the Human pastes a prompt into their own AI assistant, which follows
[onboarding/START.md](../onboarding/START.md) to set Huddle up with them. This page holds what was
decided about that walk and why. It holds no steps and no wording: **START.md is the only place for
those**, so the two can't drift apart.

Read it before you change START.md. A change that goes against a row here is the owner's to decide;
when they do, update the row and its date, and add what it replaces to
[Tried and replaced](#tried-and-replaced), in the same commit.

Related: the Welcome page's item and its prompt
([Huddle.Welcome-Specifications.md](Huddle.Welcome-Specifications.md) §8), the installers' prompt
([installer.md](engineering/installer.md)), the package's own
[README](../onboarding/README.md).

## Scope

| Decision | Why | Date |
| --- | --- | --- |
| It starts after the install and ends when the Human meets their first Team's manager | The install has its own script, and the manager takes it from there | 2026-11-21 |
| It sets up an installed app. `tour/` is marketing, not onboarding | They have different readers and promise different things | 2026-11-20 |
| Any AI assistant that can run commands will do; Claude Sonnet at medium effort is recommended | The Human already has one. It has to be plain enough for that model | 2026-11-20 |
| It ships with the install, as one copy beside the app's binaries | It matches the installed version, and a running Huddle finds it, installed or run from source | 2026-11-20, beside the binaries 2026-11-23 |
| Questions are answered from the User Guide that came with the install | It matches the installed version too. What isn't in it, the assistant doesn't claim | 2026-11-24 |

## Who does what

| Decision | Why | Date |
| --- | --- | --- |
| **The Human types their own words** (name, Team name, what it's for, an Agent's name) and the assistant says which box. An answer in the chat isn't a request to type it; the assistant types only when asked to. This holds on every page, not only Profile | They learn the page by using it, and expected to be prompted | 2026-11-25 |
| **The Human presses what saves, hires or sends**, even when they ask the assistant to | Nothing is committed on their behalf | 2026-11-21 |
| **The assistant opens pages and picks what they chose**: a Theme, a Team type, a level, **Add all suggested** | It takes away the hunting, and commits nothing that the Human can't see first. A Theme applies at once, and is as easily changed back | 2026-11-21 |
| The assistant makes and tidies up the example Project and Tasks by itself | They are there to look at, and nothing in them is the Human's | 2026-11-23 |
| It never types a password, code or key. The Human signs in, and the assistant carries on after | Secrets stay out of the chat | 2026-11-20 |
| The prompt holds no secret. The assistant fetches its own one-time link from the running app | The prompt goes through the clipboard into another app | 2026-11-20 |
| **The assistant points before it asks.** Whenever the Human is to type, click, pick or drag, a green on-screen pointer (`tools/agent-pointer/`, shipped as `agent-pointer/` beside `onboarding/`) marks the part first. It never presses. Guided mode keeps the pictures | A description of where to click makes the Human hunt; the pointer shows the very box or button, and reports whether they clicked it | 2026-11-26 |
| One Tab, shared, in a browser the Human can watch: **their own browser first** (driven by an extension or computer use), else Playwright, else a browser pane inside the assistant's app, else they click from pictures | It can't see what they do in another one. A pane inside the assistant's app doesn't open by itself and was missed in a run. Anything to install is asked about first | 2026-11-20, own browser first 2026-11-26 |
| It runs only the commands START.md gives, deletes nothing, and never edits Huddle's files by hand | It has a shell on the Human's computer | 2026-11-23 |

## How it talks

| Decision | Why | Date |
| --- | --- | --- |
| **Look before every answer and step.** Read the page as it is now | People click ahead. In a run the assistant offered answers to a question the Human was already answering | 2026-11-21 |
| **Read all of it:** field values, the page to its end, a folder's contents | Page text leaves out what is typed in fields. In a run the assistant asked for a Team name that was already filled in, and called folders empty that weren't | 2026-11-24 |
| **Read back after acting**, and click for real, never by script | A page can shift under a click: one landed on the next Theme. A scripted click doesn't leave the field, so what was typed last isn't saved | 2026-11-21, real clicks 2026-11-23 |
| **Page first, and in front.** Open the page before explaining it, and check that its Tab is the selected one | In a run the Human had **Welcome** in front of them when the message said Profile was open | 2026-11-21, in front 2026-11-25 |
| **The step's message is the last thing in a turn** | Some apps hide text written before a tool call, so in one run the hello never arrived | 2026-11-24 |
| **Open Huddle in their own browser first** (step 0): check quietly, start Huddle if needed and open it, then hello | Owner's decision: Huddle is in front of them from the start. The Chief of Staff may greet before the hello, which the hello then leaves out | 2026-11-26 |
| **It says nothing about its own work:** files, tools, commands, steps, this script | Lines like "landed on Profile as expected" mean nothing to the Human | 2026-11-24 |
| **Explain, announce, wait, create.** Before it makes an example, it says what the thing is and that it's about to create one. It creates it on the Human's answer, then explains the rest | Otherwise things appear before they mean anything. It takes two messages, because a message ends the turn | 2026-11-25 |
| **"Ready to move on" always names the next step**, the one really coming | The Human can decide whether to go on, skip or stop | 2026-11-25 |
| One step per message, one layout, a percentage that never goes down | Easy to scan, and they know how far along they are | Percentage 2026-11-21, layout 2026-11-23 |
| Warm and inviting, never bossy; optional extras are offered as optional | It's the first thing they meet | 2026-11-21 |
| **No developer words for a home.** The rows about merging, pushing and backlogs are for Development Teams | A Human with a Household asked what "merge into main" means | 2026-11-24 |
| What leaves the computer gets a plain answer | Asked in a run, and the script had none | 2026-11-24 |
| **No durations.** Never say how long the walk or a step takes | Owner's decision: the timings weren't accurate | 2026-11-26 |
| **Leave cost out.** No prices, estimates or budgets, unless they ask | Owner's decision | 2026-11-24 |
| **Already there isn't already decided.** Data from before the session is shown and asked about | The assistant can't know who made it or why | 2026-11-24 |
| A skip is one stop, a section, or the whole tour; if unclear, ask | "Skip the rest of these tabs" once ended the whole walk | 2026-11-24 |

## What it shows

| Decision | Why | Date |
| --- | --- | --- |
| **Light or dark is the first question**, and the Theme comes before the profile | No reason recorded. It worked well in the Sonnet run | First question 2026-11-23, Theme first 2026-11-24 |
| The **Theme** step stays as it is | Works really well in the owner's runs | 2026-11-23, confirmed 2026-11-25 |
| Profile texts don't say that Agents read the **Title** or **Description** | They get the Name and the Alias | 2026-11-24 |
| The Chief of Staff step is an introduction only; it doesn't build the Team in the walk | One guide at a time | 2026-11-21 |
| **The Chief of Staff is made theirs in the walk:** the assistant walks them through its name, then its picture, then **Save**, instead of only offering it | Owner's decision. A change restarts it with a fresh memory, so the start is the best time | 2026-11-26 |
| **The Draft roster message is never skipped:** it says each Agent's name and picture can change before hiring | In a run the reminder didn't come before the Team was hired | 2026-11-26 |
| **Renaming the Team isn't suggested** on the Details tab | Owner's decision | 2026-11-26 |
| First Team: one question with two suggestions, **Household** or **Development Team**, and any other card will do | No reason recorded | 2026-11-20 |
| **After hiring, it shows the recommended Skills and walks them through adding one:** the Agents tab's notice, **Get more**, the **Ask Chief of Staff to install** button (the Human presses it; the Chief of Staff does the installing), after which the Human answers the Chief of Staff's install question in its chat (which hired Agents in the role get each Skill; the assistant never answers for them), and **Add** on an Agent's card only for an Agent the Skill did not reach. Adding restarts an Agent only when it held no Skill or the Skill gives it new tools ([ADR-0114](adr/0114-a-hired-agent-gets-new-skills-of-its-role-without-a-restart.md)), and the page shows a note then; the assistant repeats it only when shown. Skipped when no notice shows | Owner's decision. Skills never block a hire ([ADR-0115](adr/0115-skills-never-block-a-hire.md)): one that is not installed is left off, so the Human meets Skills where the gap shows. Nothing is pasted into another tool | 2026-11-29 |
| The **Team's avatar** comes right after hiring and the recommended Skills, before anything with the manager | Any conversation with the manager belongs at the end | 2026-11-21 |
| The Team's page is shown **tab by tab**, and the **Library** folder by folder | Asked for after the second run | 2026-11-23 |
| A **Project** is work towards one goal, archived once the goal is reached | That is what sets it apart from a Team, and says when it ends | 2026-11-25 |
| The examples are one Project and two Tasks, both the Human's and in **To Do** | A new Team lets each person have one Task In Progress | 2026-11-23 |
| They are tidied up by archiving, never by closing the Tasks | Closing one wakes the manager. Archiving, with a Task In Progress too, woke nobody | 2026-11-24 |
| **At the Feed, the manager sends one example question.** The assistant gives it a Task in the Team, not the Project: ask one question as a question card, then close the Task. Not when **Needs you** already holds the manager's questions | Owner's choice: the Feed had nothing in **Needs you** to show. The Project's examples still ask for nothing; this Task alone asks, and closes itself, so nothing is left to tidy | 2026-11-26 |
| The window is widened before Projects and Tasks | In a narrow one the board couldn't be dragged on | 2026-11-24 |
| Afterwards, "How do I…?" goes to the Chief of Staff | It has the User Guide, as a built-in Skill | 2026-11-23 |
| **It steps back at the hand-off.** It doesn't sum up, relay or answer the manager's questions, and never presses **Send** | In a run it talked over the manager | 2026-11-21 |

## Tried and replaced

Read this before you bring one of these back.

| It used to | Now | Why | Date |
| --- | --- | --- | --- |
| Have the Chief of Staff greet and onboard a new Human inside Huddle | The Human's own assistant does, from outside the app | Moved out to this package | 2026-11-20 |
| Take the Human's answers in the chat and fill the fields | They type, and the assistant says which box | See [Who does what](#who-does-what) | 2026-11-25 |
| Watch the page after each message, with a script, for three minutes | A command in the background waits for the file that **Save** writes, and wakes the assistant | A step's message ends the turn, so nothing can keep watching after it | 2026-11-24 |
| Say the cost before each paid button, with a table of estimates and a **Spending** stop | Nothing, unless they ask | Owner's decision. The estimates were also off: they named no Model | 2026-11-24 |
| Skip a step whose data was already saved | Show it and ask: keep it, or change it? | A saved file isn't the Human's decision | 2026-11-24 |
| Send "skip" straight to the end | Three kinds of skip | It ended the whole walk | 2026-11-24 |
| Close the example Tasks, then archive the Project | Archive only | The manager was woken, and asked a question nobody saw | 2026-11-24 |
| Make the examples, then explain them | Explain, announce, wait, create | Things appeared before they meant anything | 2026-11-25 |
| Check quietly, then hello, then start Huddle on the Human's answer | Open Huddle in their own browser first (step 0), then hello | Owner's decision: Huddle in front of them from the start | 2026-11-26 |
| Offer the browser pane inside the assistant's app first | Their own browser first | The pane doesn't open by itself and was missed | 2026-11-26 |
| Say the walk takes about half an hour | No durations | Not accurate | 2026-11-26 |
| Ask "Want to make it your own?" about the Chief of Staff | Walk them through its name and picture | Owner's decision | 2026-11-26 |
| Link to the User Guide on GitHub | The copy in the install | It can describe another version than the one installed | 2026-11-24 |

## Known limits

- Creating an example Task wakes the Team's manager, by design in Huddle. START.md words the
  Project's Tasks so that they ask for nothing. The Feed's example question is the one Task that
  asks, and it relies on the manager following its description.
- Only the packaging is tested (`OnboardingBundleTests`: the files and the pointer ship unchanged). Nothing checks
  what START.md says, and no manual test case covers the walk.
- No recorded run on macOS, in the Playwright browser, in guided mode, or with Claude not signed in.
- No recorded run started an installed Huddle (steps 3 and 5).
- No recorded run used the pointer, or the Feed's example question, yet.

## Trying a change

1. Build the app you will run: the Welcome page's prompt points at the copy of START.md beside its
   binaries, not at the one in the repository.
2. Start from a new data folder, so that the first-run pages show.
3. Open the assistant in a session without a project folder. One opened in a clone loads its
   `CLAUDE.md` and memory, which a new user doesn't have.
