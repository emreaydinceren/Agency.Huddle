# 🔐 What an Agent may do

Part of the [Huddle user guide](../Huddle.UserGuide.md).

Choose how much an Agent may do on its own, and turn its account connectors and browser on or off.

## Choosing a Work mode

A **Work mode** is how much the Agent's agent may do before it must ask first.
Select **Edit** on the card and pick one in **Work mode**, directly under
**Effort**. The choices come from the Agent's Adapter, so they are the
Adapter's own names and the text under the select describes the one you picked.

For the Claude adapter the choices are:

| Choice | What it does |
| --- | --- |
| **Agent default** | Huddle sends nothing and the agent starts in its own mode, which is Manual. |
| **Manual** | The agent asks before it makes changes. |
| **Accept edits** | The agent edits files without asking. |

**Plan**, **Auto** and **Bypass permissions** are not offered. **Plan** is hidden
because an Agent in it ends its turn without posting a reply. **Auto** hands
permission decisions to the model and changes with the Model. **Bypass
permissions** removes every prompt. An operator who wants them back changes
`Team:Acp:HiddenModes`. A mode on the hidden list is never sent, even if one is
already stored for an Agent.

**In the background:**

- The mode is stored in `team.db`, not in `<Name>.md`.
- It is applied every time the Agent starts or resumes, after its Model and
  Effort.
- **Saving a different Work mode restarts the Agent and clears what it
  remembers**, as a Model change does.
- Changing the **Adapter** resets Work mode to the agent's default and the card
  says so. Each Adapter advertises its own modes, so pick one again if you want
  one.
- An Adapter that advertises no modes shows no Work mode select.

> [!WARNING]
> Work mode changes what the agent asks, not who answers. Huddle still approves
> the agent's permission requests on its own; nothing here asks you before a tool
> runs. One thing is refused whatever the mode: a tool call that writes a file
> inside the agent's own `~/.claude` folder. A shell command that redirects into
> it is not caught.

## Account connectors

An Agent cannot use your claude.ai account connectors (mail, calendar, files) unless you turn them on for that Agent. Every Agent starts with them off, including the Chief of Staff, and an Agent cannot switch them on for itself.

1. Open the Agent and find **Account connectors** under Work mode.
2. Turn the switch on. Huddle asks first: "Give {Name} access to all your connected accounts?" Choose **Give access**, or **Cancel** to leave it off.
3. Huddle restarts the Agent to apply the change; it takes effect on the Agent's next Turn. The line under the switch then says "On since" and the date.
4. Each use of a connector asks you first: a card in the Room names the Agent and the tool, shows what the Agent asked for as plain text (the Agent's words, which Huddle has not checked, and which may come from an email it read), and offers **Allow for this session**, **Always allow** or **Refuse**. Allowing for the session covers that one tool for the rest of the session; a new session asks again. **Always allow** asks once more to confirm, then lets that Agent use that one tool without asking until you remove it, so text the Agent reads (an email, say) can drive further calls to it with nobody checking. The Agent's card lists the tools you always allowed, each with a **Remove** button; turning the Agent's connectors off clears them.
5. If you do not answer within ten minutes, or press Dismiss, or the Turn stops, the call is refused, and so is every further connector call in that Turn.
6. A Work Mode that never asks before a tool runs (Bypass permissions, Auto) cannot be combined with connectors: the switch stays off and says why.

Turning the switch off applies at once, with no question. Renaming an Agent turns it off again, so switch it back on after a rename. Resetting the Chief of Staff to its default also turns it off. The switch appears only for the Claude Adapter with isolation on. For any other Adapter the card says what Huddle cannot control instead.

The Feed records each time you turn the switch on or off.

## Your Agents' browser

Every Agent has its own browser, so it can read pages that need JavaScript and work inside a site you signed in to for it. It is on for every Agent, including a new one, with nothing for you to do. An Agent opens no window until it first browses.

- **Turning it off.** Open the Agent and find **Browser** under Account connectors. The switch acts at once, with no question and no Save. The line under it says "Off. {Name} has no browser." Turn it on again the same way.
- **The window.** The first time the Agent browses, a browser window opens on this computer. It is the Agent's own, with its own sign-ins, and never your everyday browser's profile. You can watch it work.
- **Signing in.** When a site needs a login, the Agent stops and says which site. Type the password or code yourself, in that window, then tell the Agent it is done. The sign-in stays for that Agent only and is not seen by your other Agents.
- **What asks.** Reading a page runs at once. Every click, typing, key press, form step, upload, dialog answer or script asks you first, on a card in the Room that names the Agent and shows what it will do, such as the exact text to type. Choose **Allow once** or **Refuse**. There is no "always allow". If you refuse, the Agent says what it wanted to do and does not retry. If you do not answer within ten minutes, the call is refused.
- **Deleting an Agent** deletes its browser profile too, with every site it was signed in to. Renaming an Agent keeps them.
- **Work Modes.** A Work Mode that never asks before a tool runs (Bypass permissions, Auto) cannot be combined with the browser. The switch shows off and says why. Choose another Work Mode first.
- **Where it does not work.** The switch is text instead of a switch for an Adapter that is not Claude, and where no Edge or Chrome is installed. On Linux with no display the browser runs without a window, so you cannot sign in to sites for it.
- **One Room at a time.** An Agent that browses in two Rooms at once can use the browser in only one: the second gets "Browser is already in use" until the first finishes.

> [!CAUTION]
> Never give an Agent a password or a code: it is told not to type one.

The Feed records each time you turn the switch on or off. Duplicating a Team keeps a member's browser off in the copy, and resetting the Chief of Staff to its default turns it on.

## See also

- [Working with Agents](agents.md): editing an Agent, which restarts it.
- [Human gate](human-gate.md): the Messages and actions that wait for you.
