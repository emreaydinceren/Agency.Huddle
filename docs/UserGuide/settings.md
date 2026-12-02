# ⚙️ Settings

Part of the [Huddle user guide](../Huddle.UserGuide.md).

Find the tab for what you want to change; the table says what each tab changes and where it is saved.

| Tab | What it changes | Saved to |
| --- | --- | --- |
| **Profile** | You: Name, Alias (a second name that @mentions you), Title and a short description, shown as the same card an Agent gets. Click the avatar to change it. A Name or Alias an Agent already uses is refused. Renaming yourself moves your avatar and your Tasks with you, and every message you ever sent shows the new Name; the transcript files are not rewritten. | `profile.json` (avatar in `avatars.json`) |
| **Prompts** | The text Huddle sends to Agents, such as the wake-up message. **Reset all to defaults** (beside the sticky **Save**) asks "Reset every prompt to its default?" and **Reset all** confirms. | One file per changed prompt in `Prompts/`, such as `Prompts/systemPrompt.chatRules.md`; delete a file to restore that prompt's default |
| **Helpers** | The small background agents that make one judgement for you, such as whether a Task an Agent wrote needs your acceptance. Each has a card: on or off, the Adapter, Model and Effort it runs on, a daily cap, what it spent today, its last run and its last error. See [Helpers](#helpers). | `team.db` |
| **Appearance** | You pick one light Theme and one dark Theme; the picker lists the Light Themes and the Dark Themes separately. The button in the top bar switches between your two. Until you pick, Huddle uses Nordic Light and Cobalt Dark. An accent colour is set here too; your own avatar moved to **Profile**. | `appearance.json` |
| **Needs You level** | How much of the Teams' work waits for you: **Ask me** or **Run inside the Team**, with an optional **Spend cap (USD)**. Every Team and project inherits it until it sets its own. See [The Needs You level](team-process.md#the-needs-you-level). | `team.db` |
| **Skills** | Two tabs: **Installed** (the Skills on this computer, grouped by where they come from, with their state and who uses them) and **Catalog** (one row a repository; open it to tick catalog Skills and **Ask Chief of Staff to install** them, update or remove its downloads, and add a repository from a link). A row's **⋯** menu removes the repository, and **Change…** at the bottom picks the Skill Sources folder. See [Adding Skills](skills.md#adding-skills). | `Skills/…`, `SkillSources/` |
| **Team types** | Read-only list of team types, built-in or yours, with **Reload** and a **Problems** list. | `TeamTypes/…` |
| **Library** | Pinned folders (**Pin a folder**); show or hide the built-in roots. It also says where the Agent files (`Agents/…`) and the Room database (`team.db`) are stored. | `library-roots.json` |
| **Sessions** | How much a fresh session rereads of a Room: a limit in Messages and an estimated limit in tokens. Applies from the next fresh session, with no restart. | `session-settings.json` |

**Welcome page.** The Welcome page opens as a Tab each time Huddle starts, including the first time, before you have saved a profile. It is a checklist: each setup item has a checkbox that you tick when you don't need to worry about it anymore, and a ticked item shrinks to one line. Huddle never ticks one for you. The **User guide** and **What Huddle can do** entries have no checkbox. When Huddle's onboarding files are installed and you are on the same computer, the panel at the top of the right-hand column, **Set up with your AI assistant**, offers a prompt: **Copy prompt** (**Show what gets copied** opens the text first), paste it into an AI assistant that can run commands on this computer, such as Claude Code, Claude Cowork, Codex or GitHub Copilot (Claude Sonnet at medium effort is plenty), and it walks you through setup. Huddle sends the prompt nowhere; it only goes to your clipboard. Untick **Show welcome page on startup** at the foot of the Welcome page, or under **Welcome page** on the **Appearance** tab, to stop that; the choice and your ticks are saved at once to `welcome.json` in the data root. **Open Welcome page** on the Appearance tab opens it again whenever you want it.

**Spending** (**Settings › Spending**, read-only) shows what the Adapters have reported as spent: one line per Team, the Chief of Staff, each Agent in no Team and the Helpers, each with its cost and, for Helpers, its calls. Then a **Total** counts every Agent once, however many Teams it is in, so a line appears when an Agent's spend counts in more than one Team. Amounts are shown per currency and are never added across currencies. The panel covers only what the Adapters report, and removing an Agent removes its spend from it. It sets no budgets or limits.

## Helpers

A **Helper** is a small background agent that makes one judgement about something that just happened, and lets Huddle act on its answer. It is not an Agent: it has no Room, keeps no memory, uses no tools and posts no Messages. Huddle shows it what it needs to see, it answers in a few words, and Huddle makes the change itself.

The first Helper is **Needs Human**. When an Agent creates a Task, or rewrites its title or description, Needs Human reads it. If doing the work would leave the team or could not easily be undone (a message to a customer, money, signing, publishing, merging to main, deleting data), it turns on **Requires your acceptance** for that Task. The Timeline reads `human gate on (reason: …)` by `Needs Human (Helper)`, and the Task's assignee is woken, as for any other change. The Task panel says "Turned on by the Needs Human Helper: …".

What a Helper will and will not do:

- **It only adds caution.** Needs Human can turn the gate on. Only you can turn it off.
- **Your word is final.** Once you turn the gate off on a Task, Needs Human never looks at that Task again, whatever is written in it later.
- **It never judges you.** A Task you create or edit is not judged, nor is one that already has an Action, one that is Done or Cancelled, or one where only the status or an Evidence line changed.
- **It never blocks work.** If it fails, times out or answers nonsense, the Task stays as the Agent saved it, and the Helper's card says what went wrong (**Last error**).
- **It never spends without asking.** Each Helper has a **Daily cap** of calls (50 for Needs Human). At the cap it pauses and its card says **Paused — daily cap reached**. **Continue (+10 today)** allows ten more calls for today only; saves made while it is paused are skipped and counted on the card.

On **Settings › Helpers** each Helper has a card:

| Control | What it does |
| --- | --- |
| **On** | Turns the Helper on or off. |
| **Adapter, Model, Effort** | What it runs on. Needs Human starts on Claude, Haiku, low effort. Changing the Adapter clears Model and Effort, as on an Agent's card. |
| **Daily cap** | Calls a day before it pauses and asks you. At least 1. |
| **Edit the prompt** | Opens the Helper's prompt on **Settings › Prompts**, under **Helpers**. An edit applies from the Helper's next call. |
| **Save**, **Reset to defaults** | **Save** keeps your choices. **Reset to defaults** goes back to `Team:Helpers:<Id>` in the configuration, then to the built-in defaults. |

The third Helper is **AGENTS.md Changes**. When you edit an `AGENTS.md`, it reads the old and new text and lists the rules added, changed or removed, so the Agents that follow the file can be told at their next Turn. It starts on Claude, Haiku, low effort, with a **Daily cap** of 20. Its card is like the others.

Its limits:

- It never blocks a Turn for more than 30 seconds: past that, the Agent gets the changed lines instead.
- When it calls an edit not meaningful, and the edit is small (200 changed characters or fewer), no Agent is told.

The Feed lists that skip as **AGENTS.md Changes didn't tell Agents about `<path>`: `<reason>`**, in the Helpers Category. If you disagree, say the rule to an Agent, or restart it from its card.

### Memory Tidy

The fourth Helper is **Memory Tidy**. About once a week (`Team:Memory:Tidy:When`, Sunday at 03:00 unless you change it) it looks at each Agent's own Memory folder. It skips a folder that has fewer than 10 topic files, or that has not changed since its last pass. For the others it may merge two files on one topic, shorten a file, give a file a missing description, or remove a file that is out of date. It is told to add nothing and it never creates a file. It starts on Claude, Sonnet, low effort, with a **Daily cap** of 20 calls. A pass makes one call for each folder it looks at, so it costs a few calls a week for a usual team.

- **A copy comes first.** Before Huddle changes or removes a file, it copies the file to the **Memory backups** root (see [Memory backups](library.md#memory-backups)). A copy that cannot be written stops that change.
- **You get a list.** When a pass changes a topic file, the Feed shows one item, without ringing the bell: "Memory Tidy tidied 4 topic files and dropped 2 in 3 Memory folders", and clicking it opens the pass's `changes.md`. The list names each change, the files involved, why, and anything Huddle refused. For a shortened file it shows the numbers, dates, links and addresses the new text no longer holds.
- **Undoing a change is by hand.** Open the copy in the Memory backups root, copy its text, and paste it into the file in the Agent's Memory folder in the Library (or create the file again). There is no Restore button yet. The Agent's next Turn lists the file as a changed file.
- **`tidy: keep` protects a file.** Add the line `tidy: keep` to the file's frontmatter (the block between the `---` lines at the top, beside `description`) and the Helper never sees or changes it. A file you put back by hand is judged again unless you add this line. Agents do not add it: if a file must never be changed, you mark it.
- **Huddle-wide Memory is tidied too.** After the Agents' folders the pass looks at Huddle-wide Memory (`Teams/memory`), with every description left as it is: a merge or rewrite that would change or break a description is refused. Its copies are in the pass's `Huddle` folder. A running Agent is told a file a merge removed is "Now in" the file that kept it, not that it is no longer true.
- **`reported.md` and `MEMORY.md` are never shown to the Helper.** Only the old lines of `reported.md` are dropped, as before.
- **It never blocks work.** If the call fails or times out, Memory stays as it was. It pauses at its daily cap like any Helper; **Continue** on its card allows more calls for the day.

<details>
<summary>What Huddle checks</summary>

Huddle refuses a change that adds a number, a date, a link or an e-mail address that the files did not hold, a merge that loses one of them, a rewrite that makes a file longer, and a description that does not need to change. A rewrite that removes more than half a file counts as a drop, and a pass may drop at most 3 files from one folder (`Team:Memory:Tidy:MaxDropsPerFolder`). A refused change is left out and listed; the others still happen.

</details>

> [!WARNING]
> **What it does not check:** a number written as a word ("three" for 3), a month name, a person's name, or a "not" or "never" that reverses a sentence. A reworded file can change meaning without any of these changing. Read the list, and compare with the copy when a file matters. A merge can also move text into another file of the same folder.

The card on **Settings › Helpers** has one extra section for this Helper:

| Control | What it does |
| --- | --- |
| The line above the buttons | "Next pass: Sunday 03:00 · Last pass: 22 Nov, tidied 4, dropped 2". Each part shows only when it is known. |
| **Tidy now** | Starts a pass at once. It is disabled and reads "A pass is running" while a pass runs. Pressing it while the Helper is paused at its daily cap raises the "paused" Notification. |
| **Open the last list** | Opens the newest pass's `changes.md` in the Library. |

Turn the Helper **Off** on its card and no folder is looked at. Set `Team:Memory:Tidy:MaxDropsPerFolder` to 0 and it can drop nothing.

Helpers run on an Adapter, so they do nothing while `Team:Acp:Enabled` is false; the tab says so and the cards are read only. A call costs a fraction of a cent on Haiku: at the cap of 50 a day, about 12 cents. Needs Human's wake-up of the assignee, when it turns the gate on, is a full Turn on that Agent's own model and is usually the larger cost; it happens at most once per Task. The wake-up is posted by **Huddle**, shown in the Room as a muted line, and the **Feed** tells you when a Helper pauses or keeps failing.

## See also

- [Library](library.md#memory-backups): the Memory backups root that Memory Tidy writes to.
- [The Needs You level](team-process.md#the-needs-you-level): the **Needs You level** tab in detail.
- [Skills](skills.md): the **Skills** tab in detail.
