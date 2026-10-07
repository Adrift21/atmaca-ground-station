// Renders an SVG drawing to PNG at twice its size (the resolution of the RAD figures).
//   node render_svg.js <in.svg> <out.png>
const { chromium } = require('playwright-core');
const fs = require('fs');

(async () => {
  const [,, input, output] = process.argv;
  const svg = fs.readFileSync(input, 'utf8');
  const browser = await chromium.launch({ channel: 'msedge', headless: true });
  const page = await browser.newPage({ deviceScaleFactor: 2 });
  await page.setContent(`<!doctype html><html><body style="margin:0">${svg}</body></html>`);
  await page.locator('svg').screenshot({ path: output });
  await browser.close();
  console.log(`${output} rendered`);
})();
