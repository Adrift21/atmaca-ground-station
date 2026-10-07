// Prints mockups/mockups.html to docs/UI_Mockups.pdf (one 1280 × 800 page per screen, links between the screens kept)
// and renders the screens used as RAD figures.
//   node tools/mockups_pdf.js            (from docs/rad, after npm install)
const path = require('path');
const { pathToFileURL } = require('url');
const { chromium } = require('playwright-core');

const ROOT = path.join(__dirname, '..', '..', '..');
const HTML = path.join(ROOT, 'mockups', 'mockups.html');
const PDF = path.join(ROOT, 'docs', 'UI_Mockups.pdf');
const FIGURES = path.join(__dirname, '..', 'figures');
const SCREENS = {
  tx: 'fig14-transmitter', osd: 'fig15-osd', login: 'fig16-login', dashboard: 'fig17-dashboard',
  upload: 'fig18-flights', flight: 'fig19-flight-analysis', compare: 'fig20-compare', session: 'fig21-session',
  params: 'fig22-parameter-set', script: 'fig23-script', pilots: 'fig24-pilots', users: 'fig25-users',
};

(async () => {
  const browser = await chromium.launch({ channel: 'msedge', headless: true });
  const page = await browser.newPage({ viewport: { width: 1280, height: 800 }, deviceScaleFactor: 2 });
  await page.goto(pathToFileURL(HTML).href, { waitUntil: 'load' });
  // The mock-ups use Inter (falls back to Liberation Sans / Arial when offline).
  await page.addStyleTag({ url: 'https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;650;700&display=swap' });
  await page.evaluate(() => document.fonts.ready);
  await page.waitForTimeout(800);
  for (const [id, name] of Object.entries(SCREENS)) {
    await page.locator('#' + id).screenshot({ path: path.join(FIGURES, name + '.png') });
  }
  await page.pdf({ path: PDF, preferCSSPageSize: true, printBackground: true });
  await browser.close();
  console.log(`written ${path.relative(process.cwd(), PDF)} and ${Object.keys(SCREENS).length} figures`);
})();
