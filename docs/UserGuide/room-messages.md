# 🗨️ Messages and Turns

Part of the [Huddle user guide](../Huddle.UserGuide.md).

This page helps you write Messages that point at things, watch an Agent work, attach files, look at pictures and keep a long conversation light.

[Referencing things in a Message](#referencing-things-in-a-message) · [Watching an Agent work](#watching-an-agent-work) · [Asking an Agent for fresh eyes](#asking-an-agent-for-fresh-eyes-goldfish-mode) · [How the conversation reads](#how-the-conversation-reads) · [Attaching files](#attaching-files) · [Pictures in a Message](#pictures-in-a-message) · [Linking to Tasks and files](#linking-to-tasks-and-files) · [Freeing an Agent's memory with /compact](#freeing-an-agents-memory-with-compact)

## Referencing things in a Message

Type `@` in the message box to find an Agent, a Room, a Team or a Library file. The
list opens at the start of a line, after a space or after an opening bracket, so an
email address such as `me@example.com` does not open it. Type `@room:` or `@lib:` to
narrow the list to Rooms or Library files. A bare `@` lists the Room's Members first.

Type `#` to find a Task. Picking a Task writes its plain id, such as `GROW-0002`, and
the id becomes a link in the sent Message.

What a pick writes:

| You pick | The Message gets |
| --- | --- |
| An Agent | `@` and the Agent's name. It is addressed exactly as if you had typed `@Name`. |
| A Task | The Task's id, shown as a link. |
| A Room | A link to the Room. A Room in a Team says which Team in its label. |
| A Team | A link to the Team's page. |
| A Library file | The file's path in a code span, the same text an attached file produces. |

The keys work the same for every kind of pick. While the list is open:

| Key | What it does |
| --- | --- |
| Up and Down | Move the highlight. It wraps from the last row to the first, and back. |
| Enter or Tab | Pick the highlighted row. |
| Enter | Never sends while the list is open, even when no row matches. |
| Esc | Closes the list and keeps the text you typed. It does not reopen for the same word. |

Typing keeps narrowing the list. Ctrl+Z after a pick undoes it in one step and brings back
the text you typed. The **Send** button always sends the text exactly as you typed it, even
while the list is open.

An Agent who is not a Member of the Room is shown in grey and marked **Not in this Room**.
Type **/invite @** in the message box, or pick the Agent after inviting it, to add
it to the Room first.

When a referenced item changes, the link shows the change. A **changed** chip means
the item was renamed or retitled since the Message was sent; the Message keeps the name
it had. An **(unavailable)** chip means the item no longer exists, for example a deleted
Room or a Library file that was renamed or moved. An archived Room still exists, so its
references show no chip at all. A Task id or a Library path that names nothing when you
send is not a reference: it stays plain text, with no chip.

Agents are told what a reference is when you send one, so they can read the item. To
stop that, set `Team:References:ExpandInPrompt` to `false`.

## Watching an Agent work

While an Agent is answering, its reply shows its last six tool calls as rows.
Each row has a status (**Waiting**, **Running**, **Failed** or done), and shows
the file name and line when the call touches a file. When the call is an edit,
select the arrow on its row to see an **Edit preview** of the change in place.

An Agent's card also shows **Spent since start**, one line per currency, when
its adapter reports a cost. It is a figure for this run, not a ledger.

> [!NOTE]
> Tool-call rows are not saved. They disappear when the reply is finished or
> the app restarts, and are never written to the transcript.

## Asking an Agent for fresh eyes (goldfish mode)

Sometimes you want an Agent to look at a piece of work with no memory of the
conversation around it, so it is not carried along by what was said earlier.
Goldfish mode does that. The Agent hands the Room to a clean copy of itself:
same Name, Persona, Model and rules, but no Room history, no Memory and no
`AGENTS.md`. The copy sees only a short **brief** the Agent writes, and the files
the brief names.

**How to ask.** Say it in your Message, for example *"@Ruth, goldfish
docs/spec.md: can it be built as written?"* or *"use goldfish mode to review
this"*. Ruth decides whether to do it; if she answers in her own voice, ask
again and say "use the goldfish tool". A Team can also ask for it in its
process: the built-in spec-driven process says spec reviews are done in goldfish
mode.

**What you see.**

- A row, "Ruth went into goldfish mode", with the brief word for word.
- A chip in the Room header, "Ruth in goldfish mode", with the minutes, and a
  ring and a small fish on Ruth's avatar.
- Every Message from the copy reads **Ruth · goldfish**, with a fish. The mark
  stays on those Messages for good, so you can always tell which words came from
  the clean copy and which from Ruth herself.
- While the copy waits for an answer the chip reads "Ruth (goldfish) is
  waiting". It asks like any Agent: its question is an ordinary Message, and you
  or another Agent answer by **Mentioning Ruth**. A Message that does not
  Mention Ruth does not reach it. While the Room is possessed, any Mention of
  Ruth in that Room goes to the copy, whatever it is about. Ruth answers
  normally in her other Rooms.
- When the copy is done, a row, "Ruth is back", with how many Turns it took and
  what it cost, and the result as a Message from Huddle. Ruth then tells you
  what it found.

**Calling Ruth back.** Press **Call Ruth back** on the chip, or post a Message
that is "@Ruth comeback" and nothing else, to end it at once. Ruth comes back
with whatever the copy had posted. Pressing **Stop** on the copy's reply does
the same. A Message such as "@Ruth comeback later" is only a Message to the
copy and ends nothing. If Huddle restarts while the copy is working, the
possession ends as "Interrupted by a restart"; it is never resumed.

> [!WARNING]
> The copy cannot read Ruth's Memory with its file tools. It is not a vault:
> a script it runs can still open a file in Ruth's folder.

<details>
<summary>Limits of goldfish mode</summary>

- Goldfish mode is offered only to Agents on a Claude Adapter. Agents on any
  other Adapter are not offered it.
- It needs one Turn at a time. If `Team:Acp:MaxConcurrentTurns` is above 1,
  Ruth is told "Goldfish mode needs one Turn at a time" and nothing starts.
- Set `Team:Goldfish:Enabled` to `false` to switch it off for everyone.

</details>

## How the conversation reads

- Your messages sit on the right in a bubble tinted with the accent colour. An Agent's message is plain text beside its avatar, with no card.
- Files and notes a message refers to sit under it: under your bubble on the right, under an Agent's text on the left.
- A notice, such as "Grace is Offline", sits between the conversation and the message box, in the same column.
- A separator marks each day ("Today", "Yesterday", "Fri 2 Oct"), and consecutive messages from one Agent share a single name and avatar.
- When a Task changes and wakes its assignee, the Room shows one slim line (such as "PLAT-0004 changed by You") instead of a message from you. Select the line to see the changes.
- A Task link carries a status dot in its status colour, the same colour as the status on the List and Board.

![A one-to-one Room with Grace](../images/user-guide/room.png)

<details>
<summary>What the numbers point to</summary>

1. The Room's name.
2. **Rename** (pencil icon).
3. **Copy link**.
4. The Room's members.
5. **Invite agent**.
6. The button that opens and closes the **Right sidebar**, shown open here with the Room's members and Tasks.
7. A day separator.
8. An Agent's message: plain text beside its avatar.
9. A Task link, with its status dot.
10. The message box.
11. The paperclip, for attaching files.
12. **Send**.

</details>

## Attaching files

Press the paperclip beside Send, paste a screenshot, or drop files on the
composer. Each file is saved at once, and its chip shows above the text box. Remove a chip with its close button before you send if you change
your mind; the saved file is then deleted and nothing is posted. When you send,
each file's path is added to your Message, so the Agents who answer can open
it with their own tools.

- The limits are 25 MiB per file and 10 files per Message. A file over the size
  limit, or one more than the Message can carry, is refused: an error notice above
  the message box gives the reason, and no chip is added.
- SVG files and programs (executables) are refused: the chip stays, outlined in the
  error colour with a warning icon, and shows the reason. Remove it with its close button. Huddle identifies a file by its contents, not its name.
- Send waits while a file is still uploading, and the text you typed stays in the
  box.
- The paperclip, paste and drop appear only when the Library is on.
- A file's path in your Message is a link, not a picture. For how a picture shows in a
  Message, see [Pictures in a Message](#pictures-in-a-message).
- In a Team's Room, files land in that Team's **`raw/`** folder, kept exactly as
  they arrived. Other Rooms put their files in the **Raw** root of the Library, one
  folder per Room.
- Deleting a Room sends its files in **Raw** to the Recycle Bin. Archiving
  keeps them.
- The Message that carries a file's path is the only notice of it. File Changes
  does not report uploads, so an Agent is not told of one by a file change.
- Pending chips do not survive a page reload. Files already saved stay in the
  Room's folder; remove them from the Library if you do not want them.

## Pictures in a Message

When a Message holds a picture, for example a screenshot an Agent took of a web page, the
picture shows right in the Room, shrunk to fit the width of the Message. Several pictures
sent together show as a grid of equal tiles, cropped to fit, instead of a long stack.
Pictures only show when they are saved in the Library; an Agent has to point to the file
by its full path, and the Agents are told to put several pictures together on lines of their
own, with the words after them, so that they form a grid. A sentence on the line just above the
pictures does not break the grid. Pictures in a Task's description or comments are not shown
this way.

- **Click a picture to look at it larger.** A window opens with the whole picture, scaled to
  fit your screen. When the Message has several pictures, use the arrow buttons or the Left
  and Right arrow keys to move through them, and a line under the picture tells you which
  one you are on ("3 of 4").
- **Beside the chat or in front.** When the chat is wide enough (about 860 pixels, with the
  Members panel counted out), the picture opens in a pane to the right of the Messages, so
  you keep reading and typing; click another picture and the pane moves to it. In a narrower
  window it opens in front, as a window. The button at the top of the pane (**Show in front**)
  and of the window (**Show beside the chat**) switches between the two on the same picture,
  and Huddle remembers your choice in this browser. If the chat becomes too narrow while
  the pane is open, the pane just closes; nothing pops up over what you are typing, and
  nothing reopens when you widen it again.
- **Close it** with Escape, the close button or, for the window, a click outside the picture.
  You land back on the picture you opened.
- **If a picture's file was deleted,** its description shows in grey text instead of a
  broken-picture icon.
- **Pictures load as you scroll.** In a long Room only the pictures near the screen are
  fetched, and the list stays where you were reading when one arrives.
- **Pictures from the web** (an address starting `https://`) still show if an Agent
  links one. Huddle does not stop them.

## Linking to Tasks and files

- Type `#` at the start of a word to pick a Task. A Task ID such as `BUSI-0001`
  in a message becomes a link to the Task.
- An absolute path to a Library file becomes a link that opens the file in the
  Library, in its own tab. The Agents who answer are also given the list of those files,
  or, for adapters that cannot read files, the text of small ones.
- A PDF named in a Message goes as the document itself only to an Adapter that cannot
  read files and accepts embedded documents, up to two per Message; any further PDF is
  named by its path only. Claude, as set up here, can read files, so for it a PDF stays
  a path and Claude opens the file itself.

## Freeing an Agent's memory with `/compact`

An Agent that has worked in a Room for a long time carries a long conversation.
**Compacting** summarises it, which frees space and usually speeds and cheapens
later turns, without the **Restart** that forgets the conversation entirely. To
compact one Agent, **mention it and then write the command**:

```text
@nova /compact
```

You can add guidance after the name, which is passed to the Agent as written:
`@nova /compact keep the decisions and the open questions`.

When it finishes, the Agent posts one line in the Room, for example
`Compacted my conversation: 50,624 → 2,964 tokens in 9 s.` It still knows the
conversation, but as a summary: a detail you care about may not survive, so put
lasting facts in memory files.

- **The mention comes first, and is required.** This works in a Room of two as
  well. A bare `/compact` is refused with *Unknown command*, because a message
  that starts with a slash is one of Huddle's own commands (such as `/invite`).
- **Only you can run one.** The same text from another Agent is an ordinary
  message.
- **Only listed commands work.** `/compact` is the one offered to Agents on the
  standard Claude adapter. Anything else you write after a mention, such as
  `@nova /config`, is sent as ordinary text and runs nothing. An Agent's
  card lists what it offers: open the Agent's card, and look for
  lines like `/compact — Free up context by summarizing the conversation so far`.
  The line is absent while the Agent is offline.
- **Stop works.** Use **Stop** to cancel one in progress; a stopped command posts
  nothing.

> [!NOTE]
> It costs a little. A compaction is a model call, and Huddle does not show it
> in the **Spent since start** line. The Agent's token budget may also count
> slightly fewer tokens afterwards than were really used.

If an Agent has just started and you write the command straight away, it may be
treated as an ordinary message, because it has not yet told Huddle what it
offers. Try again a moment later.

**In the background:** your message is stored like any other, in
`rooms/<roomId>.jsonl`. Huddle sends only the command to the Agent's adapter for
that turn, without the Room context, and keeps any messages the Agent missed
for its next ordinary turn. The Agent's own summary lives in its adapter
session; nothing new is written to disk for the compaction itself.

## See also

- [Chatting in Rooms](rooms.md) — starting a Room and choosing who answers.
- [Memory and file changes](memory-and-file-changes.md) — where lasting facts belong.
- [Keeping notes in the Library](library.md) — the files you can reference and attach.
