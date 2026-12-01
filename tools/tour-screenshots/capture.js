// Captures the product tour's screenshots in tour/screens/ from a running seeded app, or with --about the
// tour page's in about/img/tour/.
// Usage: node capture.js [baseUrl] [outDir] [seedRoot] [--about]. See README.md in this folder.
'use strict';

const path = require('path');
const fs = require('fs');
const os = require('os');
const { chromium } = require('playwright-core');

const ABOUT = process.argv.includes('--about');
const ARGS = process.argv.slice(2).filter((a) => !a.startsWith('--'));
const BASE = ARGS[0] || 'http://localhost:5311';
const OUT = ARGS[1] || path.resolve(__dirname, ABOUT ? '../../about/img/tour' : '../../tour/screens');
const SEED = ARGS[2] || 'C:\\seeds\\tour';
const APPEARANCE = path.join(SEED, 'data', 'appearance.json');
const WELCOME = path.join(SEED, 'data', 'welcome.json');
// The tour page zooms into its pictures, so they are denser: a 1440 x 720 window saved as 2048 x 1024.
const VIEWPORT = ABOUT ? { width: 1440, height: 720 } : { width: 1440, height: 900 };
const SCALE = ABOUT ? 2048 / 1440 : 1;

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
 * Opens a Task's card in the Feed on its decision. By default the card's top is at the top of the window; with
 * 'decision', the window ends on the decision and its buttons, for a window too short to hold the whole card.
 */
function openDecision(taskId, show = 'card') {
  return async (page) => {
    const card = page.locator('.feed-card', { hasText: taskId }).first();
    await card.locator('.feed-card-chevron').click();
    const decision = card.locator('.task-decision-card');
    await decision.waitFor();
    await (show === 'decision' ? decision : card).evaluate((element, block) => element.scrollIntoView({ block }), show === 'decision' ? 'end' : 'start');
    await page.waitForTimeout(600);
  };
}

/** Scrolls the first element whose text matches near the top of its scrolling area, leaving room for the line above it, such as a message's author. */
function scrollToText(text) {
  return async (page) => {
    await page.getByText(text).first().evaluate((element) => {
      element.scrollIntoView({ block: 'start' });
      let area = element.parentElement;
      while (area && !(area.scrollHeight > area.clientHeight && /auto|scroll/.test(getComputedStyle(area).overflowY))) {
        area = area.parentElement;
      }
      (area ?? document.scrollingElement).scrollTop -= 48;
    });
    await page.waitForTimeout(600);
  };
}

/**
 * The tour's pictures, in TOUR.md's order. Each opens a URL with the saved tabs cleared, runs an
 * optional step on the page, and saves the whole window.
 */
const SHOTS = [
  { file: 'team-room.png', url: () => `/rooms/${teamRoomId('Home and Family')}` },
  { file: 'board.png', url: '/tasks/home-board' },
  { file: 'task.png', url: '/tasks/item/HOME-0001' },
  // The merge Task's card open on its decision.
  { file: 'needs-you.png', url: '/feed?category=needs-you', step: openDecision('STOR-0001') },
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

/** Opens one repository's row on the Skills page's Catalog tab, so its ticked Skills and the install button show. */
function openSource(repository) {
  return async (page) => {
    const row = page.locator(`.recommended-source[data-source$="${repository}"]`);
    await row.locator('.recommended-source-about').click();
    await row.locator('.recommended-skills').first().waitFor();
    await page.waitForTimeout(600);
  };
}

/**
 * Opens an Agent's Edit card from its Team's roster, scrolled to its Skills list, and ticks one Skill there. Nothing is
 * saved: the picture is taken with the card still open.
 */
function editSkills(agent, skill) {
  return async (page) => {
    await page.getByRole('button', { name: `Edit ${agent}`, exact: true }).click();
    await page.locator('.mud-dialog').getByRole('button', { name: 'Edit', exact: true }).click();
    const list = page.locator('.agent-profile-card-skill-list');
    await list.waitFor();
    const row = list.locator('.agent-profile-card-skill-row').filter({ has: page.getByText(skill, { exact: true }) }).first();
    await row.locator('input[type="checkbox"]').check();
    await list.evaluate((element) => element.scrollIntoView({ block: 'center' }));
    await row.evaluate((element) => element.scrollIntoView({ block: 'nearest' }));
    await page.waitForTimeout(600);
  };
}

/** A tour picture by its file name, so the tour page's set shares its URL and step. */
function shot(file) {
  return SHOTS.find((s) => s.file === file);
}

/**
 * The tour page's pictures (about/tour.html): each story's stops, in its own Theme only. The board and the decision differ by
 * story: the family tour shows the Home board and the boiler quote, the development tour Checkout's board and the
 * merge. The window is shorter than the tour's, so a Room opens on the message its stop starts from, and the
 * Process tab is taken twice: its Needs You level, then its gates.
 */
const LIGHT = ['nordic-light'];
const DARK = ['cobalt-dark'];
const ABOUT_SHOTS = [
  ...['build-team', 'task', 'board', 'library', 'feed', 'needs-you-level'].map((name) => ({ ...shot(`${name}.png`), themes: LIGHT })),
  { ...shot('team-room.png'), step: scrollToText(/Who does pick-up/), themes: LIGHT },
  { file: 'needs-you.png', url: '/feed?category=needs-you', step: openDecision('HOME-0004'), themes: LIGHT },
  ...['build-team', 'dev-team', 'dev-task', 'process', 'dev-feed'].map((name) => ({ ...shot(`${name}.png`), themes: DARK })),
  { ...shot('dev-room.png'), step: scrollToText(/coupon-field is up/), themes: DARK },
  { file: 'process-gates.png', url: '/teams/Storefront/process', step: scrollToText(/Rules Huddle enforces/i), themes: DARK },
  { file: 'needs-you.png', url: '/feed?category=needs-you', step: openDecision('STOR-0001', 'decision'), themes: DARK },
  { file: 'board.png', url: '/teams/Storefront/projects/Checkout/tasks/storefront-board', themes: DARK },
  // The Skills stop: the Catalog tab with one repository open, a different one per story.
  { file: 'skills-catalog.png', url: '/settings/skills?view=get-more', step: openSource('anthropics/skills'), themes: LIGHT },
  { file: 'skills-catalog.png', url: '/settings/skills?view=get-more', step: openSource('addyosmani/agent-skills'), themes: DARK },
  // Then an Agent's Edit card, with one Skill ticked on its Skills list.
  { file: 'skills-agent.png', url: '/teams/Home%20and%20Family/members', step: editSkills('Hattie', 'ingest'), themes: LIGHT },
  { file: 'skills-agent.png', url: '/teams/Storefront/members', step: editSkills('Noor', 'browser-check'), themes: DARK },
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

/** Captures every picture of the set in every Theme, then puts the lane's appearance.json and welcome.json back. */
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

/** Captures every picture of the set in one Theme. */
async function captureAll(browser, theme) {
  const context = await browser.newContext({ viewport: VIEWPORT, deviceScaleFactor: SCALE, colorScheme: theme.scheme });
  const shots = (ABOUT ? ABOUT_SHOTS : SHOTS).filter((s) => !s.themes || s.themes.includes(theme.id));
  for (const s of shots) {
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
