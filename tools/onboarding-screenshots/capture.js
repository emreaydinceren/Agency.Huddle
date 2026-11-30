// Captures the onboarding package's pictures in onboarding/screens/ from two running lanes.
// Usage: node capture.js <blankDataDir> <teamDataDir> [outDir]. See README.md in this folder.
'use strict';

const path = require('path');
const fs = require('fs');
const os = require('os');
const { chromium } = require('playwright-core');

const BLANK = process.argv[2];
const TEAM = process.argv[3];
const OUT = process.argv[4] || path.resolve(__dirname, '../../onboarding/screens');
const VIEWPORT = { width: 1440, height: 900 };

/** The new Team's name in the Build a team pictures; it must not be taken in the team lane. */
const DRAFT_NAME = 'Home';
const DRAFT_PURPOSE = 'Meals, school, appointments and the family calendar.';

/** A lane's address, read from the instance.json the running app writes into its data folder. */
function laneUrl(dataDir) {
  const instance = JSON.parse(fs.readFileSync(path.join(dataDir, 'instance.json'), 'utf8'));
  return instance.url.replace(/\/$/, '');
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

/** Fills Team details and adds every suggested role, as START.md step 9 does. Nothing is hired. */
async function draftTeam(page) {
  await page.getByLabel('Team name').fill(DRAFT_NAME);
  await page.getByLabel('What it’s for').fill(DRAFT_PURPOSE);
  await page.waitForTimeout(800);
}

/**
 * Scrolls a Build a team section to the top, just below the pinned step strip: it scrolls the
 * section, not its heading, because the section's scroll-margin-top is what clears the strip.
 */
async function scrollTo(page, heading) {
  await page.getByRole('heading', { name: heading, exact: true }).first().evaluate((e) => (e.closest('.build-team-section') ?? e).scrollIntoView({ block: 'start' }));
  await page.waitForTimeout(600);
}

/** The hired Team in the team lane. */
const TEAM_NAME = () => process.env.TEAM_NAME || 'Household';

/**
 * The pictures START.md names, in its order. lane picks the blank install (first run) or the one
 * with a hired Household Team. The Build a team pictures fill the form but never press Approve.
 */
const SHOTS = [
  { file: 'profile.png', lane: 'blank', url: '/settings/profile' },
  // A blank install sends every page to Profile until it is saved, so Appearance comes from the team lane.
  { file: 'appearance.png', lane: 'team', url: '/settings/appearance' },
  {
    file: 'chief-of-staff.png',
    lane: 'team',
    url: '/',
    step: async (page) => {
      await page.getByRole('link', { name: /Chief of Staff/ }).first().click();
      await page.waitForTimeout(2000);
    },
  },
  { file: 'build-team.png', lane: 'team', url: '/teams/build' },
  {
    file: 'team-details.png',
    lane: 'team',
    url: '/teams/build?type=household',
    step: async (page) => {
      await draftTeam(page);
      await scrollTo(page, 'Team details');
    },
  },
  {
    file: 'hire.png',
    lane: 'team',
    url: '/teams/build?type=household',
    step: async (page) => {
      await draftTeam(page);
      await page.getByRole('button', { name: 'Add all suggested' }).click();
      await page.getByText(/[2-9]\d* Agents drafted/).first().waitFor({ timeout: 15000 });
      await page.waitForTimeout(800);
      await scrollTo(page, 'Hire');
    },
  },
  {
    file: 'approve.png',
    lane: 'team',
    url: '/teams/build?type=household',
    step: async (page) => {
      await draftTeam(page);
      await page.getByRole('button', { name: 'Add all suggested' }).click();
      await page.waitForTimeout(2500);
      await page.getByRole('button', { name: 'Approve & hire' }).scrollIntoViewIfNeeded();
      await page.evaluate(() => window.scrollBy(0, 400));
      await page.waitForTimeout(600);
    },
  },
  {
    // The page opens on the Team's own Feed; the roster is on the Agents tab.
    file: 'team.png',
    lane: 'team',
    url: () => `/teams/${encodeURIComponent(TEAM_NAME())}`,
    step: async (page) => {
      await page.getByRole('tab', { name: 'Agents' }).first().click();
      await page.waitForTimeout(1200);
    },
  },
  {
    // Step 12: where Skills come from, on the Skills page's second tab.
    file: 'skills-get-more.png',
    lane: 'team',
    url: '/settings/skills',
    step: async (page) => {
      await page.getByRole('tab', { name: /^Get more/ }).first().click();
      await page.waitForTimeout(1500);
    },
  },
  {
    file: 'team-avatar.png',
    lane: 'team',
    url: () => `/teams/${encodeURIComponent(TEAM_NAME())}`,
    step: async (page) => {
      await page.getByRole('button', { name: 'Change avatar', exact: true }).first().click();
      await page.waitForTimeout(1500);
    },
  },
  { file: 'needs-you-level.png', lane: 'team', url: '/settings/needsyou' },
  {
    file: 'manager-chat.png',
    lane: 'team',
    url: () => `/teams/${encodeURIComponent(TEAM_NAME())}`,
    step: async (page) => {
      await page.getByRole('tab', { name: 'Agents' }).first().click();
      await page.waitForTimeout(1200);
      await page.getByRole('button', { name: /^Message / }).first().click();
      await page.waitForTimeout(2500);
    },
  },
];

/** The two Themes, one light and one dark; each picture is taken in both, as <shot>--<theme>.png. */
const THEMES = [
  { id: 'nordic-light', scheme: 'light' },
  { id: 'cobalt-dark', scheme: 'dark' },
];

/** Writes the Theme into a lane's appearance.json and waits until a fresh page renders it. */
async function applyTheme(browser, dataDir, theme) {
  // The pair START.md recommends is chosen too, so the Appearance picture shows both ticked.
  const pair = { lightTheme: THEMES[0].id, darkTheme: THEMES[1].id };
  fs.writeFileSync(path.join(dataDir, 'appearance.json'), JSON.stringify({ theme: theme.id, ...pair }) + '\n');
  const context = await browser.newContext({ viewport: VIEWPORT });
  const page = await context.newPage();
  let marker = null;
  for (let i = 0; i < 20 && marker !== theme.id; i++) {
    await page.goto(laneUrl(dataDir) + '/settings/appearance');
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
 * Switches a lane's "Show welcome page on startup" off and waits until a fresh browser opens without it. With it on, the
 * cleared Tabs of every shot bring the Welcome Tab back: on a first run it takes the picture's place, and elsewhere it adds a Tab.
 */
async function hideWelcome(browser, dataDir) {
  fs.writeFileSync(path.join(dataDir, 'welcome.json'), JSON.stringify({ showOnStartup: false }) + '\n');
  let shown = true;
  for (let i = 0; i < 20 && shown; i++) {
    const context = await browser.newContext({ viewport: VIEWPORT });
    const page = await context.newPage();
    await page.goto(laneUrl(dataDir) + '/settings/profile');
    await page.waitForLoadState('networkidle');
    await page.waitForTimeout(1500);
    shown = (await page.getByRole('tab', { name: 'Welcome' }).count()) > 0;
    await context.close();
  }
  if (shown) {
    throw new Error(`The Welcome page still opens on ${laneUrl(dataDir)}.`);
  }
}

/** Captures every picture of one lane in one Theme. */
async function captureLane(browser, lane, dataDir, theme) {
  const base = laneUrl(dataDir);
  const context = await browser.newContext({ viewport: VIEWPORT, deviceScaleFactor: 1, colorScheme: theme.scheme });
  for (const s of SHOTS.filter((shot) => shot.lane === lane)) {
    const file = s.file.replace(/\.png$/, `--${theme.id}.png`);
    const page = await context.newPage();
    const url = base + (typeof s.url === 'function' ? s.url() : s.url);
    await page.goto(url);
    await page.evaluate(() => localStorage.clear());
    await page.goto(url);
    await page.waitForLoadState('networkidle');
    await page.waitForTimeout(1200);
    if (s.step) {
      await s.step(page);
    }
    await page.evaluate(() => document.activeElement?.blur());
    // The pointer stays where a step clicked; moved away, it draws no hover that reads as a choice made.
    await page.mouse.move(0, 0);
    await page.waitForTimeout(400);
    await page.screenshot({ path: path.join(OUT, file) });
    console.log(`wrote ${file}`);
    await page.close();
  }
  await context.close();
}

/** Captures every picture in both Themes, then puts each lane's appearance.json and welcome.json back. */
async function main() {
  if (!BLANK || !TEAM) {
    throw new Error('Usage: node capture.js <blankDataDir> <teamDataDir> [outDir]');
  }
  fs.mkdirSync(OUT, { recursive: true });
  const lanes = [['blank', BLANK], ['team', TEAM]];
  const saved = lanes.flatMap(([, dir]) => ['appearance.json', 'welcome.json'].map((name) => {
    const file = path.join(dir, name);
    return [file, fs.existsSync(file) ? fs.readFileSync(file) : null];
  }));
  // Headless Chromium hides scrollbars; keep them, so a picture shows what a real browser shows.
  const browser = await chromium.launch({ executablePath: chromiumPath(), ignoreDefaultArgs: ['--hide-scrollbars'] });
  try {
    for (const [, dir] of lanes) {
      await hideWelcome(browser, dir);
    }
    for (const theme of THEMES) {
      for (const [lane, dir] of lanes) {
        await applyTheme(browser, dir, theme);
        await captureLane(browser, lane, dir, theme);
      }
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

main().catch((e) => {
  console.error(e);
  process.exit(1);
});
