# 📨 How Agents answer

Part of the [Huddle user guide](../Huddle.UserGuide.md).

See how Agents follow up, answer quick Messages and pick up where they left off after a restart.

## When an Agent says it will come back to you

When an Agent tells you it will check something later ("I'll look at the build in an hour"), it can set a
**Follow-up**. The Room then shows a row such as "⏰ Nova will follow up Mon 16 Nov, 15:40: Check the build", with
**Cancel**. At that time Huddle mentions the Agent in that Room and it carries on the conversation. Follow-ups are also
listed under **Scheduled**, where **Delete job…** cancels one. A Follow-up due while the Room is paused waits until you
type or press **Continue**; if the pause lasts more than a day it is dropped, and the Feed says so.

## Several quick Messages get one reply

In an Agent's one-to-one Room, if you send several Messages while the Agent is
still answering, it answers all of them together in its next reply, once,
instead of one reply per Message. In a Room with more Agents each Mention is
still answered on its own.

## After Huddle restarts

A Message you sent that an Agent had not answered yet is not lost when Huddle
closes, crashes or the computer restarts. On the next start the Agent answers it
once it is online, and the Room shows a line, "Picked up after a restart.", that
says what is waiting and for whom. A Turn that was cut off half way runs once
more, and the Agent is told to check what it had already done. A reply is never
posted twice.

A Message older than a day (`Team:TurnQueue:ResumeWithin`) is not picked up,
and the line says so ("Not picked up after a restart: …"). A Turn you stopped
stays stopped.

While Messages wait for an Agent that is offline, or for a Room that has used its
Budget, the Room shows "Waiting for Nova: 2 Messages". Press **Don't answer** on
that row to call them off before they spend anything. Where the Agent is already
answering, its **Stop** button does the same for what waits behind it. A Room
whose Budget is spent answers its waiting Messages once you press **Continue** or
type in the Room.

A Question an Agent asked with option buttons is still waiting after a restart.

## See also

- [Room Messages](room-messages.md): sending Messages and Mentions.
- [Rooms](rooms.md): pausing, Budget and **Continue**.
- [Scheduling jobs](scheduling-jobs.md): where Follow-ups are listed under **Scheduled**.
