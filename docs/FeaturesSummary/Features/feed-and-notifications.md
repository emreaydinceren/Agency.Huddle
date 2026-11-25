# Feed and notifications

See what your Agents and Huddle have been doing without opening every Room. For step-by-step help, see the
[User Guide](../../Huddle.UserGuide.md#feed).

[Back to Features & Capabilities](../Features-&-Capabilities.md)

The first part of this page is a quick overview. For rules, limits and fixes, see
[In more detail](#in-more-detail).

## Check the bell

The **Notifications** bell in the Top Bar counts items that need you and opens the **Notifications** panel.
It opens on **Needs you**; **All** shows the rest of the Feed.

## Catch up with the Feed

The **Feed** tab shows cards by day: Tasks created, Rooms started, documents changed, and asks raised and
resolved.

- **Filter** by Team and Agent.
- **Expand** a card for a preview.
- **Decide** on the card: accept a Task, answer a spend cap. The **Needs you** filter is the one list of what
  waits on you, and there is no separate page for it.
- **Stay current** with a live "↑ n new items" pill.

The cards sit in a centred reading column, so lines stay short.

<img src="../../images/feed/feed-tab-header.png" alt="The top of the Feed tab: a Live chip, tabs with counts, and an All teams menu." width="640">

*The Feed header, with a Live chip, tabs with counts and an All teams menu.*

## See what Helpers did

A Helper's gate change appears as a Notification with its reason. If a Helper pauses at its cap or keeps
failing, Huddle reports it in the Feed.

## Spot the less obvious items

The Feed also tells you when a Memory Tidy pass changed Agents' Memory (select the item to open the list of changes),
when an Agent set a Follow-up, when a Job or Follow-up could not run, and when a Team's spend cap needs a decision.
The **Feed** icon is the first button in the Activity bar.

## Good to know

- **Needs you** is the one complete list of what waits on you.
- Every Notification ends. An ask ends when whatever raised it settles it, and a notice ends when you dismiss it.
- Items are kept for 30 days. An ask that is still open is never deleted by age.

> [!NOTE]
> The Feed never shows Message text.

## In more detail

### What rings the bell

| Kind | What rings it |
| --- | --- |
| **Work waiting on you** | A Task assigned to you<br>A gated Task waiting for your approval<br>A Request only you can confirm<br>A Task move that a gate stopped |
| **Conversation** | A Mention, a Question or a Form<br>A Room that reached its Budget<br>A request held while its Room was paused |
| **Limits and devices** | A spend cap that was reached<br>A device asking to pair |
| **Things that did not finish** | A Job of yours that did not run<br>A Team rename that did not finish |

An item you caused yourself does not ring the bell, except a gated Task you move to **Needs you**.

### How Notifications behave

| You do this | What happens |
| --- | --- |
| Open the bell | What it shows is marked seen and the number goes away. The items stay |
| Press ✕ on a row | It's hidden from the bell and stays in the Feed |
| Select **See all activity** | The Feed tab opens on the same category |

An ask fades and leaves **Needs you** once its reason is gone, such as when you post in the Room, accept the
Task, or the Task is reassigned. A notice only tells you something, such as a Job that did not run, and leaves when you
dismiss it, from the bell or with **Dismiss** on its card. Dismissing an ask hides it from the bell, but it keeps
waiting in **Needs you** until it is settled. A gated Task you move to **Needs you** is posted as an ask.

When you decide a Task on its card in the **Feed** tab, the card stays where it is, dimmed, until the list loads
again. After **Accept** it says what your Accept did. The counts drop at once.

### Reading a Feed card

A card shows who did what, a chip for the Task, Room or document it's about, the Team, and for a Notification a pill
such as "Waiting for you". A thin bar at its left edge marks items you haven't seen, and clears next time you open the
tab.

<img src="../../images/components/feed-cards.png" alt="Two Feed cards: Hattie assigned you a Task, with an Assigned to you pill, and a Huddle card in the Helpers group saying Needs Human failed 3 times in a row, with a Waiting for you pill." width="640">

*Two Feed cards, each with a pill that says what it is waiting for.*

Press the chevron or the card's empty space to expand it. You get a preview, the other items about the same thing
under "In the Feed", and **Open Task**, **Open Room** or **Open document**. A gated Task that's waiting also
holds its decision, **Accept**, **Request changes** or **Decline**, and a spend cap holds its question,
**Let it spend another** or **No**. A notice has **Dismiss**, and a card that was held while a Room was paused keeps its
**Wake** button. Replying stays in the Room.

### Filtering

- **All | Needs you:** everything, or only what waits for you, with its count and one card per item.
- **Team:** the **All teams** select narrows the list to one Team.
- **Agent:** click an Agent's avatar to see only its items. The tab remembers this in its address.

### Helper items

| Event | What you see |
| --- | --- |
| **Needs Human** turns the gate on | A Notification with its reason, until you turn the gate off or decide the Task, it waits in **Needs you**, or it closes |
| A Helper pauses at its cap, or fails three times in a row | **Huddle** says so under **Helpers**, linking to its card on **Settings > Helpers** |
| **AGENTS.md Changes** skips a small edit | A line saying it didn't tell Agents, with the reason |
| **Team Memory** doesn't file a proposal | The reason, under **Helpers** |

A Helper's wake-up Message is written by **Huddle**, so it doesn't answer a Mention of you or clear a Room from **Needs
you**.

### Other items you may see

<details>
<summary>The full list of Activity cards and Notifications</summary>

| Item | What it tells you |
| --- | --- |
| **Memory Tidy** tidied Agents' Memory | An Activity card such as "Memory Tidy tidied 4 topic files and dropped 2 in 3 Memory folders". Select it to open the list of what changed and why, including anything Huddle refused |
| An Agent set a Follow-up | An Activity card naming the Agent, the Room and the time. Cancel it from the Room |
| A Job or Follow-up **did not run** | The Job's title and the reason, such as its Room or Agent no longer being available, or being more than a day late |
| A Team or Project reached its spend cap | A Notification asking whether to let it spend another amount. It leaves **Needs you** when you answer, or change the level or cap |
| A Team rename that could not finish | A Notification with the reason |
| You turned an Agent's account connectors or browser on or off | An Activity card, so there is a record |
| A Team was archived | An Activity card, "Team *Name* archived" |
| A Task or Sprint went ahead under **Run inside the Team** | An Activity card naming the Task that merged into main without your Accept, or the Sprint approved without you |

The Memory Tidy list stays in the Library under the **Memory backups** root.

</details>

Activity is kept for 30 days. A Notification is deleted 30 days after you dismissed it, and only once it is also
settled. An ask that is still open is never deleted by age.
