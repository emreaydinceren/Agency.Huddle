// Captures the annotated screenshots in docs/images/user-guide/ from a running seeded app.
// Usage: node capture.js [baseUrl] [outDir] [seedRoot]. See README.md in this folder.
'use strict';

const path = require('path');
const fs = require('fs');
const os = require('os');
const { chromium } = require('playwright-core');

const BASE = process.argv[2] || 'http://localhost:1111';
const OUT = process.argv[3] || path.resolve(__dirname, '../../docs/images/user-guide');
const SEED = process.argv[4] || 'C:\\seeds\\huddle\\guide-shots';
const WELCOME = path.join(SEED, 'data', 'welcome.json');
const VIEWPORT = { width: 1440, height: 900 };
const SCALE = 2;
const CALLOUT = '#d6336c';
const RADIUS = 11;

/** Finds the newest Chromium that Playwright has downloaded, unless CHROMIUM is set. */
function chromiumPath() {
  if (process.env.CHROMIUM) {
    return process.env.CHROMIUM;
  }
  const root = path.join(os.homedir(), 'AppData', 'Local', 'ms-playwright');
  const dirs = fs.readdirSync(root).filter((d) => /^chromium-\d+$/.test(d)).sort().reverse();
  for (const d of dirs) {
    for (const sub of ['chrome-win64', 'chrome-win']) {
      const exe = path.join(root, d, sub, 'chrome.exe');
      if (fs.existsSync(exe)) {
        return exe;
      }
    }
  }
  throw new Error('No Chromium found; set CHROMIUM to a chrome.exe.');
}

/** The point on a box that a callout's leader line ends at. */
function anchorPoint(box, at) {
  switch (at) {
    case 'left': return { x: box.x, y: box.y + (box.height / 2) };
    case 'right': return { x: box.x + box.width, y: box.y + (box.height / 2) };
    case 'top': return { x: box.x + (box.width / 2), y: box.y };
    case 'bottom': return { x: box.x + (box.width / 2), y: box.y + box.height };
    default: return { x: box.x + (box.width / 2), y: box.y + (box.height / 2) };
  }
}

/**
 * Resolves each callout to a badge and a leader-line end in canvas coordinates (the clip plus its
 * padding). A badge sits at the anchor moved by dx/dy, or in the middle of a padding band when
 * bx is 'left'/'right' or by is 'top'/'bottom'.
 */
async function resolveCallouts(callouts, clip, pad) {
  const width = pad.left + clip.width + pad.right;
  const height = pad.top + clip.height + pad.bottom;
  const marks = [];
  for (const c of callouts) {
    const box = await c.target.boundingBox();
    if (!box) {
      throw new Error(`Callout ${c.n} has no box.`);
    }
    const a = anchorPoint(box, c.at || 'left');
    const end = { x: a.x - clip.x + pad.left, y: a.y - clip.y + pad.top };
    let x = end.x + (c.dx || 0);
    let y = end.y + (c.dy || 0);
    if (c.bx === 'left') {
      x = pad.left / 2;
    }
    if (c.bx === 'right') {
      x = width - (pad.right / 2);
    }
    if (c.by === 'top') {
      y = pad.top / 2;
    }
    if (c.by === 'bottom') {
      y = height - (pad.bottom / 2);
    }
    marks.push({ n: c.n, end, badge: { x, y } });
  }
  return marks;
}

/** Draws the raw PNG on a padded white canvas with the numbered badges and writes the annotated PNG. */
async function annotate(page, raw, clip, pad, marks, file) {
  const width = pad.left + clip.width + pad.right;
  const height = pad.top + clip.height + pad.bottom;
  const svg = marks.map((m) => {
    const line = (m.badge.x !== m.end.x || m.badge.y !== m.end.y)
      ? `<line x1="${m.badge.x}" y1="${m.badge.y}" x2="${m.end.x}" y2="${m.end.y}" stroke="${CALLOUT}" stroke-width="2"/>`
        + `<circle cx="${m.end.x}" cy="${m.end.y}" r="3" fill="${CALLOUT}"/>`
      : '';
    return `${line}<circle cx="${m.badge.x}" cy="${m.badge.y}" r="${RADIUS}" fill="${CALLOUT}" stroke="#fff" stroke-width="2"/>`
      + `<text x="${m.badge.x}" y="${m.badge.y}" dy="0.35em" text-anchor="middle" font-family="Segoe UI, Arial, sans-serif" font-size="13" font-weight="700" fill="#fff">${m.n}</text>`;
  }).join('');
  const html = `<!doctype html><html><body style="margin:0;background:#fff">
<div id="shot" style="position:relative;width:${width}px;height:${height}px;background:#fff">
<img src="data:image/png;base64,${raw.toString('base64')}" style="position:absolute;left:${pad.left}px;top:${pad.top}px;width:${clip.width}px;height:${clip.height}px;outline:1px solid #c9c9c9">
<svg style="position:absolute;inset:0" width="${width}" height="${height}">${svg}</svg>
</div></body></html>`;
  await page.setViewportSize({ width: Math.ceil(width), height: Math.ceil(height) });
  await page.setContent(html);
  // The annotator is a background tab while the app pages are open, so an element screenshot can wait forever for
  // it to be "stable"; a clipped page screenshot of the front tab does not wait.
  await page.bringToFront();
  await page.locator('#shot img').evaluate((img) => img.decode());
  await page.screenshot({ path: path.join(OUT, file), clip: { x: 0, y: 0, width, height }, scale: 'device' });
  console.log(`wrote ${file} (${marks.length} callouts)`);
}

/** Opens a fresh page at the given path with the tab state cleared. */
async function open(context, url) {
  const page = await context.newPage();
  await page.goto(BASE + url);
  await page.evaluate(() => localStorage.clear());
  await page.goto(BASE + url);
  await page.waitForLoadState('networkidle');
  await page.waitForTimeout(800);
  return page;
}

/** Captures one shot: the clip of the app page, a padding band for badges, and the callouts. */
async function shot(app, annotator, file, clip, pad, callouts) {
  const padding = { top: 0, right: 0, bottom: 0, left: 0, ...pad };
  const marks = await resolveCallouts(callouts, clip, padding);
  const raw = await app.screenshot({ clip });
  await annotate(annotator, raw, clip, padding, marks, file);
}

/**
 * Switches the seed's "Show welcome page on startup" off and waits until a fresh browser opens without it. With it on, the
 * cleared Tabs of every shot bring a Welcome Tab back beside the page.
 */
async function hideWelcome(browser) {
  fs.writeFileSync(WELCOME, JSON.stringify({ showOnStartup: false }) + '\n');
  let shown = true;
  for (let i = 0; i < 20 && shown; i++) {
    const context = await browser.newContext({ viewport: VIEWPORT });
    const page = await context.newPage();
    await page.goto(BASE + '/feed');
    await page.waitForLoadState('networkidle');
    await page.waitForTimeout(1500);
    shown = (await page.getByRole('tab', { name: 'Welcome' }).count()) > 0;
    await context.close();
  }
  if (shown) {
    throw new Error(`The Welcome page still opens on ${BASE}. Is ${SEED} the seed that app runs on?`);
  }
}

/** Captures the six User Guide screenshots, then puts the seed's welcome.json back. */
async function main() {
  fs.mkdirSync(OUT, { recursive: true });
  const original = fs.existsSync(WELCOME) ? fs.readFileSync(WELCOME) : null;
  const browser = await chromium.launch({ executablePath: chromiumPath() });
  try {
    await hideWelcome(browser);
    await captureAll(browser);
  } finally {
    if (original) {
      fs.writeFileSync(WELCOME, original);
    } else {
      fs.rmSync(WELCOME, { force: true });
    }
    await browser.close();
  }
}

/** Captures the six User Guide screenshots. */
async function captureAll(browser) {
  const context = await browser.newContext({ viewport: VIEWPORT, deviceScaleFactor: SCALE, colorScheme: 'light' });
  const annotator = await context.newPage();
  const nav = (page, name) => page.locator('.mud-navmenu').getByText(name, { exact: true }).first();
  const aria = (page, label) => page.locator(`[aria-label="${label}"]`).first();
  const tab = (page, name) => page.locator('.tab-item').filter({ hasText: name }).first();

  // 1. The Activity bar and the sidebar, on its Rooms view. The bar's callouts sit in the left band, the
  // sidebar's in the right one. The seed has a Room waiting (a waiting Task no longer draws the card), so the
  // Rooms waiting on you card is drawn. The Agents must be Online on the mock adapter, so every Agent has its Room
  // in the list; New room is then below the fold of a 900px window, so it has no callout and the guide names it in prose.
  let page = await open(context, '/');
  await nav(page, 'Grace').click();
  await page.waitForTimeout(800);
  const drawer = await page.locator('.mud-drawer').first().boundingBox();
  const bar = page.locator('nav.activity-bar');
  const view = (name) => bar.locator(`button[data-view="${name}"]`);
  const sidebar = page.locator('#sidebar-views');
  await shot(page, annotator, 'sidebar.png', { x: 0, y: drawer.y, width: drawer.width, height: VIEWPORT.height - drawer.y }, { left: 44, right: 44 }, [
    { n: 1, target: bar.locator('[aria-label="Feed"]').first(), at: 'left', bx: 'left' },
    { n: 2, target: bar.locator('.activity-bar-shortcut').first(), at: 'left', bx: 'left' },
    { n: 3, target: view('Rooms'), at: 'left', bx: 'left' },
    { n: 4, target: view('Teams'), at: 'left', bx: 'left' },
    { n: 5, target: view('Tasks'), at: 'left', bx: 'left' },
    { n: 6, target: view('Library'), at: 'left', bx: 'left' },
    { n: 7, target: view('Scheduled'), at: 'left', bx: 'left' },
    { n: 8, target: bar.locator('[aria-label="Archived"]').first(), at: 'left', bx: 'left' },
    { n: 9, target: bar.locator('[aria-label="Settings"]').first(), at: 'left', bx: 'left' },
    { n: 10, target: sidebar.locator('.needs-you-card').first(), at: 'right', bx: 'right' },
    { n: 11, target: sidebar.locator('.mud-toggle-group').first(), at: 'right', bx: 'right' },
    { n: 12, target: aria(page, 'Toggle All'), at: 'right', bx: 'right' },
    { n: 13, target: aria(page, 'Actions for Grace'), at: 'right', bx: 'right' },
  ]);

  // 2. The tab strip: two kept tabs and a preview tab, with the middle one hovered.
  await nav(page, 'Grace').dblclick();
  await nav(page, 'Platform standup').dblclick();
  await nav(page, 'Owen').click();
  await page.waitForTimeout(800);
  const kept = tab(page, 'Platform standup');
  await kept.hover();
  await page.waitForTimeout(300);
  const strip = await page.locator('.tab-strip').first().boundingBox();
  const owen = await tab(page, 'Owen').boundingBox();
  const clipTabs = { x: strip.x, y: strip.y, width: (owen.x + owen.width + 12) - strip.x, height: strip.height };
  await shot(page, annotator, 'tab-strip.png', clipTabs, { top: 8, bottom: 44 }, [
    { n: 1, target: tab(page, 'Grace'), at: 'bottom', by: 'bottom' },
    { n: 2, target: kept.locator('svg').first(), at: 'bottom', by: 'bottom' },
    { n: 3, target: aria(page, 'More actions for Platform standup'), at: 'bottom', by: 'bottom' },
    { n: 4, target: kept.locator('[aria-label*="Move" i]').last(), at: 'bottom', by: 'bottom' },
    { n: 5, target: aria(page, 'Close Platform standup'), at: 'bottom', by: 'bottom' },
    { n: 6, target: tab(page, 'Owen'), at: 'bottom', by: 'bottom' },
  ]);

  // 3. A tab's More (⋮) menu.
  await aria(page, 'More actions for Platform standup').click();
  await page.waitForTimeout(500);
  const menu = page.locator('.mud-popover-open').last();
  const menuBox = await menu.boundingBox();
  const clipMenu = { x: strip.x, y: strip.y, width: (menuBox.x + menuBox.width + 24) - strip.x, height: (menuBox.y + menuBox.height + 16) - strip.y };
  await shot(page, annotator, 'tab-menu.png', clipMenu, { top: 40, right: 44 }, [
    { n: 1, target: aria(page, 'More actions for Platform standup'), at: 'top', by: 'top' },
    { n: 2, target: menu.getByText('Pin tab'), at: 'right', bx: 'right' },
    { n: 3, target: menu.getByText('Move left'), at: 'right', bx: 'right' },
    { n: 4, target: menu.getByText('Move right'), at: 'right', bx: 'right' },
    { n: 5, target: menu.getByText('Close', { exact: true }), at: 'right', bx: 'right' },
  ]);
  await page.keyboard.press('Escape');
  await page.close();

  // 4. A Room.
  page = await open(context, '/');
  await nav(page, 'Grace').click();
  await page.waitForTimeout(1000);
  const main = await page.locator('.mud-main-content').first().boundingBox();
  await shot(page, annotator, 'room.png', { x: main.x, y: 0, width: VIEWPORT.width - main.x, height: VIEWPORT.height }, {}, [
    { n: 1, target: page.locator('h1.page-header-h1').filter({ hasText: /^Grace$/ }).first(), at: 'bottom', dy: 30 },
    { n: 2, target: aria(page, 'Rename room'), at: 'bottom', dy: 30 },
    { n: 3, target: aria(page, 'Copy link to this Room'), at: 'bottom', dy: 30 },
    { n: 4, target: page.locator('.room-members-label').first(), at: 'bottom', dy: 30 },
    { n: 5, target: aria(page, 'Invite agent'), at: 'bottom', dx: -10, dy: 30 },
    { n: 6, target: page.locator('[aria-label$="right sidebar"]').first(), at: 'bottom', dx: -30, dy: 30 },
    { n: 7, target: page.locator('.day-separator').last(), at: 'right', dx: 60 },
    { n: 8, target: page.locator('.message-row:not(.human) .mud-avatar').last(), at: 'left', dx: -40 },
    { n: 9, target: page.locator('.message-row a[href^="/tasks/item/"]').last(), at: 'bottom', dy: 30 },
    { n: 10, target: page.locator('textarea.composer-input').first(), at: 'left', dx: -40 },
    { n: 11, target: aria(page, 'Attach files'), at: 'top', dy: -30 },
    { n: 12, target: aria(page, 'Send message'), at: 'top', dx: 20, dy: -40 },
  ]);
  await page.close();

  // 5. A Board card.
  page = await open(context, '/tasks/platform-board');
  // Match on the id element: another card's "Blocked by PLAT-0002" line also contains the text.
  const card = page.locator('.task-card').filter({ has: page.locator('.task-card-id', { hasText: /^PLAT-0002$/ }) }).first();
  // The card's More (⋮) button shows only on hover, so hover the card before the shot.
  await card.hover();
  await page.waitForTimeout(300);
  const cardBox = await card.boundingBox();
  const lane = page.getByText('In Progress', { exact: true }).first();
  const laneBox = await lane.boundingBox();
  const clipCard = { x: cardBox.x - 10, y: laneBox.y - 10, width: cardBox.width + 20, height: (cardBox.y + cardBox.height + 10) - (laneBox.y - 10) };
  await shot(page, annotator, 'board-card.png', clipCard, { left: 44, right: 44 }, [
    { n: 1, target: lane.locator('xpath=..'), at: 'left', bx: 'left' },
    { n: 2, target: card.locator('.task-card-id'), at: 'left', bx: 'left' },
    { n: 3, target: card.getByText('High'), at: 'right', bx: 'right' },
    { n: 4, target: aria(page, 'Actions for PLAT-0002'), at: 'right', bx: 'right', dy: -28 },
    { n: 5, target: card.getByText('Implement pagination for list endpoints'), at: 'left', bx: 'left' },
    { n: 6, target: card.locator('.task-tag').first(), at: 'left', bx: 'left' },
    { n: 7, target: card.locator('.mud-avatar').first(), at: 'left', bx: 'left' },
    { n: 8, target: card.locator('.task-card-field-due-date'), at: 'right', bx: 'right' },
  ]);
  await page.close();

  // 6. Build a team.
  page = await open(context, '/teams/build');
  await page.evaluate(() => document.activeElement?.blur());
  const mb = await page.locator('.mud-main-content').first().boundingBox();
  await shot(page, annotator, 'build-team.png', { x: mb.x, y: 0, width: VIEWPORT.width - mb.x, height: 465 }, { bottom: 36 }, [
    { n: 1, target: page.getByText('Choose one', { exact: true }), at: 'bottom', dy: 22 },
    { n: 2, target: page.getByText(/^name and what it.s for$/), at: 'bottom', dy: 22 },
    { n: 3, target: page.getByText('add the roles'), at: 'bottom', dy: 22 },
    { n: 4, target: page.getByText('only you'), at: 'bottom', dy: 22 },
    { n: 5, target: page.getByText('Blank Team', { exact: true }), at: 'right', dx: -16 },
    { n: 6, target: page.getByText('Development Team', { exact: true }), at: 'right', dx: -16 },
    { n: 7, target: page.getByText('Manager + 7 roles').first(), at: 'bottom', by: 'bottom' },
  ]);
  await page.close();
}

main().catch((e) => {
  console.error(e);
  process.exit(1);
});
