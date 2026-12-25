// Pictures of the vehicles in the real WebGL build. Usage: node tools/webgl-vehicles.js <build-dir> <out-prefix>      (VEH_ONLY=car_sport_01 limits it)
// For every new vehicle: round the outside in a Kano street by day, the cockpit and cabin views, a drive with the wheel turned (the hands must follow), and the cockpit at night.
// It checks what a program can check (the vehicle file was used, the vehicle stood on the road, drove and steered, nothing threw); whether it LOOKS right is for a person to judge from the pictures.
const http = require('http'), fs = require('fs'), path = require('path');
const dir = path.resolve(process.argv[2] || 'Builds/WebGL'), prefix = process.argv[3] || 'webgl-veh';
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.png': 'image/png', '.jpg': 'image/jpeg', '.ico': 'image/x-icon' };
const ALL = ['car_sport_01', 'truck_light_01', 'bus_city_01', 'suv_sahel_01', 'van_danfo_01', 'car_saloon_01', 'car_hatch_01', 'car_lux_01', 'car_coupe_01', 'suv_family_01', 'van_family_01', 'pickup_01', 'truck_medium_01'], IDS = process.env.VEH_ONLY ? process.env.VEH_ONLY.split(',').filter(v => v !== 'traffic') : ALL;
const REACH = { truck_light_01: 1.65, truck_medium_01: 2.0, bus_city_01: 2.3, suv_sahel_01: 1.12, van_danfo_01: 1.12, van_family_01: 1.1, suv_family_01: 1.05, pickup_01: 1.18, car_lux_01: 1.12 };      // how much further back the outside pictures stand for a long vehicle
const orbit = id => [[32, 9, 6.2], [148, 11, 6.2], [90, 4, 6.6], [-28, 3, 5.0]].map(([y, h, d]) => `${y}:${h}:${(d * (REACH[id] || 1)).toFixed(1)}`).join(',');
const STREET = '&route=ng-kano-city&corridor=fi02_street_1&start=400';
const results = []; const check = (n, ok, d) => { results.push({ n, ok: !!ok, d }); console.log(`  ${ok ? 'PASS' : 'FAIL'}  ${n}${d ? ' (' + d + ')' : ''}`); };
function serve() {
  return new Promise(r => { const s = http.createServer((q, a) => { let p = decodeURIComponent(q.url.split('?')[0]); if (p.endsWith('/')) p += 'index.html'; const f = path.join(dir, p);
    if (!f.startsWith(dir) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { a.writeHead(404); a.end(); return; } a.writeHead(200, { 'Content-Type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(a); }).listen(0, '127.0.0.1', () => r(s)); });
}
(async () => {
  const t00 = Date.now(); const { chromium } = require('playwright'); const server = await serve(), port = server.address().port; const allLogs = [];
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--no-sandbox'] });
  async function open(id, tag, query) {
    const page = await browser.newPage({ viewport: { width: 1280, height: 720 } }); page.setDefaultTimeout(240000); page.setDefaultNavigationTimeout(240000); const logs = [], errors = []; page.on('console', m => { logs.push(m.text()); allLogs.push(`${id}/${tag} ${m.text()}`); }); page.on('pageerror', e => errors.push(String(e)));
    const waitFor = async (re, secs, from = 0) => { for (let i = 0; i < secs * 4; i++) { const l = logs.slice(from).find(x => re.test(x)); if (l) return l; await page.waitForTimeout(250); } return null; };
    await page.goto(`http://127.0.0.1:${port}/index.html?smoke=drive&vehicle=${id}${STREET}${query}`);
    const ok = await waitFor(/\[Smoke\] drive scenario/, 150) && await waitFor(/\[Drive\] ground ready/, 120);
    const view = async (key, name) => { for (let i = 0; i < 4; i++) { const n = logs.length; await page.keyboard.press(key, { delay: 900 }); if (await waitFor(new RegExp('\\[Camera\\] view=' + name), 8, n)) return true; } return false; };
    return { page, logs, errors, waitFor, view, ok, shot: n => page.screenshot({ path: `${prefix}${prefix.endsWith(id) || id === 'car_saloon_01' && n.startsWith('traffic') ? '' : '-' + id}-${n}.png` }) };
  }
  const jobs = [];
  for (const id of IDS) {
    jobs.push(async () => {
      const p = await open(id, 'outside', '&hour=11&quality=medium&hold=1&orbit=' + orbit(id));
      check(`${id}: read from its vehicle file`, p.logs.some(l => l.includes(`[Vehicles] ${id} read from its vehicle file`)) && !p.logs.some(l => /PLACEHOLDER|a vehicle material is missing/.test(l)), (p.logs.find(l => l.includes(`[Vehicles] ${id}`)) || '').slice(0, 200));
      for (let i = 0; i < 4; i++) { const l = await p.waitFor(new RegExp(`\\[Review\\] shot ${i} `), 150); if (!l) { check(`${id}: review shot ${i}`, false); break; } await p.page.waitForTimeout(3000); await p.shot(['front', 'rear', 'side', 'low'][i]); }
      check(`${id}: no exception outside`, !p.errors.length && !p.logs.some(l => /Exception/.test(l)), (p.logs.find(l => /Exception/.test(l)) || p.errors[0] || '').slice(0, 300)); await p.page.close();
    });
    jobs.push(async () => {
      const p = await open(id, 'inside', '&hour=11&quality=medium&hold=1'); await p.waitFor(/smoke hold: vehicle frozen/, 60); await p.page.waitForTimeout(6000); await p.page.mouse.click(640, 200); await p.shot('chase');
      check(`${id}: cockpit view`, await p.view('1', 'Cockpit')); await p.page.waitForTimeout(4000); await p.shot('cockpit');
      check(`${id}: the driver cabin view exists (hands on the wheel)`, await p.view('2', 'DriverCabin')); await p.page.waitForTimeout(4000); await p.shot('cabin'); await p.page.close();
    });
    jobs.push(async () => {
      const p = await open(id, 'drive', '&hour=16.5&quality=low'); await p.page.waitForTimeout(5000); await p.page.mouse.click(640, 200); await p.view('1', 'Cockpit'); await p.page.keyboard.down('w'); await p.page.waitForTimeout(5000); await p.shot('drive-1');
      await p.page.keyboard.down('d'); await p.page.waitForTimeout(1800); await p.shot('drive-turn'); await p.page.keyboard.up('d'); await p.view('3', 'RearChase'); await p.page.waitForTimeout(4000); await p.shot('drive-chase'); await p.page.keyboard.up('w');
      const s = p.logs.map(l => /\[Drive\] t=([\d.]+) pos=\(([-\d.]+),([-\d.]+),([-\d.]+)\) kmh=([-\d.]+) dist=([\d.]+)(?: ground=([-\d.]+))?/.exec(l)).filter(Boolean); const top = Math.max(0, ...s.map(m => Math.abs(+m[5]))), low = Math.min(...s.filter(m => m[7] !== undefined).map(m => m[3] - m[7]));
      s.slice(0, 40).forEach(m => console.log('   ', m[0].slice(0, 150))); check(`${id}: drives`, top > 25, `top ${top.toFixed(0)} km/h`); const h = s.filter(m => m[7] !== undefined).map(m => m[3] - m[7]), rest = h.slice().sort((a, b) => a - b)[Math.floor(h.length / 2)]; check(`${id}: stands on the road, not in it`, rest > -0.2 && low > -0.5, `standing ${rest.toFixed(2)} m, lowest over the bumps ${low.toFixed(2)} m`);      // a jump off the kerb uses the whole spring: one deep moment is not sinking, the middle one is await p.page.close();
    });
    jobs.push(async () => {
      const p = await open(id, 'night', '&hour=21&quality=medium&hold=1'); await p.waitFor(/smoke hold: vehicle frozen/, 60); await p.page.mouse.click(640, 200); await p.page.keyboard.press('l', { delay: 900 }); await p.page.waitForTimeout(3000); await p.shot('night'); await p.view('1', 'Cockpit'); await p.page.waitForTimeout(4000); await p.shot('night-cockpit'); await p.page.close();
    });
  }
  if (!process.env.VEH_ONLY || process.env.VEH_ONLY === 'traffic') jobs.splice(4, 0, async () => {      // the traffic: the camera rides beside one moving vehicle after another
    const p = await open('car_saloon_01', 'traffic', '&hour=16&quality=medium&style=hurried&hold=1&orbit=-32:12:7,30:7:6.5,148:14:8,60:9:7&watch=van_danfo_01,keke_01,okada_01,car_lux_01,truck_medium_01,suv_family_01,bus_city_01,car_hatch_01'); let best = 0;
    for (let i = 0; i < 8; i++) { await p.waitFor(new RegExp('\\[Review\\] shot ' + i + ' '), 90); await p.page.waitForTimeout(6000); await p.shot('traffic-' + i); }
    const lines = p.logs.filter(l => /\[Traffic\]/.test(l)); lines.slice(0, 40).forEach(l => console.log('   ', l.slice(0, 200))); for (const l of lines) { const m = /active=(\d+)/.exec(l); if (m) best = Math.max(best, +m[1]); }
    check('traffic: its models were read', lines.filter(l => /model \w+: triangles/.test(l)).length === 13 && !p.logs.some(l => /no model file/.test(l)), `${lines.filter(l => /model \w+: triangles/.test(l)).length} of 13`); check('traffic: vehicles are on the road', best >= 5, `at most ${best} at once`);
    p.logs.filter(l => /\[TrafficNet\]|\[Parked\]/.test(l)).slice(-6).forEach(l => console.log('   ', l.slice(0, 240))); check('traffic: the city drives in the style asked for', p.logs.some(l => /drivers hurried/.test(l))); check('traffic: empty cars are parked', p.logs.some(l => /\[Parked\]/.test(l)));
    check('traffic: no exception', !p.errors.length && !p.logs.some(l => /Exception/.test(l)), (p.logs.find(l => /Exception/.test(l)) || p.errors[0] || '').slice(0, 300)); await p.page.close();
  });
  let next = 0; await Promise.all([0].map(async () => { while (next < jobs.length) { const j = jobs[next++]; try { await j(); console.log(`  (${Math.round((Date.now() - t00) / 1000)} s)`); } catch (e) { check('a scene ended early', false, String(e).slice(0, 300)); } } }));      // one page at a time: a frame of the software renderer takes a second or more, and a second page doubled it
  fs.writeFileSync(`${prefix}-log.txt`, allLogs.filter(l => /\[(Vehicles|Camera|Light|Render|Review|Smoke|Perf|Drive)\]|rror|xception|arning/.test(l)).map(l => l.slice(0, 400)).slice(0, 1500).join('\n')); fs.writeFileSync(`${prefix}-report.json`, JSON.stringify(results, null, 1));
  await browser.close(); server.close(); process.exit(results.every(r => r.ok) ? 0 : 1);
})();
