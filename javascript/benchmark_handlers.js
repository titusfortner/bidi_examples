// The Node port of python/benchmark_handlers.py: per request, blocking work (Atomics.wait) or awaited work
// (setTimeout), in a route handler or a response listener, on the control page.
//   node benchmark_handlers.js [rounds] [--data <dir>]
// PW_PACKAGE points at another copy of the playwright package, such as the one Microsoft.Playwright bundles.
const fs = require('fs');
const path = require('path');
const packagePath = process.env.PW_PACKAGE || 'playwright';
const { chromium } = require(packagePath);
const version = require(path.join(packagePath, 'package.json')).version;

const CONTROL = 'http://127.0.0.1:8740/control';
const COLUMNS = ['run', 'round', 'api', 'mode', 'page', 'work', 'load_ms', 'navigated_ms', 'next_command_ms', 'finish_ms',
  'called', 'returned', 'max_open', 'max_working', 'page_requests', 'playwright', 'browser_version'];
const CASES = [];
for (const [page, duration] of [['burst/10', '1s'], ['burst/200', '20ms']]) {
  CASES.push({ mode: 'baseline', page, work: '' });
  for (const mode of ['intercept', 'observe'])
    for (const kind of ['blocking', 'awaited']) CASES.push({ mode, page, work: `${kind}-${duration}` });
}

function readPage() {
  const timing = performance.getEntriesByType('navigation')[0];
  return {
    timeOrigin: performance.timeOrigin, loadEventEnd: timing.loadEventEnd,
    requests: 1 + performance.getEntriesByType('resource').length,
    version: navigator.userAgent.match(/Chrome\/(\S+)/)?.[1],
  };
}

const milliseconds = work => {
  const value = work.split('-')[1];
  return value.endsWith('ms') ? parseInt(value) : parseInt(value) * 1000;
};
const blocker = new Int32Array(new SharedArrayBuffer(4));
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
const round1 = value => Math.round(value * 10) / 10;

function seeded(seed) {
  let state = seed;
  return () => (state = (state * 1103515245 + 12345) % 2147483648) / 2147483648;
}

async function load(chrome, { mode, page: pagePath, work }) {
  const tally = { called: 0, returned: 0, open: 0, maxOpen: 0, working: 0, maxWorking: 0, finished: null };
  const browser = await chromium.launch({ executablePath: chrome });
  const page = await browser.newPage();
  const doWork = async () => {
    tally.working++;
    tally.maxWorking = Math.max(tally.maxWorking, tally.working);
    if (work.startsWith('blocking')) Atomics.wait(blocker, 0, 0, milliseconds(work));
    else await sleep(milliseconds(work));
    tally.working--;
  };
  const enter = () => {
    tally.called++;
    tally.open++;
    tally.maxOpen = Math.max(tally.maxOpen, tally.open);
  };
  const leave = () => {
    tally.open--;
    tally.returned++;
    tally.finished = Date.now();
  };
  if (mode === 'intercept') {
    await page.route('**/*', async route => {
      enter();
      try {
        await doWork();
        await route.continue();
      } finally {
        leave();
      }
    });
  } else if (mode === 'observe') {
    page.on('response', async () => {
      enter();
      try {
        await doWork();
      } finally {
        leave();
      }
    });
  }
  await page.goto(`${CONTROL}/${pagePath}`);
  const navigated = Date.now();
  await page.title();
  const nextCommand = Date.now();
  const started = Date.now();
  let quiet = started;
  let last = -1;
  while (Date.now() - quiet < 1000) {
    if (Date.now() - started > 240000) throw new Error('handlers still running after 240 s');
    if (tally.called !== last || tally.returned < tally.called) {
      last = tally.called;
      quiet = Date.now();
    }
    await sleep(50);
  }
  const facts = await page.evaluate(readPage);
  await browser.close();
  const origin = facts.timeOrigin;
  return {
    api: 'node', mode, page: pagePath, work,
    load_ms: round1(facts.loadEventEnd), navigated_ms: round1(navigated - origin), next_command_ms: round1(nextCommand - origin),
    finish_ms: tally.finished === null ? '' : round1(tally.finished - origin),
    called: tally.called, returned: tally.returned, max_open: tally.maxOpen, max_working: tally.maxWorking,
    page_requests: facts.requests, browser_version: facts.version,
  };
}

(async () => {
  let rounds = 5;
  let data = path.join(__dirname, '..', '.local', 'research', 'network-handler-perf-data', 'handlers');
  const args = process.argv.slice(2);
  for (let i = 0; i < args.length; i++) {
    if (args[i] === '--data') data = args[++i];
    else rounds = parseInt(args[i]);
  }
  const chrome = process.env.BENCHMARK_CHROME;
  if (!chrome || !fs.existsSync(chrome)) throw new Error('set BENCHMARK_CHROME to a Chrome for Testing binary');
  const run = new Date().toISOString().replace(/[-:]/g, '').replace('T', '-').slice(0, 15) + `-${rounds}r`;
  fs.mkdirSync(data, { recursive: true });
  const out = path.resolve(data, `${run}-node.tsv`);
  fs.writeFileSync(out, COLUMNS.join('\t') + '\n');
  console.log(`run ${run}: Playwright (Node) ${version}, ${chrome}, rows to ${out}`);
  for (let round = 1; round <= rounds; round++) {
    const random = seeded(round);
    const order = CASES.map(c => [random(), c]).sort((a, b) => a[0] - b[0]).map(([, c]) => c);
    for (const c of order) {
      const clock = Date.now();
      const row = { ...(await load(chrome, c)), run, round, playwright: version };
      fs.appendFileSync(out, COLUMNS.map(column => row[column] ?? '').join('\t') + '\n');
      console.log(`round ${round}/${rounds} node  ${c.mode.padEnd(9)} ${c.page.padEnd(9)} ${(c.work || '-').padEnd(15)}` +
        ` load ${String(Math.round(row.load_ms)).padStart(7)} ms, finish ${String(row.finish_ms || '-').padStart(8)},` +
        ` max open ${row.max_open}, max working ${row.max_working}, ${((Date.now() - clock) / 1000).toFixed(1)} s`);
    }
  }
})().catch(error => {
  console.error(error);
  process.exit(1);
});
