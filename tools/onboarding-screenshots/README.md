# Onboarding screenshots

`capture.js` takes the pictures in `onboarding/screens/` that `onboarding/START.md` shows when the
person clicks for themselves. Each picture is the whole 1440 x 900 window, taken twice: in Nordic
Light and in Cobalt Dark, saved as `<shot>--nordic-light.png` and
`<shot>--cobalt-dark.png`.

It needs two running lanes with Agents off (`Team__Acp__Enabled=false`), so nothing is spent:

- a **blank** lane: a fresh data folder, for the first-run Profile page;
- a **team** lane: a profile saved and a Household Team named `Household` hired, with the
  manager's question card in its one-to-one chat. Set `TEAM_NAME` if yours has another name.

The Build a team pictures fill in a Team named `Home` and press **Add all suggested**, but never
**Approve & hire**.

The pictures ship in every release, so use lanes whose paths hold no user name (for example
`C:\HuddleOnboard\data`), give the profile a made-up name, and look at every picture before
committing it.

## How to run

1. Start each lane: the published app with `Team__DataDir` set to the lane's data folder and
   `Team__Desktop__Enabled=true`, so it writes `instance.json` with its address.
2. Install `playwright-core` anywhere outside the repo, for example `npm i playwright-core` in a
   scratch folder, and point `NODE_PATH` at its `node_modules`.
3. Run `node tools/onboarding-screenshots/capture.js <blankDataDir> <teamDataDir> [outDir]`. The
   default `outDir` is `onboarding/screens/`.

The script switches the Theme by writing each lane's `appearance.json`, waits until the page
renders it, and puts the file back when it is done. It also turns **Show welcome page on startup**
off in each lane's `welcome.json` and puts that file back, because the Welcome Tab would otherwise
take the place of the first-run Profile page and add a Tab to the others. It finds Chromium the same
way as `tools/tour-screenshots/capture.js`.
