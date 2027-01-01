// Two real players in two browsers on the same road, through the real online service (Unity Sessions + Relay over secure WebSockets). Usage: node tools/webgl-online.js <build-dir> [prefix] [meet|crash]
// Every run uses a street of its own ("net=<random>"), so it never meets a real player. No backend, no account of a person: the service gives each page an anonymous test identity.
// Checked: both get onto one street; each sees the other's car, model and name; when one drives, the other sees the car where its driver says it is; the wheel is manned; when the host leaves, the other finds a street again.
// Whether it LOOKS right is for a person to judge from the pictures.
const http = require('http'), fs = require('fs'), path = require('path');
const dir = path.resolve(process.argv[2] || 'Builds/WebGL'), prefix = process.argv[3] || 'webgl-online';
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.png': 'image/png', '.jpg': 'image/jpeg', '.ico': 'image/x-icon' };
const part = /^(meet|crash)$/.test(process.argv[4] || '') ? process.argv[4] : 'all';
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
  async function player(name, room, query, size = { width: 1024, height: 576 }, set = null) {      // a browser of its own for each player: a tab behind another one is put to sleep
    const cfg = set || PLAYERS[name]; const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--no-sandbox'] }); open.push(browser);
    const page = await browser.newPage({ viewport: size }); page.setDefaultTimeout(240000); page.setDefaultNavigationTimeout(240000); const logs = [], errors = [], net = { on: false, up: 0, down: 0 };
    page.on('console', m => { logs.push(m.text()); say(`${name} ${m.text()}`); }); page.on('pageerror', e => { errors.push(String(e)); say(`${name} PAGEERROR ${e}`); });
    page.on('requestfailed', q => { if (!q.url().includes('127.0.0.1')) say(`${name} REQUESTFAILED ${q.method()} ${q.url().split('?')[0]} ${q.failure() && q.failure().errorText}`); });
    page.on('response', async r => { if (r.url().includes('127.0.0.1')) return; let b = ''; if (r.status() >= 400) try { b = (await r.text()).slice(0, 300); } catch (e) { } say(`${name} HTTP ${r.status()} ${r.request().method()} ${r.url().split('?')[0]} ${b}`); });
    page.on('websocket', w => { say(`${name} WEBSOCKET ${w.url().split('?')[0]}`); w.on('close', () => say(`${name} WEBSOCKET closed ${w.url().split('?')[0]}`)); w.on('framesent', f => { if (net.on) net.up += Buffer.byteLength(f.payload); }); w.on('framereceived', f => { if (net.on) net.down += Buffer.byteLength(f.payload); }); w.on('socketerror', e => say(`${name} WEBSOCKET error ${e}`)); });
    const waitFor = async (re, secs, from = 0) => { for (let i = 0; i < secs * 4; i++) { const l = logs.slice(from).find(x => re.test(x)); if (l) return l; await page.waitForTimeout(250); } return null; };
    await page.goto(`http://127.0.0.1:${port}/index.html?smoke=drive&net=${room}&name=${name}&vehicle=${cfg.vehicle}${cfg.route ? `&route=${cfg.route}` : '&route=ng-kano-city&corridor=fi02_street_1'}&${/&start=/.test(query) ? '' : 'start=' + cfg.start}${cfg.extra}&hour=11${query}`);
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
  async function meet(label, query, size, set = PLAYERS) {
    const room = 'ci' + word(); const a = await player('Musa', room, query, size, set.Musa); check(`${label}: Musa stands on the road`, a.up); const ha = await a.waitFor(/\[Online\] on street/, 180); check(`${label}: Musa is on a street`, ha, ha || a.logs.filter(l => /\[Session\]|\[Online\] no street/.test(l)).slice(-1)[0]);
    if (!ha) return { a }; const b = await player('Ada', room, query, size, set.Ada); check(`${label}: Ada stands on the road`, b.up); const hb = await b.waitFor(/\[Online\] on street/, 180); check(`${label}: Ada is on a street`, hb, hb);
    const okA = await a.waitFor(new RegExp(`sees Ada in ${set.Ada.vehicle} .* drawn=True`), 90), okB = await b.waitFor(new RegExp(`sees Musa in ${set.Musa.vehicle} .* drawn=True`), 90);
    check(`${label}: Musa sees Ada's car`, okA, okA); check(`${label}: Ada sees Musa's car`, okB, okB); return { a, b, room, ok: okA && okB };
  }
  const BUMP = new RegExp(`\\[Bump\\] t=${num} me=${num},${num},${num} v=${num} other=${num},${num},${num} v=${num} gap=${num} solid=(\\d)`), HIT = /\[Bump\] hit with (\w+) closing=(\d+) km\/h blame=([\d.]+) seen=(\w+) speed (\d+) to (\d+) km\/h lift=(-?[\d.]+)/;
  const key = async (p, k, ms) => { await p.page.keyboard.down(k); await sleep(ms); await p.page.keyboard.up(k); }, sleep = ms => new Promise(r => setTimeout(r, ms));
  const eyes = async (p, open) => { const n = p.logs.length; await p.page.keyboard.press('F9', { delay: 1500 }); const l = await p.waitFor(open ? /\[Eyes\] open/ : /\[Eyes\] shut/, 20, n); if (open && l) p.fps = +/frames=([\d.]+)/.exec(l)[1]; };
  const self = p => { const m = SELF.exec(p.logs.filter(l => SELF.test(l)).pop()); return { x: +m[2], y: +m[3], z: +m[4], kmh: +m[5] }; }, seen = p => { const m = SEES.exec(p.logs.filter(l => SEES.test(l)).pop()); return { x: +m[4], y: +m[5], z: +m[6] }; }, off = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);
  /** Presence: a driver who does nothing for half a minute is taken for away, and cannot be hit. A little steering now and then. */
  const awake = p => { let on = true; const run = (async () => { while (on) { await key(p, 'a', 250); await sleep(6000); } })(); return async () => { on = false; await run; }; };
  /** `who` keeps the pedal down until a hit is felt (or `secs` are over), then lets go. Returns what both games wrote about it. */
  async function ram(label, who, whom, secs, after = 5000) {
    const n = [who.logs.length, whom.logs.length], y0 = [self(who).y, self(whom).y], from = self(whom); await who.page.keyboard.down('w'); const h = await who.waitFor(HIT, secs, n[0]); await who.page.keyboard.up('w'); await sleep(after);
    const m = HIT.exec(h || ''); check(`${label}: ${who.name} hits ${whom.name}`, m && m[1] === whom.name, h); if (!m) return null; const o = whom.logs.slice(n[1]).map(l => HIT.exec(l)).find(Boolean); check(`${label}: ${whom.name} feels it too`, o && o[1] === who.name, o && o[0]);
    const lines = p => p.logs.slice(p === who ? n[0] : n[1]).map(l => BUMP.exec(l)).filter(Boolean).map(x => x.slice(1).map(Number)); let high = 0, jump = 0, pieces = 0, deep = 0;
    [who, whom].forEach((p, i) => { const t = lines(p); pieces += t.length; for (let j = 0; j < t.length; j++) { if (t[j][10]) deep = Math.min(deep, t[j][9]); high = Math.max(high, t[j][2] - y0[i], t[j][6] - y0[1 - i]); if (j && t[j][0] - t[j - 1][0] < 0.5 && t[j][10] && t[j - 1][10]) for (const [a, v] of [[1, 4], [5, 8]]) { const dt = t[j][0] - t[j - 1][0]; jump = Math.max(jump, Math.hypot(t[j][a] - t[j - 1][a], t[j][a + 2] - t[j - 1][a + 2]) - Math.max(t[j][v], t[j - 1][v]) * dt); } } });
    check(`${label}: nobody is thrown into the air`, pieces > 20 && high < 0.7, `highest ${high.toFixed(2)} m above where it stood, ${pieces} moments`); check(`${label}: no car jumps`, pieces > 20 && jump < 1.5, `the largest step beyond its own speed is ${jump.toFixed(2)} m`);
    check(`${label}: they stop at each other's metal`, pieces > 20 && deep > -0.5, `deepest ${(-deep).toFixed(2)} m`);
    const moved = off(self(whom), from); return { closing: +m[2], blame: +m[3], before: +m[5], after: +m[6], other: o && { blame: +o[3], after: +o[6], seen: o[4] }, moved };
  }
  const agree = (label, a, b) => { const d = [off(self(a), seen(b)), off(self(b), seen(a))]; check(`${label}: both games have both cars in the same place`, Math.max(...d) < 1, d.map(x => x.toFixed(2) + ' m').join(', ')); };
  async function picture(name, pages, still) { if (still) await still.page.keyboard.down('Space'); for (const p of pages) await eyes(p, true); await pages[0].page.setViewportSize({ width: 800, height: 450 }); await sleep(5000); await pages[0].shot(name + '-driver'); await pages[0].page.keyboard.press('F8', { delay: 2500 }); await sleep(6000); await pages[0].shot(name + '-side'); await pages[0].page.keyboard.press('F8', { delay: 2500 }); await pages[0].page.setViewportSize({ width: 480, height: 270 }); await sleep(2000); for (const p of pages) await eyes(p, false); await sleep(15000); if (still) await still.page.keyboard.up('Space'); }      // `still` keeps its handbrake on. At one picture a second the news of the other piles up by some seconds: let it drain
  async function ready(label, a, b) { for (const p of [a, b]) { await p.page.mouse.click(240, 135); await eyes(p, false); } const n = [a.logs.length, b.logs.length], ok = [await a.waitFor(/sees Ada .* solid=True/, 60, n[0]), await b.waitFor(/sees Musa .* solid=True/, 60, n[1])]; return check(`${label}: the two cars are solid for each other`, ok[0] && ok[1], ok.join(' | ')); }

  /** `p` steers towards `q` while it drives. */
  const aim = (p, q) => { let on = true; const run = (async () => { let was = self(p); while (on) { await sleep(300); const me = self(p); if (off(me, was) < 0.8) continue; const it = self(q), way = Math.atan2(me.x - was.x, me.z - was.z), to = Math.atan2(it.x - me.x, it.z - me.z); was = me; let e = (to - way) * 57.3; e = ((e + 540) % 360) - 180; if (off(me, it) > 5 && Math.abs(e) > 1.5 && Math.abs(e) < 70) await key(p, e > 0 ? 'd' : 'a', Math.min(700, 90 * Math.abs(e))); } })(); return async () => { on = false; await run; }; };

  async function crashes() {
    console.log('--- a car drives into another one'); const m = await meet('cars', '&quality=low', { width: 480, height: 270 }, { Musa: { vehicle: 'car_sport_01', start: 400, extra: '' }, Ada: { vehicle: 'suv_sahel_01', start: 414, extra: '' } });      // a short run-up: the sports car is quick, and after a hit at 57 km/h its engine is dead
    if (m.ok) {
      const { a, b } = m, stop = awake(b); if (await ready('cars', a, b)) { await b.page.keyboard.down('Space');      // Ada stands with the handbrake on
        const r = await ram('first hit', a, b, 15); if (r) { check('first hit: it was a real one', r.closing >= 15 && r.after < r.before, `${r.closing} km/h, Musa from ${r.before} to ${r.after} km/h, Ada ends ${r.moved.toFixed(1)} m further`); check('first hit: Musa is to blame, Ada is not', r.blame > 0.7 && r.other && r.other.blame < 0.3, `${r.blame} and ${r.other && r.other.blame}`); check('first hit: Ada is pushed away', r.moved > 0.3 && r.moved < 40, `${r.moved.toFixed(1)} m`); }
        await key(a, 'Space', 4000); agree('first hit', a, b); await picture('1-crash', [a, b], a);      // it stays there: from far away the next hits would be so hard that its engine stops
       
        for (const n of ['second', 'third', 'fourth']) { if (a.logs.some(l => /\[Bump\] out for ramming/.test(l))) break; await key(a, 's', 1100); await key(a, 'Space', 1200); await ram(`${n} hit`, a, b, 12, 2500); }
        const out = await a.waitFor(/\[Bump\] out for ramming/, 5); check('whoever rams again and again is taken out', out, out); const n = b.logs.length; const thru = await b.waitFor(/sees Musa .* solid=False/, 10, n); check("Ada's game lets them pass through", thru, thru);
      }
      for (const p of [a, b]) await eyes(p, true); check('the games ran fast enough for this to mean something', a.fps > 8 && b.fps > 8, `${a.fps} and ${b.fps} pictures a second`); await stop(); check('cars: no exception', !a.errors.length && !b.errors.length && ![...a.logs, ...b.logs].some(l => /Exception/.test(l) && !/\[Session\]/.test(l)), [...a.logs, ...b.logs].find(l => /Exception/.test(l)) || a.errors[0] || b.errors[0]);
    }
    for (const p of [m.a, m.b]) if (p) await p.browser.close();
    console.log('--- a long truck with its body'); const t = await meet('truck', '&quality=low', { width: 480, height: 270 }, { Musa: { vehicle: 'car_sport_01', start: 400, extra: '' }, Ada: { vehicle: 'aro_titan_480', start: 430, extra: '&trailer=trailer_box_01:box' } });
    if (t.ok) {
      const { a, b } = t, stop = awake(b), pulls = await a.waitFor(/\[Online\] Ada pulls a /, 40); check('Musa sees the body behind the truck', pulls, pulls); if (await ready('truck', a, b)) {
        const start = self(a), ada = self(b), len = off(start, ada), along = p => ((p.x - start.x) * (ada.x - start.x) + (p.z - start.z) * (ada.z - start.z)) / len;
        await b.page.keyboard.down('Space'); const r = await ram('into the body', a, b, 15); if (r) check('into the body: the car stops, the truck hardly moves', r.after < r.before && r.moved < 2.5, `Musa from ${r.before} to ${r.after} km/h, the truck moved ${r.moved.toFixed(2)} m`); check('into the body: Musa is still behind the truck', along(self(a)) < along(self(b)) - 5, `${(along(self(b)) - along(self(a))).toFixed(1)} m`); agree('into the body', a, b); await picture('2-into-the-body', [a, b], a);
        const n = a.logs.length; await a.page.keyboard.down('w'); const opens = await a.waitFor(/\[Bump\] Ada bars the road/, 25, n); check('whoever stands in the way for three seconds can be driven through', opens, opens); for (let i = 0; i < 160 && along(self(a)) < along(self(b)) + 5; i++) await sleep(120); await a.page.keyboard.up('w'); await a.page.keyboard.down('Space'); await key(a, 's', 1500); await sleep(4000); await b.page.keyboard.up('Space'); check('Musa came through', along(self(a)) > along(self(b)) + 8, `${(along(self(a)) - along(self(b))).toFixed(0)} m ahead of the truck's head`);
        await stop(); const again = awake(a), steer = aim(b, a), k = b.logs.length; await b.waitFor(/sees Musa .* solid=True/, 30, k); const q = await ram('the truck hits the car', b, a, 40, 6000); await steer(); if (q) check('the truck pushes the car away', q.moved > 1, `${q.closing} km/h, the car moved ${q.moved.toFixed(1)} m, the truck went from ${q.before} to ${q.after} km/h`); await again(); for (const p of [a, b]) await p.page.keyboard.down('Space'); await sleep(7000); agree('the truck hits the car', a, b); await picture('3-truck-hits-car', [b, a]);
      }
      await stop(); check('truck: no exception', !a.errors.length && !b.errors.length && ![...a.logs, ...b.logs].some(l => /Exception/.test(l) && !/\[Session\]/.test(l)), [...a.logs, ...b.logs].find(l => /Exception/.test(l)) || a.errors[0] || b.errors[0]);
    }
    for (const p of [t.a, t.b]) if (p) await p.browser.close();
  }
  const track = (p, re, map) => p.logs.map(l => re.exec(l)).filter(Boolean).map(map);

  try {
    if (part !== 'meet') await crashes();
    if (part !== 'crash') {
    console.log('--- two players on one road'); const m = await meet('meet', '&quality=low', { width: 720, height: 405 });
    if (m.ok) {
      const { a, b } = m; for (const p of [a, b]) { const l = p.logs.find(x => x.includes(`[Online] ${other(p.name)} is here`)); check(`${p.name} sees a driver in ${other(p.name)}'s car`, l && /at the wheel/.test(l), l); }
      await b.page.waitForTimeout(4000); await a.shot('1-musa-sees-ada'); await b.shot('2-ada-sees-musa');
      await a.page.mouse.click(360, 200); for (const p of [a, b]) await eyes(p, false); await sleep(12000);      // measured while the cameras are shut: at one picture a second the news waits for the page, not for the network
      const before = track(b, SEES, x => +x[1]).pop(); let over; const drive = new Promise(r => { over = r; }); guard(a, drive); guard(b, drive); await a.page.keyboard.down('w'); const n0 = Date.now(); for (const p of [a, b]) p.net.on = true; await sleep(9000); for (const p of [a, b]) p.net.on = false; const secs = (Date.now() - n0) / 1000; console.log(`  traffic with one car moving: ${[a, b].map(p => `${p.name} up ${(p.net.up / secs).toFixed(0)} B/s, down ${(p.net.down / secs).toFixed(0)} B/s`).join('; ')}`); await a.page.keyboard.up('w'); await a.page.keyboard.down('Space'); for (let i = 0; i < 40; i++) { await b.page.waitForTimeout(1000); const e = track(b, SEES, x => +x[7]).slice(-3), m = track(a, SELF, x => +x[5]).slice(-2); if (e.length === 3 && e.every(v => v < 1) && m.every(v => v < 1)) break; } over(); check('no page stood still while driving', !a.stood && !b.stood); for (const p of [a, b]) await eyes(p, true); await sleep(4000); await b.shot('3-musa-drove-past');
      const self = track(a, SELF, x => ({ t: +x[1], x: +x[2], y: +x[3], z: +x[4], kmh: +x[5] })), seen = track(b, SEES, x => ({ t: +x[1], x: +x[4], y: +x[5], z: +x[6], kmh: +x[7] })).filter(s => s.t >= before);
      const went = Math.hypot(self[self.length - 1].x - self[0].x, self[self.length - 1].z - self[0].z), top = Math.max(...self.map(s => s.kmh)), d = apart(self, seen); let best = 0; for (let lag = 0; lag <= 4000; lag += 100) if (mid(apart(self, seen, lag)) < mid(apart(self, seen, best))) best = lag;
      check('Musa drove', went > 15, `${went.toFixed(0)} m, top ${top.toFixed(0)} km/h`); check('Ada saw the car where Musa was', d.length > 3 && mid(apart(self, seen, best)) < 4 && best <= 1000, `${d.length} moments, ${mid(d).toFixed(1)} m apart at the same instant, ${mid(apart(self, seen, best)).toFixed(1)} m allowing for a delay of ${best} ms`);
      const end = apart(self.slice(-3), seen.slice(-3)); check('standing still, both agree on the place', Math.hypot(self[self.length - 1].x - seen[seen.length - 1].x, self[self.length - 1].z - seen[seen.length - 1].z) < 25, `${end.map(x => x.toFixed(1))}`);
      console.log('--- the host leaves'); const from = b.logs.length; await a.browser.close(); const again = await b.waitFor(/\[Online\] on street/, 200, from); check('Ada finds a street again after the host left', again, again || b.logs.slice(from).filter(l => /\[(Session|Online)\]/.test(l) && !/at=\d/.test(l)).slice(-2).join(' | ')); check("Musa's car is gone for Ada", !SEES.test(b.logs.slice(-3).join('\n')));
      const away = await player('Musa', m.room, '&quality=low', { width: 320, height: 180 }, { vehicle: 'car_sport_01', start: 400, extra: '', route: 'ng-jos-city' }); const jos = await away.waitFor(/\[Online\] on street/, 180); check('Musa drives in Jos now', jos, jos); await b.page.setViewportSize({ width: 960, height: 540 }); await sleep(3000); const n1 = b.logs.length; await b.page.keyboard.press('p', { delay: 1500 });
      const where = await b.waitFor(/\[People\] players drive in.* ng-jos-city=1/, 75, n1); check('Ada, in Kano, sees that somebody drives in Jos', where && / ng-kano-city=\d/.test(where), where || b.logs.slice(n1).filter(l => /\[People\]|list of streets/.test(l)).pop()); await sleep(5000); await b.shot('7-where-players-drive'); await away.browser.close();
      check('no exception', !a.errors.length && !b.errors.length && ![...a.logs, ...b.logs].some(l => /Exception/.test(l) && !/\[Session\]/.test(l)), ([...a.logs, ...b.logs].find(l => /Exception/.test(l)) || a.errors[0] || b.errors[0] || '').slice(0, 300)); await b.browser.close();
      console.log('--- pictures of each other'); const q = await meet('pictures', '&quality=low&netcam=1', { width: 640, height: 360 });       // small while they shake hands: the software renderer needs seconds for a large frame
      if (q.ok) for (const p of [q.a, q.b]) await p.page.setViewportSize({ width: 960, height: 540 });
      if (q.ok) for (const s of [0, 1]) for (const p of [q.a, q.b]) { if (s === 1) for (const o of [q.a, q.b]) await o.page.setViewportSize(o === p ? { width: 640, height: 360 } : { width: 320, height: 180 });       // the inside of a car costs the software renderer several seconds a frame: only the one that takes the picture is large
       const l = await p.waitFor(new RegExp(`\\[Online\\] shot ${s}`), 150); check(`${p.name}: picture ${s}`, l); await p.page.waitForTimeout(4000); if (s === 0) { const o = p === q.a ? q.b : q.a, n = p.logs.length; await o.page.keyboard.press('p', { delay: 1500 }); await o.waitFor(/\[CarScreen\] open people/, 15); for (let i = 0; i < 3 && !p.logs.slice(n).some(x => /\[People\] says: \w+: Hello!/.test(x)); i++) { const c = await o.page.locator('#unity-canvas').boundingBox(); await o.page.mouse.move(c.x + 1349 / 1920 * c.width, c.y + 400 / 1080 * c.height); await sleep(400); await o.page.mouse.down(); await sleep(400); await o.page.mouse.up(); await sleep(1200); } const h = p.logs.slice(n).find(x => /\[People\] says: \w+: Hello!/.test(x)); check(`${p.name} hears what ${o.name} says`, h, h); await p.shot(`6-word-of-${o.name.toLowerCase()}`); await o.page.keyboard.press('p', { delay: 1500 }); } await p.shot(`${s === 0 ? '4-car' : '5-driver'}-of-${other(p.name).toLowerCase()}`).catch(e => check(`${p.name}: picture ${s} taken`, false, String(e).slice(0, 120))); }
    }
    for (const start of [400, 700, 1100]) {      // flat out across the streets and the fields: the ground must come fast enough and nothing may stand still
      const f = await player('Musa', 'ci' + word(), `&quality=low&start=${start}`, { width: 480, height: 270 }); let end; const run = new Promise(r => { end = r; }); const g = guard(f, run); await f.page.mouse.click(240, 135); await f.page.keyboard.down('w'); await new Promise(r => setTimeout(r, 75000)); end(); await g;
      const t = track(f, SELF, x => ({ x: +x[2], z: +x[4], kmh: +x[5] })); let way = 0; for (let i = 1; i < t.length; i++) way += Math.hypot(t[i].x - t[i - 1].x, t[i].z - t[i - 1].z); check(`flat out from ${start}`, !f.stood && way > 100, `${way.toFixed(0)} m, top ${Math.max(0, ...t.map(v => v.kmh)).toFixed(0)} km/h, stood still ${f.stood} times`); await f.browser.close();
    }
    }
    if (part !== 'crash') {      // the car meet: Musa stands in the yard of the city, Ada is asked to come and shown the way
      console.log('--- the car meet'); const room = 'ci' + word(), size = { width: 320, height: 180 }, a = await player('Musa', room, '&quality=low', size, { vehicle: 'car_sport_01', start: 400, extra: '&meet=1&place=depot' }); const here = await a.waitFor(/\[People\] at the car meet, \d+ here/, 90); check('Musa is at the car meet', here, here || a.logs.filter(l => /\[People\]/.test(l)).pop());
      const b = await player('Ada', room, '&quality=low', size, { vehicle: 'suv_sahel_01', start: 400, extra: '&meet=1' }); const ask = await b.waitFor(/\[People\] asks: Car meet in/, 90); check('Ada is asked to come', ask, ask); await b.page.setViewportSize({ width: 960, height: 540 }); await sleep(5000); await b.shot('8-car-meet-question'); const n = b.logs.length; await b.page.keyboard.press('y', { delay: 1500 }); const go = await b.waitFor(/\[People\] goes to the car meet/, 20, n); check('she says yes and gets the way', go, go);
      await sleep(6000); await b.shot('9-the-way-to-the-car-meet'); await b.page.keyboard.press('p', { delay: 1500 }); await sleep(6000); await b.shot('10-car-meet-on-the-page'); await b.page.setViewportSize(size); await a.page.setViewportSize({ width: 960, height: 540 }); await sleep(9000); await a.shot('11-at-the-car-meet'); check('the car meet: no exception', ![...a.logs, ...b.logs].some(l => /Exception/.test(l) && !/\[Session\]/.test(l))); await a.browser.close(); await b.browser.close();
    }
  } catch (e) { check('the test ran to its end', false, String(e).slice(0, 400)); }
  const keep = all.filter(l => /\[(Online|Session|Vehicles|Smoke|Perf|World|Race|Bump|Eyes|Trailer|People|CarScreen|Drive|Help|Breakdown|Trouble|Care|Gate|CarNav)\]|STANDS|said nothing|left the world|HTTP|WEBSOCKET|REQUESTFAILED|PAGEERROR|rror|xception|arning/.test(l)).map(l => l.slice(0, 500)); fs.writeFileSync(`${prefix}-log.txt`, keep.slice(0, 9000).join('\n')); fs.writeFileSync(`${prefix}-report.json`, JSON.stringify(results, null, 1));
  console.log('--- the online service, line by line'); keep.filter(l => !/ at=\d/.test(l)).slice(0, 220).forEach(l => console.log(l.slice(0, 420)));
  for (const b of open) await b.close().catch(() => { }); server.close(); process.exit(results.length && results.every(r => r.ok) ? 0 : 1);
})();
