# Tour screenshots

`capture.js` takes the product tour's pictures in `tour/screens/` from a running seeded app, so
they can be retaken when the screens change. Each picture is the whole 1440 x 900 window, taken
twice: in Nordic Light and in Cobalt Dark, saved as `<shot>--nordic-light.png` and
`<shot>--cobalt-dark.png`. `TOUR.md` names each shot without the Theme suffix.

The pictures are published on GitHub, so take them only from a seed root whose path holds no
user name (the default, `C:\seeds\tour`), and look at every one before committing it.

## How to run

1. Build a seed into its own root:
   `dotnet run --project src/Huddle.Seeder -- --root C:\seeds\tour`.
2. Start the app on it:
   `pwsh -NoProfile -File run.ps1 -Seed -SeedRoot C:\seeds\tour -NoAcp -NoBrowser -Port 5311`.
3. Install `playwright-core` anywhere outside the repo, for example `npm i playwright-core` in a
   scratch folder, and point `NODE_PATH` at its `node_modules`.
4. Run `node tools/tour-screenshots/capture.js [baseUrl] [outDir] [seedRoot]`. The defaults are
   `http://localhost:5311`, `tour/screens/` and `C:\seeds\tour`.

The script switches the Theme by writing the seed's `data/appearance.json`, waits until the page
renders it, and puts the file back when it is done. It also turns **Show welcome page on startup**
off in the seed's `data/welcome.json` and puts that file back, because the Welcome Tab would
otherwise open beside the page in every picture. It reads each Team Room's id from the seed's
`manifest.md`, because ids are minted on every seed run. It finds Chromium the same way as
`tools/guide-screenshots/capture.js`.

## The tour page's pictures

`--about` takes the pictures for `about/tour.html` instead, into `about/img/tour/`. That page
zooms into them, so they are denser: a 1440 x 720 window saved as 2048 x 1024. Each story's
pictures are taken in its own Theme only: Personal and family in Nordic Light, Development team
in Cobalt Dark. The window is shorter than the tour's, so each Room opens on the message its stop
starts from. The Storefront Process tab is taken twice: `process` shows its Needs You level, and
`process-gates` shows the rules Huddle enforces.

Build the seed with `--today 2026-11-27`, as for the tour's pictures, so the release on the
Storefront Feed falls on a Thursday.
