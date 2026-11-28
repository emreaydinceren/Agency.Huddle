// Captures the product tour's screenshots in tour/screens/ from a running seeded app.
// Usage: node capture.js [baseUrl] [outDir] [seedRoot]. See README.md in this folder.
'use strict';

const path = require('path');
const fs = require('fs');
const os = require('os');
const { chromium } = require('playwright-core');

const BASE = process.argv[2] || 'http://localhost:5311';
const OUT = process.argv[3] || path.resolve(__dirname, '../../tour/screens');
const SEED = process.argv[4] || 'C:\\seeds\\tour';
const APPEARANCE = path.join(SEED, 'data', 'appearance.json');
const WELCOME = path.join(SEED, 'data', 'welcome.json');
const VIEWPORT = { width: 1440, height: 900 };

/** A Team Room's id, read from the seed's manifest: ids are minted on each seed run. */
function teamRoomId(team) {
  const manifest = fs.readFileSync(path.join(SEED, 'manifest.md'), 'utf8');
  const match = manifest.match(new RegExp(`\\| ${team} Team Room \\| \`([0-9a-f]+)\``));
  if (!match) {
    throw new Error(`No Team Room for ${team} in ${SEED}\\manifest.md.`);
  }
  return match[1];
}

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

/** Clicks a sidebar or page item by its exact text, if it is there. */
async function clickText(page, text) {
  await page.getByText(text, { exact: true }).first().click();
  await page.waitForTimeout(1200);
}

/**
 * The tour's pictures, in TOUR.md's order. Each opens a URL with the saved tabs cleared, runs an
 * optional step on the page, and saves the whole 1440 x 900 window.
 */
const SHOTS = [
  { file: 'team-room.png', url: () => `/rooms/${teamRoomId('Home and Family')}` },
  { file: 'board.png', url: '/tasks/home-board' },
  { file: 'task.png', url: '/tasks/item/HOME-0001' },
  {
    // The merge Task's card open on its decision, at the top of the window.
    file: 'needs-you.png',
    url: '/feed?category=needs-you',
    step: async (page) => {
      const card = page.locator('.feed-card', { hasText: 'STOR-0001' }).first();
      await card.locator('.feed-card-chevron').click();
      await card.locator('.task-decision-card').waitFor();
      await card.evaluate((element) => element.scrollIntoView({ block: 'start' }));
      await page.waitForTimeout(600);
    },
  },
  {
    // Hattie's school feed open, and its Project's folder unfolded in the tree so raw, memory and outputs show.
    file: 'library.png',
    url: '/library?root=teams&path=Home%20and%20Family%2FKids%20and%20School%2Foutputs%2FSchool-Feed.md',
    step: async (page) => {
      const tree = page.locator('.library-tree-node-name');
      if (!(await tree.getByText('raw', { exact: true }).first().isVisible())) {
        await tree.getByText('Home and Family', { exact: true }).first().click();
        await page.waitForTimeout(1200);
      }
    },
  },
  { file: 'build-team.png', url: '/teams/build' },
  { file: 'dev-team.png', url: '/teams/Storefront/members' },
  { file: 'process.png', url: '/teams/Storefront/process' },
  { file: 'dev-room.png', url: () => `/rooms/${teamRoomId('Storefront')}` },
  {
    // The Task panel scrolled down to its Timeline's Evidence lines.
    file: 'dev-task.png',
    url: '/tasks/item/STOR-0003',
    step: async (page) => {
      await page.getByText('browser-check /checkout').first().scrollIntoViewIfNeeded();
      await page.waitForTimeout(600);
    },
  },
  // The Home and Family Team's own Feed, the first tab of its page: its items and its Projects', with Worth knowing on top.
  { file: 'feed.png', url: '/teams/Home%20and%20Family' },
  // The Kids and School Project's Feed: only that Project's items and radar.
  { file: 'project-feed.png', url: '/teams/Home%20and%20Family/projects/Kids%20and%20School' },
  // The Storefront Team's own Feed, for the software path: the release and the audit on its radar, then the merges waiting.
  { file: 'dev-feed.png', url: '/teams/Storefront' },
  { file: 'needs-you-level.png', url: '/settings/needsyou' },
];

/** The tour's two Themes, one light and one dark; each picture is taken in both, as <shot>--<theme>.png. */
const THEMES = [
  { id: 'nordic-light', scheme: 'light' },
  { id: 'cobalt-dark', scheme: 'dark' },
];

/** Writes the Theme into the lane's appearance.json and waits until a fresh page renders it. */
async function applyTheme(browser, theme) {
  fs.writeFileSync(APPEARANCE, JSON.stringify({ theme: theme.id }) + '\n');
  const context = await browser.newContext({ viewport: VIEWPORT });
  const page = await context.newPage();
  let marker = null;
  for (let i = 0; i < 20 && marker !== theme.id; i++) {
    await page.goto(BASE + '/feed');
    marker = await page.evaluate(() => document.querySelector('[data-huddle-theme]')?.getAttribute('data-huddle-theme') ?? null);
    if (marker !== theme.id) {
      await page.waitForTimeout(500);
    }
  }
  await context.close();
  if (marker !== theme.id) {
    throw new Error(`The Theme did not switch to ${theme.id} (the page reports ${marker}).`);
  }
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

/** Captures every picture in SHOTS in every Theme, then puts the lane's appearance.json and welcome.json back. */
async function main() {
  fs.mkdirSync(OUT, { recursive: true });
  const saved = [APPEARANCE, WELCOME].map((file) => [file, fs.existsSync(file) ? fs.readFileSync(file) : null]);
  const browser = await chromium.launch({ executablePath: chromiumPath() });
  try {
    await hideWelcome(browser);
    for (const theme of THEMES) {
      await applyTheme(browser, theme);
      await captureAll(browser, theme);
    }
  } finally {
    for (const [file, original] of saved) {
      if (original) {
        fs.writeFileSync(file, original);
      } else {
        fs.rmSync(file, { force: true });
      }
    }
    await browser.close();
  }
}

/** Captures every picture in SHOTS in one Theme. */
async function captureAll(browser, theme) {
  const context = await browser.newContext({ viewport: VIEWPORT, deviceScaleFactor: 1, colorScheme: theme.scheme });
  for (const s of SHOTS) {
    const file = s.file.replace(/\.png$/, `--${theme.id}.png`);
    const page = await context.newPage();
    const url = BASE + (typeof s.url === 'function' ? s.url() : s.url);
    await page.goto(url);
    await page.evaluate(() => localStorage.clear());
    await page.goto(url);
    await page.waitForLoadState('networkidle');
    await page.waitForTimeout(1200);
    if (s.step) {
      await s.step(page);
    }
    await page.evaluate(() => document.activeElement?.blur());
    await page.screenshot({ path: path.join(OUT, file) });
    console.log(`wrote ${file}`);
    await page.close();
  }
  await context.close();
}

main().catch((e) => {
  console.error(e);
  process.exit(1);
});
