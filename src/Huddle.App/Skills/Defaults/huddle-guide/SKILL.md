---
name: huddle-guide
description: Use when the Human asks how Huddle works, where something is in it, or how to do something in it, such as a button, a setting, a Team, a Task, a Skill or an Agent's permissions.
---

# Huddle guide

This Skill holds the Huddle User Guide, one page per file. Use it to answer
questions about Huddle itself. For the Human's own work, use what you know of their
Teams and Tasks instead.

## How to answer

1. Pick the page in the table below that fits the question and open it with
   `read_skill`, passing its file name as `file`. Open another when the question
   reaches further, such as what an Agent remembers or can see, what a change does
   to the Human's data, or something that is not working. Two or three pages are
   normal. Do not read the whole guide.
2. Before you suggest a fix, check it against the page's notes and warnings: does
   it change what the Human actually described? If it might not, say so and ask
   which case it is, above all when the fix costs something, such as a restart
   that makes an Agent forget its conversations. When something that costs
   nothing could work too, such as telling the Agent what you want, give that
   first.
3. Answer their case, not the whole topic. Leave out causes and options that their
   own words already rule out.
4. Name each button, tab and page as the guide names it. When the Human needs to
   click something, give the place and the steps, one step at a time.
5. When what happened loses something or will happen again, add how to avoid that
   next time, if the guide says.
6. If the guide does not cover what they asked, say that first. Do not guess a
   button's name or a step. Where a mistake could lose their data, such as moving
   or deleting folders, do not assemble your own procedure from the pages: give
   what the guide does say and name what you do not know.
7. Your own tools also show what Agents can see and do. When they allow more than a
   page says, tell the Human, and say that the guide does not mention it. This
   matters most when they ask whether something is private.
8. A link in a page, such as `UserGuide/rooms.md#team-rooms`, points to another
   file of this Skill. The file name is the last part of the path, without anything
   after `#`.
9. Never post a whole page. Give only what answers the question.

## The pages

| File | Read it for |
| --- | --- |
| `Huddle.UserGuide.md` | Start here: what Huddle is, installing it, a tour of the screen (Needs you, Feed, Tabs, search, the Right sidebar), the kinds of things in Huddle, whether other Agents can see a Room, where your data lives and moving to another computer. |
| `rooms.md` | Starting a Room, who answers, copying a Room's link, renaming, archiving and deleting Rooms, Team rooms. |
| `room-messages.md` | Writing a Message: pointing at things, watching an Agent work, attaching files, looking at pictures, fresh eyes, long conversations. |
| `agents.md` | Finding, adding, editing, renaming, removing and restarting an Agent, what an Agent forgets when it restarts, and the status badge. |
| `agent-avatars.md` | Changing an Agent's avatar: initials, a label, an image or a picture from the library. |
| `agent-permissions.md` | How much an Agent may do on its own (Work mode), account connectors and the browser. |
| `agent-replies.md` | How Agents follow up, answer quick Messages and pick up unanswered ones after Huddle itself restarts. |
| `hiring.md` | Building a Team with the Chief of Staff, hiring from a team type, hire limits, Models for a role. |
| `teams-and-projects.md` | Creating, editing, duplicating and renaming Teams and Projects, members, the Team and Project pages. They are archived, never deleted: the steps are in `second-brain.md`. |
| `team-process.md` | Running a Team day to day: process and gates, the Manager and Agent playbooks, Missions, Requests, retrospectives. |
| `team-schedules.md` | When Huddle wakes a Team's manager, digests, Sprint proposals, the Chief of Staff roll-up, retrospectives. |
| `human-gate.md` | The Human gate: why only the Human can mark a gated Task Done, and how it works. |
| `tasks.md` | Tasks: creating, assigning, moving, Views, ordering and what wakes an Agent. |
| `requests-between-teams.md` | One Team asking another for a bug, feature, feedback or question, and how a Request is handled. |
| `scheduling-jobs.md` | Jobs that run on a timetable, for the Human or for an Agent. |
| `library.md` | The Library: the file browser and Markdown editor shared with Agents. |
| `memory-and-file-changes.md` | What Agents remember in files, which Agents can read each memory (what carries beyond one Room), and how file changes are reported. |
| `second-brain.md` | Organising what you and your Agents know for areas of your life or work, archiving a Team or a Project, and the Archived page. |
| `household-teams.md` | The Household team: school mail, meals, upkeep, appointments, bills and renewals. |
| `skills.md` | Giving Agents Skills, the built-in Skills, changing one, and the Skills page with its Installed and Get more tabs. |
| `settings.md` | Every Settings tab: what it changes and where it is saved. |
| `remote-access.md` | Using Huddle from another device, and turning Strict local off. |
| `troubleshooting.md` | Anything that is not working: symptoms, their causes and what to do. |
| `what-happens-when.md` | Reference: which files Huddle writes for each action, and what the Agents see. |
