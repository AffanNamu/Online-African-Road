// Two real players in two browsers on the same road, through the real online service (Unity Sessions + Relay over secure WebSockets). Usage: node tools/webgl-online.js <build-dir> [prefix]
// Every run uses a street of its own ("net=<random>"), so it never meets a real player. No backend, no account of a person: the service gives each page an anonymous test identity.
// Checked: both get onto one street; each sees the other's car, model and name; when one drives, the other sees the car where its driver says it is; the wheel is manned; when the host leaves, the other finds a street again.
// Whether it LOOKS right is for a person to judge from the pictures.
const http = require('http'), fs = require('fs'), path = require('path');
const dir = path.resolve(process.argv[2] || 'Builds/WebGL'), prefix = process.argv[3] || 'webgl-online';
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.png': 'image/png', '.jpg': 'image/jpeg', '.ico': 'image/x-icon' };
const results = []; const check = (n, ok, d) => { results.push({ n, ok: !!ok, d }); console.log(`  ${ok ? 'PASS' : 'FAIL'}  ${n}${d ? ' (' + d + ')' : ''}`); return !!ok; };
const PLAYERS = { Musa: { vehicle: 'car_sport_01', start: 400, extra: '' }, Ada: { vehicle: 'suv_sahel_01', start: 422, extra: '&facing=back' } };
const num = '(-?[\\d.]+)', SELF = new RegExp(`\\[Online\\] at=(\\d+) self \\w+ pos=\\(${num},${num},${num}\\) kmh=${num}`), SEES = new RegExp(`\\[Online\\] at=(\\d+) sees (\\w+) in (\\w+) pos=\\(${num},${num},${num}\\) kmh=${num} drawn=(\\w+)`);

function serve() {
  return new Promise(r => { const s = http.createServer((q, a) => { let p = decodeURIComponent(q.url.split('?')[0]); if (p.endsWith('/')) p += 'index.html'; const f = path.join(dir, p);
    if (!f.startsWith(dir) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { a.writeHead(404); a.end(); return; } a.writeHead(200, { 'Content-Type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(a); }).listen(0, '127.0.0.1', () => r(s)); });
}
/** How far apart, in metres, what the watcher sees and what the driver says are, at the same moment (the driver's own track interpolated), for a lag of `lag` ms. */
function apart(selfTrack, seenTrack, lag = 0) {
  const out = []; for (const s of seenTrack) { const t = s.t - lag; let i = selfTrack.findIndex(x => x.t >= t); if (i <= 0) continue; const a = selfTrack[i - 1], b = selfTrack[i], k = (t - a.t) / Math.max(1, b.t - a.t); out.push(Math.hypot(a.x + (b.x - a.x) * k - s.x, a.z + (b.z - a.z) * k - s.z)); }
  return out.sort((x, y) => x - y);
}
const mid = a => a.length ? a[a.length >> 1] : NaN;
if (process.argv.includes('--selftest')) {
  const self = Array.from({ length: 20 }, (_, i) => ({ t: 1000 * i, x: 10 * i, z: 0 })), seen = Array.from({ length: 18 }, (_, i) => ({ t: 1000 * i + 1500, x: 10 * i + 10, z: 0 }));
  if (Math.abs(mid(apart(self, seen)) - 5) > 0.01 || mid(apart(self, seen, 500)) > 0.01) { console.error('selftest failed', mid(apart(self, seen))); process.exit(1); }
  if (!SELF.test('[Online] at=17 self Musa pos=(1.0,2.0,-3.5) kmh=0.0 session=InSession') || !SEES.test('[Online] at=17 sees Ada in suv_sahel_01 pos=(1.0,2.0,-3.5) kmh=12.0 drawn=True')) { console.error('selftest: the log lines are not read'); process.exit(1); }
  console.log('selftest ok'); process.exit(0);
}

(async () => {
  const { chromium } = require('playwright'); const server = await serve(), port = server.address().port, all = [], t0 = Date.now(), open = [];
  const say = l => all.push(`${((Date.now() - t0) / 1000).toFixed(0)}s ${l}`);
  async function player(name, room, query, size = { width: 1024, height: 576 }) {      // a browser of its own for each player: a tab behind another one is put to sleep
    const cfg = PLAYERS[name]; const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--no-sandbox'] }); open.push(browser);
    const page = await browser.newPage({ viewport: size }); page.setDefaultTimeout(240000); page.setDefaultNavigationTimeout(240000); const logs = [], errors = [], net = { on: false, up: 0, down: 0 };
    page.on('console', m => { logs.push(m.text()); say(`${name} ${m.text()}`); }); page.on('pageerror', e => { errors.push(String(e)); say(`${name} PAGEERROR ${e}`); });
    page.on('requestfailed', q => { if (!q.url().includes('127.0.0.1')) say(`${name} REQUESTFAILED ${q.method()} ${q.url().split('?')[0]} ${q.failure() && q.failure().errorText}`); });
    page.on('response', async r => { if (r.url().includes('127.0.0.1')) return; let b = ''; if (r.status() >= 400) try { b = (await r.text()).slice(0, 300); } catch (e) { } say(`${name} HTTP ${r.status()} ${r.request().method()} ${r.url().split('?')[0]} ${b}`); });
    page.on('websocket', w => { say(`${name} WEBSOCKET ${w.url().split('?')[0]}`); w.on('close', () => say(`${name} WEBSOCKET closed ${w.url().split('?')[0]}`)); w.on('framesent', f => { if (net.on) net.up += Buffer.byteLength(f.payload); }); w.on('framereceived', f => { if (net.on) net.down += Buffer.byteLength(f.payload); }); w.on('socketerror', e => say(`${name} WEBSOCKET error ${e}`)); });
    const waitFor = async (re, secs, from = 0) => { for (let i = 0; i < secs * 4; i++) { const l = logs.slice(from).find(x => re.test(x)); if (l) return l; await page.waitForTimeout(250); } return null; };
    await page.goto(`http://127.0.0.1:${port}/index.html?smoke=drive&net=${room}&name=${name}&vehicle=${cfg.vehicle}&route=ng-kano-city&corridor=fi02_street_1&${/&start=/.test(query) ? '' : 'start=' + cfg.start}${cfg.extra}&hour=11${query}`);
    const p = { name, page, net, browser, logs, errors, waitFor, shot: n => page.screenshot({ path: `${prefix}-${n}.png`, timeout: 60000 }) }; p.up = await waitFor(/\[Drive\] ground ready/, 240); return p;
  }
  /** A page that says nothing for 12 s stands still. Where: the engine is stopped there and its call stack goes into the log (the numbers of the functions are read with Build/*.symbols.json of the same build). */
  async function guard(p, until) {
    const cdp = await p.page.context().newCDPSession(p.page); let n = p.logs.length, quiet = Date.now(), caught = 0, names = null; cdp.on('Debugger.paused', async e => {
      if (!names) { names = {}; const f = path.join(dir, 'Build'); const sym = fs.existsSync(f) && fs.readdirSync(f).find(x => /symbols\.json$/.test(x)); if (sym) names = JSON.parse(fs.readFileSync(path.join(f, sym), 'utf8')); }
      say(`${p.name} STANDS STILL at: ${e.callFrames.slice(0, 26).map(c => { const m = /(\d+)\D*$/.exec(c.functionName || ''); return (m && names[m[1]]) || c.functionName || '?'; }).join(' < ')}`); await cdp.send('Debugger.resume').catch(() => { }); });
    await cdp.send('Debugger.enable', { maxScriptsCacheSize: 1 }).catch(e => say(`${p.name} no debugger: ${e}`)); let done = false; until.then(() => { done = true; }, () => { done = true; });
    while (!done) { await new Promise(r => setTimeout(r, 1000)); if (p.logs.length !== n) { n = p.logs.length; quiet = Date.now(); continue; } if (Date.now() - quiet > 12000 && caught < 5) { caught++; say(`${p.name} has said nothing for ${((Date.now() - quiet) / 1000).toFixed(0)} s`); cdp.send('Debugger.pause').catch(() => { }); await new Promise(r => setTimeout(r, 4000)); } }
    p.stood = caught; await cdp.detach().catch(() => { });
  }
  const other = n => n === 'Musa' ? 'Ada' : 'Musa', word = () => Math.random().toString(36).slice(2, 10).replace(/[^a-z0-9]/g, 'x');
  async function meet(label, query, size) {
    const room = 'ci' + word(); const a = await player('Musa', room, query, size); check(`${label}: Musa stands on the road`, a.up); const ha = await a.waitFor(/\[Online\] on street/, 180); check(`${label}: Musa is on a street`, ha, ha || a.logs.filter(l => /\[Session\]|\[Online\] no street/.test(l)).slice(-1)[0]);
    if (!ha) return { a }; const b = await player('Ada', room, query, size); check(`${label}: Ada stands on the road`, b.up); const hb = await b.waitFor(/\[Online\] on street/, 180); check(`${label}: Ada is on a street`, hb, hb);
    const okA = await a.waitFor(/sees Ada in suv_sahel_01 .* drawn=True/, 90), okB = await b.waitFor(/sees Musa in car_sport_01 .* drawn=True/, 90);
    check(`${label}: Musa sees Ada's car`, okA, okA); check(`${label}: Ada sees Musa's car`, okB, okB); return { a, b, ok: okA && okB };
  }
  const track = (p, re, map) => p.logs.map(l => re.exec(l)).filter(Boolean).map(map);

  try {
    console.log('--- two players on one road'); const m = await meet('meet', '&quality=low', { width: 720, height: 405 });
    if (m.ok) {
      const { a, b } = m; for (const p of [a, b]) { const l = p.logs.find(x => x.includes(`[Online] ${other(p.name)} is here`)); check(`${p.name} sees a driver in ${other(p.name)}'s car`, l && /at the wheel/.test(l), l); }
      await b.page.waitForTimeout(4000); await a.shot('1-musa-sees-ada'); await b.shot('2-ada-sees-musa');
      await a.page.mouse.click(360, 200); const before = track(b, SEES, x => +x[1]).pop(); let over; const drive = new Promise(r => { over = r; }); guard(a, drive); guard(b, drive); await a.page.keyboard.down('w'); const n0 = Date.now(); for (const p of [a, b]) p.net.on = true; for (let i = 0; i < 4; i++) { await b.page.waitForTimeout(3000); await b.shot('3-musa-drives-past-' + i); } for (const p of [a, b]) p.net.on = false; const secs = (Date.now() - n0) / 1000; console.log(`  traffic with one car moving: ${[a, b].map(p => `${p.name} up ${(p.net.up / secs).toFixed(0)} B/s, down ${(p.net.down / secs).toFixed(0)} B/s`).join('; ')}`); await a.page.keyboard.up('w'); await a.page.keyboard.down('Space'); for (let i = 0; i < 40; i++) { await b.page.waitForTimeout(1000); const e = track(b, SEES, x => +x[7]).slice(-3), m = track(a, SELF, x => +x[5]).slice(-2); if (e.length === 3 && e.every(v => v < 1) && m.every(v => v < 1)) break; } over(); check('no page stood still while driving', !a.stood && !b.stood);
      const self = track(a, SELF, x => ({ t: +x[1], x: +x[2], y: +x[3], z: +x[4], kmh: +x[5] })), seen = track(b, SEES, x => ({ t: +x[1], x: +x[4], y: +x[5], z: +x[6], kmh: +x[7] })).filter(s => s.t >= before);
      const went = Math.hypot(self[self.length - 1].x - self[0].x, self[self.length - 1].z - self[0].z), top = Math.max(...self.map(s => s.kmh)), d = apart(self, seen); let best = 0; for (let lag = 0; lag <= 4000; lag += 100) if (mid(apart(self, seen, lag)) < mid(apart(self, seen, best))) best = lag;
      check('Musa drove', went > 15, `${went.toFixed(0)} m, top ${top.toFixed(0)} km/h`); check('Ada saw the car where Musa was', d.length > 3 && mid(apart(self, seen, best)) < 4 && best < 3500, `${d.length} moments, ${mid(d).toFixed(1)} m apart at the same instant, ${mid(apart(self, seen, best)).toFixed(1)} m allowing for a delay of ${best} ms`);
      const end = apart(self.slice(-3), seen.slice(-3)); check('standing still, both agree on the place', Math.hypot(self[self.length - 1].x - seen[seen.length - 1].x, self[self.length - 1].z - seen[seen.length - 1].z) < 25, `${end.map(x => x.toFixed(1))}`);
      console.log('--- the host leaves'); const from = b.logs.length; await a.browser.close(); const again = await b.waitFor(/\[Online\] on street/, 200, from); check('Ada finds a street again after the host left', again, again || b.logs.slice(from).filter(l => /\[(Session|Online)\]/.test(l) && !/at=\d/.test(l)).slice(-2).join(' | ')); check("Musa's car is gone for Ada", !SEES.test(b.logs.slice(-3).join('\n')));
      check('no exception', !a.errors.length && !b.errors.length && ![...a.logs, ...b.logs].some(l => /Exception/.test(l) && !/\[Session\]/.test(l)), ([...a.logs, ...b.logs].find(l => /Exception/.test(l)) || a.errors[0] || b.errors[0] || '').slice(0, 300)); await b.browser.close();
      console.log('--- pictures of each other'); const q = await meet('pictures', '&quality=low&netcam=1', { width: 640, height: 360 });       // small while they shake hands: the software renderer needs seconds for a large frame
      if (q.ok) for (const p of [q.a, q.b]) await p.page.setViewportSize({ width: 960, height: 540 });
      if (q.ok) for (const s of [0, 1]) for (const p of [q.a, q.b]) { if (s === 1) for (const o of [q.a, q.b]) await o.page.setViewportSize(o === p ? { width: 640, height: 360 } : { width: 320, height: 180 });       // the inside of a car costs the software renderer several seconds a frame: only the one that takes the picture is large
       const l = await p.waitFor(new RegExp(`\\[Online\\] shot ${s}`), 150); check(`${p.name}: picture ${s}`, l); await p.page.waitForTimeout(4000); await p.shot(`${s === 0 ? '4-car' : '5-driver'}-of-${other(p.name).toLowerCase()}`).catch(e => check(`${p.name}: picture ${s} taken`, false, String(e).slice(0, 120))); }
    }
    for (const start of [400, 700, 1100]) {      // flat out across the streets and the fields: the ground must come fast enough and nothing may stand still
      const f = await player('Musa', 'ci' + word(), `&quality=low&start=${start}`, { width: 480, height: 270 }); let end; const run = new Promise(r => { end = r; }); const g = guard(f, run); await f.page.mouse.click(240, 135); await f.page.keyboard.down('w'); await new Promise(r => setTimeout(r, 75000)); end(); await g;
      const t = track(f, SELF, x => ({ x: +x[2], z: +x[4], kmh: +x[5] })); let way = 0; for (let i = 1; i < t.length; i++) way += Math.hypot(t[i].x - t[i - 1].x, t[i].z - t[i - 1].z); check(`flat out from ${start}`, !f.stood && way > 100, `${way.toFixed(0)} m, top ${Math.max(0, ...t.map(v => v.kmh)).toFixed(0)} km/h, stood still ${f.stood} times`); await f.browser.close();
    }
  } catch (e) { check('the test ran to its end', false, String(e).slice(0, 400)); }
  const keep = all.filter(l => /\[(Online|Session|Vehicles|Smoke|Perf|World|Race)\]|STANDS|said nothing|HTTP|WEBSOCKET|REQUESTFAILED|PAGEERROR|rror|xception|arning/.test(l)).map(l => l.slice(0, 500)); fs.writeFileSync(`${prefix}-log.txt`, keep.slice(0, 4000).join('\n')); fs.writeFileSync(`${prefix}-report.json`, JSON.stringify(results, null, 1));
  console.log('--- the online service, line by line'); keep.filter(l => !/ at=\d/.test(l)).slice(0, 220).forEach(l => console.log(l.slice(0, 420)));
  for (const b of open) await b.close().catch(() => { }); server.close(); process.exit(results.length && results.every(r => r.ok) ? 0 : 1);
})();
