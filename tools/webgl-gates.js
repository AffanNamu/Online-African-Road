// Drives out of one map and into the next in the real WebGL build (docs/NATIONAL_ROADS.md): the road sign comes up, the cover stands while the world changes, the vehicle arrives on the other side of the same road and drives on.
// Usage: node tools/webgl-gates.js <build-dir> <out-prefix>        Output: <prefix>-<link>-1-sign.png, -2-way.png, -3-arrived.png, -4-on.png
const http = require('http'), fs = require('fs'), path = require('path');
const dir = path.resolve(process.argv[2] || 'Builds/WebGL'), prefix = process.argv[3] || 'webgl-gates';
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.png': 'image/png' };
const serve = () => new Promise(r => { const s = http.createServer((q, a) => { let p = decodeURIComponent(q.url.split('?')[0]); if (p.endsWith('/')) p += 'index.html'; const f = path.join(dir, p); if (!f.startsWith(dir) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { a.writeHead(404); a.end(); return; } a.writeHead(200, { 'Content-Type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(a); }).listen(0, '127.0.0.1', () => r(s)); });
const TRIPS = [{ id: 'kaduna-kano', from: 'ng-kaduna-city', to: 'ng-kano-city', name: 'Kano' }, { id: 'lokoja-abuja', from: 'ng-lokoja-city', to: 'ng-abuja-central', name: 'Abuja' }];
const failed = [], check = (n, ok, d) => { if (!ok) failed.push(n); console.log(`  ${ok ? 'PASS' : 'FAIL'}  ${n}${d ? ' (' + d + ')' : ''}`); };
(async () => {
  const { chromium } = require('playwright'), server = await serve(), port = server.address().port;
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--no-sandbox'] });
  for (const t of TRIPS) {
    const page = await browser.newPage({ viewport: { width: 1024, height: 576 } }), logs = [], errors = []; page.on('console', m => logs.push(m.text())); page.on('pageerror', e => errors.push(String(e)));
    const wait = async (re, secs, from = 0) => { for (let i = 0; i < secs * 4; i++) { const l = logs.slice(from).find(x => re.test(x)); if (l) return l; await page.waitForTimeout(250); } return null; }, shoot = n => page.screenshot({ path: `${prefix}-${t.id}-${n}.png`, timeout: 120000 });
    console.log(`\n=== ${t.id} ===`); await page.goto(`http://127.0.0.1:${port}/index.html?smoke=drive&quality=low&hour=10&route=${t.from}&start=230&facing=back&area=1`);
    const gates = await wait(/\[Gate\] \d+ roads lead out/, 240), ground = await wait(/\[Drive\] ground ready/, 240); check(`${t.id}: the map knows its roads out`, gates, (gates || '').slice(0, 200)); check(`${t.id}: the vehicle stands`, ground);
    if (gates && ground) {
      await wait(/\[Area\] loading map \d+ was up/, 120); await page.waitForTimeout(2500); await page.mouse.click(512, 288); await page.keyboard.down('w'); await page.waitForTimeout(7000); await shoot('1-sign');
      const left = await wait(new RegExp(`\\[Gate\\] leaving by .* for ${t.to}`), 150); await page.waitForTimeout(300); if (left) await shoot('2-way'); await page.keyboard.up('w'); check(`${t.id}: the vehicle leaves the map at the end of the road`, left);
      const from = left ? logs.indexOf(left) : logs.length, came = left && await wait(/\[Gate\] arrived from/, 240); check(`${t.id}: it comes in on the same road`, came && came.includes(' in ' + t.name), came || '');
      if (came) {
        const again = await wait(/\[Drive\] ground ready/, 240, from); await wait(/\[Area\] loading map \d+ was up/, 120, from); await page.waitForTimeout(5000); await shoot('3-arrived'); check(`${t.id}: it stands on the ground there`, again);
        const mark = logs.length; await page.mouse.click(512, 288); await page.keyboard.down('w'); await page.waitForTimeout(16000); await shoot('4-on'); await page.keyboard.up('w');
        const at = logs.slice(mark).map(l => /\[Drive\] t=[\d.]+ pos=\(([-\d.]+),([-\d.]+),([-\d.]+)\) kmh=([-\d.]+)/.exec(l)).filter(Boolean).map(m => m.slice(1).map(Number)); check(`${t.id}: it drives on`, at.length > 1 && Math.hypot(at[at.length - 1][0] - at[0][0], at[at.length - 1][2] - at[0][2]) > 15, at.length ? at[at.length - 1].join(', ') : 'no samples');
        check(`${t.id}: it does not turn back through the gate`, !logs.slice(mark).some(l => /\[Gate\] leaving/.test(l)));
      }
    }
    const bad = logs.filter(l => /exception|NullReference|IndexOutOfRange|invalid route data/i.test(l) && !/GLib|swiftshader/i.test(l)); check(`${t.id}: nothing threw`, !bad.length && !errors.length, (bad[0] || errors[0] || '').slice(0, 300)); for (const l of logs) if (/^\[(Gate|Area|Route|World)\]/.test(l)) console.log('    ' + l.slice(0, 220)); await page.close();
  }
  await browser.close(); server.close(); if (failed.length) { console.log('\nFAILED: ' + failed.join('; ')); process.exit(1); } console.log('\nAll checks passed.');
})();
