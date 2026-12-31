// Pictures of a city from set places in the real WebGL build, to be compared with photographs, plus the loading map and its timing.
// Usage: node tools/webgl-city.js <build-dir> <out-prefix> [quality] [only,ids]        Output: <prefix>-<shot>.png, <prefix>-sheet.png, <prefix>-report.json; the log carries the [Area], [World] and [Instancing] lines.
// The checks are about the running game (the route loaded, the area was prepared, the vehicle stood on real ground, nothing threw). Whether it looks like the city is for a person to judge.
const http = require('http'), fs = require('fs'), path = require('path');
const dir = path.resolve(process.argv[2] || 'Builds/WebGL'), prefix = process.argv[3] || 'webgl-city', quality = process.argv[4] || 'medium', only = (process.argv[5] || '').split(',').filter(Boolean);
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.png': 'image/png' };
const serve = () => new Promise(r => { const s = http.createServer((q, a) => { let p = decodeURIComponent(q.url.split('?')[0]); if (p.endsWith('/')) p += 'index.html'; const f = path.join(dir, p); if (!f.startsWith(dir) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { a.writeHead(404); a.end(); return; } a.writeHead(200, { 'Content-Type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(a); }).listen(0, '127.0.0.1', () => r(s)); });
// start: metres along the main drive (or along `corridor`); cams: x, y, z, yaw (0 = north, 90 = east), pitch (down positive)
const PAGES = [
  { id: 'kanogate', route: 'ng-kano-city', start: 330, hour: '10', bumper: true, cams: [['entrance', -4745, 13.2, -4573, 50, -3], ['above', -4680, 48, -4560, 50, 9]] },
  { id: 'kanofountain', route: 'ng-kano-city', start: 3700, hour: '10', bumper: true, cams: [['fountain', -2016, 13, -2160, 40, -3], ['above', -2090, 60, -2300, 32, 12]] },
  { id: 'kanocrown', route: 'ng-kano-city', corridor: 'radial_045', start: 120, hour: '16', bumper: true, cams: [['crown', 2010, 13, 1742, 223, -8], ['above', 2090, 60, 1850, 220, 12]] },
  { id: 'kanodust', route: 'ng-kano-city', start: 330, hour: '11', weather: 'dust', bumper: true, cams: [['entrance', -4745, 13.2, -4573, 50, -3]] },
  { id: 'lagosrain', start: 7948, hour: '15', weather: 'rain', bumper: true, cams: [['street', -330, 11.8, -1108, 123, -7]] },
  { id: 'bridgehead', start: 140, hour: '9', bumper: true, cams: [['behind', 1313, 19, 5810, 8, 1], ['ahead', 1311, 40, 5850, 190, 8]] },
  { id: 'bridge', start: 4048, hour: '9', bumper: true, cams: [['skyline', -110, 24, 1900, 196, 3], ['landing', -250, 60, 1250, 200, 14]] },
  { id: 'ringroad', start: 6698, hour: '16', bumper: true, cams: [['west', -1650, 70, 60, 110, 14], ['oldtown', -1050, 55, 350, 135, 18]] },
  { id: 'marina', start: 8448, hour: '10', bumper: true, cams: [['shore', -760, 26, -1330, 62, -4], ['aerial', -900, 150, -1450, 55, 20], ['cathedral', -285, 12.5, -1235, 32, -8], ['street', -330, 11.8, -1108, 123, -7]] },
  { id: 'broad', corridor: 'broad_0', start: 1500, hour: '15', bumper: true, cams: [['mosque', -530, 12.5, -205, 302, -10], ['tinubu', -400, 22, -560, 145, 8]] },
  { id: 'tenements', corridor: 'idumagbo_1', start: 700, hour: '11', bumper: true, cams: [['roofs', 40, 42, 190, 200, 16], ['lane', 144, 11.8, 120, 178, -3]] },
  { id: 'link', route: 'ng-lagos-victoria', start: 1620, hour: '9', bumper: true, cams: [['deck', 6920, 20.5, -1008, 266, -14], ['shore', 6420, 30, -1290, 52, -6]] },
  { id: 'victoria', route: 'ng-lagos-victoria', start: 8300, hour: '15', bumper: true, cams: [['aerial', 3330, 95, -2450, 172, 14], ['street', 2300, 12.2, -3184, 95, -5]] },
  { id: 'lekki', route: 'ng-lagos-victoria', corridor: 'lk_ew_b_1', start: 300, hour: '11', bumper: true, cams: [['homes', 7480, 48, -2010, 118, 18]] },
  { id: 'port', route: 'ng-lagos-apapa', corridor: 'quay_n_0', start: 330, hour: '9', bumper: true, cams: [['quay', -1330, 12.4, -1690, 117, -4], ['above', -300, 58, -2690, 310, 12], ['yard', -1545, 15, -2215, 32, -2], ['loading', -1462, 12.5, -2182, 317, -4]] },
  { id: 'boats', route: 'ng-lagos-apapa', start: 11242, hour: '10', bumper: true, cams: [['landing', -1952, 14.5, -1300, 128, -8], ['shore', -1959, 12.9, -1356, 106, -5]] },
  { id: 'eko', route: 'ng-lagos-apapa', start: 1472, hour: '10', bumper: true, cams: [['rail', -1500, 19.9, 592, -48, -3], ['water', -1440, 24, 300, 232, 3]] },
  { id: 'theatre', route: 'ng-lagos-apapa', corridor: 'theatre_0', start: 560, hour: '10', bumper: true, cams: [['station', -2652, 12.6, 1624, 321, -10], ['platform', -2745, 23.5, 1722, 105, 2]] },
  { id: 'badroad', route: 'ng-lagos-apapa', start: 11632, hour: '16', bumper: true, cams: [['holes', -2492, 13, -2594, 252, 10], ['works', -1868, 13.5, -2378, 254, 7]] },
  { id: 'terminal', start: 9088, hour: '9', bumper: true, cams: [['station', -20, 13, -1384, 138, -7], ['harbour', 20, 16, -1562, 215, 2]] },
  { id: 'gate', route: 'ng-abuja-central', corridor: 'south_arm_0', start: 1060, hour: '9', bumper: true, cams: [['gate', -4428, 13, -1850, 244, -7], ['stadium', -3790, 62, -1830, 323, 8]] },
  { id: 'avenue', route: 'ng-abuja-central', start: 5600, hour: '10', bumper: true, cams: [['aerial', -700, 55, 280, 64, 5]] },
  { id: 'nmosque', route: 'ng-abuja-central', start: 6560, hour: '9', bumper: true, cams: [['mosque', -20, 16, 680, 32, -13]] },
  { id: 'assembly', route: 'ng-abuja-central', corridor: 'assembly_way_0', start: 880, hour: '10', bumper: true, cams: [['front', 2070, 12, 1395, 34, 0], ['rock', 1960, 40, 1240, 58, 2]] },
  { id: 'independence', route: 'ng-abuja-central', start: 13320, hour: '15', bumper: true, cams: [['centre', 573, 14, 153, 211, -13], ['tower', 440, 22, 190, 327, -20]] },
  { id: 'abujanight', route: 'ng-abuja-central', start: 5900, hour: 'night', bumper: true, cams: [['aerial', -700, 60, 280, 64, 5]] },
  { id: 'kadbridge', route: 'ng-kaduna-city', start: 9900, hour: '16', bumper: true, cams: [['deck', -1615, 18, -3895, 222, 2], ['river', -1600, 18, -4110, 305, 5], ['bank', -1840, 30, -3945, 338, 14]] },
  { id: 'petrol', route: 'ng-kaduna-city', start: 4400, hour: '16', bumper: true, cams: [['station', 368, 13.6, 1319, 216, -2]] },
  { id: 'phmain', route: 'ng-portharcourt-city', start: 8900, hour: '10', bumper: true, cams: [['street', -1358, 13.2, 4265, 190, -3], ['above', -1375, 50, 4268, 190, 8]] },
  { id: 'lugard', route: 'ng-kaduna-city', start: 5400, hour: '10', bumper: true, cams: [['hall', -46, 13.5, 318, 4, -6], ['garden', -110, 27, 285, 24, 10], ['square', 300, 60, -650, 345, 9]] },
  { id: 'kadmosque', route: 'ng-kaduna-city', start: 2700, hour: '9', bumper: true, cams: [['mosque', 762, 14, 2675, 176, -7]] },
  { id: 'kadmarket', route: 'ng-kaduna-city', corridor: 'mk_a_1', start: 60, hour: '13', bumper: true, cams: [['roofs', -480, 45, -2000, 140, 14]] },
  { id: 'patti', route: 'ng-lokoja-city', start: 4700, hour: '10', bumper: true, cams: [['river', 1050, 26, 2500, 262, -2], ['above', 1000, 95, 1500, 318, 6]] },
  { id: 'rivers', route: 'ng-lokoja-city', start: 15600, hour: '16', bumper: true, cams: [['meet', 480, 60, -6600, 42, 8], ['seam', 900, 130, -5200, 85, 14]] },
  { id: 'loktown', route: 'ng-lokoja-city', corridor: 'arc_0', start: 1470, hour: '9', bumper: true, cams: [['house', -438, 13, 392, 306, -4], ['roofs', -420, 55, 660, 168, 13]] },
  { id: 'ganaja', route: 'ng-lokoja-city', start: 10800, hour: '13', bumper: true, cams: [['creek', -1230, 22, -1660, 232, 8]] },
  { id: 'yolagate', route: 'ng-yola-city', corridor: 'numan_road_0', start: 3430, hour: '9', bumper: true, cams: [['gate', -5580, 13, 2854, 105, -3]] },
  { id: 'benue', route: 'ng-yola-city', start: 3560, hour: '16', bumper: true, cams: [['bridge', 1970, 24, 5025, 325, 4], ['river', 1690, 30, 5480, 150, 7]] },
  { id: 'jimeta', route: 'ng-yola-city', start: 10700, hour: '10', bumper: true, cams: [['town', -1350, 60, 2500, 25, 10]] },
  { id: 'yolamosque', route: 'ng-yola-city', corridor: 'y_ew3_3', start: 520, hour: '9', bumper: true, cams: [['mosque', 4095, 15, -4078, 116, -12], ['palace', 4150, 12.5, -4096, 45, -6], ['roofs', 3900, 55, -4000, 110, 10]] },
  { id: 'mubimarket', route: 'ng-mubi-city', start: 4480, hour: '10', bumper: true, cams: [['cattle', -776, 11.5, -1722, 292, 6], ['street', -698, 13.2, -1668, 356, -3]] },
  { id: 'mubitown', route: 'ng-mubi-city', start: 8640, hour: '16', bumper: true, cams: [['bridge', 1500, 34, 150, 42, 6], ['town', 1382, 13.2, 35, 48, -3]] },
  { id: 'josterminus', route: 'ng-jos-city', start: 8640, hour: '10', bumper: true, cams: [['terminus', 828, 13.2, -1297, 340, -3], ['street', 721, 13.2, -1060, 332, -3]] },
  { id: 'josfarin', route: 'ng-jos-city', corridor: 'west_road_0', start: 7600, hour: '16', bumper: true, cams: [['stadium', -2480, 60, 2880, 75, 14], ['road', -2496, 13.2, 3333, 332, -3]] },
  { id: 'jalbridge', route: 'ng-jalingo-city', start: 5150, hour: '9', bumper: true, cams: [['bridge', -3400, 34, 60, 33, 6]] },
  { id: 'jaltown', route: 'ng-jalingo-city', start: 7500, hour: '16', bumper: true, cams: [['town', -1572, 13.2, 2059, 58, -3], ['street', -1357, 13.2, 2188, 60, -3]] },
  { id: 'phport', route: 'ng-portharcourt-city', start: 16900, hour: '10', bumper: true, cams: [['quay', -1330, 34, -3420, 32, 7], ['landing', -1480, 14, -4350, 20, -4]] },
  { id: 'phtown', route: 'ng-portharcourt-city', start: 13900, hour: '16', bumper: true, cams: [['park', -1300, 40, -520, 40, 9], ['street', -1530, 13.2, -293, 148, -3]] },
  { id: 'ibtower', route: 'ng-ibadan-city', start: 11480, hour: '16', bumper: true, cams: [['tower', -454, 13.2, -638, 42, -10], ['dugbe', -550, 70, -801, 30, 6]] },
  { id: 'ibhall', route: 'ng-ibadan-city', corridor: 'mapo_road_0', start: 1540, hour: '9', bumper: true, cams: [['hall', 861, 14, -1869, 58, 2], ['above', 852, 55, -1983, 25, 10]] },
  { id: 'ibold', route: 'ng-ibadan-city', corridor: 'mapo_road_0', start: 1050, hour: '10', bumper: true, cams: [['street', 839, 13.2, -2303, 3, -3], ['roofs', 836, 70.0, -2303, -32, 12]] },
  { id: 'night', start: 8648, hour: 'night', bumper: true, cams: [['aerial', -700, 90, -1420, 62, 10]] },
];
const results = [], check = (n, ok, d) => { results.push({ name: n, ok: !!ok, detail: d }); console.log(`  ${ok ? 'PASS' : 'FAIL'}  ${n}${d ? ' (' + d + ')' : ''}`); };
(async () => {
  const { chromium } = require('playwright'), { PNG } = require('pngjs'); const server = await serve(), port = server.address().port;
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--no-sandbox'] }); const shots = [], report = { quality, pages: [] };
  for (const pl of PAGES) {
    if (only.length && !only.includes(pl.id)) continue;
    const page = await browser.newPage({ viewport: { width: 1280, height: 720 } }), logs = [], errors = []; page.on('console', m => logs.push(m.text())); page.on('pageerror', e => errors.push(String(e)));
    const wait = async (re, secs, from = 0) => { for (let i = 0; i < secs * 4; i++) { if (logs.slice(from).some(l => re.test(l))) return true; await page.waitForTimeout(250); } return false; };
    const shoot = async name => { const f = `${prefix}-${name}.png`; await page.screenshot({ path: f, timeout: 120000 }); shots.push(f); console.log('  wrote ' + f); };
    console.log(`\n=== ${pl.id} (start ${pl.start} m${pl.corridor ? ' on ' + pl.corridor : ''}, hour ${pl.hour}, ${quality}) ===`);
    await page.goto(`http://127.0.0.1:${port}/index.html?smoke=drive&hold=1&quality=${quality}&route=${pl.route || 'ng-lagos-island'}&start=${pl.start}${pl.corridor ? '&corridor=' + pl.corridor : ''}&area=1&hour=${pl.hour}${pl.weather ? '&weather=' + pl.weather : ''}&cams=${pl.cams.map(c => c.slice(1).join(',')).join('~')}`);
    const up = await wait(/\[Area\] ng-[a-z]+-[a-z]+ is driven in areas/, 150); if (up && pl.id === 'marina') { await page.waitForTimeout(3500); await shoot('loadingmap'); }
    const ready = up && await wait(/\[Area\] loading map \d+ was up/, 240), held = ready && await wait(/\[Drive\] smoke hold: vehicle frozen/, 90);
    check(`${pl.id}: the area was prepared`, ready, (logs.find(l => /\[Area\] prepared/.test(l)) || '').slice(0, 220)); check(`${pl.id}: the vehicle stood on real ground and was held`, held, (logs.filter(l => /\[Drive\] (ground|no ground)/.test(l)).pop() || '').slice(0, 160));
    if (held) {
      await page.mouse.click(640, 360); await page.waitForTimeout(400); await page.keyboard.press('8', { delay: 350 }); await page.waitForTimeout(5000); await shoot(pl.id + '-drive');
      for (let k = 0; k < pl.cams.length; k++) { await page.keyboard.press('n', { delay: 2500 }); if (await wait(new RegExp(`\\[CityCam\\] shot ${k + 1} of`), 90)) { await page.waitForTimeout(600); await shoot(`${pl.id}-${pl.cams[k][0]}`); } }
    }
    const bad = logs.filter(l => /exception|NullReference|IndexOutOfRange|invalid route data|could not build|stage of chunk .* failed/i.test(l) && !/GLib|swiftshader/i.test(l)); check(`${pl.id}: nothing threw`, !bad.length && !errors.length, (bad[0] || errors[0] || '').slice(0, 300));
    for (const l of logs) if (/^\[(Area|World|Hills|Skyline|Water|Instancing|Perf|Route|Render)\]/.test(l)) console.log('    ' + l.slice(0, 260));
    report.pages.push({ id: pl.id, area: logs.filter(l => /^\[Area\]/.test(l)), slow: logs.filter(l => /slow stage/.test(l)) }); await page.close();
  }
  if (shots.length) {
    const cols = 3, tw = 640, th = 360, out = new PNG({ width: cols * tw, height: Math.ceil(shots.length / cols) * th }); out.data.fill(24);
    shots.forEach((f, k) => { const p = PNG.sync.read(fs.readFileSync(f)); for (let y = 0; y < th; y++) for (let x = 0; x < tw; x++) { const s = (Math.floor(y * p.height / th) * p.width + Math.floor(x * p.width / tw)) * 4, d = ((Math.floor(k / cols) * th + y) * out.width + (k % cols) * tw + x) * 4; for (let c = 0; c < 4; c++) out.data[d + c] = p.data[s + c]; } });
    fs.writeFileSync(prefix + '-sheet.png', PNG.sync.write(out));
  }
  report.checks = results; fs.writeFileSync(prefix + '-report.json', JSON.stringify(report, null, 1)); await browser.close(); server.close();
  const failed = results.filter(r => !r.ok); console.log(`\n${results.length - failed.length} of ${results.length} checks passed.`); if (failed.length) { failed.forEach(f => console.log(' - ' + f.name + ' (' + (f.detail || '') + ')')); process.exit(1); }
})();
