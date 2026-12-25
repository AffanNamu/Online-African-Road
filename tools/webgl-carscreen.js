// The car's screen in the real WebGL build (docs/CAR_SCREEN.md). Usage: node tools/webgl-carscreen.js <build-dir> kano|lagos|phone|race|job|friends
// Takes the pictures and checks what a program can check: the way is found, the map lies on the cabin's tablet, a touch on it opens the big screen, its pages open, the car drives along the way, a song of the player's own plays, nothing threw.
// Whether it LOOKS right is for a person to judge from the pictures.
const http = require('http'), fs = require('fs'), path = require('path');
const dir = path.resolve(process.argv[2] || 'Builds/WebGL'), which = process.argv[3] || 'kano';
const ROOM = 'cs' + Date.now().toString(36);      // a street of its own for this run: it never meets a real player
const PAGES = {
  kano: 'vehicle=car_lux_01&route=ng-kano-city&corridor=fi02_street_1&start=400&hour=16.5&goto=hospital:3', lagos: 'vehicle=van_danfo_01&route=ng-lagos-island&start=6700&hour=10&goto=market:4',
  phone: 'vehicle=car_saloon_01&route=ng-kano-city&corridor=fi02_street_1&start=400&hour=11&goto=worship:3', race: 'route=ng-kano-raceway&race=street&vehicle=car_saloon_01&stage=1&hour=16',
  job: 'vehicle=truck_medium_01&route=ng-kano-city&corridor=fi02_street_1&start=400&hour=9&goto=job', friends: `vehicle=suv_family_01&route=ng-kano-city&corridor=fi02_street_1&start=400&hour=17&net=${ROOM}&name=Musa`,
};
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.png': 'image/png', '.jpg': 'image/jpeg', '.ico': 'image/x-icon', '.mp3': 'audio/mpeg' };
const results = []; const check = (n, ok, d) => { results.push({ n, ok: !!ok, d }); console.log(`  ${ok ? 'PASS' : 'FAIL'}  ${n}${d ? ' (' + d + ')' : ''}`); };
const server = http.createServer((q, a) => { let p = decodeURIComponent(q.url.split('?')[0]); if (p.endsWith('/')) p += 'index.html'; const f = path.join(dir, p);
  if (!f.startsWith(dir) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { a.writeHead(404); a.end(); return; } a.writeHead(200, { 'Content-Type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(a); });
/** A quiet tone as a wav file: the "own song" of the test. */
function tone(seconds) { const n = 8000 * seconds, b = Buffer.alloc(44 + n * 2); b.write('RIFF', 0); b.writeUInt32LE(36 + n * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22); b.writeUInt32LE(8000, 24); b.writeUInt32LE(16000, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(n * 2, 40); for (let i = 0; i < n; i++) b.writeInt16LE(Math.round(3000 * Math.sin(i * 440 * 2 * Math.PI / 8000)), 44 + i * 2); return b; }
(async () => {
  await new Promise(r => server.listen(0, '127.0.0.1', r)); const { chromium } = require('playwright'); const phone = which === 'phone', W = phone ? 844 : 1280, H = phone ? 390 : 720;
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--no-sandbox', '--autoplay-policy=user-gesture-required'] });
  const ctx = await browser.newContext(phone ? { viewport: { width: W, height: H }, deviceScaleFactor: 2, isMobile: true, hasTouch: true, userAgent: 'Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Mobile Safari/537.36' } : { viewport: { width: W, height: H } });
  const page = await ctx.newPage(); page.setDefaultTimeout(240000); page.setDefaultNavigationTimeout(240000); const logs = [], errors = [], t0 = Date.now(); page.on('console', m => logs.push(m.text())); page.on('pageerror', e => errors.push(String(e)));
  const waitFor = async (re, secs, from = 0) => { for (let i = 0; i < secs * 4; i++) { const l = logs.slice(from).find(x => re.test(x)); if (l) return l; await page.waitForTimeout(250); } return null; };
  const shot = async n => { await page.screenshot({ path: `screen-${which}-${n}.png` }); console.log(`    ${n} after ${Math.round((Date.now() - t0) / 1000)} s`); }, wait = ms => page.waitForTimeout(ms);
  const view = async (key, name) => { for (let i = 0; i < 4; i++) { const n = logs.length; await page.keyboard.press(key, { delay: 900 }); if (await waitFor(new RegExp('\\[Camera\\] view=' + name), 8, n)) return true; } return false; };
  // a place on the 1920 x 1080 stage of the big screen, and a press there that lasts long enough for the slow software renderer to see it
  const k = Math.min(W / 1920, H / 1080), at = (x, y) => [W / 2 + (x - 960) * k, H / 2 + (y - 540) * k];
  const press = async (x, y) => { if (phone) { const c = await ctx.newCDPSession(page); await c.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x, y }] }); await wait(900); await c.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] }); await c.detach(); } else { await page.mouse.move(x, y); await wait(400); await page.mouse.down(); await wait(900); await page.mouse.up(); } await wait(1500); };
  const tab = async i => { await press(...at(160 + 85, 70 + 122 + i * 148 + 66)); await wait(2500); };
  try {
    await page.goto(`http://127.0.0.1:${server.address().port}/index.html?smoke=drive&quality=medium&${PAGES[which]}`); check('the game started', await waitFor(/\[Smoke\] drive scenario/, 200));
    if (which === 'job') {
      check('a job leads the way', await waitFor(/\[CarNav\] way to .*\(Job\)/, 300)); await wait(5000); await shot('outside'); await view('1', 'Cockpit'); await waitFor(/\[CarScreen\] the map is on the tablet/, 40); await wait(4000); await shot('inside'); await page.keyboard.press('m', { delay: 900 }); await waitFor(/\[CarScreen\] open map/, 20); await wait(3000); await shot('big-map'); await tab(3); await shot('big-car');
    } else if (which === 'friends') {      // a second player on the same street, in a browser of its own
      await waitFor(/\[CarNav\] map complete/, 300); const other = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--no-sandbox'] }), p2 = await other.newPage({ viewport: { width: 640, height: 360 } }); p2.setDefaultNavigationTimeout(240000);
      await p2.goto(`http://127.0.0.1:${server.address().port}/index.html?smoke=drive&quality=low&vehicle=car_sport_01&route=ng-kano-city&corridor=fi02_street_1&start=470&hour=17&net=${ROOM}&name=Ada`); const met = await waitFor(/\[Online\] at=\d+ sees Ada .*drawn=True/, 300); check('the friend is on the same street', met, (met || '').slice(0, 200)); await wait(5000); await shot('outside'); await view('1', 'Cockpit'); await wait(6000); await shot('inside');
      await page.keyboard.press('m', { delay: 900 }); await waitFor(/\[CarScreen\] open map/, 20); await wait(3000); await shot('big-map'); await tab(1); await press(...at(160 + 170 + 40 + 112, 70 + 146 + 5 * 106 + 47)); await shot('big-friends'); let n = logs.length; await press(...at(1696, 70 + 146 + 57)); check('the way leads to the friend', await waitFor(/\[CarNav\] the player goes to Ada/, 15, n)); await wait(5000); await shot('big-way-to-friend'); await other.close();
    } else if (which === 'race') {
      for (const [i, n] of ['grid', 'lights', 'go', 'mid', 'cockpit'].entries()) {
        if (!await waitFor(new RegExp(`\\[Race\\] shot ${n} at`), i === 0 ? 240 : 900)) { check('picture: ' + n, false); break; } await wait(i === 0 ? 12000 : 7000); if (n !== 'grid' && n !== 'lights') await shot(n);
        if (n === 'cockpit') { await page.keyboard.press('m', { delay: 900 }); if (await waitFor(/\[CarScreen\] open map/, 20)) { await wait(4000); await shot('big'); } else check('the big screen opens in a race', false); break; }
        for (let j = 0; j < 12; j++) { const from = logs.length; await page.keyboard.press('n', { delay: 1500 }); if (logs.some(l => l.includes(`[Race] shot ${n} done`)) || await waitFor(new RegExp(`shot ${n} done`), 3, from)) break; }
      }
    } else {
      check('the ground is ready', await waitFor(/\[Drive\] ground ready/, 200)); const whole = await waitFor(/\[CarNav\] map complete/, 200); check('the map is complete', whole, (whole || '').slice(0, 160)); const way = await waitFor(/\[CarNav\] way to .*steps/, 60); check('a way was found', way, (way || '').slice(0, 200)); await wait(5000); if (!phone) await page.mouse.click(640, 250); await shot('outside');
      check('the view from inside', await view('1', 'Cockpit')); const on = await waitFor(/\[CarScreen\] the map is on the tablet/, 40); check('the map lies on the tablet of the cabin', on, (on || '').slice(0, 200)); await wait(4000); await shot('inside');
      if (!phone) {      // the car drives a little: the map must go with it
        await page.keyboard.down('w'); await wait(9000); await shot('driving'); await page.keyboard.up('w'); await page.keyboard.press(' ', { delay: 2500 }); const s = logs.map(l => /\[Drive\] t=.*?dist=([\d.]+)/.exec(l)).filter(Boolean).map(m => +m[1]); check('the car drove', Math.max(0, ...s) > 5, `${Math.max(0, ...s).toFixed(0)} m`);
      }
      // a touch on the tablet itself opens the big screen; where it stands is in the log of the game
      const seen = logs.filter(l => /\[CarScreen\] tablet at/.test(l)).pop(), m = seen && /x=([\d.]+) y=([\d.]+)/.exec(seen); let n = logs.length; if (m) await press(+m[1] * W, +m[2] * H); check('a touch on the tablet opens the big screen', m && await waitFor(/\[CarScreen\] open map/, 15, n), seen); if (!logs.slice(n).some(l => /open map/.test(l))) { await page.keyboard.press('m', { delay: 900 }); await waitFor(/\[CarScreen\] open map/, 20, n); }
      await wait(4000); await shot('big-map'); await press(...at(1710, 70 + 298)); await wait(3000); await shot('big-whole-way'); await tab(1); await shot('big-places'); await tab(3); await shot('big-car'); await tab(2); await shot('big-music');
      const input = await page.$('#aro-own-songs input'); check('the button for own songs carries the device\'s file chooser', input); if (input) { n = logs.length; await input.setInputFiles([{ name: '01 - Ada_Obi - Evening on the Island (Official Audio).wav', mimeType: 'audio/wav', buffer: tone(40) }, { name: 'My second song.wav', mimeType: 'audio/wav', buffer: tone(30) }]); check('own songs are taken', await waitFor(/\[Music\] the player added 2 songs/, 20, n)); await wait(6000); await shot('big-music-playing'); const a = await page.evaluate(() => { const r = document.querySelector('#aro-own-songs').getBoundingClientRect(); return [r.width, r.height]; }); check('the chooser is as large as the button', a[0] > 100 * k && a[1] > 60 * k, a.map(Math.round).join(' x ')); }
      n = logs.length; await press(...at(160 + 85, 70 + 826)); check('Close closes it', await waitFor(/\[CarScreen\] closed/, 15, n)); await wait(3000); await shot('inside-with-music');
    }
  } catch (e) { check('the page held to the end', false, String(e).slice(0, 300)); await shot('broken').catch(() => {}); }
  logs.filter(l => /\[(CarNav|CarScreen|Music)\]/.test(l)).slice(0, 60).forEach(l => console.log('   ', l.slice(0, 240)));
  check('nothing threw', !errors.length && !logs.some(l => /Exception|not found: the car's screen|material is missing/.test(l)), (logs.find(l => /Exception|material is missing/.test(l)) || errors[0] || '').slice(0, 400));
  fs.writeFileSync(`screen-${which}-log.txt`, logs.map(l => l.slice(0, 400)).slice(0, 2500).join('\n')); fs.writeFileSync(`screen-${which}-report.json`, JSON.stringify(results, null, 1)); await browser.close(); server.close(); process.exit(results.every(r => r.ok) ? 0 : 1);
})();
