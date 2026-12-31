// Pictures of the vehicles in the real WebGL build. Usage: node tools/webgl-vehicles.js <build-dir> <out-prefix>      (VEH_ONLY=car_sport_01 limits it)
// For every new vehicle: round the outside in a Kano street by day, the cockpit and cabin views, a drive with the wheel turned (the hands must follow), and the cockpit at night (the lamps come on by themselves after dark: pressing L would switch them off).
// It checks what a program can check (the vehicle file was used, the vehicle stood on the road, drove and steered, nothing threw); whether it LOOKS right is for a person to judge from the pictures.
const http = require('http'), fs = require('fs'), path = require('path');
const dir = path.resolve(process.argv[2] || 'Builds/WebGL'), prefix = process.argv[3] || 'webgl-veh';
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.png': 'image/png', '.jpg': 'image/jpeg', '.ico': 'image/x-icon' };
const ALL = ['car_sport_01', 'truck_light_01', 'bus_city_01', 'suv_sahel_01', 'van_danfo_01', 'car_saloon_01', 'car_hatch_01', 'car_lux_01', 'car_coupe_01', 'suv_family_01', 'van_family_01', 'pickup_01', 'truck_medium_01'], IDS = process.env.VEH_ONLY ? process.env.VEH_ONLY.split(',').filter(v => !['traffic', 'crash', 'help1', 'help2', 'people', 'react', 'ebike'].includes(v)) : ALL;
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
    return { page, logs, errors, waitFor, view, ok, shot: n => page.screenshot({ path: `${prefix}${prefix.endsWith(id) || id === 'car_saloon_01' && n.startsWith('traffic') ? '' : '-' + id}-${n}.jpg`, type: 'jpeg', quality: 90 }) };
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
      check(`${id}: the driver cabin view exists (hands on the wheel)`, await p.view('2', 'DriverCabin')); await p.page.waitForTimeout(4000); await p.shot('cabin');
      for (const [key, name, file] of [['4', 'FarChase', 'far'], ['5', 'Left', 'left'], ['6', 'Right', 'right'], ['7', 'Overhead', 'top'], ['8', 'FrontBumper', 'bumper']]) { check(`${id}: view ${key} ${name}`, await p.view(key, name)); await p.page.waitForTimeout(4000); await p.shot('view-' + file); }
      await p.page.close();
    });
    for (const [tag, hour] of [['day', 11], ['night', 21]]) jobs.push(async () => {      // the lamps from behind, as the player sees them, and the hand on its way to the gear; time runs slowly so that both can be caught
      const p = await open(id, 'lamps-' + tag, `&hour=${hour}&quality=medium&hold=1&slow=0.12`); await p.waitFor(/smoke hold: vehicle frozen/, 60); await p.page.mouse.click(640, 200); await p.view('3', 'RearChase'); await p.page.waitForTimeout(6000); await p.shot(`lamps-${tag}-off`);
      let n = p.logs.length; await p.page.keyboard.down(' '); check(`${id}: the brake lamps light (${tag})`, await p.waitFor(/brakeLamp=True/, 20, n)); await p.page.waitForTimeout(3500); await p.shot(`lamps-${tag}-brake`); await p.page.keyboard.up(' ');
      n = p.logs.length; await p.page.keyboard.press('q', { delay: 900 }); check(`${id}: the left indicator blinks (${tag})`, await p.waitFor(/indicatorLeft=True/, 40, n)); await p.page.waitForTimeout(900); await p.shot(`lamps-${tag}-left`); await p.page.keyboard.press('q', { delay: 900 });
      await p.page.keyboard.down('s'); await p.page.waitForTimeout(6000); await p.shot(`lamps-${tag}-reverse`); await p.page.keyboard.up('s'); await p.view('1', 'Cockpit'); await p.page.waitForTimeout(6000);
      await p.page.keyboard.down('w'); for (let i = 0; i < 4; i++) { await p.page.waitForTimeout(700); await p.shot(`gear-${tag}-${i}`); } await p.page.keyboard.up('w'); const e = p.logs.find(l => /Exception/.test(l)); check(`${id}: no exception with lamps and gears (${tag})`, !e, (e || '').slice(0, 300)); await p.page.close();
    });
    jobs.push(async () => {
      const p = await open(id, 'drive', '&hour=16.5&quality=low'); await p.page.waitForTimeout(5000); await p.page.mouse.click(640, 200); await p.view('1', 'Cockpit'); await p.page.keyboard.down('w'); await p.page.waitForTimeout(2200); await p.shot('dial-low'); await p.page.waitForTimeout(2800); await p.shot('drive-1');
      await p.page.keyboard.down('d'); await p.page.waitForTimeout(1800); await p.shot('drive-turn'); await p.page.keyboard.up('d'); await p.view('3', 'RearChase'); await p.page.waitForTimeout(4000); await p.shot('drive-chase'); await p.page.keyboard.up('w');
      const s = p.logs.map(l => /\[Drive\] t=([\d.]+) pos=\(([-\d.]+),([-\d.]+),([-\d.]+)\) kmh=([-\d.]+) dist=([\d.]+)(?: ground=([-\d.]+))?/.exec(l)).filter(Boolean); const top = Math.max(0, ...s.map(m => Math.abs(+m[5]))), low = Math.min(...s.filter(m => m[7] !== undefined).map(m => m[3] - m[7]));
      s.slice(0, 40).forEach(m => console.log('   ', m[0].slice(0, 150))); check(`${id}: drives`, top > 25, `top ${top.toFixed(0)} km/h`); const h = s.filter(m => m[7] !== undefined).map(m => m[3] - m[7]), rest = h.slice().sort((a, b) => a - b)[Math.floor(h.length / 2)]; check(`${id}: stands on the road, not in it`, rest > -0.2, `standing ${rest.toFixed(2)} m`); check(`${id}: the ground is there wherever it drives`, low > -0.5, `lowest ${low.toFixed(2)} m below the road's height`);      // a jump off the kerb uses the whole spring; metres below means that it fell where no ground was built yet
      const snd = p.logs.find(l => /\[Sound\] engine/.test(l)); check(`${id}: the engine has its sound`, snd, (snd || '').slice(0, 160)); await p.page.close();
    });
    jobs.push(async () => {
      const p = await open(id, 'night', '&hour=21&quality=medium&hold=1'); await p.waitFor(/smoke hold: vehicle frozen/, 60); await p.page.mouse.click(640, 200); await p.view('1', 'Cockpit'); await p.page.waitForTimeout(4000); await p.shot('night-cockpit'); await p.view('2', 'DriverCabin'); await p.page.waitForTimeout(4000); await p.shot('night-cabin'); await p.page.close();
    });
  }
  if (!process.env.VEH_ONLY || ['crash', 'help1', 'help2'].includes(process.env.VEH_ONLY)) { const part = process.env.VEH_ONLY || 'all';      // a crash and its marks, and the call for help from the offer to the road again (RoadsideHelp)
    if (part === 'all' || part === 'crash') for (const [id, hour] of [['car_saloon_01', 11], ['suv_family_01', 11], ['car_sport_01', 21], ['truck_light_01', 11]]) jobs.push(async () => {
      const p = await open(id, 'crash', `&hour=${hour}&quality=medium&hold=1&trouble=crash&orbit=` + [[38, 8, 5.2], [-30, 6, 4.6], [150, 9, 6.2]].map(([y, h, d]) => `${y}:${h}:${(d * (REACH[id] || 1)).toFixed(1)}`).join(',')); check(`${id}: the crash is made`, await p.waitFor(/test trouble: crash/, 90)); await p.page.waitForTimeout(9000);
      for (let i = 0; i < 3; i++) { const l = await p.waitFor(new RegExp(`\\[Review\\] shot ${i} `), 150); if (!l) { check(`${id}: crash shot ${i}`, false); break; } await p.page.waitForTimeout(3500); await p.shot(`crash-${id}-${i}`); }
      const e = p.logs.find(l => /Exception/.test(l)); check(`${id}: no exception after a crash`, !e, (e || '').slice(0, 300)); await p.page.close();
    });
    for (const [id, how, help, hour] of [['car_saloon_01', 'dead', 'garage', 11], ['suv_sahel_01', 'roll', 'moving', 16.5], ['car_lux_01', 'fuel', 'moving', 20.5], ['truck_medium_01', 'dead', 'garage', 11], ['van_danfo_01', 'stuck', 'moving', 11]].filter((_, i) => part === 'all' || part === 'help' + (i < 2 ? 1 : 2))) jobs.push(async () => {
      const p = await open(id, 'help-' + how, `&hour=${hour}&quality=medium&trouble=${how}&help=${help}`); const name = `help-${how}-${id}`; await p.page.mouse.click(640, 200); await p.waitFor(/test trouble: /, 90); if (how === 'stuck') await p.page.keyboard.down('w');
      const stage = async (s, secs) => { const l = await p.waitFor(new RegExp(`\\[Help\\] stage=${s} `), secs); check(`${id} ${how}: ${s}`, l, (l || '').slice(0, 120)); return l; }; const film = async (tag, n, ms) => { for (let i = 0; i < n; i++) { await p.page.waitForTimeout(ms); await p.shot(`${name}-${tag}${i}`); } };
      if (await stage('Offered', 120)) { await film('offered', 1, 1500); if (how === 'stuck') await p.page.keyboard.up('w'); await stage('Coming', 60); await film('coming', 5, 2500); await stage('Here', 180); await film('here', 1, 1500); await stage('Working', 60); await film('working', 5, 2000); await stage('Done', 120); await film('done', 4, 1500); await stage('None', 90); }
      if (help === 'garage') check(`${id} ${how}: back from the garage, repaired`, await p.waitFor(/\[Help\] garage: damage 100 -> 0/, 60)); const n = p.logs.length; await p.page.keyboard.down('w'); await p.page.waitForTimeout(9000); await film('after', 1, 100); await p.page.keyboard.up('w');
      const top = Math.max(0, ...p.logs.slice(n).map(l => /kmh=([-\d.]+)/.exec(l)).filter(Boolean).map(m => Math.abs(+m[1]))); check(`${id} ${how}: drives again`, top > 8, `top ${top.toFixed(0)} km/h`); check(`${id} ${how}: the recovery truck came`, p.logs.some(l => /\[Help\] called .*truck=ready/.test(l)));
      const e = p.logs.find(l => /Exception/.test(l)); check(`${id} ${how}: no exception`, !e, (e || '').slice(0, 300)); await p.page.close();
    });
  }
  if (!process.env.VEH_ONLY || process.env.VEH_ONLY === 'people') for (const [tag, hour] of [['day', 11], ['night', 20]]) jobs.push(async () => {      // the people of the street, close and in a group, then four of them from the side and behind (PeopleCam)
    const p = await open('car_saloon_01', 'people-' + tag, `&people=1&peoplecam=1&hour=${hour}&quality=medium&hold=1`);
    for (let i = 1; i <= 6; i++) { const l = await p.waitFor(new RegExp(`\\[PeopleCam\\] shot ${i} `), i === 1 ? 240 : 40); if (i <= 4 || l) check(`people ${tag}: shot ${i}`, l, (l || '').slice(0, 160)); if (!l) break; await p.page.waitForTimeout(1500); await p.shot(`people-${tag}-${i}`); }
    const r = p.logs.find(l => /\[Crowd\] real people:/.test(l)); check(`people ${tag}: the real people are drawn, in their own material`, r && /own material=True/.test(r), (r || p.logs.find(l => /real people/.test(l)) || 'no real people line').slice(0, 200));
    p.logs.filter(l => /\[Crowd\] agents/.test(l)).slice(-3).forEach(l => console.log('   ', l.slice(0, 200))); check(`people ${tag}: no exception`, !p.errors.length && !p.logs.some(l => /Exception/.test(l)), (p.logs.find(l => /Exception/.test(l)) || p.errors[0] || '').slice(0, 300)); await p.page.close();
  });
  if (!process.env.VEH_ONLY || process.env.VEH_ONLY === 'street') for (const [what, n] of [['danfo', 6], ['seller', 3], ['tyres', 3]]) jobs.push(async () => {      // a danfo that stops for passengers, a street seller at the car's window, and a tyre mender's stand (StreetCam)
    const p = await open('car_saloon_01', 'street-' + what, `&people=1&street=${what}&style=hurried&hour=11&quality=medium`);
    for (let i = 1; i <= n; i++) { const l = await p.waitFor(new RegExp(`\\[StreetCam\\] shot ${i} `), i === 1 ? 420 : 90); check(`street ${what}: shot ${i}`, l, (l || '').slice(0, 160)); if (!l) break; await p.page.waitForTimeout(1200); await p.shot(`street-${what}-${i}`); }
    p.logs.filter(l => /\[Crowd\] (danfo stop|seller at|street sellers)|\[StreetCam\]|\[Stands\]/.test(l)).slice(-12).forEach(l => console.log('   ', l.slice(0, 200)));
    const e = p.logs.find(l => /Exception/.test(l)) || p.errors[0]; check(`street ${what}: no exception`, !e, (e || '').slice(0, 300)); await p.page.close();
  });
  if (!process.env.VEH_ONLY || process.env.VEH_ONLY === 'street') jobs.push(async () => {      // a car with worn oil, brakes and tyres: the driver is told, the engine sign lights, and it still drives
    const p = await open('car_saloon_01', 'worn', '&hour=11&quality=medium&wear=95,95,95'); await p.page.mouse.click(640, 200); await p.view('1', 'Cockpit'); await p.page.keyboard.down('w'); const l = await p.waitFor(/\[Wear\] due=/, 90); check('worn: the driver is told', l, (l || '').slice(0, 200)); await p.page.waitForTimeout(1500); await p.shot('worn-told'); await p.page.keyboard.up('w');
    const e = p.logs.find(x => /Exception/.test(x)) || p.errors[0]; check('worn: no exception', !e, (e || '').slice(0, 300)); await p.page.close();
  });
  if (!process.env.VEH_ONLY || process.env.VEH_ONLY === 'react') for (const [how, n] of [['run', 8], ['push', 9]]) jobs.push(async () => {      // a car comes at people on the road: they run; and one who steps out too late is pushed aside (ReactCam: the game stands still for every picture)
    const p = await open('car_saloon_01', 'react-' + how, `&people=1&react=${how}&hour=11&quality=medium`); let last = '';
    for (let i = 1; i <= n; i++) { const l = await p.waitFor(new RegExp(`\\[ReactCam\\] shot ${i} `), i === 1 ? 260 : 90); check(`react ${how}: shot ${i}`, l, (l || '').slice(0, 160)); if (!l) break; last = l; await p.page.waitForTimeout(700); await p.shot(`react-${how}-${i}`); }
    const m = /ran=(\d+) pushed=(\d+)/.exec(last) || [0, 0, 0]; if (how === 'run') { check('react run: they ran', +m[1] > 0, last.slice(0, 160)); check('react run: nobody was touched', +m[2] === 0, last.slice(0, 160)); } else check('react push: the one who was touched was pushed aside', +m[2] > 0, last.slice(0, 160));
    const e = p.logs.find(l => /Exception/.test(l)) || p.errors[0]; check(`react ${how}: no exception`, !e, (e || '').slice(0, 300)); await p.page.close();
  });
  if (!process.env.VEH_ONLY || process.env.VEH_ONLY === 'ebike') for (const [tag, hour] of [['day', 11], ['night', 20.5]]) jobs.push(async () => {      // Yola's rule on these streets: only small electric motorcycles; by night also the light of the whole traffic, and what traffic and people cost on the low setting
    const p = await open('car_saloon_01', 'ebike-' + tag, `&hour=${hour}&quality=${tag === 'day' ? 'medium' : 'low'}&ebikes=1&style=hurried&hold=1&orbit=-32:10:5,148:11:5.5&watch=ebike_01,ebike_01${tag === 'night' ? ',car_lux_01,van_danfo_01' : ''}`);
    for (let i = 0; i < (tag === 'day' ? 2 : 4); i++) { await p.waitFor(new RegExp('\\[Review\\] shot ' + i + ' '), 150); const n = p.logs.findIndex(l => l.includes('[Review] shot ' + i + ' ')); const w = await p.waitFor(/\[Review\] watching/, 62, Math.max(0, n)); check(`ebike ${tag}: picture ${i}`, w, (w || '').slice(0, 90)); await p.page.waitForTimeout(5000); await p.shot(`ebike-${tag}-${i}`); }
    p.logs.filter(l => /\[Traffic\] active|\[Crowd\] agents|\[Perf\]/.test(l)).slice(-9).forEach(l => console.log('   ', l.slice(0, 260))); check(`ebike ${tag}: no big motorcycle is watched`, !p.logs.some(l => /watching okada_01/.test(l)));
    if (tag === 'night') check('traffic by night: the lamps burn in one drawing', p.logs.some(l => /glow=([1-9]\d*)/.test(l))); const e = p.logs.find(l => /Exception/.test(l)) || p.errors[0]; check(`ebike ${tag}: no exception`, !e, (e || '').slice(0, 300)); await p.page.close();
  });
  if (!process.env.VEH_ONLY || process.env.VEH_ONLY === 'traffic') jobs.splice(4, 0, async () => {      // the traffic: the camera rides beside one moving vehicle after another
    const p = await open('car_saloon_01', 'traffic', '&hour=16&quality=medium&style=hurried&hold=1&orbit=-32:12:7,30:7:6.5,148:14:8,60:9:7&watch=van_danfo_01,keke_01,okada_01,car_lux_01,truck_medium_01,suv_family_01,bus_city_01,car_hatch_01'); let best = 0;
    for (let i = 0; i < 8; i++) { await p.waitFor(new RegExp('\\[Review\\] shot ' + i + ' '), 150); const n = p.logs.findIndex(l => l.includes('[Review] shot ' + i + ' ')); const w = await p.waitFor(/\[Review\] watching/, 62, Math.max(0, n)); check(`traffic: picture ${i} follows a moving vehicle`, w, (w || '').slice(0, 90)); await p.page.waitForTimeout(5000); await p.shot('traffic-' + i); }
    const lines = p.logs.filter(l => /\[Traffic\]/.test(l)); lines.slice(0, 40).forEach(l => console.log('   ', l.slice(0, 200))); for (const l of lines) { const m = /active=(\d+)/.exec(l); if (m) best = Math.max(best, +m[1]); }
    check('traffic: its models were read', lines.filter(l => /model \w+: triangles/.test(l)).length === 13 && !p.logs.some(l => /no model file/.test(l)), `${lines.filter(l => /model \w+: triangles/.test(l)).length} of 13`); check('traffic: vehicles are on the road', best >= 5, `at most ${best} at once`);
    p.logs.filter(l => /\[TrafficNet\]|\[Parked\]/.test(l)).slice(-6).forEach(l => console.log('   ', l.slice(0, 240))); check('traffic: the city drives in the style asked for', p.logs.some(l => /drivers hurried/.test(l))); check('traffic: empty cars are parked', p.logs.some(l => /\[Parked\]/.test(l)));
    check('traffic: no exception', !p.errors.length && !p.logs.some(l => /Exception/.test(l)), (p.logs.find(l => /Exception/.test(l)) || p.errors[0] || '').slice(0, 300)); await p.page.close();
  });
  let next = 0; await Promise.all([0].map(async () => { while (next < jobs.length) { const j = jobs[next++]; try { await j(); console.log(`  (${Math.round((Date.now() - t00) / 1000)} s)`); } catch (e) { check('a scene ended early', false, String(e).slice(0, 300)); } } }));      // one page at a time: a frame of the software renderer takes a second or more, and a second page doubled it
  fs.writeFileSync(`${prefix}-log.txt`, allLogs.filter(l => /\[(Vehicles|Camera|Light|Render|Review|Smoke|Perf|Drive|Sound|Help|Traffic|TrafficNet|Crowd|ReactCam)\]|rror|xception|arning/.test(l)).map(l => l.slice(0, 400)).slice(0, 6000).join('\n')); fs.writeFileSync(`${prefix}-report.json`, JSON.stringify(results, null, 1));
  await browser.close(); server.close(); process.exit(results.every(r => r.ok) ? 0 : 1);
})();
