# Huddle user guide

Huddle gives you a team of AI **Agents** that do work for you and remember what
they learn. Each Agent has one job and its own Skills, and knows only its slice of
your life: school, meals, the house, a codebase, so they don't just agree with each other.
You talk to them in Rooms, and they run on the Claude subscription you already have,
with no API key and no second bill.
What is worth keeping does not stay in the chat: it is filed as a Task, a note in
Memory or a document, in the same folders in every Team. That is your
[Second Brain](UserGuide/second-brain.md), and it is plain files on your own machine:
open them in any editor, and keep them if you stop using Huddle.

**Tasks** are where the two meet. A Task is remembered like everything else, and
it is how Agents hand work to each other and to you: who owns it, what happened
on it, and the proof that it was done.

This guide is for the person running Huddle on their own machine. It explains what
each part of the app does, how the parts relate, and **what Huddle writes to
disk** every time you change something. It does not cover installing adapters or
configuring models; see [the chat-surface hub](Huddle.EngineeringGuide.md) for that.

🚀 [Install](#install) · 🧭 [A tour of the screen](#a-quick-tour-of-the-screen) · 🗂️ [The data model](#the-data-model) · 📑 [All topic pages](#the-rest-of-the-guide)

## Contents at a glance

| If you want to… | Read |
| --- | --- |
| Get started with your own copy | [Install](#install) |
| Find your way around the screen | [A quick tour of the screen](#a-quick-tour-of-the-screen), [Tabs](#tabs) and [Global search](#global-search) |
| See which Rooms and Tasks are waiting on you | [Needs you](#needs-you) |
| See what your Agents did while you were away | [Feed](#feed) |
| Have your Agents keep track of dates and news for you | [Feed](#feed), under **Worth knowing, your radar** |
| Decide whether a Task is done, or what leaves the Team | [The Human gate](UserGuide/human-gate.md) |
| Read an Agent's status badge or a chip | [Status at a glance](UserGuide/agents.md#status-at-a-glance) and [Chips](UserGuide/tasks.md#chips) |
| Understand how Agents, Teams, Tasks and memory relate | [The data model](#the-data-model) |
| Free a long-running Agent's memory without restarting it | [Freeing an Agent's memory with `/compact`](UserGuide/room-messages.md#freeing-an-agents-memory-with-compact) |
| Know which file a change lands in | [Where your data lives](#where-your-data-lives) and [What happens when…](UserGuide/what-happens-when.md) |
| Move Huddle to a new computer | [Moving to another computer](#moving-to-another-computer) |
| Add or change an Agent | [Working with Agents](UserGuide/agents.md) |
| Set up Teams and Projects | [Organising Teams and Projects](UserGuide/teams-and-projects.md) |
| Hire a Team from a type | [Hiring a Team from a type](UserGuide/hiring.md#hiring-a-team-from-a-type) |
| Set a Team's process and gates, schedules and Household | [Running a Team](UserGuide/team-process.md) |
| Change how a Team's Agents work, or give a Project a goal | [Playbooks](UserGuide/team-process.md#playbooks) and [Missions](UserGuide/team-process.md#missions) |
| Handle asks between Teams, or Team retrospectives | [Requests between Teams](UserGuide/requests-between-teams.md) and [Retrospectives](UserGuide/team-schedules.md#retrospectives) |
| Chat with one or several Agents | [Chatting in Rooms](UserGuide/rooms.md) |
| Have an Agent look at work with fresh eyes | [Asking an Agent for fresh eyes (goldfish mode)](UserGuide/room-messages.md#asking-an-agent-for-fresh-eyes-goldfish-mode) |
| Open a Room inside a Team, or find its Team Room | [Team rooms](UserGuide/rooms.md#team-rooms) |
| Track work | [Tracking work with Tasks](UserGuide/tasks.md) |
| Have an Agent, or yourself, reminded of something on a timetable | [Scheduling jobs](UserGuide/scheduling-jobs.md) |
| Share notes and documents | [Keeping notes in the Library](UserGuide/library.md) |
| See a Room's members, Tasks and files, or a note's outline and links | [The Right sidebar](#the-right-sidebar) |
| Teach Agents a procedure | [Giving Agents Skills](UserGuide/skills.md) |
| Understand where files go, and use the Second Brain pattern | [Your Second Brain](UserGuide/second-brain.md) |
| Give every Agent, or one Team, standing rules | [Writing rules in `AGENTS.md`](UserGuide/second-brain.md#writing-rules-in-agentsmd) |
| See what Agents remember and which files they changed | [Memory and file changes](UserGuide/memory-and-file-changes.md) |
| Use Huddle from a phone, a tablet or another computer | [Using Huddle from another device](UserGuide/remote-access.md) |
| Change prompts, Themes, Skills or Library roots | [Settings](UserGuide/settings.md) |
| Turn a Helper on or off, or change what it may spend | [Helpers](UserGuide/settings.md#helpers) |
| Fix something that went wrong | [Troubleshooting](UserGuide/troubleshooting.md) |

## Install

Get Huddle running on your machine with one command. No admin rights are needed, and
nothing has to be installed first.

**Windows:** open PowerShell (a normal window) and run:

```powershell
irm https://github.com/emreaydinceren/Agency.Huddle/releases/latest/download/install.ps1 | iex
```

**macOS (Apple Silicon, M1 or later; Intel Macs are not supported):** open Terminal and run:

```sh
curl -fsSL https://github.com/emreaydinceren/Agency.Huddle/releases/latest/download/install.sh | sh
```

The installer checks your machine first and tells you plainly if something is missing. It then
downloads the app, sets it up in your own folders and starts it in your browser. Running the
same command again is safe: it only changes what is out of date.

**Signing in to Claude.** Your Agents run on your own Claude subscription (Pro, Max or Team) or a
Claude Console account, so there's no API key to paste and no second bill. If you are not signed in
yet, the installer prints a command to run once. It opens your browser:

```sh
claude auth login
```

**Setting it up with your AI assistant.** When it finishes, the installer also prints a prompt
to paste into an AI assistant that can run commands on your computer, such as Claude Code,
Claude Cowork, Codex or GitHub Copilot. The assistant asks you a few questions, opens Huddle in
a browser, takes you through your profile and your first Team, and shows you around; you type your
own words and press the buttons that save, hire or send. It never types your passwords. The script it
follows is `app/onboarding/START.md` in the install folder.

**Starting it later.** On Windows use the Start menu entry `Agency Huddle`, or type `huddle`
in a new PowerShell window. On macOS open `Agency Huddle` from your Applications folder in your
home folder, or type `huddle` in Terminal. The installer may ask whether to put an `Agency Huddle`
icon on your Desktop; if you said no, or there is no icon, run `huddle shortcut` to add it.

**Stopping it.** Run `huddle stop`. Closing the browser tab does not stop the app; it keeps running in the
background until you stop it. (On Windows you can also close the console window it opened.)

**Upgrading.** Run the install command again. Your rooms and settings are kept.

**Uninstalling.** Your data is kept unless you ask for it to be removed.

<details>
<summary>Uninstalling</summary>

```powershell
$env:HUDDLE_UNINSTALL='1'; irm https://github.com/emreaydinceren/Agency.Huddle/releases/latest/download/install.ps1 | iex
```

```sh
curl -fsSL https://github.com/emreaydinceren/Agency.Huddle/releases/latest/download/install.sh | sh -s -- --uninstall
```

</details>

> [!CAUTION]
> Add `$env:HUDDLE_PURGE_DATA='1'` (Windows) or `--purge-data` (macOS) as well to delete your data
> too.

For the options, troubleshooting and how releases are made, see
[Installer](engineering/installer.md).


## A quick tour of the screen

You get around the app from the left edge of the window, which works like Visual Studio Code. The narrow
**Activity bar** at the far left has two rows of buttons. The buttons at the top choose
what the **sidebar** beside it shows. The highlighted button is the one showing now.
Select another to switch; select the highlighted one again to fold the sidebar away and
give the page more room. The sidebar opens on **Rooms**.

The **Feed** icon is always the first button in the Activity bar. Below it is one avatar tile
per Team, its shortcut. To hide or bring back a Team's tile, open the Team's page and select
**Hide shortcut** or **Show shortcut** beside **Edit avatar…**, or right-click the tile.

| Activity bar button | What the sidebar shows |
| --- | --- |
| **Rooms** | Your Rooms, grouped by **All** or by **Team**, under a **Rooms waiting on you** card that is drawn only while a Room is waiting (see [Needs you](#needs-you)). Details below the table. |
| **Teams** | One row per Team. Expand it to see its Team Room, its other Rooms and its Projects. **Build a team** sits at the bottom. The More (⋮) menu on a Team row has **New room**, **New project** and **Archive team**. A Project row has its own More (⋮) menu with **Archive project**. |
| **Tasks** | Your saved Views of Tasks: **All Tasks**, **My Tasks**, any you saved, and **New view**. Not shown when Tasks are turned off. |
| **Library** | One **Library** link. The Library's roots (see [Library roots](UserGuide/library.md#library-roots)) are on the Library page; pin a folder in **Settings › Library**. Not shown when the Library is turned off. |
| **Scheduled** | Every Job, for you and for each Agent, and **New job**. See [Scheduling jobs](UserGuide/scheduling-jobs.md). |

The **Rooms** view in more detail:

- **Rooms waiting on you** is a card drawn only while a Room is waiting (see [Needs you](#needs-you)), above **Group by: All | Team**.
- **All** lists your root Rooms in two folders: **Needs you** on top, holding the Rooms waiting on you, and **All** with the rest, plus **New room**. It never folds the list behind "Show all". A Team's Rooms are not listed under **All**; see [Team rooms](UserGuide/rooms.md#team-rooms).
- **Team** lists every Room in a folder per Team ("No team" first); click a folder to close or open it. The choice and the closed folders are remembered.
- A Room that is waiting on you also wears a **Needs you** pill in the list.

The two buttons at the bottom of the Activity bar are **Archived** and **Settings**. **Archived**
opens the [Archived page](UserGuide/second-brain.md#the-archived-page).

![The Activity bar beside the sidebar, which shows Rooms with Grace selected and the card of Rooms waiting on you on top](images/user-guide/sidebar.png)

<details>
<summary>What the numbers point to</summary>

1. **Feed**, always the first button.
2. A Team's shortcut tile, one per Team.
3. **Rooms**, highlighted because the sidebar is showing it.
4. **Teams**.
5. **Tasks**.
6. **Library**.
7. **Scheduled**.
8. **Archived**.
9. **Settings**.
10. The **Rooms waiting on you** card.
11. **Group by: All | Team**.
12. The **All** folder. The arrow folds it away.
13. A Room. Its More (⋮) menu sits at the end of the row.

</details>

When a Room is waiting on you, the **Rooms waiting on you** card sits above **Rooms**.

<details>
<summary>Every page has its own address</summary>

Every page has its own address, so you can bookmark it:

| Address | Page |
| --- | --- |
| `/rooms/{roomId}` | A Room |
| `/teams/{Team}`, `/teams/{Team}/files` | A Team page and its tabs |
| `/teams/{Team}/projects/{Project}` | A Project page |
| `/tasks/{viewId}` | A saved Task View |
| `/tasks/item/{TaskId}` | One Task, opened over your last View, for example `/tasks/item/BUSI-0001` |
| `/tasks/item/{TaskId}/edit` | One Task in edit mode, in a Tab of its own, for example `/tasks/item/BUSI-0001/edit` |
| `/library?scopeRoot=teams&scopePath=` | The Library, scoped to a root |
| `/settings/{tab}` | Settings: Profile, Prompts, Helpers, Spending, Appearance, Skills, Team types, Library, Sessions, Remote access. A blank system opens on the Welcome page, and sends every other address to `/settings/profile` until you save a profile |

</details>

### Needs you

Everything that waits on you is in the [Feed](#feed), under **Needs you**: Tasks to decide, Rooms, Requests, spend caps and the rest. You decide on its cards.

When several Rooms are running, **Rooms waiting on you** at the top of the sidebar's **Rooms** view also lists those Rooms, longest wait first. Select its heading to open the Feed's **Needs you**. A Room is listed when:

- an Agent **mentions you** in a Message you have not answered (the row shows who and when);
- an Agent has asked you a **Question** or opened a **Form** that is still waiting;
- the Room has used up its **Budget** and is paused until you speak.

Each row shows an icon for every reason, the Room's name, and who asked and when. Select it to open the Room.

A Room leaves the list when you **post in it**, or when you press **Dismiss** (×) on its row. Opening a Room does not clear it, so you can read a Room and come back to it later. Dismiss hides the Room until something new makes it wait again; it does not answer the Question or Form behind it. Pressing **Continue** on a paused Room clears only the paused reason. When nothing is waiting, the card is not drawn.

<details>
<summary>After a restart</summary>

The list lives in memory. After a restart, Rooms with an unanswered mention (within the last 50 Messages) are listed again; a Question that was waiting is listed again, with its card still in the Room; a Form that was waiting is gone, and so is any dismissal.

</details>

**Tasks waiting for your decision** are in the Feed's **Needs you**. A Task waits while it is under the [Human gate](UserGuide/human-gate.md), in the Needs you status, and not yet accepted. Expand its card to Accept, Request changes or Decline. Once you decide, the card stays where it is, dimmed, so you can see what happened; it is gone the next time the list is loaded (another filter, or the Tab opened again). It also leaves when its status changes somewhere else; a restart loses none of them. The **Tasks need you** pill in the Top Bar opens the same list.

### Feed

The **Feed** is one list of what your Agents and Huddle did, and what is waiting for you. It is the way to catch up after an hour away: the Tasks Agents created, the Rooms that started, the documents that changed, and the asks that came and went. Its **Needs you** list is the one place that holds every ask, and you can decide there. It never shows the text of a Message.

**The Notifications bell.** The **Notifications** button at the right of the Top Bar shows how many new items ask for you:

- a Task assigned to you
- a gated Task waiting for your approval
- a Mention, a Question or a Form
- a Room that reached its Budget
- a Request only you can confirm
- a Task move that a gate stopped
- a Spend cap that was reached
- a Job of yours that did not run
- a Team rename that did not finish
- a device asking to pair

Opening it shows the **Notifications** panel in the Right sidebar and marks what it shows as seen, so the number goes away; the items stay. The panel opens on **Needs you**, with the number of items waiting for you. Choose **All** to see the rest of the Feed. Hover a row and press its ✕ to hide that Notification from the bell and from **All**. An ask still waits under the Feed Tab's **Needs you** until it is settled. **See all activity** at the bottom opens the Feed Tab on the same Category.

An item you caused yourself does not ring the bell, with one exception: a gated Task you move to Needs you. A Notification fades and leaves **Needs you** once the reason is gone: you posted in the Room, you accepted the Task, the Task was reassigned. A few only tell you something, such as a Job that did not run or a Team rename that did not finish. Nothing else ends those, so they leave when you dismiss them, from the bell or with **Dismiss** on their card.

**The Feed Tab.** The **Feed** icon at the top of the Activity bar opens the Feed in a Tab. The header shows a **Live** chip, because new items arrive on their own, and the note "You can decide here. The Feed never shows message text." Below it, **All** shows everything, **Needs you** (with its count) only what waits for you, **Worth knowing** only your radar (below), and the **All teams** select narrows the list to one Team. Click an Agent's avatar to open their profile, as you would in a Room. Hover the small badge on an avatar to see what kind of item it is.

Items are cards, newest first, under day headings. A card shows who did what, a chip for the Task, Room or document it is about, the Team, and for a Notification a pill such as "Waiting for you". Press the chevron, or the empty space on the card, to expand a card into a preview of the Task, Room or document, with the other items about it under "In the Feed", and **Open Task**, **Open Room** or **Open document**. On a gated Task that is waiting, the expanded card also holds the decision: **Accept**, **Request changes** and, under **More decisions**, **Decline**. On a spend cap it holds the question with its two answers. Replying to an Agent stays in the Room. Under **Needs you** each item is a card of its own, so a decision never sits beside another item's summary. Every card has **Dismiss** at its right: press it when you have read the card, and the card, or the whole group it draws, leaves the Feed. A dismissed ask still waits under **Needs you** until it is settled, so an open ask there has no **Dismiss**. A thin bar at a card's left edge marks items you have not seen in the Feed Tab yet; it clears the next time you open the Tab. If new items arrive while you are scrolled down, a "↑ n new items" pill appears at the top. Press it to add them.

**Worth knowing, your radar.** Your Agents keep a radar of what you should have in mind without having to ask. **Coming up** lists what has a day, such as a school trip, an exam, a deadline or a renewal, soonest first, with the day and how far off it is; an item drops off once its day has passed. **Heads-up** lists news with no day, such as a new teacher or an approved plan. **All** opens with both, above the day headings, and **Worth knowing** shows them alone. You do not have to ask for it: tell an Agent "keep track of what I need to know" about a pasted email, or point it at a file you dropped in the Team's `raw` folder, and it puts the dates and the news there and leaves out what needs nothing from you. When something changes, say so and the Agent moves the item to its new day; when it is called off, the Agent closes it. Press **Dismiss** to hide an item; it comes back if an Agent changes it.

**Follow a Task or a note.** To hear about every change your Agents make to one thing, follow it. On a Task, tick **Show changes in the Feed** in its editor, or ask the Agent to follow it. On a Library note, put `feed: true` in its front matter. Each Agent edit or comment then appears under **All**: a Task's card says what changed, such as a new due date, and a note's card carries the Agent's summary and the sources it learned it from, as links. Your own edits are never posted.

**A Team's or a Project's Feed.** The first tab of a Team's or a Project's page is its own Feed, with the same **All**, **Needs you** and **Worth knowing**, and its own unseen marks. A Team's Feed includes its Projects. The Feed icon in the Activity bar still shows everything, and the bell counts across all of them.

<details>
<summary>Every kind of Feed item</summary>

**Helpers in the Feed.** When the Needs Human Helper turns **Requires your acceptance** on for a Task, the Feed shows it as a Notification, with the Helper's reason and a Helper mark where an Agent's avatar would be, until you turn the gate off, decide the Task, it waits in Needs You, or it closes. If a Helper pauses at its daily cap, or fails three times in a row, **Huddle** says so in the **Helpers** Category and links to the Helper's card on **Settings › Helpers**, where **Continue** is; the item is done when you continue, the day ends or the Helper works again. The Helper's wake-up Message to the Task's assignee is written by **Huddle**, not by you, so it no longer answers a Mention of you or clears a Room from Needs you.

**Other items you may see.** These ring the bell (they are Notifications):

- **A Spend cap reached.** "*Team* has spent 5 USD running inside the Team, its cap. Let it spend another 5 USD?" Expand the card to answer, or decide it as described under [The Needs You level](UserGuide/team-process.md#the-needs-you-level).
- **A Job that did not run.** "*Title* did not run: *reason*", for a one-off Job of yours that was removed without posting, such as one more than a day late. The same item for an Agent's Job or Follow-up is only Activity, not a Notification, and the Agent finds a line about it in its Job Room.
- **A Team rename that did not finish.** "Renaming *Old* to *New* did not finish: *what*. Huddle will try again at the next start."

These are Activity only, in the Feed without ringing the bell:

- **Memory Tidy.** One item per pass that changed topic files, as under [Memory Tidy](UserGuide/settings.md#memory-tidy).
- **A Follow-up set.** "*Agent* set a Follow-up in *Room* for *time*."
- **A Team archived.** "Team *Name* archived."
- **A Task or Sprint that went ahead.** "proceeded under Team level Run inside the Team", naming the Task that merged into main without an Accept, or the Sprint approved without you.
- **A switch you made.** "You turned on account connectors for *Agent*" and "You turned *Agent*'s browser on", and the same for off.

</details>

> [!NOTE]
> Activity is kept for 30 days, and a Notification that is over for 30 days after you dismissed it. An ask that is still open is never deleted. See the [Engineering Guide](Huddle.EngineeringGuide.md) for the keys.

### Tabs

Everything you open from the sidebar opens in a tab, in a strip above the page.
The Library is one tab like any other.

- **One click** on a sidebar item opens a preview tab. Its title is grey until you keep
  it, and the next sidebar item you select replaces it, so browsing does not pile up
  tabs.
- **Keep a tab** by double-clicking its sidebar item or the tab itself, or by typing in
  a message box on that tab. The title turns the same colour as the other tabs, and the
  next item you select opens beside it.
- **Close a tab** with its **×**, by middle-clicking it, or with **Alt+W**. If you
  close the last tab, the page shows "No pages are open". **Alt+Page Down** and
  **Alt+Page Up** move to the next and previous tab. (Ctrl+W and Ctrl+Tab belong to
  the browser, which does not let a page take them.)
- **Rooms, Teams and Projects:** a Room's tab takes the Room's name when you rename
  the Room, and closes when the Room is archived or deleted. A Team's or Project's
  tab closes when that Team or Project is removed.
- **Half-written messages:** the text you have typed but not sent is kept for each
  Room while you switch between tabs, and it is still there after you reload the page.

![The tab strip with two kept tabs, one hovered, and a preview tab](images/user-guide/tab-strip.png)

<details>
<summary>What the numbers point to</summary>

1. A kept tab.
2. A kept tab under the pointer: its buttons take the place of the end of its name.
3. **More (⋮)**, for the tab's menu.
4. The quick **Move left** and **Move right** buttons.
5. **Close (×)**.
6. A preview tab, the one open now. The next sidebar item you select replaces it.

</details>

**Right-click a tab**, or hover it and press **More (⋮)** beside its **Close (×)**, for its menu (hovering also shows quick **Move left** and **Move right** buttons when those apply):

- **Pin tab** keeps the tab at the start of the strip as just its icon, with no ×
  (hover for its name). **Unpin tab** puts it back.
- **Move right** and **Move left** move the tab to the other side of a split. The first
  time, they open a second pane beside the first, so you can see two pages at once. The
  item is shown in grey when there is nowhere to move the tab, for example when it is the
  only tab or the window already holds two panes. A moved tab is kept.
- **Close** closes the tab.

![A tab's More (⋮) menu, open](images/user-guide/tab-menu.png)

<details>
<summary>What the numbers point to</summary>

1. **More (⋮)** on the hovered tab.
2. **Pin tab**.
3. **Move left**.
4. **Move right**.
5. **Close**.

</details>

With two panes, the one you last clicked or tabbed into is the one the address bar shows,
and what you open from the menu opens there. The other pane keeps its page exactly as you
left it. A page that is already open in one pane is never opened a second time in the
other: opening it takes you to it. Closing the last tab in a pane closes the pane.

Your open tabs and panes come back after you reload the page or restart the app, in the
same order, with the tab for the page you are on active. They are remembered by the
browser, so another browser starts with its own. Each tab is at least a fixed width, so with many open the strip scrolls sideways.

### Global search

The search box sits in the top bar, above the sidebar and every page.

- **Open the box** with `Ctrl+K` from anywhere, with `/` when no text field has focus, or by
  clicking it. `Esc` closes it and returns you to where you were.
- **Narrow the search** with the chips under the box: **All**, **Teams**, **Agents**,
  **Library**, **Tasks** and **Rooms**. Picking a chip is the same as typing its prefix at the
  start of the box: `team:`, `agent:`, `lib:`, `task:` or `room:`. `Alt+1` to `Alt+6` pick
  them from the keyboard, and `Ctrl+Left` and `Ctrl+Right` move between them.
- **A search starts at 3 characters**, after any prefix. `task:fi` waits; `task:fix` searches.
  Matching ignores case and looks for the exact phrase you typed.
- **Results come in groups:** Teams, Agents, Library, Tasks and Rooms. With All, each group
  shows up to five results. With one chip picked, that group shows up to 50. Library matches
  its contents as well as its names, for entries up to 1 MB. Closed Tasks and archived Rooms come
  last, shown in grey.
- **Open a result** with `Enter` in the current Tab, or `Ctrl+Enter` to open it in a new Tab that
  stays. An Agent opens its card. A Room opens at the matching Message, which is highlighted for
  a moment.
- **Every search reads again.** Global Search keeps no index of its own, so a new Message or file
  shows up on your next search, and nothing is kept after it. `Results may be incomplete.` means a
  limit was reached: narrow the search or pick one chip.

### The Right sidebar

The button at the right end of the top bar opens and closes the **Right sidebar**, a panel on
the window's right edge that shows things about the page you are looking at. It is open the
first time, and after that stays as you left it. With two panes open, it follows the pane you last clicked.

It holds one or more panels, depending on the page:

| On | Panels |
| --- | --- |
| A Room | **Members**, **Tasks in this Room**, **Task order** (for a Room that belongs to a Team), **Documents in this Room** |
| A Markdown note in the Library | **Outline**, **Linked documents** |
| A Task you opened on the Tasks page | **Task**: its details, read-only, with **Edit**, and **Task order** (the sidebar opens by itself when you open a Task) |
| A Task in its edit page | **Activity**, **Blocked by**, **Blocks**, **Task order**, **Linked documents** (Blocked by, Blocks and Linked documents only when they have something to show) |
| Any other page | None. The sidebar says `Nothing to show here`, with a line on where panels appear. |

<details>
<summary>What each panel shows</summary>

| Panel | What it shows | What selecting it does |
| --- | --- | --- |
| **Members** | Everyone in the Room, Agents first, each with their avatar and, for an Agent, the [presence badge](UserGuide/agents.md#status-at-a-glance) on it. | The avatar opens the member's profile. |
| **Tasks in this Room** | Each Task the Room's Messages mention, most recent first, with its current title and state. A deleted Task shows `(unavailable)`. A code such as an invoice number (`INV-2043`) is listed only if its letters are the Task prefix of a Team that exists or once existed; otherwise it stays plain text. | The row opens the Task. The arrow beside it scrolls the Room to the Message that last mentioned it. |
| **Task order** | The Team's open Tasks in the order to work them: **Started** first, then **Next**, where a Task that blocks another is listed ahead of it and the one to start now has the accent dot; the Backlog is collapsed under its count. The Task you have open is in bold, and a second line gives each Task's id and why it sits there (blocks, blocked by, in a blocker cycle). Read-only: change the order by rank on the Board. | The title opens the Task. |
| **Documents in this Room** | Each Library file the Room's Messages mention, most recent first. A file that is no longer in the Library is shown in grey. | The row opens the file in the Library. The arrow scrolls the Room to the Message. |
| **Outline** | The note's headings, indented by level. In **Split** mode it follows your typing; in **Read** and **Edit** it shows the note as last loaded or saved. | Scrolls the note to that heading. In **Edit** mode it moves the cursor to the heading's line. |
| **Linked documents** | The notes this note links to with `[[...]]`, in the order they appear. A link to a note that does not exist shows `(not found)`. | Opens the linked note. |

</details>

Each panel's header shows its name and a count. Press the header to fold the panel away; your
browser remembers which panels you folded. A panel with nothing in it stays, with one line
saying so, such as `No Tasks mentioned in this Room yet.` The Tasks panel appears only while
Tasks are switched on, and the two Library panels only while the Library is.

**In the background:** the sidebar reads the same files and records as the page beside it and
changes nothing. The Room panels update when a Message is posted in that Room, and Members
also when someone joins or leaves; the Library
panels update when a note is saved, renamed, moved or deleted.

## The data model

Huddle has a small number of things, and almost all of them are plain files you
can open in any editor. This section names each one and explains how they
connect. Later sections explain how to work with them.

### The things in Huddle

| Entity | What it is | Stored as |
| --- | --- | --- |
| **You (the Human)** | The person using the app. You set your Name, Alias, Title and avatar on **Settings > Profile**; `Team:HumanName` (default `You`) is only the Name a blank system starts with. Your Alias @mentions you like your Name. You are in every Room. | `profile.json`, `avatars.json` and a row in `team.db` |
| **Agent** (also called a **Persona**) | One AI Agent: its name, job title, @alias, Teams, Skills, and its instructions. | `Agents/<Name>/<Name>.md` |
| **Agent** | An Agent that is running and online in chat. There is one Agent per Agent file. | A row in `team.db`, plus a running adapter process |
| **Team** | A named group of Agents. Its membership is a label in each member's `teams:` list; a Team set up from a type also has a manager, a workspace and a process. | A label in each member's `teams:` list, plus a folder `Teams/<Team>/` holding `_team.md` (settings) and `AGENTS.md` (rules) |
| **Project** | A piece of work inside one Team. | A sub-folder `Teams/<Team>/<Project>/` |
| **Room** | A shared space where you and one or more Agents chat: its members, Messages, Budget and files. You chat *in* a Room; the app never calls the Room itself a chat. | Rows in `team.db` |
| **Message** | One chat message, in one Room. | One line in `rooms/<roomId>.jsonl` |
| **Room Session** | An Agent's private working conversation for one Room. | Only a resume pointer, in `room-sessions/<Name>.json` |
| **Task** | A unit of work filed under a Team or Project, optionally assigned to someone. | `Teams/<Team>/[<Project>/]_tasks/<ID>.md` |
| **View** | A saved list or board of Tasks with filters. | `views.json` |
| **Library item** | Any note, folder or file you browse in the Library. | The file itself, wherever it lives |
| **Personal memory** | What one Agent remembers across Rooms. | `Agents/<Name>/work/memory/*.md` |
| **Team Memory** | Facts shared by every member of a Team, or by a Project. | `Teams/<Team>/memory/*.md` and `Teams/<Team>/<Project>/memory/*.md` |
| **Skill** | A named, reusable set of instructions an Agent can read on demand. | `Skills/<skill-name>/SKILL.md` plus extra `.md` files |

### How they relate

```mermaid
erDiagram
    AGENT }o--o{ TEAM : "is a member of (teams: list)"
    TEAM ||--o{ PROJECT : "has sub-folders"
    TEAM ||--o{ TASK : "files tasks in _tasks/"
    PROJECT ||--o{ TASK : "files tasks in _tasks/"
    TASK }o--o| AGENT : "assigned to"
    TASK }o--o| TASK : "parent / blocked by / duplicate of"
    AGENT }o--o{ SKILL : "holds (skills: list)"
    ROOM }o--|{ AGENT : "has members"
    ROOM ||--o{ MESSAGE : "transcript"
    AGENT ||--o{ ROOM_SESSION : "one per Room it works in"
    ROOM ||--o{ ROOM_SESSION : ""
    AGENT ||--|| PERSONAL_MEMORY : "work/memory/"
    TEAM ||--|| TEAM_MEMORY : "memory/"
    PROJECT ||--o| TEAM_MEMORY : "memory/"
```

The relationships that matter most:

- **An Agent can belong to many Teams.** Membership is written on the
  Agent, not on the Team. An Agent file with
  `teams: ['Business', 'Household']` is a member of both, and is on both Teams'
  **Agents** tabs. **Add an Agent** → **From other teams** lists the Agents by Team;
  an Agent with no `teams:` line appears there under **No team**.
- **A Team is a label plus a folder.** The list of Teams is every label used by
  any Agent, plus every folder directly under `Teams/`. A folder with no
  members still shows, as **No Agents**. A label with no folder gets one
  created automatically. A Team's folder may also hold `_team.md`, which names its
  team type, manager and workspace and holds its process settings, and `AGENTS.md`,
  which says how it works.
- **A Project belongs to exactly one Team** and has no members of its own. The
  Team's members work on it. Any ordinary sub-folder of a Team folder is a
  Project, except `memory` and names starting with `_` or `.`.
- **A Task belongs to one Team, and optionally one Project.** Which one is
  decided by the folder the file sits in, not by a field. A Task has at most
  **one assignee**: an Agent or you. A Task can have one parent Task
  (sub-tasks), a list of Tasks that block it, and can be marked a duplicate of
  another.
- **A Room always includes you**, plus one or more Agents. A Message belongs to
  exactly one Room.
- **An Agent keeps a separate conversation per Room**: a Room Session. It does
  not carry what was said in one Room into another. Memory, Team Memory, Tasks and
  file changes do cross between Rooms.
- **A Room is not private from your other Agents.** Every Agent can search
  Messages. By default it searches the Rooms it is a member of and its Teams'
  Rooms, and it can choose to search every Room. The Chief of Staff searches every
  Room by default.
- **A Skill is attached to Agents only**, by name, through the Agent's
  `skills:` list. One Skill can be held by any number of Agents. Skills are
  not attached to Teams, Projects or Rooms.

### Example: one Agent file

<details>
<summary>What an Agent file looks like</summary>

An Agent is a Markdown file with frontmatter. Everything below the frontmatter
is the Agent's private instructions.

```markdown
---
name: 'Nova'
title: 'Coordinator'
alias: 'nova'
teams: ['Business', 'Household']
skills: ['team-building']
---
You are Nova. You keep the team's Tasks moving and summarise progress.
```

| Field | Required | Meaning |
| --- | --- | --- |
| `name` | Yes | The Agent's identity. Must match the folder and file name. |
| `title` | Yes | Job title, shown on cards and to other Agents. |
| `alias` | Yes | Short handle for mentions, as in `@nova`. |
| `teams` | No | The Teams this Agent belongs to. |
| `skills` | No | Skills this Agent may read. |
| `adapter` | No | Which AI adapter runs it. |
| `watches` | No | Extra folders it is told about when files change. |

**Model**, **Effort** and **Work mode** are not in the file. They are stored in
`team.db`, so you can change them without touching the Markdown. The **avatar**
is stored in `avatars.json`.

</details>

## Where your data lives

Everything Huddle keeps is under one **data root**. Where it is depends on how
you run Huddle:

| How you run Huddle | Data root |
| --- | --- |
| Installed on Windows | `%LOCALAPPDATA%\Agency.Huddle\data` |
| Installed on macOS | `~/Library/Application Support/Agency.Huddle/data` |
| From a development checkout | `src/Huddle.App/App_Data` |

The configuration key `Team:DataDir` sets it. Without one it is `App_Data`,
relative to where Huddle runs. An install made with its own data folder keeps the
data in `data` inside that folder.

```text
<data root>/
├── Agents/                     Team:Acp:AgentsDir
│   └── Nova/
│       ├── Nova.md                the Agent definition
│       └── work/                  Nova's working folder (Team:Acp:WorkDir)
│           └── memory/            Nova's personal memory
├── Teams/                         Team:Teams:Dir
│   └── Business/                  a Team
│       ├── memory/                Team Memory
│       ├── _tasks/                open Tasks for the Team
│       │   ├── BUSI-0001.md
│       │   └── _closed/           closed Tasks
│       └── Website/               a Project
│           ├── memory/            Project memory
│           └── _tasks/
├── Skills/                        Team:Acp:SkillsDir; your own and overridden Skills
├── rooms/<roomId>.jsonl           one transcript per Room
├── room-sessions/<Name>.json      where each Agent can resume each Room
├── file-state/<Name>.json         what each Agent last saw of its folders
├── team.db                        SQLite: users, agents, rooms, members, models, task ID counters
├── views.json                     saved Task Views
├── library-roots.json             pinned Library folders (created on first change)
├── custom-roles.json              your own roles from Build a team (created on first change)
├── Prompts/<key>.md               one file per prompt you changed in Settings
├── appearance.json                theme and accent colour
├── avatars.json, avatars/         avatars
└── logs/                          log files, when file logging is on
```

> [!WARNING]
> Some folders under the data root are managed by the app. Do not rename or move
> `rooms/`, `room-sessions/`, `file-state/`, `avatars/`, `logs/` or `team.db`.
> The Library refuses to open them, and hand edits can lose chat history.

### Moving to another computer

For an installed copy. Your Agents, Teams, Tasks, Rooms and memory move with the
data root.

1. On the old computer, run `huddle stop`.
2. Copy the whole `data` folder from the place in the table above. Copy only
   `data`, not the folders beside it.
3. On the new computer, put it in the same place **before** you install Huddle,
   creating the folders above it. If Huddle is already installed there, run
   `huddle stop` and move its own `data` folder aside first.
4. Install Huddle, or start it if it is already installed, and sign in with
   `claude auth login`.
5. Check your Rooms and Teams. Keep the old computer's folder until you have, and
   do not run both copies: each would run your scheduled jobs.

What the folder does not carry:

- **Folders outside the data root**, such as a Team's Library folder kept
  elsewhere, pinned Library folders or a Skill Sources folder you chose. Copy
  those yourself.
- **Your Claude sign-in and Claude's own settings.**
- **Anything you set outside Huddle**, such as environment variables or edits to
  `appsettings.json`.
- **Conversations.** Expect each Agent to start afresh in each Room and catch up
  from its recent Messages.
- **Sign-ins in an Agent's browser** may need doing again.

If your user name or operating system differs, full paths change with it:

- Open each Team's **Details** tab. Where it warns that the workspace folder can't
  be read, correct **Library folder** and select **Save changes**.
- Add again any pinned or watched folder you gave as a full path.

## The rest of the guide

Everything else has a page of its own in the `UserGuide/` folder:

| Page | What it covers |
| --- | --- |
| [🤖 Working with Agents](UserGuide/agents.md) | The Agent card and its status badge; adding, editing, renaming, removing and restarting an Agent; its file; setup warnings |
| [🎨 Agent avatars](UserGuide/agent-avatars.md) | Initials, a label or an image, the background colour, and the avatar library |
| [🔐 What an Agent may do](UserGuide/agent-permissions.md) | Work modes, account connectors and the Agent's own browser |
| [📨 How Agents answer](UserGuide/agent-replies.md) | Follow-ups, several quick Messages, and what happens to unanswered Messages after a restart |
| [👥 Organising Teams and Projects](UserGuide/teams-and-projects.md) | Creating Teams and Projects, members, renaming, archiving and deleting, and the Team and Project pages |
| [🤝 Hiring Agents and Teams](UserGuide/hiring.md) | Building a team with the Chief of Staff, hiring from a team type, hire limits and models |
| [📋 Running a Team](UserGuide/team-process.md) | Process and gates, Playbooks, Missions and the Needs You level |
| [🗓️ Schedules and retrospectives](UserGuide/team-schedules.md) | Digests, manager wake-ups, Sprint proposals, the Chief of Staff roll-up and retrospectives |
| [📬 Requests between Teams](UserGuide/requests-between-teams.md) | Asking another Team for work, triage and confirming |
| [🏠 Household teams](UserGuide/household-teams.md) | The Household team |
| [💬 Chatting in Rooms](UserGuide/rooms.md) | Starting a Room, who answers, what a Message does, Room links, archiving and Team rooms |
| [🗨️ Messages and Turns](UserGuide/room-messages.md) | Referencing things, watching an Agent work, goldfish mode, attachments, pictures, links and `/compact` |
| [🧠 Your Second Brain](UserGuide/second-brain.md) | The Second Brain pattern, `AGENTS.md` rules, tidying and archiving |
| [📝 Memory and file changes](UserGuide/memory-and-file-changes.md) | What Agents remember and which files they changed |
| [✅ Tracking work with Tasks](UserGuide/tasks.md) | Tasks, their Timeline, statuses, chips, Views, editing by hand and Sprints |
| [🚦 The Human gate](UserGuide/human-gate.md) | Proof, the Definition of Done, and Accept, Request changes or Decline |
| [⏰ Scheduling jobs](UserGuide/scheduling-jobs.md) | Reminders and jobs on a timetable |
| [📚 Keeping notes in the Library](UserGuide/library.md) | Library roots, memory backups, notes, links and files |
| [🧩 Giving Agents Skills](UserGuide/skills.md) | Assigning, writing and adding Skills; the Skills page |
| [📱 Using Huddle from another device](UserGuide/remote-access.md) | Using Huddle from a phone, a tablet or another computer |
| [⚙️ Settings](UserGuide/settings.md) | Settings, Helpers and Memory Tidy |
| [💾 What happens when… (reference)](UserGuide/what-happens-when.md) | Which file each action writes |
| [🩺 Troubleshooting](UserGuide/troubleshooting.md) | Fixing what went wrong |
