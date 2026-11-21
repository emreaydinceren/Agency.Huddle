# ⏰ Scheduling jobs

Part of the [Huddle user guide](../Huddle.UserGuide.md).

A **job** is an instruction that runs on a timetable, for you or for one Agent: "every weekday at 09:00, summarise
yesterday". Each job runs in its own Room, named with ⏰ and its title. Huddle posts the instruction there; an Agent then
replies, and a job for you puts its Room on [Needs you](../Huddle.UserGuide.md#needs-you) until you post in it.

To schedule one, click **Scheduled** in the Activity bar, then **New job**:

1. Choose who it is for, and give it a title and an instruction.
2. Choose how it repeats: once, every day, every weekday, on chosen days, every month on a day you pick (the 1st to the 31st), or every few hours. A day that a month does not have, such as the 31st in April, runs on that month's last day.
3. Check the **Next runs** preview, then click **Schedule**.

![The New job dialog, with For, Title, Instruction, Repeats, Time and Time zone fields, a Next runs preview, and Cancel and Schedule buttons](../images/components/dialog-job-editor.png)

A job's page shows when it runs next and how its last run went, with **Edit…**, **Pause**, **Run now**, **Open Room** and
**Delete job…**. Deleting a job keeps its Room.

Agents schedule their own jobs with the `jobs` tool. A manager can also schedule a job for a member of its Team. Only the
Chief of Staff can schedule a job for any other Agent or for you, so you can ask it: "remind me every Friday at 16:00 to
send the weekly update".

Jobs are kept in `schedule.md`: beside each Agent's definition in its Agent folder, and in `Human/schedule.md` under
the data folder for yours. You can edit the file by hand; a line Huddle cannot read is listed on the Scheduled page and
that job does not run until you fix it.

> [!NOTE]
> Huddle runs jobs only while it is running. A run that was due while Huddle was stopped or the computer was asleep
> runs once when Huddle sees it, marked "ran late", and the job carries on from then. It is never run twice for
> several missed times.
>
> A one-time job more than a day late does not run; you see "did not run" in the Feed.
>
> A paused job does not run late when you resume it.

## See also

- [Your Second Brain](second-brain.md)
- [Tasks](tasks.md)
- [Team schedules](team-schedules.md)
