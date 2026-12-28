// What depth the browser is asked for, and whether 24 bits instead of 16 mend the broken stripes. Usage: node depth.js <build> plain|deep
const http = require('http'), fs = require('fs'), path = require('path'); const dir = path.resolve(process.argv[2]), mode = process.argv[3];
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.wasm': 'application/wasm', '.json': 'application/json' };
(async () => {
  const s = http.createServer((q, a) => { let p = decodeURIComponent(q.url.split('?')[0]); const f = path.join(dir, p); if (!fs.existsSync(f) || fs.statSync(f).isDirectory()) { a.writeHead(404); a.end(); return; } a.writeHead(200, { 'Content-Type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(a); }); await new Promise(r => s.listen(0, '127.0.0.1', r));
  const { chromium } = require('playwright'); const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--no-sandbox'] }); const page = await b.newPage({ viewport: { width: 1280, height: 720 } }); page.setDefaultTimeout(240000); page.setDefaultNavigationTimeout(240000); const logs = [];
  page.on('console', m => { const t = m.text(); logs.push(t); if (/\[GL\]|\[Vehicles\] (aro|trailer)|graphicsApi/.test(t)) console.log(t.slice(0, 700)); });
  await page.addInitScript(mode => {
    const seen = {}, D = { 0x81A5: 'D16', 0x81A6: 'D24', 0x8CAC: 'D32F', 0x88F0: 'D24S8', 0x8CAD: 'D32FS8', 0x1902: 'DEPTH', 0x84F9: 'DS' }, P = WebGL2RenderingContext.prototype;
    const wrap = (name, at) => { const o = P[name]; P[name] = function (...a) { const f = a[at]; if (D[f]) { const k = name + ' ' + D[f] + ' ' + a.slice(at + 1, at + 3).join('x'); if (!seen[k]) { seen[k] = 1; console.log('[GL] ' + k + (name === 'texImage2D' ? ' type ' + a[7] : '') + (name.includes('Multi') ? ' samples ' + a[1] : '')); } if (mode === 'deep' && f === 0x81A5) a[at] = 0x81A6; } return o.apply(this, a); }; };
    wrap('renderbufferStorage', 1); wrap('renderbufferStorageMultisample', 2); wrap('texStorage2D', 2); wrap('texImage2D', 2); const g = HTMLCanvasElement.prototype.getContext; HTMLCanvasElement.prototype.getContext = function (t, o) { if (/webgl/.test(t)) console.log('[GL] context ' + t + ' ' + JSON.stringify(o)); return g.call(this, t, o); };
  }, mode);
  for (const [q, n] of [['quality=medium', 'medium'], ['quality=low', 'low'], ['quality=high', 'high']]) { logs.length = 0; await page.goto(`http://127.0.0.1:${s.address().port}/index.html?smoke=drive&vehicle=aro_titan_480&start=9000&hour=10&hold=1&trailer=trailer_box_01:box&orbit=34:7:20,30:6:9&${q}`); for (let i = 0; i < 2; i++) { for (let k = 0; k < 600 && !logs.some(l => l.includes(`[Review] shot ${i} `)); k++) await page.waitForTimeout(250); await page.waitForTimeout(3000); await page.screenshot({ path: `probe-${mode}-${n}-${i}.jpg`, type: 'jpeg', quality: 90 }); } }
  await b.close(); s.close();
})();
