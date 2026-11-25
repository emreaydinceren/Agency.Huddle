# Finding your way around

Huddle's window works like a code editor: an Activity bar, sidebars, tabs and one search box for
everything. For step-by-step help, see the
[User Guide](../../Huddle.UserGuide.md#a-quick-tour-of-the-screen).

[Back to Features & Capabilities](../Features-&-Capabilities.md) · 🔍 [Search everything](#search-everything) · 📖 [In more detail](#in-more-detail) for rules, limits and fixes

## Start from the Welcome page

Each time Huddle starts, a **Welcome** tab opens unless you untick **Show welcome page on startup**. It is a checklist
in two groups. **Get started** holds **Set up your profile**, **Hire your first Team** and **Open a chat**. **Learn**
holds the **User guide** and **What Huddle can do** (this feature tour, shipped with the app). Tick a setup item when
you don't need to worry about it anymore. To bring the page back, choose **Open Welcome page** in
**Settings > Appearance**.

## Search everything

Press `Ctrl+K` or `/`, then type at least 3 characters. One box finds Teams, Agents, Library files and
their contents, Tasks, and Rooms down to the matching Message.

| To | Do this |
| --- | --- |
| Narrow the search | Use a chip, or the prefix `team:`, `agent:`, `lib:`, `task:` or `room:` |
| Open in this tab | `Enter` |
| Open in a new tab | `Ctrl+Enter` |

![The search box dropdown, with chips for All, Teams, Agents, Library, Tasks and Rooms, and results grouped under Library, Tasks, Closed Tasks and Rooms, with the matching word highlighted.](../../images/components/global-search-dropdown.png)

*Search results grouped by Library files, Tasks, closed Tasks and Rooms, with the matching text highlighted.*

## Move between areas

The **Activity bar** opens the **Feed** and switches the sidebar between **Rooms**, **Teams**, **Tasks**, **Library**
and **Scheduled**. **Archived** and **Settings** are there too.

Each Team has a tile there as well, which narrows the sidebar to that one Team. Hide a tile by right-clicking it, or
with **Hide shortcut** on the Team's page.

Agents are on their Team's page, on the **Agents** tab. To find one anywhere, search for its name.

![The Activity bar, with a tile for each Team under the Feed icon, beside the Rooms sidebar with its Group by control and Needs you and All folders.](../../images/components/shell-activity-bar-sidebar.png)

*The Activity bar, with Team tiles under the Feed icon, beside the Rooms sidebar.*

## Work in tabs

| Gesture | What happens |
| --- | --- |
| **Preview** | One click opens an italic preview tab that the next click replaces |
| **Keep** | Double-click, or type on the page, to keep a tab |
| **Pin** or **close** | Pin a tab, or close it with ×, a middle-click or `Alt+W` |
| **Split** | Move a tab into a second pane to see two pages at once |
| **Come back** | Tabs and panes return after a reload or restart, per browser |

![A tab strip with a kept tab, a hovered tab showing its menu, split and close controls, and an italic preview tab.](../../images/user-guide/tab-strip.png)

*A tab strip: a kept tab, a hovered tab with its menu, split and close controls, and an italic preview tab.*

## Use the Right sidebar

The panel on the right changes with the page:

| On | Panels |
| --- | --- |
| A chat Room | **Members**, **Tasks in this chat**, **Documents in this chat** |
| A Markdown note | **Outline**, **Linked documents**, **Backlinks**, **History**, **Tags** |
| A Task from a List or Board | **Task** |
| A Task's edit page | **Activity**, **Blocked by**, **Blocks**, **Linked documents** |
| Anything, from the bell | **Notifications** |

## Use the Top Bar

The bar shows the focused tab's trail, with each crumb clickable, plus search, the light/dark switch, the
Notifications bell and the Right sidebar toggle. While a gated Task waits on you, a **Tasks need you** pill with the
count opens the Feed's **Needs you** list.

![The Top Bar, with the page's trail, the search box, the Notifications bell, the Right sidebar toggle and the light/dark switch.](../../images/components/shell-top-bar.png)

*The Top Bar: the page's trail, search, the Notifications bell, the Right sidebar toggle and the light/dark switch.*

## In more detail

### The Welcome page

- **Setting up with an assistant.** **Set up with your AI assistant** offers a prompt to copy into your own AI
  assistant, which sets Huddle up with you. It is offered on the computer running Huddle, when the setup script ships
  beside the app.
- **The items.** **User guide** opens the guide in the Library. **Set up your profile** opens **Settings > Profile**,
  **Hire your first Team** opens **Build a team**, and **Open a chat** opens the root chat.
- **First run.** The Chief of Staff starts on Sonnet, the model tiers have defaults, and Huddle itself posts the first
  onboarding message, not an Agent. The hire step of **Build a team** has **Add all suggested**.

### Search in depth

<details>
<summary>Keys, matching rules and limits</summary>

| Key | What it does |
| --- | --- |
| `Alt+1` to `Alt+6` | Pick a chip |
| `Ctrl+Left`, `Ctrl+Right` | Move between chips |

- **Matching** ignores case and looks for the exact phrase you typed.
- **Library** matches contents as well as names, for entries up to 1 MB, and note aliases.
- **Tasks** match the title, assignee, Action and the first 4,000 characters of the description, with title hits first.
- **Older items.** Closed Tasks and archived chats are found too, after the rest.
- **What opens.** An Agent opens its card. A Room opens at the matching Message.
- **No index.** Every search reads fresh, so new Messages and files appear straight away.
- **Agents search too.** An Agent's search lists every matching Message, not only the newest one in each Room, and
  can match a pattern. The Chief of Staff searches every Room; other Agents search the Rooms they are in unless they ask for all.

</details>

### Sidebar views

| Button | What the sidebar shows |
| --- | --- |
| **Rooms** | The **Rooms waiting on you** card, then **Group by: All \| Team**. **All** has **Needs you** and **All** folders. **Team** puts every Room in a folder per Team, in name order |
| **Teams** | One Team at a time, the one whose page you have open, with a Team selector, its **Projects**, and the **Rooms**, **Tasks** and **Library** of what you select. See [The Teams sidebar](#the-teams-sidebar) |
| **Tasks** | **All Tasks**, **My Tasks**, your Views and **New view** |
| **Library** | The folders and files of every root, with a search box, **New note** and **New folder** |
| **Scheduled** | Every Job, and **New job** |

**Archived** opens one page with **Teams**, **Projects** and **Rooms** tabs, where you **Restore** what you
archived.

### The Teams sidebar

The **Teams** button and a Team's tile show the same view, for one Team.

- **Team selector.** **Switch team** lists every Team and **Build a team**.
- **Projects.** **PROJECTS** lists the Team's Projects, each with its open Tasks, and its "+" starts a Project. Select
  a Project, or **No project**, to narrow what is below to its Rooms, Tasks and files.
- **Sections below.** **ROOMS**, **TASKS** and **LIBRARY** show the Team, the selected Project or **No project**. Start
  a chat with the "+" on **ROOMS**, and create a View with the "+" on **TASKS**.
- **Archiving.** The More (⋮) menus on a Team and on a Project archive it. Restore it from the **Archived** page.

### Tabs in depth

<details>
<summary>Tab shortcuts</summary>

| To | Do this |
| --- | --- |
| Move to the next or previous tab | `Alt+Page Down`, `Alt+Page Up` |
| Open a tab's menu | Right-click it, or hover and press **More (⋮)** |
| Pin it | **Pin tab**, which keeps it at the start of the strip as an icon with no × |
| Split | **Move right** or **Move left**, which opens a second pane the first time |

</details>

### Bookmarking a page

<details>
<summary>The address of every page</summary>

Every page has its own address:

| Address | Page |
| --- | --- |
| `/rooms/{roomId}` | A chat Room |
| `/teams/{Team}`, `/teams/{Team}/files` | A Team and its **Library** tab |
| `/teams/{Team}/no-project/files` | The files of a Team that belong to no Project |
| `/teams/{Team}/projects/{Project}` | A Project |
| `/teams/{Team}/tasks/{View}` | A View, narrowed to a Team |
| `/teams/{Team}/projects/{Project}/tasks/{View}` | A View, narrowed to a Project |
| `/teams/{Team}/no-project/tasks/{View}` | A View, narrowed to a Team's Tasks that belong to no Project |
| `/welcome` | The Welcome page |
| `/feed`, `/archived` | The Feed, and the Archived page |
| `/library` | The Library page, showing a document |
| `/tasks/{viewId}` | A saved View |
| `/tasks/item/{TaskId}` | One Task, over your last View |
| `/tasks/item/{TaskId}/edit` | One Task in its edit tab |
| `/settings/{tab}` | A Settings section |

</details>

### Right sidebar panels

| Panel | What it shows | What selecting it does |
| --- | --- | --- |
| **Members** | Everyone in the Room, Agents first, with status and context fill | Opens the member's profile |
| **Tasks in this chat** | Each Task mentioned, newest first | Opens the Task. The arrow scrolls to the Message |
| **Documents in this chat** | Each Library file mentioned, newest first | Opens the file. The arrow scrolls to the Message |
| **Outline** | The note's headings | Scrolls to the heading, or moves the cursor in **Edit** |
| **Linked documents** | The notes this one links to, with `(not found)` for a missing one | Opens the note |
