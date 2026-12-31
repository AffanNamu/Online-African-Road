// Pictures and checks of the long trucks in the real WebGL build. Usage: SCENE=connect node tools/webgl-longtrucks.js <build-dir> <out-prefix>      (no SCENE: all of them)
// A program can check that a body connects, follows, keeps its pin on the plate, stands up and comes off again; whether it LOOKS right is for a person to judge from the pictures.
const http = require('http'), fs = require('fs'), path = require('path');
const dir = path.resolve(process.argv[2] || 'Builds/WebGL'), prefix = process.argv[3] || 'webgl-long';
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.png': 'image/png', '.jpg': 'image/jpeg', '.ico': 'image/x-icon' };
const STREET = '&route=ng-kano-city&corridor=fi02_street_1&start=400', EXPRESS = '&start=9000';
const results = []; const check = (n, ok, d) => { results.push({ n, ok: !!ok, d }); console.log(`  ${ok ? 'PASS' : 'FAIL'}  ${n}${d ? ' (' + d + ')' : ''}`); };
function serve() {
  return new Promise(r => { const s = http.createServer((q, a) => { let p = decodeURIComponent(q.url.split('?')[0]); if (p.endsWith('/')) p += 'index.html'; const f = path.join(dir, p);
    if (!f.startsWith(dir) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { a.writeHead(404); a.end(); return; } a.writeHead(200, { 'Content-Type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(a); }).listen(0, '127.0.0.1', () => r(s)); });
}
(async () => {
  const t00 = Date.now(); const { chromium } = require('playwright'); const server = await serve(), port = server.address().port; const allLogs = [];
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--no-sandbox'] });
  async function open(id, tag, query, size = { width: 1280, height: 720 }) {
    const page = await browser.newPage({ viewport: size }); page.setDefaultTimeout(240000); page.setDefaultNavigationTimeout(240000); const logs = [], errors = []; page.on('console', m => { logs.push(m.text()); allLogs.push(`${tag} ${m.text()}`); }); page.on('pageerror', e => errors.push(String(e)));
    const waitFor = async (re, secs, from = 0) => { for (let i = 0; i < secs * 4; i++) { const l = logs.slice(from).find(x => re.test(x)); if (l) return l; await page.waitForTimeout(250); } return null; };
    await page.goto(`http://127.0.0.1:${port}/index.html?smoke=drive&vehicle=${id}${query}`);
    const ok = await waitFor(/\[Smoke\] drive scenario/, 150) && await waitFor(/\[Drive\] ground ready/, 120); if (!ok) check(`${tag}: the page starts`, false);
    const view = async (key, name) => { for (let i = 0; i < 4; i++) { const n = logs.length; await page.keyboard.press(key, { delay: 900 }); if (await waitFor(new RegExp('\\[Camera\\] view=' + name), 8, n)) return true; } return false; };
    const done = async () => { const e = logs.find(l => /Exception/.test(l)); check(`${tag}: no exception`, !errors.length && !e, (e || errors[0] || '').slice(0, 300)); await page.close(); };
    return { page, logs, waitFor, view, ok, done, wait: ms => page.waitForTimeout(ms), down: k => page.keyboard.down(k), up: k => page.keyboard.up(k), tap: k => page.keyboard.press(k, { delay: 700 }), shot: n => page.screenshot({ path: `${prefix}-${n}.jpg`, type: 'jpeg', quality: 90 }), last: re => { for (let i = logs.length - 1; i >= 0; i--) { const m = re.exec(logs[i]); if (m) return m; } return null; } };
  }
  const STATE = /\[Trailer\] t=([\d.]+) (\w+) (\w+) kg=(\d+) legs=([\d.]+) bend=([-\d.]+) nod=([-\d.]+) lean=([-\d.]+) gap=([\d.]+) kmh=([\d.]+)/;
  // a held picture puts the head back on its mark in one go, and the body follows in the next second: those lines say nothing about the pin
  const states = p => { let skip = 0; return p.logs.map(l => { if (/smoke hold: vehicle frozen/.test(l)) skip = 2; const m = STATE.exec(l); return m && skip-- > 0 ? null : m; }).filter(Boolean).map(m => ({ t: +m[1], now: m[2], kg: +m[4], legs: +m[5], bend: +m[6], nod: +m[7], lean: +m[8], gap: +m[9], kmh: +m[10] })); };
  const calm = (p, tag) => { const s = states(p).filter(x => x.now === 'Coupled'); check(`${tag}: the pin stays on the plate`, s.length > 2 && Math.max(...s.map(x => x.gap)) < 0.12, s.length ? `at most ${Math.max(...s.map(x => x.gap)).toFixed(3)} m` : 'no lines'); check(`${tag}: it stands up straight`, s.length && Math.max(...s.map(x => Math.abs(x.lean))) < 9 && Math.max(...s.map(x => Math.abs(x.nod))) < 9, s.length ? `leans ${Math.max(...s.map(x => Math.abs(x.lean))).toFixed(1)}, nods ${Math.max(...s.map(x => Math.abs(x.nod))).toFixed(1)}` : ''); };
  // a truck with its body on, held still, from four sides
  const look = (id, trailer, names, where = EXPRESS, hour = 10, orbits = '34:7:20,150:9:20,90:3:21,-22:4:15') => async () => {
    const tag = names; const p = await open(id, tag, `${where}&hour=${hour}&quality=medium&hold=1&trailer=${trailer}&orbit=${orbits}`);
    check(`${tag}: head and body come from their files`, await p.waitFor(new RegExp(`\\[Vehicles\\] ${id} read`), 30) && await p.waitFor(new RegExp(`\\[Vehicles\\] ${trailer.split(':')[0]} read`), 30)); check(`${tag}: coupled`, await p.waitFor(/\[Trailer\] coupled/, 30));
    for (let i = 0; i < orbits.split(',').length; i++) { const l = await p.waitFor(new RegExp(`\\[Review\\] shot ${i} `), 150); if (!l) { check(`${tag}: picture ${i}`, false); break; } await p.wait(3000); await p.shot(`${names}-${['front', 'rear', 'side', 'low', 'more'][i] || i}`); } calm(p, tag); await p.done();
  };
  const placed = async (id, place, tag, orbits, more = '', hour = 10) => {
    const p = await open(id, `start ${tag}`, `&place=${place}&hour=${hour}&quality=medium&hold=1&orbit=${orbits}${more}`); check(`start ${tag}: it stands at the ${place}`, p.logs.some(l => l.includes(`stands at the ${place}`)), (p.logs.find(l => l.includes('[Start]')) || '').slice(0, 160));
    for (let i = 0; i < orbits.split(',').length; i++) { if (!await p.waitFor(new RegExp(`\\[Review\\] shot ${i} `), 150)) { check(`start ${tag}: picture ${i}`, false); break; } await p.wait(3000); await p.shot(`${tag}-${i + 1}`); } await p.done();
  };
  const away = async (id, place, tag, secs) => {      // straight out of the gate, onto the road
    const p = await open(id, `away ${tag}`, `&place=${place}&hour=10&quality=low`); await p.wait(3000); await p.page.mouse.click(640, 200); await p.shot(`${tag}-out-0`); const at = () => { const m = p.last(/\[Drive\].*?pos=\(([-\d.]+), ?([-\d.]+), ?([-\d.]+)\)/); return m ? [+m[1], +m[3]] : null; }; const a = at();
    await p.down('w'); await p.wait(secs * 500); await p.shot(`${tag}-out-1`); await p.wait(secs * 500); await p.shot(`${tag}-out-2`); await p.up('w'); await p.down(' '); await p.wait(3000); await p.up(' '); const b = at(); const d = a && b ? Math.hypot(a[0] - b[0], a[1] - b[1]) : 0; check(`start ${tag}: it drives out`, d > (place === 'depot' ? 25 : 12), `${d.toFixed(0)} m`); await p.done();
  };
  const SCENES = {
    look_480: look('aro_titan_480', 'trailer_box_01:box', '480-container'), look_460: look('aro_titan_460', 'trailer_tank_01:fuel', '460-tank'), look_440: look('aro_titan_440', 'trailer_open_01:sacks', '440-open', STREET), look_board: look('aro_titan_440', 'trailer_flat_01:pipes', '440-pipes', EXPRESS, 16.5),
    look_40: look('aro_titan_40', 'trailer_flat_01:cement', '40-cement', STREET, 9), look_60: look('aro_titan_60', 'trailer_box_01:box', '60-container', EXPRESS, 17),
    inside: async () => {
      const p = await open('aro_titan_480', 'inside', `${STREET}&hour=11&quality=medium&hold=1&trailer=trailer_box_01:box`); await p.waitFor(/smoke hold: vehicle frozen/, 60); await p.wait(6000); await p.page.mouse.click(640, 200); await p.shot('chase');
      for (const [key, name, file] of [['1', 'Cockpit', 'cockpit'], ['2', 'DriverCabin', 'cabin'], ['4', 'FarChase', 'far'], ['5', 'Left', 'left'], ['6', 'Right', 'right'], ['7', 'Overhead', 'top']]) { check(`inside: view ${key} ${name}`, await p.view(key, name)); await p.wait(4500); await p.shot('view-' + file); } await p.done();
    },
    connect: async () => {
      const p = await open('aro_titan_480', 'connect', `${EXPRESS}&hour=10&quality=low&trailer=trailer_box_01:box&gap=8`); await p.wait(5000); await p.page.mouse.click(640, 200); await p.shot('1-waiting');
      await p.down('s'); let mid = false; for (let i = 0; i < 240; i++) { await p.wait(500); const m = p.last(/reversing back=([-\d.]+) side=([-\d.]+) angle=([-\d.]+) ready=(\w+) kmh=([\d.]+)/); if (!m) continue; if (!mid && +m[1] < 3.5) { mid = true; await p.shot('2-reversing'); } if (m[4] === 'True' && +m[1] < 0.35) break; }
      await p.up('s'); const m = p.last(/reversing back=([-\d.]+) side=([-\d.]+) angle=([-\d.]+) ready=(\w+)/); check('connect: reversing brings the pin into the jaw', m && m[4] === 'True', m ? m[0] : 'never near'); await p.wait(2000); await p.shot('3-ready');
      await p.tap('g'); check('connect: G connects', await p.waitFor(/\[Trailer\] coupled/, 40)); await p.wait(1200); await p.shot('4-connecting'); for (let i = 0; i < 60; i++) { await p.wait(500); const s = states(p).pop(); if (s && s.legs >= 1) break; } check('connect: the legs come up', (states(p).pop() || {}).legs >= 1); await p.wait(2500); await p.shot('5-connected');
      await p.down('w'); await p.wait(14000); await p.shot('6-driving-off'); await p.up('w'); check('connect: it drives off with the body', Math.max(0, ...states(p).map(s => s.kmh)) > 8, `top ${Math.max(0, ...states(p).map(s => s.kmh)).toFixed(0)} km/h`);
      await p.down(' '); for (let i = 0; i < 60; i++) { await p.wait(500); if ((states(p).pop() || {}).kmh < 0.3) break; } await p.shot('7-braking'); await p.wait(1500); await p.tap('g'); check('connect: G drops it', await p.waitFor(/\[Trailer\] parked/, 60)); await p.up(' '); await p.wait(1500); await p.shot('8-dropped');
      await p.down('w'); await p.wait(9000); await p.up('w'); await p.shot('9-head-alone'); calm(p, 'connect'); states(p).forEach(s => console.log('   ', JSON.stringify(s))); await p.done();
    },
    drive: async () => {
      const p = await open('aro_titan_460', 'drive', `${EXPRESS}&hour=16.5&quality=low&trailer=trailer_tank_01:fuel`); await p.wait(5000); await p.page.mouse.click(640, 200); await p.down('w'); await p.wait(20000); await p.shot('straight');
      await p.down('d'); await p.wait(2500); await p.shot('turn'); await p.wait(2500); await p.view('7', 'Overhead'); await p.wait(2500); await p.shot('turn-top'); await p.up('d'); await p.down('a'); await p.wait(4000); await p.shot('turn-left-top'); await p.up('a'); await p.view('5', 'Left'); await p.wait(4000); await p.shot('side'); await p.up('w');
      await p.view('3', 'RearChase'); await p.wait(3000); let n = p.logs.length; await p.down(' '); await p.wait(3500); await p.shot('brake-lamps'); await p.wait(9000); await p.up(' '); await p.tap('q'); await p.waitFor(/indicatorLeft=True/, 20, n); await p.shot('indicator'); await p.tap('q'); await p.down('s'); await p.wait(9000); await p.shot('reversing'); await p.up('s');
      const s = states(p); check('drive: it moves under load', Math.max(0, ...s.map(x => x.kmh)) > 15, `top ${Math.max(0, ...s.map(x => x.kmh)).toFixed(0)} km/h with ${s.length ? s[0].kg : 0} kg`); check('drive: the body bends behind the head', Math.max(0, ...s.map(x => Math.abs(x.bend))) > 3, `at most ${Math.max(0, ...s.map(x => Math.abs(x.bend))).toFixed(1)} degrees`); calm(p, 'drive'); s.forEach(x => console.log('   ', JSON.stringify(x))); await p.done();
    },
    look_560: look('aro_titan_560', 'trailer_flat_01:container', '560-container', EXPRESS, 9, '32:6:21,150:9:21,90:3:23,-18:3:13'), look_620: look('aro_titan_620', 'trailer_open_01:sacks', '620-open', STREET, 11, '32:6:21,150:9:21,90:3:23,-18:3:13'),
    alone: async () => {      // the two long noses by themselves, near
      for (const [id, n] of [['aro_titan_560', '560'], ['aro_titan_620', '620']]) { const p = await open(id, 'alone', `${EXPRESS}&hour=${n === '560' ? 8 : 16.5}&quality=high&hold=1&orbit=28:4:11,150:7:12,62:2:9`); for (let i = 0; i < 3; i++) { const l = await p.waitFor(new RegExp(`\\[Review\\] shot ${i} `), 150); if (!l) { check(`alone: ${n} picture ${i}`, false); break; } await p.wait(3000); await p.shot(`${n}-${['front', 'rear', 'near'][i]}`); } await p.done(); }
    },
    inside_long: async () => {
      for (const [id, n] of [['aro_titan_560', '560'], ['aro_titan_620', '620'], ['aro_titan_40', '40']]) { const p = await open(id, 'inside', `${EXPRESS}&hour=11&quality=medium&hold=1`); await p.waitFor(/smoke hold: vehicle frozen/, 60); await p.wait(6000); await p.page.mouse.click(640, 200); await p.shot(`${n}-chase`); for (const [key, name, f] of [['1', 'Cockpit', 'cockpit'], ['2', 'DriverCabin', 'cabin']]) { check(`inside: ${n} ${name}`, await p.view(key, name)); await p.wait(5000); await p.shot(`${n}-${f}`); } await p.done(); }
    },
    crane: async () => {      // a container comes down on the long board, as a crane sets it there
      const p = await open('aro_titan_560', 'crane', `${EXPRESS}&hour=9&quality=medium&trailer=trailer_flat_01&crane=1`); await p.page.mouse.click(640, 200); await p.view('5', 'Left'); await p.wait(3000); await p.shot('1-over'); await p.wait(9000); await p.shot('2-low'); check('crane: the container lands', await p.waitFor(/container set down on trailer_flat_01/, 90)); await p.wait(2500); await p.shot('3-on');
      await p.view('3', 'RearChase'); await p.down('w'); for (let i = 0; i < 60; i++) { await p.wait(2000); if (states(p).some(x => x.kmh > 8.5)) break; } await p.up('w'); await p.shot('4-away');      // by its speed and not by the clock: the slow test computer draws one picture in three seconds const s = states(p); check('crane: it drives off with the weight', s.length && s[s.length - 1].kg > 30000 && Math.max(...s.map(x => x.kmh)) > 8, s.length ? `${s[s.length - 1].kg} kg` : ''); calm(p, 'crane'); await p.done();
    },
    warehouse: async () => {  // the head alone goes to another warehouse and takes a job there
      const p = await open('aro_titan_40', 'warehouse', `${EXPRESS}&hour=10&quality=medium&warehouse=1`); await p.page.mouse.click(640, 200); await p.wait(4000); await p.shot('1-nearby'); await p.down('w'); for (let i = 0; i < 240; i++) { await p.wait(250); const m = p.last(/\[Drive\].*? dist=([\d.]+)/); if (m && +m[1] > 95) break; } await p.up('w'); await p.down(' ');
      const at = await p.waitFor(/\[Warehouse\] at Second depot: 3 jobs/, 40); await p.wait(2500); await p.up(' '); check('warehouse: the list opens there', at, at || ''); await p.shot('2-list'); await p.tap('g'); check('warehouse: G takes the job', await p.waitFor(/\[Warehouse\] took TEST-B ok=True/, 20)); check('warehouse: the job asks for its body', await p.waitFor(/needs trailer_box_01/, 20)); await p.wait(4000); await p.shot('3-taken'); await p.done();
    },
    barrier: async () => {    // the body rubs along the barrier in the middle of the road; it must not climb it
      const p = await open('aro_titan_480', 'barrier', `${EXPRESS}&hour=10&quality=low&trailer=trailer_box_01:box`); await p.wait(4000); await p.page.mouse.click(640, 200); await p.down('w'); await p.wait(9000); await p.down('a'); await p.wait(2200); await p.up('a'); await p.shot('1-touch'); await p.wait(5000); await p.shot('2-along'); await p.view('7', 'Overhead'); await p.wait(3000); await p.shot('3-top'); await p.up('w'); await p.wait(2000);
      const s = states(p); check('barrier: the body stays upright', s.length && Math.max(...s.map(x => Math.abs(x.lean))) < 9 /* one side on the kerb at the barrier's foot, 25 cm high, is 7; on the barrier itself it was over 20 */, s.length ? `leans ${Math.max(...s.map(x => Math.abs(x.lean)))}` : ''); states(p).forEach(x => console.log('   ', JSON.stringify(x))); await p.done();
    },
    yard: async () => {
      const p = await open('aro_titan_440', 'yard', `${EXPRESS}&hour=9&quality=medium&bodies=1`); await p.page.mouse.click(640, 200); for (const b of ['box', 'tank', 'flat', 'open']) check(`yard: the ${b} body waits beside the road`, await p.waitFor(new RegExp(`\\[Trailer\\] trailer_${b}_01 waits`), 60)); await p.wait(5000); await p.shot('street'); await p.view('7', 'Overhead'); await p.wait(4000); await p.shot('top'); await p.done();
    },
    // where a drive begins: a truck in the hall of its depot, a car at its home (NetCore/StartPlaces.cs), first held still for the pictures, then driven out through the gate
    start_truck: async () => { await placed('truck_light_01', 'depot', 'truck', '12:6:32,38:24:58,176:6:11,-24:4:15'); await away('truck_light_01', 'depot', 'truck', 26); },
    start_car: async () => { await placed('car_saloon_01', 'home', 'car', '18:7:13,-32:22:34,160:7:9,60:4:9'); await away('car_saloon_01', 'home', 'car', 14); },
    start_titan: async () => {
      await placed('aro_titan_560', 'depot', 'titan', '14:7:34,-40:26:60,176:7:13,-150:9:24,160:14:40', '&bodies=1'); const p = await open('aro_titan_480', 'titan-bays', `&place=depot&hour=10&quality=medium&bodies=1`); for (const b of ['box', 'tank', 'flat', 'open']) check(`titan: the ${b} body waits in its bay`, await p.waitFor(new RegExp(`\\[Trailer\\] trailer_${b}_01 waits`), 60)); check('titan: the other trucks of the depot stand', await p.waitFor(/\[Yard\] 5 vehicles stand/, 60)); await p.page.mouse.click(640, 200); await p.wait(2500); await p.shot('titan-first'); await p.down('w'); await p.wait(5500); await p.shot('titan-yard-1'); await p.wait(2500); await p.shot('titan-yard-2'); await p.up('w'); await p.down(' '); await p.wait(3500); await p.up(' '); await p.shot('titan-yard-3'); await p.view('5', 'Left'); await p.wait(2500); await p.shot('titan-yard-left'); await p.view('6', 'Right'); await p.wait(2500); await p.shot('titan-yard-right'); await p.view('7', 'Overhead'); await p.wait(4000); await p.shot('titan-bays'); await p.done();
    },
    start_cities: async () => {
      for (const [route, id, place, hour] of [['ng-kano-city', 'car_hatch_01', 'home', 17], ['ng-lagos-victoria', 'car_saloon_01', 'home', 9], ['ng-yola-city', 'truck_medium_01', 'depot', 16], ['ng-lagos-apapa', 'aro_titan_620', 'depot', 19.5]]) await placed(id, place, route.slice(3), place === 'home' ? '20:12:20' : '16:10:40', `&route=${route}`, hour);
    },
    job: async () => {
      const p = await open('aro_titan_460', 'job', `${EXPRESS}&hour=12&quality=medium&cargo=Fuel%20(Diesel)`); await p.page.mouse.click(640, 200); check('job: a fuel job asks for the tank', await p.waitFor(/needs trailer_tank_01 \(fuel\)/, 40)); check('job: the tank waits near the pickup', await p.waitFor(/trailer_tank_01 waits/, 60)); await p.wait(3000); await p.shot('asked'); await p.down('w'); await p.wait(9000); await p.up('w'); await p.down(' '); await p.wait(6000); await p.shot('near'); await p.up(' '); await p.done();
    },
    // contracts between cities (docs/CONTRACTS.md): the list at a depot, the road from city to city with the load on, the hand-over. On a test page the same rules make the offers and nothing is paid.
    contract_take: async () => {
      const p = await open('aro_titan_480', 'contract', `&route=ng-kano-city&place=depot&hour=9&quality=medium&bodies=1&contracts=1`); await p.page.mouse.click(640, 200); check('contract: the depot offers loads for other cities', await p.waitFor(/\[Warehouse\] at the Aro depot in Kano: 3 jobs/, 60)); await p.wait(2500); await p.shot('contract-1-offers');
      await p.tap('g'); check('contract: G takes the marked one', await p.waitFor(/\[Contract\] took /, 40), p.last(/\[Contract\] took .*/)?.[0] || ''); await p.wait(3500); await p.shot('contract-2-taken'); check('contract: its body waits in the bay', await p.waitFor(/\[Trailer\] .* needs /, 20)); await p.view('7', 'Overhead'); await p.wait(3500); await p.shot('contract-3-bay'); await p.done();
    },
    contract_road: async () => {
      const p = await open('aro_titan_480', 'road', `&route=ng-kaduna-city&start=230&facing=back&hour=10&quality=low&area=1&contracts=1&carry=ng-kaduna-city,ng-kano-city&trailer=trailer_box_01:box`); await p.waitFor(/\[Area\] loading map \d+ was up/, 120); check('road: the load is on', await p.waitFor(/\[Contract\] carries /, 20)); await p.wait(2500); await p.page.mouse.click(640, 200); await p.shot('contract-4-to-the-road');
      await p.down('w'); const left = await p.waitFor(/\[Contract\] on the road by /, 240); check('road: it leaves the city with the load', left, left || ''); const n = p.logs.length; await p.up('w'); check('road: it comes into Kano', left && await p.waitFor(/\[Gate\] arrived from/, 240, 0)); check('road: the body came along', await p.waitFor(/trailer_box_01 came along/, 240), p.last(/trailer_box_01 came along.*/)?.[0] || '');
      await p.waitFor(/\[Drive\] ground ready/, 240, n); await p.waitFor(/\[Area\] loading map \d+ was up/, 120, n); await p.wait(4000); await p.shot('contract-5-in-kano'); await p.page.mouse.click(640, 200); await p.down('w'); await p.wait(14000); await p.shot('contract-6-on-to-the-depot'); await p.up('w'); check('road: it drives on with the body', states(p).slice(-3).some(s => s.now === 'Coupled' && s.kmh > 5)); await p.done();
    },
    contract_deliver: async () => {
      const p = await open('aro_titan_480', 'deliver', `&route=ng-kano-city&place=depot&hour=16&quality=medium&contracts=1&carry=ng-kaduna-city,ng-kano-city&trailer=trailer_box_01:box`); const l = await p.waitFor(/\[Contract\] delivered /, 60); check('deliver: handed over in Kano, in time, all of it', l && /cargo 100 %, in time, (\d+) of \1 coins/.test(l), l || ''); await p.wait(1200); await p.shot('contract-7-delivered'); await p.done();
    },
  };
  const want = process.env.SCENE ? process.env.SCENE.split(',') : Object.keys(SCENES); for (const s of want) { try { await SCENES[s](); console.log(`  (${Math.round((Date.now() - t00) / 1000)} s)`); } catch (e) { check(`${s} ended early`, false, String(e).slice(0, 300)); } }
  fs.writeFileSync(`${prefix}-log.txt`, allLogs.filter(l => /\[(Start|Trailer|Contract|Gate|Area|Warehouse|Vehicles|Camera|Light|Review|Smoke|Perf|Drive|Traffic|Hud)\]|rror|xception|arning/.test(l)).map(l => l.slice(0, 400)).slice(0, 2500).join('\n')); fs.writeFileSync(`${prefix}-report.json`, JSON.stringify(results, null, 1));
  await browser.close(); server.close(); process.exit(results.every(r => r.ok) ? 0 : 1);
})();
