# 🏠 Household teams

Part of the [Huddle user guide](../Huddle.UserGuide.md).

Household runs a family's home: school mail, meals, upkeep, appointments, bills and
renewals. Only the Household Manager is required; it gives every job one owner,
checks each draft and leads the weekly check-in. Add the roles your family needs:

| Role | Owns |
| --- | --- |
| School Liaison | School emails: parent to-dos, events, the weekly digest and draft replies. Needs `email:read`. |
| Meal Planner | The week's menu around the family's allergies, the pantry list and the grocery list. |
| Home Keeper | The upkeep calendar (boiler service, filters, bin day), contractors and warranties. |
| Health Admin | Appointments, vaccinations, prescriptions and health forms. Needs `email:read`. |
| Schedule Keeper | The family calendar and the renewals list: passports, insurance, car, memberships. |
| Finance Tracker | Bills, subscriptions and spending against the household budget. |
| Comparison Shopper | Quotes and prices for a big purchase or a renewal. |
| Retro Agent | The monthly retro, on a different vendor from the manager. Without one, the manager runs it. |

The default process, household basics, keeps a few family rules:

- **One owner per job.** Whoever owns a job notices when it is needed and sees it
  through. The "who owns what" note in Team Memory lists each area and its owner.
- **A recurring chore is one Task each time.** Huddle has no repeating Tasks, so the
  owner opens the next one a week before it is due.
- **Every spend and signature waits for you.** Such a Task carries an `action:` line,
  so it waits in In Progress until its Proof is complete, then in **Needs You** however small
  the amount.
- **Notes say where a document is kept, never its number.** "Passports in the blue
  folder", never a passport, policy or account number.
- **A weekly check-in.** Huddle wakes the Household Manager every 7 days, counted from
  the day you adopt the process, for what is done, due and slipped, and who owns each
  item. Adopt it on the day your family meets, such as a Sunday. A retro runs every 28
  days.

At onboarding the manager writes notes on allergies, emergency contacts, bin day, the
check-in day and the school's usual senders.

## Connectors

A card whose connector is not yet connected shows "Not connected yet: <connector>".
It is information, not **Needs setup**: the Agent is hired either way. A connector
counts as connected when it is listed in `connectors.json` in your data folder, such
as `{"connected": ["email:read"]}`. Huddle rereads the file each time it makes a
card; a missing or malformed file means nothing is connected. Huddle does not
connect anything itself. A Household has no workspace requirement.

**Example:** Emre picks **Household** and hires a School Liaison. The
card shows "Not connected yet: email:read" and he hires it anyway. Once email is
listed in `connectors.json`, the line is gone from the next card.

## See also

- [Running a Team](team-process.md) — the process, gates and Needs You level behind household basics.
- [Schedules and retrospectives](team-schedules.md) — the weekly check-in and monthly retro wake-ups.
- [Organising Teams and Projects](teams-and-projects.md) — how a Team is set up.
