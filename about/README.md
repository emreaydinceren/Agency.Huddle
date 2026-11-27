# About Agency.Huddle

The product page: one static page that shows what Huddle does for you, in two stories you switch
between, personal and family life or a development team, and a features page with more detail.
Plain HTML, CSS and JavaScript, no build step and no library.

Open [index.html](index.html) in a browser, or serve the folder with any static file server.

## What's here

| File | What it is |
| --- | --- |
| [index.html](index.html) | The story: the problem, how Huddle answers it, the screens, and how to start |
| [features.html](features.html) | The features in detail, for both stories |
| `style.css`, `page.js` | The look and the scroll steps, shared by both pages. Under reduced motion each step changes without moving, and with JavaScript off the page reads top to bottom |
| [img/](img/) | The screenshots, from Huddle's demo data, in Nordic Light and Cobalt Dark |

## Rules for changes

- **Claim only what ships.** Every sentence is checked against
  [Features & Capabilities](../docs/FeaturesSummary/Features-&-Capabilities.md).
- **Screenshots come from the demo data,** in a data folder that holds no user name. Look at every
  picture for paths and names before committing it: the public mirror scrubs text, not pixels.
  Most pictures are the same files as [the tour's](../tour/screens/); retake them with
  `tools/tour-screenshots/`.
- **Only `transform` and `opacity` animate,** so scrolling stays smooth.
