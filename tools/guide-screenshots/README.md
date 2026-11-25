# Guide screenshots

`capture.js` takes the annotated screenshots in `docs/images/user-guide/` from a running,
seeded app, so they can be retaken when the screens change rather than redrawn by hand.

Each image is a crop of a 1440 x 900 window in the Lumen Light Theme, taken at twice the pixel
density, with numbered callouts burned in. The callouts are placed from the live page's
element boxes, so they follow a layout change. The numbers match the numbered legend under
each image in the user guide pages under `docs/UserGuide/`; if you add, remove or reorder a callout here,
change that legend in the same commit.

| Image | Shows |
| --- | --- |
| `sidebar.png` | The Activity bar and the sidebar's Rooms view, with the Rooms waiting on you card and Grace selected |
| `tab-strip.png` | Two kept tabs (one hovered) and a preview tab |
| `tab-menu.png` | A tab's More (⋮) menu, open |
| `room.png` | The Room with Grace, with the Right sidebar open |
| `board-card.png` | PLAT-0002 on the Platform board, hovered so its More (⋮) shows |
| `build-team.png` | Build a team, step 1 |

Take them from a fresh seed, so the Rooms waiting on you card and the overdue date on PLAT-0002 are there:
`dotnet run --project src/Huddle.Seeder -- --root C:\seeds\huddle\guide-shots`, then run the app with
the mock adapter (see below). The pictures need the Agents Online, so start the app on the
free mock adapter: `run.ps1 -Seed` alone starts real, paid Agents.

## How to run

1. Start the seeded app on the mock adapter with the arguments in
   [`agents/DataSeeding.md`](../../agents/DataSeeding.md) (`Team:Acp:Enabled=true` and the four
   `Adapters:0` keys, with `Team:DataDir` set to the seed's `data` folder), build `src/Huddle.MockAdapter`
   first, and wait until the Agents show Online. Do not use `run.ps1 -Seed` or the `huddle-seed`
   launch entry: they start real Agents that spend money. The app must be in Lumen Light: pick it under Settings > Appearance, or put
   `{"theme":"lumen-light"}` in `appearance.json` in the seed's data folder. The card needs a
   Room that is waiting; a waiting Task no longer draws it.
2. Install `playwright-core` anywhere outside the repo, for example
   `npm i playwright-core` in a scratch folder, and point `NODE_PATH` at its `node_modules`.
3. Run `node tools/guide-screenshots/capture.js [baseUrl] [outDir] [seedRoot]`. The defaults are
   `http://localhost:1111`, `docs/images/user-guide/` and `C:\seeds\huddle\guide-shots`.

The script uses the newest Chromium under `%LOCALAPPDATA%\ms-playwright`
(`npx playwright install chromium` puts one there), or the `chrome.exe` named by the
`CHROMIUM` environment variable. It clears the browser's saved tabs before each shot, so
it does not depend on what you had open. It also turns **Show welcome page on startup** off in the
seed's `data/welcome.json` and puts that file back when it is done, because the Welcome Tab would
otherwise open beside the page.
