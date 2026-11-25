# Settings and appearance

Make Huddle look the way you like, see what it costs, and change the text it sends to models. For
step-by-step help, see the [User Guide](../../UserGuide/settings.md).

[Back to Features & Capabilities](../Features-&-Capabilities.md) · 📖 [In more detail](#in-more-detail) for rules, limits and fixes

## Find the rest

| Section | What it holds |
| --- | --- |
| 👤 **Profile** | Your name, alias, title, description and avatar |
| 📝 **Prompts** | The text sent to models |
| **Helpers** | Each Helper's on/off, Adapter, Model, Effort and daily cap, and **Tidy now** on the Memory Tidy card |
| **Spending** | Reported cost |
| 🎨 **Appearance** | Themes, accent colour and the Welcome page |
| **Needs You level** | How much of the Teams' work waits for you |
| 🧩 **Skills** | Skills, Packs and Sources |
| **Team types** | Built-in and custom types, and any **Problems** |
| **Library** | Pinned folders, and where Agent definitions are stored |
| **Sessions** | How much an Agent rereads when it catches up |
| **Remote access** | Devices and connection settings |

## Pick a Theme

**Settings > Appearance** offers four Theme sets, each in light and dark.

| Theme set | Out of the box |
| --- | --- |
| **Lumen** | – |
| **Fluent** | – |
| **Nordic** | Nordic Light |
| **Cobalt** | Cobalt Dark |

Choose one light and one dark Theme plus an accent colour. The Top Bar button switches between them.

## Bring back the Welcome page

Huddle opens a **Welcome** tab on each start. Untick **Show welcome page on startup** under **Settings > Appearance**
to stop that, and choose **Open Welcome page** there whenever you want it back. See
[The Welcome page](finding-your-way.md#the-welcome-page).

## See what you've spent

**Settings > Spending** shows what the Adapters reported: a line per Team, the Chief of Staff, each Agent
in no Team and the Helpers, then a **Total**. Currencies are never added together.

> [!IMPORTANT]
> This page reports only. It sets no budgets or limits.

## Change what Huddle says to models

Every piece of text sent to a model can be changed in **Settings > Prompts**, and changes apply without a
restart. Pick a prompt from the list on the left and edit it on the right. Each change is one file in the **Prompts**
root, and deleting the file restores the default.

## In more detail

### Your profile

A Name or Alias an Agent already uses is refused. Renaming yourself moves your avatar and Tasks with you, and every
Message you ever sent shows the new Name without rewriting the transcripts. A blank system opens on this page until you
save a profile.

### Themes

A Theme is a JSON skin of palette, tokens and structural traits, so adding one means editing data. The picker lists
Light Themes and Dark Themes separately. Nordic Light and Cobalt Dark apply until you choose others, and your own
choice always wins. A saved Cobalt Soft choice becomes Cobalt and keeps its accent; other older Theme choices map to Lumen.

### The Welcome page switch

<details>
<summary>Where the switch is saved</summary>

**Settings > Appearance** ends with a **Welcome page** section: the **Show welcome page on startup** switch and an
**Open Welcome page** button. The choice is saved in `welcome.json` beside the ticks you set on the Welcome page, which
the switch keeps. A hand edit of that file is picked up while Huddle runs. A missing or unreadable file counts as on,
with nothing ticked.

</details>

### Spending in depth

- A line can appear when an Agent's spend counts in more than one Team, because **Total** counts every Agent once.
- Money is shown with no trailing zeros and at most two decimals.
- The panel covers only what the Adapters report.
- Removing an Agent removes its spend from the panel.
- For one Agent, see **Spent since start** and **Total spent** on its card. For a Team, see **Spent** on its page.

### Prompts in depth

The list has a **Search prompts** box and an **All** or **Changed** filter. Prompts sit under group headings, each with a
one-sentence description, and a dot marks one you changed and haven't saved. The editor shows the prompt's description, a
table of its placeholders (what each is, and whether it is required), any warnings and **Reset**. You can switch between
prompts without losing an edit, and one **Save** writes every pending edit. On a narrow window the list becomes a select
above the editor.

**Reset all to defaults**, beside **Save**, asks first and restores every prompt. A changed prompt is a file such as
`Prompts/systemPrompt.chatRules.md`. Helper prompts are listed under **Helpers**, and an edit applies from the Helper's
next call.

The **Playbooks** group holds the default Manager and Agent Playbooks. A Team can customize its own copy on its
**Playbooks** tab, see [Running a Team](running-a-team.md#give-a-team-its-playbooks).

To see which prompts reach an Agent, use **What this Agent reads** on
[its card](agents.md#look-after-a-running-agent).

### The Needs You level

**Settings > Needs You level** sets how much of the Teams' work waits for you: **Ask me**, the default, or **Run
inside the Team**. You can also set a **Spend cap (USD)**. Every Team and Project inherits the level until it sets its
own, on its page's **Process** tab or with **Needs You level...** on a Project, and the most specific one wins. Pushes,
Tasks with an Action and connector calls wait for your Accept at both levels. The
[User Guide](../../UserGuide/team-process.md#the-needs-you-level) lists what each level lets through.

### Helpers

Each Helper has a card with an on/off switch, the Adapter, Model and Effort it runs on, a daily cap, what it spent
today and its last error. A Helper that cannot run, because Adapters are off, shows **Not running**. At its cap a Helper pauses until you allow more calls for the day. The **Memory Tidy** card
adds the next and last pass, **Tidy now** and **Open the last list**. See
[Memory Tidy](second-brain-and-memory.md#memory-tidy).

![A Helper's card with its on/off switch, Adapter, Model, Effort and daily cap, and a notice that it is paused.](../../images/components/helper-card.png)

*A Helper's card, with its on/off switch, Adapter, Model, Effort, daily cap and the paused notice.*

### Sessions

This section sets how much a fresh session rereads of a Room: a limit in Messages and an estimated limit in tokens. See
[Rooms and chat](rooms-and-chat.md#sessions-and-catch-up). A change saves when you leave the field, and a small
confirmation appears.

### Where each setting is saved

<details>
<summary>The file behind each section</summary>

| Section | Saved to |
| --- | --- |
| **Profile** | `profile.json`, with the avatar in `avatars.json` |
| **Prompts** | One file per changed prompt in `Prompts/` |
| **Helpers** | `team.db` |
| **Appearance** | `appearance.json`, and `welcome.json` for the Welcome page switch |
| **Needs You level** | `team.db` |
| **Skills** | `Skills/…` and `SkillSources/` |
| **Team types** | `TeamTypes/…`. This section is a read-only list with **Reload** |
| **Library** | `library-roots.json` |
| **Sessions** | `session-settings.json` |

</details>

### Pinning a folder

The add row in **Settings > Library** is one task: type a **Name** and a **Path**, then choose **Add**. Agent definitions
(`Agents/…`) are files in the Library's **Agents** root, and this section says where they are stored.

### Memory backups

<details>
<summary>Where Memory Tidy keeps its copies</summary>

Memory Tidy keeps its copies in the **Memory backups** root of the [Library](library.md), under `MemoryBackups/`. It is
a read-only root, and Search leaves it out. Pass folders are deleted after 90
days, set by `Team:Memory:Tidy:KeepBackupDays`.

</details>

### The User guide root

<details>
<summary>What the User guide root is</summary>

The **User guide** is a built-in, read-only root of the [Library](library.md). It ships with Huddle and is replaced
when Huddle updates. Search leaves it out, and you can hide it in **Settings > Library** like the other built-in roots.

</details>

### Other switches

<details>
<summary>Configuration keys that turn features on or off</summary>

Some features are turned on or off in configuration under the `Team:` root, such as
`Team:Jobs:Enabled`, `Team:Library:Enabled` and `Team:Tasks:Enabled`. A feature that's off also disappears from the
Activity bar or its page. For every key, see the [Engineering Guide](https://github.com/emreaydinceren/Agency.Huddle/blob/main/docs/Huddle.EngineeringGuide.md).

</details>
