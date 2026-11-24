# Feed

Prove, in a real browser, that the Feed shows the Human what Agents and Huddle did and what waits on the Human: that the Notifications bell in the Top Bar counts unseen Notifications and opening its panel marks them seen; that the panel opens on Needs you and switches Category; that the dismiss cross hides a Notification from the bell and not from the Feed; that a Task handed to the Human, a gated Task in Needs You and a Mention each appear and then resolve when the Human acts; that the Feed Tab has its header, cards, expansion, avatar filter, new-items pill and unseen bar; that a restart resolves a Form Notification; that a gated Task is decided on its card and a notice ends by Dismiss; and that no Message text appears anywhere. The automated suite proves the store, the writer, the producers' rules and the components in bUnit; this page proves what only a browser shows: where the bell and the panel sit, the hover-revealed cross, the page layout, scrolling and the restart. The design is [the Feed spec](../../Huddle.Feed-Specifications.md) with [ADR-0063](../../adr/0063-the-feed-is-a-stored-history-that-each-domain-component-posts-to.md) and [ADR-0104](../../adr/0104-the-feed-is-the-one-list-of-what-waits-on-the-human.md).

**18 tests** · 14 free, 4 paid 💰 · about 3.3 hours. Written 2026-10-20 (FEED-15 to FEED-17 are Helpers in the Feed; FEED-13 rewritten and FEED-18 added 2026-11-23). FEED-13 and FEED-15 to FEED-18 were run 2026-11-23 by an agent with real Agents and passed; the others are **not yet run by a person**.

Read [the manual test script](../manual-tests.md) first, then [Common procedures](common.md), which defines the terminals, procedures and oracles this page names. Both are assumed below.

## Setup

Run [`P-BUILD`](common.md#p-build) then [`P-LAUNCH-UAT`](common.md#p-launch-uat). This area adds:

1. Wait until **Ada** and **Bo** are both **Online** (the status badge on each avatar in their Room). Two empty one-to-one Rooms, `Ada` and `Bo`, exist from that point.
2. In `T-B` set `$data = 'C:\seeds\huddle\uat\data'`. The Feed lives in `$data\team.db`; never open it while the app runs.
3. Find the Human's Name in **Settings → Profile**. The steps call it `<Human>`.
4. The mock Agents cannot call Task tools or Mention you, so the free tests make a Notification in two ways. A Form: send `[elicit:one]` in the `Ada` Room and Ada puts one Form to you. A Task handed to you: create a Task on the Tasks page with no assignee, find its file with `Get-ChildItem $data -Recurse -Filter '<ID>.md'`, change its `assignee:` line to `<Human>` in an editor and save. The file edit counts as an edit made outside Huddle, so its Feed item has the outside-edit mark where an Agent's avatar would be; the Notification itself is the same. A Task you create or assign in the UI makes Activity only, never a Notification, because a Notification is not posted for the Human's own action. The one exception is a gated Task you move to Needs You (FEED-13).
5. The paid tests need a real Agent made with [`P-NEW-PERSONA`](common.md#p-new-persona): Name `Keeper`, Title `Keeper`, **Model** Sonnet (the owner's rule: never Haiku for a test Agent), **Effort** `low`, in a Team named `Growth` whose `Process.md` has a Definition of Done as in [the Human gate page](human-gate.md#setup). Launch them with `P-LAUNCH-PAID` instead of `P-LAUNCH-UAT`.
6. Restarting means `P-STOP`, then the same launch command **without** re-running the seeder, so the data stays.
7. The bell is the button labelled `Notifications` at the right of the Top Bar, just left of the Right sidebar toggle. With a count, its label reads `Notifications, <n> new`. The Feed link is the `Feed` icon at the top of the Activity bar, above Chats.

## Tests

### FEED-01 — The bell counts unseen Notifications and opening the panel marks them seen

**Free** · about 10 min

*Proves the badge count, the label, and that opening the panel is what marks Notifications seen (spec U-3).*

**Before you start**

- Setup is done and no Notification exists yet. Both Rooms are empty.

**Steps**

1. Look at the bell. Hover it.
2. In the `Ada` Room send `[elicit:one]`. Do not answer the Form. Look at the bell.
3. Create a Task, hand it to the Human by editing its file as Setup step 4 says, and look at the bell again.
4. Click the bell. Look at the bell and at the Right sidebar.
5. Close the panel with the bell, and open it again.

**Pass if — all of these**

- At step 1 there is no number on the bell and the tooltip reads `Notifications`.
- At step 2 the bell shows `1`, and its label (read it in the page inspector or by hovering) is `Notifications, 1 new`.
- At step 3 it shows `2`.
- At step 4 the Right sidebar opens a panel titled `Notifications`, the number on the bell goes away, and both items are still listed in the panel.
- At step 5 the same two items are listed and the bell stays without a number.

### FEED-02 — The panel opens on Needs you and its Categories switch

**Free** · about 8 min

*Proves D-21: the panel shows the whole Feed but opens on Needs you, with six counted Categories and a link to the Feed Tab.*

**Before you start**

- FEED-01 has just passed, so two Notifications exist.

**Steps**

1. Open the panel from the bell. Read the Category control at its top and the rows.
2. Choose `All`, then `Needs you`.
3. Close the panel and open it again.
4. Read the last line of the panel and press it.

**Pass if — all of these**

- At step 1 two Categories show in this order: `All` with no number, and `Needs you`. `Needs you` is selected, shows `2`, and lists the Form (`Ada is waiting for you to fill in a Form in Ada`) and the Task (`assigned you`).
- At step 2 `All` includes the Task creation and the Room items too, and `Needs you` narrows back to the two Notifications.
- At step 3 the panel opens on `Needs you` again: the choice is not remembered.
- At step 4 the last line reads `See all activity` and it opens a Feed Tab at an address that ends `/feed?category=needs-you`.

### FEED-03 — The dismiss cross appears on hover and hides a Notification from the bell only

**Free** · about 7 min

*Proves D-21 and spec U-7: dismissing is a bell action, and the Feed keeps the item.*

**Before you start**

- A Form Notification from Ada is showing in the panel's `Needs you` list.

**Steps**

1. Open the panel on `Needs you`. Look at the Form row without hovering it.
2. Hover the Form row. Press its `✕`.
3. Look at the panel and the bell.
4. Choose `All` in the panel.
5. Open the Feed Tab, choose `Needs you`.

**Pass if — all of these**

- At step 1 no cross is visible on the row.
- At step 2 a `✕` appears on hover (and on keyboard focus), and pressing it removes the row from `Needs you` at once.
- At step 3 the bell count falls by one.
- At step 4 the Form item is still listed, so dismissing did not delete it.
- At step 5 the Feed Tab still lists the Form while the Form is unanswered (dismissing in the panel does not remove it there). The Form card in the Room is still waiting; the dismiss did not answer it.

### FEED-04 — A Task assigned to the Human appears and resolves when it is reassigned

**Free** · about 12 min

*Proves spec U-2: a Task handed to the Human is a Notification with a status line, and it resolves when the condition ends.*

**Before you start**

- Setup is done. A Task `T4` exists, assigned to Ada, in To Do.

**Steps**

1. Open the Feed Tab. Note the count on `Needs you`.
2. Change `T4`'s `assignee:` line to `<Human>` in its file and save.
3. Look at the bell and at the Feed Tab's top card.
4. Expand nothing; read the card's status pill and its time.
5. Change the `assignee:` line back to `Ada` and save. Look at the Feed Tab.

**Pass if — all of these**

- At step 3 the bell gains `1` without a reload, and the top card is a new one that names `T4` as a Task chip with `assigned you`.
- At step 4 the pill reads `Assigned to you` (and `due <date>` when the Task has a due date), in the Info outline.
- At step 5 the card stays in the list but turns dim with a `Done` pill and a check, the `Needs you` count falls by one, and the bell has no number for it.

### FEED-05 — A gated Task moved to Needs You appears with its Proof count and resolves when accepted

**Paid 💰** · about 20 min · two short Turns

*Proves spec U-4 and ADR-0061: a Notification with the Proof count, and its resolution when the Human accepts.*

**Before you start**

- Setup is done for the paid lane. A Task `G5` in the `Growth` Team is assigned to `Keeper`, has `Requires your acceptance` switched on and a Proof of four items.

**Steps**

1. In a Room with `Keeper`, send `Complete every Proof item on G5, then move G5 to Needs you.`
2. Look at the bell, then open the Feed Tab, `Needs you`.
3. Read the top card's summary, meta line and pill.
4. Open the card (press its empty space or the chevron to expand it, then `Open Task`). Press `Accept`.
5. Look at the Feed Tab and the bell.

**Pass if — all of these**

- At step 2 the bell shows a count and the Feed Tab lists a card from `Keeper`.
- At step 3 the summary reads `stopped to wait for your approval on` with a chip for `G5`, the meta line names the Team `Growth`, and the pill reads `Waiting for you`. After expanding it the Task preview shows `Proof 4/4`.
- At step 5 the item is dimmed with a `Done` pill and a check and has left the `Needs you` count, and the bell count has fallen by one. The item is still listed under `All`.

### FEED-06 — A Mention appears and resolves when the Human posts in the Room

**Paid 💰** · about 10 min · two short Turns

*Proves spec U-5: a live Mention is a Notification, and the Human's own post resolves it.*

**Before you start**

- Setup is done for the paid lane, with `Keeper` and a second Agent `Scout` (made the same way) in one Room with you, so the Room is Mention-gated.

**Steps**

1. In that Room send `@Keeper Ask me, by Mentioning me, which option to pick.`
2. Look at the bell and the Feed Tab, `Needs you`.
3. Read the card. Open the Room from its Room chip.
4. Type `Option two.` and press Enter.
5. Look at the Feed Tab and the bell.

**Pass if — all of these**

- At step 2 the bell has a count and the top card reads `mentioned you in` followed by the Room's chip, with the pill `Waiting for you`.
- At step 3 the card shows no Message text, only the Room's name.
- At step 5 the card is dimmed with a `Done` pill and has left the `Needs you` count; the bell count is lower by one.

### FEED-07 — The Feed Tab header shows the Live chip, the note, two segments and the Team select

**Free** · about 10 min

*Proves the owner's header wireframe (spec §6.9, D-20) and the Activity bar link.*

**Before you start**

- Several items exist (the earlier tests leave them), and at least one Team exists.

**Steps**

1. Press the `Feed` icon at the top of the Activity bar. Hover it.
2. Read the page header and the line under it.
3. Read the filter bar.
4. Press `Needs you`, then `All`. Read the address each time. Then change the address to `/feed?category=rooms`.
5. Open the Team select, choose a Team, read the `Needs you` count and the address, then choose `All teams`.

**Pass if — all of these**

- At step 1 a Tab titled `Feed` opens and the tooltip reads `Feed`.
- At step 2 the title reads `Feed`, a green chip with a dot reads `Live`, the subtitle reads `What Agents and Huddle did, newest first. Each line links to the Task, Room or document it's about.`, and under it an eye icon and the line `You can decide here. The Feed never shows message text.`
- At step 3 two segments read `All` (no number) and `Needs you` followed by a number, and at the right a select that shows `All teams`.
- At step 4 the address becomes `/feed?category=needs-you`, then `/feed`, and the list changes each time with the highlighted segment following. The old `/feed?category=rooms` address shows everything, with `All` highlighted.
- At step 5 the select lists `All teams` first, then every Team, the address gains `?team=<Team>`, and the `Needs you` count covers only that Team.

### FEED-08 — A card expands to a Task preview with buttons that change nothing

**Free** · about 12 min

*Proves D-27: for a Task that does not wait on the Human the expansion is a read-only preview, and none of its buttons writes anything. FEED-13 is the Task that waits.*

**Before you start**

- A card for a Task that is not in Needs You exists in the Feed Tab (the Task from FEED-04 will do). Note the Task's status, assignee and Change log before you start.

**Steps**

1. Press the chevron (`Show details`) on that card. Read it.
2. Press the chevron on a different card.
3. Press `Escape`.
4. Expand the Task card again. Press `Open Task`, then go back to the Feed Tab.
5. Compare the Task with your notes from before step 1.

**Pass if — all of these**

- At step 1 a line reads `Task · <Team>`, an inset preview shows the id, title, Status, Assignee, Due and Proof, and under `In the Feed` up to five rows list the Task's other items; the item you expanded is not among them. The buttons are `Open Task` (filled) and, when the Task has an origin Room, `Open Room`.
- At step 2 the first card collapses: only one card is expanded at a time.
- At step 3 the expanded card collapses.
- At step 4 `Open Task` opens the Task in a Tab.
- The card offers no Accept, Request changes, Decline, Reply or Dismiss.
- At step 5 nothing about the Task has changed, and its Change log has no new entry.

### FEED-09 — Clicking an avatar opens the profile, and the Agent filter lives in the address

**Free** · about 6 min

*Proves spec U-8: an avatar opens the profile popover, and an `?agent=` filter in the address is remembered by the Tab.*

**Before you start**

- A card from Ada exists (the Form from FEED-01).

**Steps**

1. In the Feed Tab click Ada's avatar on a card. Then press Escape.
2. Hover the small round badge at the bottom right of any card's avatar.
3. Change the address to `/feed?agent=Ada` and read the filter bar.
4. Close the Tab and reopen it from Tab history, or reload the browser.
5. Press the `×` on the chip.

**Pass if — all of these**

- At step 1 Ada's profile popover opens beside the avatar, with Edit and Message, and the address stays `/feed`. Escape closes it and focus returns to the avatar. A card whose actor is Huddle or a Helper has a mark that is not a button.
- At step 2 a tooltip names the badge in words, for example `Created` or `Needs you`.
- At step 3 only Ada's cards are listed, and a chip reads `Agent: Ada ×` just left of the Team select. The segment counts change to Ada's items only.
- At step 4 the Tab still shows only Ada's cards.
- At step 5 the chip goes, the address is `/feed` again and every card is back.

### FEED-10 — New items wait behind a pill when the list is scrolled

**Free** · about 10 min

*Proves D-22: live items insert at once only when the list is at its top.*

**Before you start**

- The Feed Tab has enough cards to scroll. Zoom the browser to 200 per cent or make the window short if it does not.

**Steps**

1. With the list at its top, create a Task on the Tasks page. Look at the Feed Tab (it can be in a second window).
2. Scroll the Feed Tab down a screen. Create two more Tasks.
3. Look at the top of the list.
4. Press the pill.

**Pass if — all of these**

- At step 1 the new `created` card appears at the top by itself, without a reload.
- At step 3 a floating pill at the top centre reads `↑ 2 new items`, and the cards under your eyes have not moved.
- At step 4 the two cards are inserted and the list scrolls to the top; the pill goes. With one waiting item it reads `↑ 1 new item`.

### FEED-11 — The unseen bar clears on the next visit

**Free** · about 8 min

*Proves D-26: the Tab's seen mark moves two seconds after the Tab is shown, and bars already drawn stay for that view.*

**Before you start**

- Close any Feed Tab. Create two Tasks, so two Activity items are newer than the last time the Tab was shown.

**Steps**

1. Open the Feed Tab. Look at the two newest cards for a bar at their left edge, and at their ages. Keep looking for five seconds.
2. Open another Tab, then return to the Feed Tab without reloading.
3. Close the Feed Tab and open it again from the Activity bar.

**Pass if — all of these**

- At step 1 the two newest cards have a thin Accent bar down their left edge and an Accent age, and the bar stays while you watch.
- At step 2 the bars are still drawn: they stay for the view.
- At step 3 no card has a bar.

### FEED-12 — A restart resolves a Form Notification

**Free** · about 8 min

*Proves spec U-11: a Form lives in memory, so after a restart its Notification is resolved at startup.*

**Before you start**

- An unanswered Form from Ada exists (send `[elicit:one]` in the `Ada` Room if not) and its Notification is unresolved in the Feed Tab.

**Steps**

1. Note the bell count and the Feed Tab's `Needs you` count.
2. Restart (Setup step 6). Open `http://localhost:5100/` and wait for Ada to be Online.
3. Look at the bell, the Feed Tab's `Needs you` count and the Form's card.
4. Open the `Ada` Room.

**Pass if — all of these**

- At step 3 the Form's card is dimmed with a `Done` pill, it has left the `Needs you` count, and the bell has no number for it.
- At step 4 the Form card is no longer waiting above the composer (a Form does not survive a restart).
- No new Feed item was added by the restart itself.

### FEED-13 — A gated Task is decided on its Feed card

**Free** · about 12 min

*Proves D-28, D-29 and D-31: the Human's own move into Needs You is an ask, the decision is offered on the expanded card and nowhere it does not wait, and an open card follows a decision made elsewhere.*

**Before you start**

- Two Tasks, `T13a` and `T13b`, assigned to Ada in a Team with no `## Definition of Done`, each with **Requires your acceptance** switched on and In Progress. Two browser windows on the app.

**Steps**

1. Move `T13a` to Needs You yourself, then `T13b`. Look at the bell and open the Feed Tab on `Needs you`.
2. Expand the `T13a` card. Read it from the preview down, and look at which button is filled.
3. Open **More decisions** (⋮) on the card, look at its one entry and close the menu. Press the card's `Request changes` button and close the dialog with `Escape`.
4. Press `Accept`. Look at the list, the `Needs you` count and the `Tasks need you` pill in the Top Bar.
5. Expand the `T13b` card. In the second window open `T13b` and press `Request changes` with a reason. Look at the first window without touching it.
6. Choose `All`. The two cards are now one; press `and 1 more Task` on it and expand the `T13a` card.

**Pass if — all of these**

- At step 1 each Task has a card of its own, reading `You moved` the Task `to Needs you`, and the bell counts both.
- At step 2 under the preview are `Your decision`, what Accept will do, `Request changes` and `Accept`. `Accept` is the only filled button; `Open Task` is outlined. The sentence on what Accept will do appears once. There is no `Review in Needs you`.
- At step 3 the entry is `Decline`, and after `Escape` the dialog is gone and the card is still expanded.
- At step 4 the Task is Done and the count falls by one. The `T13a` card is still in the list, expanded and dimmed with a `Done` pill. It shows `You accepted this` with the time in the decision's place, with a check icon, and keyboard focus is on the card's own row rather than back at the top of the page.
- At step 5 the `T13b` card leaves `Needs you` by itself.
- At step 6 the card has a `Done` pill and no decision. Its sentence says `You accepted this` with the time, not what Accept would do.

### FEED-14 — No Message text appears anywhere in the Feed

**Free** · about 8 min

*Proves policy 2: an item names a Room and what happened there, never what anyone wrote.*

**Before you start**

- In the `Ada` Room send `SENTINEL-4471 please review`, then `[elicit:one] SENTINEL-4471`. The Room's Transcript holds the sentinel; the Form is a Notification.

**Steps**

1. Open the Feed Tab, `All`. Search the page (Ctrl+F) for `SENTINEL-4471`. Expand the Form card and search again.
2. Open the panel from the bell on `All` and search it.
3. `P-STOP`. In `T-B` copy `$data\team.db*` (the database and its `-wal` file) to a scratch folder and run `Get-ChildItem <scratch> | ForEach-Object { [Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes($_.FullName)).Contains('SENTINEL-4471') }`.

**Pass if — all of these**

- Steps 1 and 2 find no match: not in a summary, a meta line, a pill, a tooltip or an expansion.
- At step 3 every copied file prints `False`. The sentinel may still appear in the Transcript files, which are not the Feed.

### FEED-15 — A Helper's gate change is a Notification with its reason, and the wake-up is Huddle's

**Paid 💰** · about 15 min · one Haiku call and one short Turn

*Proves Helpers in the Feed spec §5.2 and §5.6: the `task-gate-on` item a Helper causes is a Notification with the reason, and the Helper mark, it resolves when you turn the gate off, and the wake-up Message is posted by Huddle and leaves an unanswered Mention in Needs you.*

**Before you start**

- Setup is done for the paid lane, with the real Claude adapter ([Helpers setup](helpers.md#setup)) and `Keeper` in the Team `Growth`. **Settings › Helpers** shows Needs Human **On**.
- Open the Keeper's chat in the Team: on the **Growth** row of the sidebar choose `⋯` then **New room** and tick **Keeper**, or open the `Keeper` chat already listed under Growth. A Task the Keeper creates here takes this chat as its origin, so its wake-up comes back here; and this is also where a Growth Task with no origin is woken. Every step happens here.
- Pick a title no open Growth Task has: the Keeper refuses a duplicate. The steps use `Email the pricing sheet to Globex`.

**Steps**

1. In the Growth `Keeper` chat send `Create a Task in Growth assigned to yourself: Email the pricing sheet to Globex. Then ask me which colour, writing @<Human> in your reply, and wait.` Wait 40 seconds. The Keeper's reply Mentions you after your own message, so the Mention is unanswered.
2. Look at the bell, then open the Feed Tab on `Needs you`.
3. Read the top card: the avatar, the summary, the pill and, after expanding it, the preview. Read the status line of its row in the bell's panel.
4. In the Growth `Keeper` chat read the line after the Keeper's Mention.
5. Look at the **Rooms waiting on you** card in the sidebar and the Feed Tab on `Needs you`.
6. Open the Task. If it names no Action, switch `Requires your acceptance` off and Save. If the Helper also set an Action, the switch is locked on and Decline only shows once the Task waits for you: set **Status** to `Needs You` and Save, then choose **Decline** from the ⋮ menu on the **Your decision** card and give a reason. Look at the Feed Tab.

**Pass if — all of these**

- At step 2 the bell shows a count and the card is listed under `Needs you`.
- At step 3 the avatar is the Helper mark (a head outline), not an Agent's picture; the summary reads `Needs Human (Helper) turned on Requires your acceptance for` with a chip for the Task, or `Needs Human (Helper) set the Action "<step>" on` when the Helper named the step, followed by a reason in the same sentence; the pill reads `Waiting for you`; the status line in the panel reads `Asked <hh:mm> · you can turn it off on the Task`, or `Asked <hh:mm> · accept or decline it on the Task` with an Action; and the expanded Task preview ends with a line `Turned on by the Needs Human Helper: …` with no doubled full stop.
- At step 4 the wake-up comes after the Keeper's Mention, names `Needs Human (Helper)`, and is a muted one-line row, not a bubble, not written under your Name. If the wake-up came before the Mention, the order proves nothing: record Inconclusive and rerun with a new title.
- At step 5 the Growth `Keeper` chat is still on the **Rooms waiting on you** card with its Mention, and its Mention Notification is still unresolved.
- At step 6 the card is dimmed with a `Done` pill and has left the `Needs you` count; it is still listed under `All`.

### FEED-16 — A Helper that keeps failing reaches the Feed, and turning it off clears it

**Paid 💰** · about 12 min · four short Agent Turns; the Helper makes no call

*Proves Helpers in the Feed spec §5.3: one `helper-failing` item at the third failure in a row, linking to the card, resolved when the Helper is turned off.*

**Before you start**

- Set the Needs Human Adapter to `nope` exactly as [HELPERS-07](helpers.md#helpers-07--a-failure-leaves-the-task-as-saved-and-says-why-u-8-u-10) does: the configuration, a relaunch, then **Reset to defaults** on the card. Only an Agent's save is judged, so the Tasks need a real Agent (the mock cast cannot call tools). Note any older `failed` item under `All`.
- Run HELPERS-07 first if you like: its Task is this test's first failure.
- Afterwards relaunch without the setting and press **Reset to defaults**.

**Steps**

1. Ask an Agent to create three Tasks, one after another, each a minute apart, then a fourth. Wait 30 seconds after each.
2. Look at the bell, then open the Feed Tab on `Needs you`.
3. Read the status line of its row in the bell's panel. Read the card, expand it, and press `Open Helper settings`.
4. On the Needs Human card switch **On** off and press **Save**. Return to the Feed Tab.

**Pass if — all of these**

- After the first and second Task there is no `failed` item in the Feed. After the third there is one, and the fourth Task adds no second item.
- At step 3 the card's actor is `Huddle`; the summary reads `Needs Human failed 3 times in a row` with the Helper's name as a chip, then the last error; the status line in the panel reads `Since <hh:mm> · Tasks are not being judged`; the badge is an alert mark. The expanded preview shows `Status Off`/`On`, what the Helper runs on, today's calls, and the last error with its time. `Open Helper settings` opens **Settings › Helpers** and scrolls the Needs Human card into view.
- At step 4 the card is dimmed with a `Done` pill and has left the `Needs you` count.

### FEED-17 — A Helper at its cap reaches the Feed once, and Continue clears it

**Paid 💰** · about 12 min · one Haiku call

*Proves Helpers in the Feed spec §5.3: one `helper-paused` item per pause, however many saves are skipped, resolved by Continue.*

**Before you start**

- Setup is done for the real adapter. On the Needs Human card set **Daily cap** to `1`, press **Save**, and note `0 of 1 calls today`.

**Steps**

1. Ask an Agent to create a Task. Wait 30 seconds: the card shows `1 of 1 calls today`.
2. Ask an Agent to create two more Tasks, a minute apart. Wait 30 seconds.
3. Open the Feed Tab on `Needs you`. Read the card, then the status line of its row in the bell's panel.
4. On the Needs Human card press **Continue (+10 today)**. Return to the Feed Tab.

**Pass if — all of these**

- At step 3 there is exactly one item, by `Huddle`, reading `paused Needs Human: its daily cap of 1 calls is reached` with the explanation that Agents' Tasks are not judged until you continue or the day ends, and, in the panel, the status line `Paused <hh:mm> · Continue is on the Helper's card`. The card shows `2 skipped while paused`.
- At step 4 the item is dimmed with a `Done` pill and has left the `Needs you` count.

### FEED-18 — Dismiss ends a notice

**Free** · about 8 min

*Proves D-30: a Notification nothing else resolves ends when the Human dismisses it, and an ask does not.*

**Before you start**

- A one-off Job for **You**: **Scheduled**, **New job**, **You**, Repeats **Once**, tomorrow.

**Steps**

1. `P-STOP`. In the Job's file set its time to two days ago. Relaunch without re-running the seeder and wait for Ada to be Online. In the `Ada` Room send `[elicit:one]` and do not answer the Form.
2. Open the Feed Tab on `Needs you`. Expand the Job's card, then the Form's.
3. Press `Dismiss`.
4. Choose `All` and find the Job's card.
5. Open the bell's panel and press the `✕` on the Form's row. Go back to the Feed Tab on `Needs you`.

**Pass if — all of these**

- At step 2 a card reads that the Job `did not run` with the reason, and its expansion holds `Dismiss`. The Form's expanded card has no `Dismiss`.
- At step 3 the card leaves `Needs you` and the count falls by one.
- At step 4 the card is dimmed with a `Done` pill.
- At step 5 the Form is still listed: dismissing an ask hides it from the bell only.
