// Builds docs/RAD.pdf (version 2.0) from the sources in docs/rad/src.
//
//   cd docs/rad && npm install && npm run build
//
// Needs Microsoft Edge (Playwright channel "msedge") and pdftotext (poppler) on the PATH; pdftotext reads the page of
// every heading after a first pass so that the table of contents gets its page numbers.
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');
const { pathToFileURL } = require('url');
const { chromium } = require('playwright-core');

const ROOT = __dirname;
const SRC = path.join(ROOT, 'src');
const OUT_DIR = path.join(ROOT, 'out');
const HTML = path.join(OUT_DIR, 'rad.html');
const PDF = path.join(ROOT, '..', 'RAD.pdf');

const PARTS = [
  '00-front.html', '01-introduction.html', '02-current-system.html', '03-1-overview.html',
  '03-2-requirements.html', '@usecases.txt', '03-2-scenarios.html', '@scenarios.txt',
  '03-3-nonfunctional.html', '03-4-models.html', '04-other.html', '05-glossary.html', '06-references.html',
  '07-appendix.html',
];

const esc = (s) => s; // the sources contain HTML on purpose (≤, <i>, <b>)

// --- use cases ------------------------------------------------------------------------------------------------------
function parseBlocks(text) {
  const blocks = [];
  let current = null;
  for (const raw of text.split(/\r?\n/)) {
    const line = raw.trimEnd();
    if (!line.trim() || line.startsWith('#')) continue;
    const head = line.match(/^== (\S+) (.+)$/);
    if (head) {
      current = { id: head[1], title: head[2], fields: [] };
      blocks.push(current);
      continue;
    }
    const field = line.match(/^(\w+):\s?(.*)$/);
    const section = line.match(/^(flow|alt|exc)\s+(.*)$/);
    if (section) {
      current.fields.push({ key: section[1], title: section[2], items: [] });
    } else if (line.trimStart().startsWith('- ')) {
      current.fields[current.fields.length - 1].items.push(line.trimStart().slice(2));
    } else if (field) {
      current.fields.push({ key: field[1], value: field[2] });
    } else {
      const last = current.fields[current.fields.length - 1];
      if (last.items && last.items.length) last.items[last.items.length - 1] += ' ' + line.trim();
      else last.value = (last.value ? last.value + ' ' : '') + line.trim();
    }
  }
  return blocks;
}

const values = (b, key) => b.fields.filter((f) => f.key === key).map((f) => f.value);
const value = (b, key) => values(b, key)[0] ?? '–';

function sectionsHtml(b, key) {
  const sections = b.fields.filter((f) => f.key === key);
  if (!sections.length) return '–';
  return sections.map((s) => {
    if (s.title === '–') return '–';
    const items = s.items.map((i) => `<li>${esc(i)}</li>`).join('');
    return `<div class="flow">${esc(s.title)}</div>${items ? `<ol>${items}</ol>` : ''}`;
  }).join('');
}

function useCaseTable(b) {
  const row = (label, html) => `<tr><th>${label}</th><td colspan="5">${html}</td></tr>`;
  return `<table class="uc" id="${b.id.toLowerCase()}">
<thead><tr><th colspan="6">Table ${value(b, 'table')}. Use case ${b.id} – ${esc(b.title)}</th></tr></thead><tbody>
<tr><th>Primary actor</th><td>${esc(value(b, 'primary'))}</td><th>Secondary actors</th><td>${esc(value(b, 'secondary'))}</td>
<th class="prio">Priority</th><td class="prio">${esc(value(b, 'priority'))}</td></tr>
${row('Description', esc(value(b, 'description')))}
${row('Trigger', esc(value(b, 'trigger')))}
${row('Pre&shy;conditions', values(b, 'pre').map(esc).join('<br>'))}
${row('Post&shy;conditions', values(b, 'post').map(esc).join('<br>'))}
${row('Normal flow', sectionsHtml(b, 'flow'))}
${row('Alternative flows', sectionsHtml(b, 'alt'))}
${row('Exceptions', sectionsHtml(b, 'exc'))}
</tbody></table>`;
}

function scenarioTable(b) {
  const row = (label, html) => `<tr><th>${label}</th><td>${html}</td></tr>`;
  const steps = values(b, 'step').map((s, i) => `<li><b>STEP ${i + 1}:</b> ${esc(s)}</li>`).join('');
  return `<table class="uc scn" id="${b.id.toLowerCase()}">
<thead><tr><th colspan="2">Table ${value(b, 'table')}. Scenario ${b.id} – ${esc(b.title)}</th></tr></thead><tbody>
${row('Related use cases', esc(value(b, 'uc')))}
${row('Description', esc(value(b, 'description')))}
${row('Actors and interfaces', esc(value(b, 'actors')))}
${row('Initial status', esc(value(b, 'initial')))}
${row('Basic flow', `<ol class="steps" style="list-style:none;padding-left:0">${steps}</ol>`)}
${row('Post condition', esc(value(b, 'post')))}
${row('Alternative flow', esc(value(b, 'alt')))}
</tbody></table>`;
}

// --- assembly -------------------------------------------------------------------------------------------------------
function assemble(pages) {
  let body = '';
  for (const part of PARTS) {
    if (part === '@usecases.txt') body += parseBlocks(fs.readFileSync(path.join(SRC, 'usecases.txt'), 'utf8')).map(useCaseTable).join('\n');
    else if (part === '@scenarios.txt') body += parseBlocks(fs.readFileSync(path.join(SRC, 'scenarios.txt'), 'utf8')).map(scenarioTable).join('\n');
    else body += fs.readFileSync(path.join(SRC, part), 'utf8');
    body += '\n';
  }
  const headings = [...body.matchAll(/<h([123])([^>]*)>([\s\S]*?)<\/h\1>/g)]
    .filter((m) => !/notoc/.test(m[2]))
    .map((m) => ({ level: Number(m[1]), text: m[3].replace(/<[^>]+>/g, '').replace(/&amp;/g, '&').replace(/\s+/g, ' ').trim() }));
  const toc = headings.map((h) => `<div class="entry l${h.level}"><span class="t">${h.text}</span><span class="dots"></span>`
    + `<span class="p">${pages ? (pages.get(h.text) ?? '?') : '00'}</span></div>`).join('\n');
  body = body.replace('<!--TOC-->', toc);
  const html = `<!doctype html><html lang="en"><head><meta charset="utf-8"><base href="../">
<title>ATMACA – Requirements Analysis Document (Version 2.0)</title><link rel="stylesheet" href="rad.css"></head>
<body>${body}</body></html>`;
  fs.mkdirSync(OUT_DIR, { recursive: true });
  fs.writeFileSync(HTML, html);
  return headings;
}

function headingPages(pdf, headings) {
  const text = execFileSync('pdftotext', ['-enc', 'UTF-8', pdf, '-'], { encoding: 'utf8', maxBuffer: 64 << 20 });
  const pages = text.split('\f').map((p) => p.split(/\r?\n/).map((l) => l.replace(/\s+/g, ' ').trim()));
  const result = new Map();
  for (const h of headings) {
    let found = null;
    // pdftotext may join a heading with the first line of its paragraph, so the line only has to start with it.
    // The last match counts: the table of contents comes first.
    pages.forEach((lines, i) => { if (lines.some((l) => l === h.text || l.startsWith(h.text + ' '))) found = i + 1; });
    result.set(h.text, found);
  }
  return { result, count: pages.filter((p) => p.some((l) => l)).length };
}

(async () => {
  const browser = await chromium.launch({ channel: 'msedge', headless: true });
  const page = await browser.newPage();
  let pages = null;
  for (let pass = 1; pass <= 3; pass++) {
    const headings = assemble(pages);
    await page.goto(pathToFileURL(HTML).href, { waitUntil: 'load' });
    await page.evaluate(() => document.fonts.ready);
    await page.pdf({ path: PDF, preferCSSPageSize: true, printBackground: true, tagged: true, outline: true });
    const { result, count } = headingPages(PDF, headings);
    const missing = headings.filter((h) => !result.get(h.text)).map((h) => h.text);
    const stable = pages && headings.every((h) => pages.get(h.text) === result.get(h.text));
    console.log(`pass ${pass}: ${count} pages${missing.length ? `, headings not found: ${missing.join(' | ')}` : ''}`);
    pages = result;
    if (stable) break;
  }
  await browser.close();
  console.log(`written ${path.relative(process.cwd(), PDF)}`);
})();
