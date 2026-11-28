# 🩺 Troubleshooting

Part of the [Huddle user guide](../Huddle.UserGuide.md).

Find the symptom you see; the right column says why and what to do.

| Symptom | Cause and fix |
| --- | --- |
| `@nova /compact` got an ordinary reply instead of compacting | The Agent does not offer that command (check its card), it was not yet online, or another Agent wrote it. Only you can run a command, and only those listed on the card. |
| `/compact` on its own says *Unknown command* | Write the mention first: `@nova /compact`. |
| An Agent forgot our conversation | It was restarted: an edit, a membership change, or **Restart**. Put lasting facts in memory files. |
| An Agent file does not appear | See **Files that didn't load** at the top of any Team's **Agents** tab. Common causes: missing `name`, `title` or `alias`, a duplicate alias, or `name` not matching the file. |
| All Agents show **Offline** | The agent host is off, for example when Huddle is started with `--Team:Acp:Enabled=false`. |
| Huddle stops at start-up: *Another program is already listening on the pipe 'team'* | Another copy of Huddle is running on this computer. Stop it, or start this copy with its own `Team:PipeName`. |
| A **Notice** row says **Auto mode unavailable** | The Agent runs on a model without auto mode; see [Running an Agent on Haiku](hiring.md#running-an-agent-on-haiku). |
| A Task did not wake its assignee | The assignee is you, the change was made by the assignee, the assignee is offline or no longer exists, or the Task's wake budget is spent (**Allow 10 more**; after a restart, use **Wake** on the Task's Notification). |
| A Task file is missing from every View | It is under **Tasks that didn't load**, or it is in `_closed/` and the View's scope is Active. |
| A Team still appears after I removed everyone | Removing members never deletes the folder. The Team shows **No Agents**. |
| A membership change was undone | An Agent Edit card that was open during the change saved its old text. Re-add the member. |
| Delete in the Library says the Recycle Bin isn't available | The file is on a network or removable drive. Delete it in your file manager. |
| A new Skill doesn't show | Check **Settings › Skills**: the **Skills** tab, under **Problems**. The `name` must match the folder name. |
| A Team type I wrote is missing from the Team type list | Check **Settings › Team Types › Problems** for the file and reason, fix it, then select **Reload**. |
| **Approve & hire** is disabled | The team details are not complete, the roster has no Agent, or it holds more Agents than a Team may; the hint beside the button says which. |
| A hire says a Team is full, or that agent processes are running | A hire limit was reached; see [Hire limits](hiring.md#hire-limits). |
| A Task would not move, with a message naming a gate | The Team's process has that gate on. Add the Evidence it asks for, or use **Move anyway** in the Task panel. |
| An Agent's `git push` was denied | The Team's `checks-before-merge` gate wants an Evidence line showing the `checkCommand` passing. The reason is in the log, not shown to the Agent. |
| A Task I edited by hand went back to its old status | A gate refused the new status; the Timeline says `outside edit refused by gate`. |
| An imported Skill says it already exists | The name belongs to a built-in Skill or to one from another source. Nothing was changed. |
| A card says **Not connected yet** for a connector | Nothing blocks the hire. To clear it, list the connector in `connectors.json` in the data folder. |
| An Agent shows Offline with *Claude needs you to sign in again* | Your Claude sign-in has expired or was never made. Run `claude` in a terminal, sign in, then send the Message again. |

## See also

- [Hiring](hiring.md): hire limits and running an Agent on Haiku.
- [Tasks](tasks.md): gates, Views and waking an assignee.
- [Skills](skills.md): writing and importing Skills.
