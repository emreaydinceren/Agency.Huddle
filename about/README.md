# About Agency.Huddle

The product page: one static page that shows what Huddle does for you, in two stories you switch
between, personal and family life or a development team, and a tour of the real app, screen by
screen.
Plain HTML, CSS and JavaScript, no build step and no library.

Open [index.html](index.html) in a browser, or serve the folder with any static file server.

It is published on GitHub Pages from the public mirror by
[`.github/workflows/pages.yaml`](../.github/workflows/pages.yaml), whenever a sync carries a
change to this folder across. Everything committed here is public.

## What's here

| File | What it is |
| --- | --- |
| [index.html](index.html) | The story: the problem, how Huddle answers it, the screens, and how to start |
| [tour.html](tour.html) | The tour: nine real screens for each story. Each step moves the camera onto one part of the screen and marks it, and a click opens the screen larger to explore, with the same parts as numbered spots |
| `style.css`, `page.js` | The look and the scroll steps, shared by both pages. Under reduced motion each step changes without moving, and with JavaScript off the page reads top to bottom |
| [img/](img/) | The story's screenshots, from Huddle's demo data, in Nordic Light and Cobalt Dark, and `launch-video.png`: the video's thumbnail, which is also the picture a link to either page shows when it's shared |
| [img/tour/](img/tour/) | The tour's screenshots: 2048 x 1024, so the camera stays sharp when it zooms, each story in its own Theme |

## Rules for changes

- **Claim only what ships.** Every sentence is checked against
  [Features & Capabilities](../docs/FeaturesSummary/Features-&-Capabilities.md).
- **Screenshots come from the demo data,** in a data folder that holds no user name. Look at every
  picture for paths and names before committing it: the public mirror scrubs text, not pixels.
  Most pictures in `img/` are the same files as [the tour's](../tour/screens/); retake them with
  `tools/tour-screenshots/`, and the ones in `img/tour/` with its `--about` option.
- **A tour step's `data-box` is `x y w h`,** in percent of its picture. Retaking a picture can move
  what it shows, so check each step's box against the new picture.
- **Only `transform` and `opacity` animate,** so scrolling stays smooth.
