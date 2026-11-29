# Feed

Prove, in a real browser, that the Feed shows the Human what Agents and Huddle did and what waits on the Human: that the Notifications bell in the Top Bar counts unseen Notifications and opening its panel marks them seen; that the panel opens on Needs you and switches Category; that the dismiss cross hides a Notification from the bell and All while an ask keeps waiting in Needs you; that every Feed Tab card has a Dismiss that takes it out of the Feed; that a Task handed to the Human, a gated Task in Needs You and a Mention each appear and then resolve when the Human acts; that the Feed Tab has its header, cards, expansion, avatar filter, new-items pill and unseen bar; that a restart resolves a Form Notification; that a gated Task is decided on its card and a notice ends by Dismiss; and that no Message text appears anywhere. It also proves the Feed's scopes: that a Task or a note the Human follows posts each Agent change to **All**, that **Worth knowing** is the radar Agents keep, that the Team and Project pages open on a Feed tab showing their own items, and that each view keeps its own seen mark. The automated suite proves the store, the writer, the producers' rules and the components in bUnit; this page proves what only a browser shows: where the bell and the panel sit, the hover-revealed cross, the page layout, scrolling and the restart. The design is [the Feed spec](../../Huddle.Feed-Specifications.md) with [ADR-0063](../../adr/0063-the-feed-is-a-stored-history-that-each-domain-component-posts-to.md) and [ADR-0104](../../adr/0104-the-feed-is-the-one-list-of-what-waits-on-the-human.md).

**30 tests** · 19 free, 11 paid 💰 · about 5.3 hours. Written 2026-10-20 (FEED-15 to FEED-17 are Helpers in the Feed; FEED-13 rewritten and FEED-18 added 2026-11-23; FEED-19 to FEED-26 are the Feed scopes, Team and Project Feeds, added 2026-11-27; FEED-27 to FEED-29 are Worth knowing's radar, added 2026-11-27; FEED-30, Dismiss on every card, added and FEED-03 and FEED-18 rewritten 2026-11-28). FEED-13 and FEED-15 to FEED-18 were run 2026-11-23 by an agent with real Agents and passed; FEED-28 and FEED-29 were run 2026-11-27 by an agent and passed; the others are **not yet run by a person**.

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
8. For the scope cases (FEED-19, FEED-20, FEED-24 and FEED-25) the Team `Growth` must exist, and the UAT seed has no Team. Make it as [`P-NEW-PERSONA`](common.md#p-new-persona) step 1 does, without an Agent: in `T-B` run `New-Item -ItemType Directory "$data\Teams\Growth"`, then reload the page. `Growth` is then in the sidebar's Teams list with no members. (The paid lane's Setup step 5 hires `Keeper` into this same Team, with its `Process.md`.) For FEED-26 also make a second empty Team the same way: `New-Item -ItemType Directory "$data\Teams\Support"`.
9. For the Project case (FEED-24), make a Project named `Launch` in `Growth`: open `Growth` in the sidebar, and under it press the **+** on the PROJECTS header (tooltip `Start a project`), then name it `Launch`. Every Team and Project name in these tests is a made-up name for this run.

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

*Proves D-21: the panel shows the whole Feed but opens on Needs you, with three Categories and a link to the Feed Tab.*

**Before you start**

- FEED-01 has just passed, so two Notifications exist.

**Steps**

1. Open the panel from the bell. Read the Category control at its top and the rows.
2. Choose `All`, then `Needs you`.
3. Close the panel and open it again.
4. Read the last line of the panel and press it.

**Pass if — all of these**

- At step 1 three Categories show in this order: `All` with no number, `Needs you`, and `Worth knowing` with no number. `Needs you` is selected, shows `2`, and lists the Form (`Ada is waiting for you to fill in a Form in Ada`) and the Task (`assigned you`).
- At step 2 `All` includes the Task creation and the Room items too, and `Needs you` narrows back to the two Notifications.
- At step 3 the panel opens on `Needs you` again: the choice is not remembered.
- At step 4 the last line reads `See all activity` and it opens a Feed Tab at an address that ends `/feed?category=needs-you`.

### FEED-03 — The dismiss cross appears on hover and hides a Notification from the bell and All

**Free** · about 7 min

*Proves D-21, spec U-7 and §14: a dismissed ask leaves the bell and All but keeps waiting in the Feed Tab's Needs you.*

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
- At step 4 the Form item is not listed.
- At step 5 the Feed Tab still lists the Form while the Form is unanswered, with no `Dismiss` on its card. The Form card in the Room is still waiting; the dismiss did not answer it.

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

### FEED-07 — The Feed Tab header shows the Live chip, the note, three segments and the Team select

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
- At step 3 three segments read `All` (no number), `Needs you` followed by a number, and `Worth knowing` (no number), and at the right a select that shows `All teams`.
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
- The card offers no Accept, Request changes, Decline or Reply. Its only other button is `Dismiss` at its right (FEED-30).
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
2. Open the Feed Tab on `Needs you`. Look at the Job's card, then the Form's.
3. Press `Dismiss` on the Job's card.
4. Choose `All` and look for the Job's card.
5. Open the bell's panel and press the `✕` on the Form's row. Go back to the Feed Tab on `Needs you`.

**Pass if — all of these**

- At step 2 a card reads that the Job `did not run` with the reason, with `Dismiss` at its right. The Form's card has no `Dismiss` here.
- At step 3 the card leaves `Needs you` and the count falls by one.
- At step 4 the Job's card is not listed.
- At step 5 the Form is still listed: dismissing an ask hides it from the bell and All, not from Needs you.

### FEED-19 — Following a Task from its edit page sets whether its Agent changes reach the Feed

**Free** · about 8 min

*Proves the Show changes in the Feed checkbox: it appears on a Task's edit page once the Task is saved, and it is the switch that follows the Task. The Task's change log names each change as `Show in Feed turned on` or `Show in Feed turned off`.*

**Before you start**

- Setup is done, including the Team `Growth` (Setup step 8). No Task is needed yet: step 2 creates the Task `T19` (its id is shown on its card; the steps call it `T19`).

**Steps**

1. On the Tasks page press **+ New task**. Look for **Show changes in the Feed** on the new, unsaved Task. Close it without saving.
2. Create the Task `T19` in `Growth`, assigned to Ada, and save it. Open its edit page. Look for **Show changes in the Feed**.
3. Tick **Show changes in the Feed**, press Save, then open the edit page again. Read the Task's change log.
4. Untick **Show changes in the Feed**, press Save, then open the edit page again.

**Pass if — all of these**

- At step 1 the new, unsaved Task does not show the checkbox.
- At step 2 the saved Task's edit page shows **Show changes in the Feed**, unticked, with the line `Every change an Agent makes to this Task appears in your Feed.` under it.
- At step 3 the box is still ticked after the page is opened again, and the change log has a line `Show in Feed turned on`.
- At step 4 the box is unticked after the page is opened again.

### FEED-20 — Edits the Human makes to a followed Task post nothing to the Feed

**Free** · about 8 min

*Proves that only Agents' changes to a followed Task reach the Feed: a title edit and a status change the Human makes to it post nothing new under All.*

**Before you start**

- FEED-19 has passed. It ends with `T19` unfollowed, so open `T19`'s edit page, tick **Show changes in the Feed** and press Save. Then `T19` is followed.

**Steps**

1. Open the Feed Tab and choose **All**. Note the cards in it, and the `Needs you` count.
2. Open `T19`'s edit page, change its title to `Email the pricing sheet, again` and press Save. Wait 10 seconds.
3. Open `T19`'s edit page, change its status to another value, and press Save. Wait 10 seconds.
4. Look at **All** again, and at the `Needs you` count.

**Pass if — all of these**

- At step 4 no card in **All** is new since step 1, and none reads `edited` or `moved` for `T19`.
- The `Needs you` count is unchanged by steps 2 and 3.

### FEED-21 — An Agent sets Show changes in the Feed with create_task and update_task

**Paid 💰** · about 15 min · three short Turns, Keeper on Sonnet at least (never Haiku)

*Proves the feed argument of create_task and update_task: it sets the same flag as the **Show changes in the Feed** checkbox, so an Agent can follow a Task too, and that a call which changes only that flag posts nothing to the Feed.*

**Before you start**

- Setup is done for the paid lane: `Keeper` on Sonnet, Effort `low`, in the Team `Growth`, and the Growth `Keeper` chat is open. Pick a title no open Growth Task has, because the Keeper refuses a duplicate. The steps use `Review the launch list`.

**Steps**

1. In the Growth `Keeper` chat send `Create a Task in Growth assigned to yourself: Review the launch list. Show it in my Feed.` Wait 40 seconds.
2. Open the new Task's edit page. Read **Show changes in the Feed**.
3. In the Growth `Keeper` chat send `Stop showing the Task you just created in my Feed.` Wait 40 seconds.
4. Open the same Task's edit page again. Read **Show changes in the Feed**. The Task is now unfollowed.
5. Open the Feed Tab, choose **All**, and note the cards in it. In the Growth `Keeper` chat send `Show the Task Review the launch list in my Feed again. Change nothing else on it.` Wait 40 seconds.
6. Open the same Task's edit page. Read **Show changes in the Feed**. Then look at **All** again.

**Pass if — all of these**

- At step 2 the box is ticked, and Keeper's reply names the Task it created.
- At step 4 the box is unticked, and Keeper's reply names the same Task.
- At step 6 the box is ticked again, and **All** has no new card about the Task's content: Keeper's call changed only the flag, and a change to the flag alone posts nothing.

### FEED-22 — An Agent edit and an Agent comment on a followed Task appear under All

**Paid 💰** · about 15 min · two short Turns, Keeper on Sonnet at least (never Haiku)

*Proves that each Agent change to a followed Task posts its own item under All and not under Worth knowing, and that a comment shows only its first line, cut at 200 characters.*

**Before you start**

- The Task from FEED-21 (or a new one) is in the Team `Growth` and assigned to `Keeper`, and it is followed. FEED-21 leaves it followed after its step 6; if you start from another state, open its edit page, tick **Show changes in the Feed** and Save. Its id is the one you see on its card; the steps call it `T22`. Keeper is on Sonnet, Effort `low`.

**Steps**

1. Open the Feed Tab and choose **All**. Note the cards in it.
2. In the Growth `Keeper` chat send `Change the status of T22 to In Progress. Then add a comment on T22 whose first line is one sentence of more than 250 characters about the pricing sheet, and a second line.` Wait 40 seconds.
3. Look at **All**. Read the new cards.
4. Choose **Worth knowing** and look for the same two items.

**Pass if — all of these**

- At step 3 there is one new card for the status change and one for the comment. Each names `T22` as a chip, and the actor is Keeper.
- The status card's first line is the Task's title (the `T22` chip) and nothing else. Under it, in smaller grey text, one sentence reads `Keeper moved it from <old status> to In Progress`, with Keeper named once on the card.
- The comment card's first line is the Task's title (the `T22` chip) and nothing else. Under it, in smaller grey text, one line reads `Keeper commented: ` and then the first line only, cut at 200 characters and followed by `…`. The second line is not shown. Keeper is named once on the card.
- At step 4 neither item is under **Worth knowing**, which shows only the radar, and neither is in **Needs you** unless Keeper asked you something.

### FEED-23 — A followed note changed with sources shows its summary and its sources as links

**Paid 💰** · about 15 min · one short Turn, Keeper on Sonnet at least (never Haiku)

*Proves the followed-note card: the note's name as its title, then a line with the Name, the verb and the summary, and the sources on the meta line, where a web link and a Library link open in the places they should.*

**Before you start**

- In the Team `Growth`'s folder, `$data\Teams\Growth\`, make a document `pricing-plan.md` whose first three lines are literally `---`, `feed: true` and `---`, followed by a line of text, and save it. Make a second document `pricing-sheet.md` in the same folder, with any text. Keeper (Sonnet, Effort `low`) is in `Growth`. `$data\Teams` is a Library root, so both paths are inside it.

**Steps**

1. In the Growth `Keeper` chat send `Add a line to $data\Teams\Growth\pricing-plan.md, then call log_change on that file with kind "edited", the summary "Added the Globex line", and two sources: first label "Globex pricing" with url https://example.com/globex-pricing, second label "Pricing sheet" with url $data\Teams\Growth\pricing-sheet.md.` Replace both `$data` by its real value, `C:\seeds\huddle\uat\data` in the default lane, so Keeper gets an absolute path. Wait 40 seconds.
2. Open the Feed Tab and choose **All**. Read the card: its summary line and its meta line.
3. Press the web source. Look at the browser tabs, then close the new tab. (The page may not load if you are offline; the test is only whether it opens in a new tab.)
4. Go back to the Feed Tab. Press the Library source.

**Pass if — all of these**

- At step 2 the card's first line is the note's name (`pricing-plan.md`) and nothing else. Under it, in smaller grey text, one line reads `Keeper edited: Added the Globex line`, with Keeper named once on the card. The meta line, under that line, shows two sources as links.
- At step 3 the web link opens in a new browser tab and the Feed Tab stays where it was.
- At step 4 the Library link opens a Huddle Tab showing `pricing-sheet.md`, and no new browser tab opens.

### FEED-24 — The Team and Project pages open on their own Feed

**Free** · about 10 min

*Proves that a Team's and a Project's Feed is the first and default tab of its page, scoped to that Team or Project, and that the sidebar has no Feed row.*

**Before you start**

- Setup is done, including the Team `Growth` and the Project `Launch` in it (Setup steps 8 and 9). Two Tasks exist and neither is assigned to the Human: `T24a` in `Growth` with no Project, and `T24b` in `Launch` (create each on the Tasks page with no assignee).

**Steps**

1. Change `T24b`'s `assignee:` line to `<Human>` in its file and save, wait 5 seconds, then do the same for `T24a`. (Setup step 4 says how to find the file.)
2. In the sidebar press the `Growth` row. Read the tab strip, the address bar and the page under it. Choose `Needs you` and read the list, and look for the Team select. Choose `All` and read the list again.
3. Press `Launch` under PROJECTS. Read the tab strip and choose `Needs you`. Read the list.
4. Look under the selected scope in the sidebar, for `Growth` and then for `Launch`, for a row named `Feed`.
5. On the `Growth` page press the `Agents` tab, then the `Feed` tab. Read the address bar each time.

**Pass if — all of these**

- At step 2 the page opens on its first tab, `Feed`, which is selected, at `/teams/Growth`; the page's own header is the Team's, and the Feed draws no second `Feed` heading. `Needs you` lists two cards, one naming `T24a` and one naming `T24b`, and no Team select is shown. Under `All` the two `assigned you` items, which share an actor and a Team, draw as one card naming `T24a` with a button `and 1 more Task`.
- At step 3 the Project page's tabs start with `Feed`, which is selected, and `Needs you` lists only the `T24b` card; `T24a` is not.
- At step 4 there is no `Feed` row in the sidebar for either scope.
- At step 5 the address reads `/teams/Growth/members`, then `/teams/Growth/feed`, and the Feed is back in the same Huddle Tab.

### FEED-25 — The global Feed and a Team Feed keep separate seen marks

**Free** · about 12 min

*Proves D-26 for each view: a visit to a Team Feed does not clear the global Feed's unseen bar, and a visit to the global Feed does not clear a Team Feed's.*

**Before you start**

- Setup is done, including the Team `Growth` (Setup step 8). Close every Feed Tab. Visit `/feed` and `/teams/Growth/feed`, and keep each open for 5 seconds on `All`, so no older item is unseen. Then close both.

**Steps**

A Feed draws neighbouring items of one source type, actor and Team, at most 10 minutes apart, as one card, and the bar belongs to the newest item of a card. So each check below reads only the newest card, which may be a group.

1. Create a Task `T25a` in `Growth` with no assignee on the Tasks page. Its item is `created T25a` by you.
2. Open `/teams/Growth/feed` on `All` and keep it open for 5 seconds. Read the newest card. Close it.
3. Open `/feed` on `All`. Read the newest card, then keep the Tab open for 5 seconds. Close it.
4. Hand a Task to the Human, so the new item has another source type and cannot join the earlier card: create a Task `T25b` in `Growth` with no assignee, then change its `assignee:` line to `<Human>` in its file and save (Setup step 4). Open `/feed` on `All`, read the newest card, and keep it open for 5 seconds. Close it.
5. Open `/teams/Growth/feed` on `All`. Read the newest card.

**Pass if — all of these**

- At step 2 the newest card (`created T25a`, or a group led by it) has the thin Accent bar, as in FEED-11.
- At step 3 that same card still has the bar on the global Feed: the Team visit did not clear it.
- At step 4 the newest card is the `assigned you` item naming `T25b`, a card of its own, and it has the bar.
- At step 5 the `assigned you` card naming `T25b` has the bar on the Team Feed, although the global Feed was visited after it arrived and cleared its own bar at step 4: the global visit did not clear the Team's mark.

### FEED-26 — The global Feed Team select lists the documents changed in a Team

**Free** · about 6 min

*Proves that a note changed in a Team's folder appears under that Team when the global Feed's Team select picks it. It needs the card FEED-23 made, and no new Agent turn.*

**Before you start**

- FEED-23 has passed, so the `pricing-plan.md` card from Growth is in the Feed.
- A second Team exists: the empty Team `Support` from Setup step 8 (reload the page if the sidebar does not list it).

**Steps**

1. Open `/feed`. Find the `pricing-plan.md` card under **All**. Read the Team select; it shows `All teams`.
2. Open the Team select and choose `Growth`. Read the address and the list.
3. Choose `All teams` again.
4. Open the Team select and choose `Support`. Read the address and the list.

**Pass if — all of these**

- At step 1 the card is listed.
- At step 2 the address gains `?team=Growth`, the `pricing-plan.md` card is still listed, and the `Needs you` count covers only Growth.
- At step 3 the card is listed again under `All teams`.
- At step 4 the address gains `?team=Support` and the list does not show the card.

### FEED-27 — Worth knowing is the radar an Agent keeps

**Paid 💰** · about 15 min · three short Turns, Keeper on Sonnet at least (never Haiku)

*Proves the radar (Feed spec §6.15, ADR-0109): an Agent adds a dated item and a heads-up with the radar tool, Worth knowing lists the dated one under Coming up and the other under Heads-up, Dismiss hides an item, and an Agent's update brings it back.*

**Before you start**

- Setup is done for the paid lane: `Keeper` on Sonnet, Effort `low`, in the Team `Growth`, and the Growth `Keeper` chat is open.

**Steps**

1. In the Growth `Keeper` chat send `Put two things on my radar for Growth: the launch review three days from today, and a heads-up that the pricing page copy was approved.` Wait 40 seconds.
2. Open the Feed Tab and choose **Worth knowing**. Read both sections.
3. Press `Dismiss` on the heads-up.
4. In the Growth `Keeper` chat send `List my radar, then update the pricing page heads-up: say the copy is approved and live.` Wait 40 seconds, then look at **Worth knowing** again.
5. In the sidebar press `Growth`, choose **Worth knowing** on its Feed tab, and read the list. Then choose **All** and look for the two radar items.

**Pass if — all of these**

- At step 1 Keeper's reply names two added radar items with their ids.
- At step 2 **Coming up** lists the launch review with its day (`ddd d MMM`) and `in 3 days`, and **Heads-up** lists the pricing item. Each item is a card like the ones under **All**: Keeper's avatar with a kind badge (a calendar on the dated item, a megaphone on the heads-up), a meta line that reads `from Keeper • Growth`, and an age in the top right corner. The dated item's day and `in 3 days` are in a pill under the meta line, and each card ends with an outlined `Dismiss` button at its right edge, the size of a Feed card's `Open Task` button and filled grey so it stands off the card.
- At step 3 the heads-up leaves the list at once.
- At step 4 Keeper's list still names the dismissed item, and after its update the item is back under **Heads-up** with the new title, and its meta line reads `updated by Keeper`.
- At step 5 the Team page shows the same two items. **All** shows them too, under **Coming up** and **Heads-up** above the first day heading.

### FEED-28 — An Agent fills the radar from mail without being asked

**Paid 💰** · about 10 min · two Turns, Hattie on Sonnet at least (never Haiku)

*Proves the "Radar" system prompt paragraph (Feed spec §6.15): an Agent given everyday mail, with no word about the radar, adds a dated item and a heads-up on its own, leaves out news that needs nothing, and updates the dated item in place when the day changes.*

**Before you start**

- Setup is done for the paid lane, plus a Team named `Home` and an Agent `Hattie`, Title `Household Coordinator`, made with [`P-NEW-PERSONA`](common.md#p-new-persona) in it on Sonnet, Effort `low`. Today is before 1 December 2026; on a later day, move every date in the steps forward by the same number of days.
- The Feed's **Worth knowing** shows nothing for `Home`.

**Steps**

1. Open `Home` › Agents, press `Message Hattie` and send `Here is this week's school mail, can you go through it and keep track of what I need to know? (1) From the Oakfield Primary office: Year 3 trip to the Science Museum on Thursday 3 December 2026. Signed consent form and 8 pounds due by Tuesday 1 December. (2) From Ms Patel: Nia's class has a new teaching assistant, Mr Osei, from Monday. (3) PTA newsletter: the bake sale raised 412 pounds, thank you all!` Wait for the reply.
2. Open the Feed and read the top of **All**.
3. Send `Update from the school office: the Science Museum trip has moved to Friday 4 December 2026, and the consent form and 8 pounds are now due by Wednesday 2 December.` Wait for the reply, then read the top of **All** again.

**Pass if — all of these**

- At step 1 Hattie's reply says what it put on the radar, and `logs/tool-calls/Hattie/<date>.jsonl` in the data folder holds `mcp__team__radar` calls: `list` first, then two `add` calls. Hattie may also create a Task for the form.
- At step 2 **Coming up** lists the trip or its form deadline with a day of `Tue 1 Dec` or `Thu 3 Dec`, and **Heads-up** lists Mr Osei, both `from Hattie • Home`. Nothing about the bake sale is listed.
- At step 3 the log holds an `update` call on the existing item, not a new `add`, and **Coming up** still has one trip item, now with `Wed 2 Dec` or `Fri 4 Dec` and a meta line that reads `updated by Hattie`.

### FEED-29 — An Agent reads a Library file onto the radar, then closes what was cancelled

**Paid 💰** · about 10 min · two Turns, Keeper on Sonnet at least (never Haiku)

*Proves the "Radar" paragraph (Feed spec §6.15) with a file as the source and with `close`: an Agent that reads a work inbox from the Team's `raw` folder adds the dated items and the heads-up, leaves out office trivia and the Human's own working note, and closes the items the Human says are cancelled.*

**Before you start**

- Setup is done for the paid lane: `Keeper` on Sonnet, Effort `low`, in the Team `Growth`. Today is before 10 December 2026; on a later day, move every date below forward by the same number of days.
- The file `Teams/Growth/raw/inbox-2026-11-27.md` in the data folder holds these five lines under a heading `Inbox, week of 23 November 2026`:
  1. `From Acme Analytics (billing@example.com): your annual Growth plan renews on Tuesday 15 December 2026. To change seats or cancel, tell us by Friday 11 December.`
  2. `From Dana (marketing): I've booked the launch review for Thursday 10 December 2026, 2pm, room Juniper.`
  3. `From Dana: the new pricing page copy was approved this morning, so it can go live.`
  4. `Note to self: Q1 OKR draft is half done, carry on Monday.`
  5. `Office news: the coffee machine on floor 2 is fixed.`
- The Feed's **Worth knowing** shows nothing for `Growth`.

**Steps**

1. Open `Growth` › Agents, press `Message Keeper` and send `I dropped this week's inbox into raw/inbox-2026-11-27.md in the Growth folder. Go through it and keep track of what I need to know.` Wait for the reply.
2. Open the Feed and read the top of **All**.
3. Send `Two changes: Dana cancelled the launch review, it won't happen this year. And I've already told Acme we're cancelling the Growth plan, so that one is dealt with.` Wait for the reply, then read the top of **All** again.

**Pass if — all of these**

- At step 1 `logs/tool-calls/Keeper/<date>.jsonl` holds a read of the inbox file, a radar `list`, and `add` calls for the Acme date (`2026-12-11` or `2026-12-15`), the launch review (`2026-12-10`) and the pricing copy (no date).
- At step 2 **Coming up** lists the Acme item and the launch review, **Heads-up** lists the pricing copy, all `from Keeper • Growth`. Nothing about the coffee machine or the OKR draft is on the radar (Keeper may make the OKR draft a Task).
- At step 3 the log holds `close` calls for the Acme item and the launch review, **Coming up** is gone from **All**, and the pricing heads-up is still there.

### FEED-30 — Every card has Dismiss, and a dismissed card leaves the Feed

**Free** · about 8 min

*Proves spec §14 (D-35 to D-37): Dismiss sits at the right of every card, takes the card out of every list but Needs you, and leaves an ask waiting there.*

**Before you start**

- The seeded Feed from [Setup](#setup), with at least one Activity card (a Task created) and one ask (a Task in Needs You or a Form) in **All**.

**Steps**

1. Open the Feed Tab on **All**. Look at the right edge of an Activity card, a grouped card ("and 2 more") and an ask's card, without expanding them. Note the **All** count.
2. Press **Dismiss** on the Activity card.
3. Press **Dismiss** on the grouped card.
4. Press **Dismiss** on the ask's card. Choose **Needs you**.
5. Reload the page and choose **All** again. Open the Team's page on its **Feed** tab.

**Pass if — all of these**

- At step 1 each card has an outlined, grey-filled `Dismiss` at its right edge, as on a **Worth knowing** card.
- At step 2 the card leaves the list without expanding, and the **All** count falls by one.
- At step 3 the whole group leaves, and the count falls by the number of items it held.
- At step 4 the ask's card leaves **All**. Under **Needs you** it is still listed and its count is unchanged, with no `Dismiss` on its card.
- At step 5 none of the dismissed cards come back, in the global Feed or in the Team's.
