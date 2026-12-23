// A race in the real WebGL build. Usage: node tools/webgl-races.js <build-dir> weaker|stronger|kings|menu
// The page drives the race by itself and stands still at the moments worth a picture (RaceReview); this script takes each one, presses N to go on, and then checks what a program can check: that the race ran from the
// grid to the result, that the order is the order of the engines, and that the real car needed the time the race rules promise. Whether it LOOKS right is for a person to judge from the pictures.
const http = require('http'), fs = require('fs'), path = require('path');
const dir = path.resolve(process.argv[2] || 'Builds/WebGL'), which = process.argv[3] || 'weaker';
const RACES = { weaker: 'race=street&vehicle=car_saloon_01&stage=0&hour=16', stronger: 'race=street&vehicle=car_saloon_01&stage=1&hour=16', kings: 'race=kings&vehicle=car_sport_01&stage=2&hour=19.6', menu: 'race=menu&vehicle=car_saloon_01&hour=16' };
const PLACE = { weaker: 2, stronger: 1, kings: 1 };       // docs/RACES.md: 204 hp against 231; 245 against 231; 723 against 620
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.png': 'image/png', '.jpg': 'image/jpeg', '.ico': 'image/x-icon' };
const results = []; const check = (n, ok, d) => { results.push({ n, ok: !!ok, d }); console.log(`  ${ok ? 'PASS' : 'FAIL'}  ${n}${d ? ' (' + d + ')' : ''}`); };
const server = http.createServer((q, a) => { let p = decodeURIComponent(q.url.split('?')[0]); if (p.endsWith('/')) p += 'index.html'; const f = path.join(dir, p);
  if (!f.startsWith(dir) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { a.writeHead(404); a.end(); return; } a.writeHead(200, { 'Content-Type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(a); });
(async () => {
  await new Promise(r => server.listen(0, '127.0.0.1', r)); const { chromium } = require('playwright');
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--no-sandbox'] });
  const page = await browser.newPage({ viewport: { width: 1280, height: 720 } }); page.setDefaultTimeout(240000); page.setDefaultNavigationTimeout(240000); const logs = [], errors = [], t0 = Date.now(); page.on('console', m => logs.push(m.text())); page.on('pageerror', e => errors.push(String(e)));
  const waitFor = async (re, secs, from = 0) => { for (let i = 0; i < secs * 4; i++) { const l = logs.slice(from).find(x => re.test(x)); if (l) return l; await page.waitForTimeout(250); } return null; };
  const shot = n => page.screenshot({ path: `race-${which}-${n}.png` }), secs = () => Math.round((Date.now() - t0) / 1000) + ' s';
  try {
    await page.goto(`http://127.0.0.1:${server.address().port}/index.html?smoke=drive&route=ng-kano-raceway&quality=medium&${RACES[which]}`); check('the game started', await waitFor(/\[Smoke\] drive scenario/, 200), secs());
    if (which === 'menu') { await waitFor(/\[Drive\] ground ready/, 150); await page.waitForTimeout(45000); await shot('menu'); }
    else {
      const grid = await waitFor(/\[Race\] \w+ on kano_raceway/, 60); console.log('   ', grid); check('four cars on the grid', grid && (grid.match(/ hp top /g) || []).length === 4);
      for (const [i, n] of ['grid', 'lights', 'go', 'mid', 'cockpit', 'finish', 'result'].entries()) {
        if (!await waitFor(new RegExp(`\\[Race\\] shot ${n} at`), i === 0 ? 240 : 900)) { check('picture: ' + n, false, 'never came, ' + secs()); await shot(n + '-missing'); break; }
        await page.waitForTimeout(i === 0 ? 12000 : 7000); await shot(n); console.log(`    ${n} taken after ${secs()}`);
        for (let k = 0; k < 12; k++) { const from = logs.length; await page.keyboard.press('n', { delay: 1500 }); if (logs.some(l => l.includes(`[Race] shot ${n} done`)) || await waitFor(new RegExp(`shot ${n} done`), 3, from)) break; }
      }
      const end = logs.find(l => /\[Race\] finish place=/.test(l)) || ''; console.log('   ', end); const m = /finish place=(\d+)/.exec(end); check('the race was run to the end', m); check('the place is the one the engines promise', m && +m[1] === PLACE[which], m && `place ${m[1]}, promised ${PLACE[which]}`);
      const hp = [...end.matchAll(/\d:[^:]+:(\d+)hp/g)].map(x => +x[1]); check('the order is the order of the engines', hp.length === 4 && hp.every((h, i) => !i || h <= hp[i - 1]), hp.join(' > '));
      const you = +(/YOU:\d+hp:([\d.]+)/.exec(end) || [])[1], model = +(/model finish ([\d.]+)/.exec(logs.find(l => /model finish/.test(l)) || '') || [])[1]; check('the real car is as fast as the race rules say (3%)', you && model && Math.abs(you - model) < model * 0.03, `car ${you} s, rules ${model} s`);
      const lat = logs.map(l => /lat=(-?[\d.]+) lane/.exec(l)).filter(Boolean).map(x => +x[1]); check('the car stayed on the strip', lat.length > 5 && lat.every(x => Math.abs(x) < 9), `furthest from the middle ${Math.max(0, ...lat.map(Math.abs))} m`);
      logs.filter(l => /\[Race\]/.test(l)).slice(0, 120).forEach(l => console.log('   ', l.slice(0, 220)));
    }
  } catch (e) { check('the page held to the end', false, String(e).slice(0, 300)); await shot('broken').catch(() => {}); }
  check('nothing threw', !errors.length && !logs.some(l => /Exception/.test(l)), (logs.find(l => /Exception/.test(l)) || errors[0] || '').slice(0, 400));
  fs.writeFileSync(`race-${which}-log.txt`, logs.filter(l => /\[(Race|Vehicles|Camera|Crowd|Perf|Drive|Route|Smoke)\]|rror|xception|arning/.test(l)).map(l => l.slice(0, 500)).slice(0, 2500).join('\n')); fs.writeFileSync(`race-${which}-report.json`, JSON.stringify(results, null, 1));
  await browser.close(); server.close(); process.exit(results.every(r => r.ok) ? 0 : 1);
})();
