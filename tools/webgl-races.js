// A race in the real WebGL build. Usage: node tools/webgl-races.js <build-dir> weaker|stronger|kings|trial|menu|shop|photos
// The page drives the race by itself and stands still at the moments worth a picture (RaceReview); this script takes each one, presses N to go on, and then checks what a program can check: that the race ran from the
// grid to the result, that the order is the order of the engines, and that the real car needed the time the race rules promise. Whether it LOOKS right is for a person to judge from the pictures.
const http = require('http'), fs = require('fs'), path = require('path');
const dir = path.resolve(process.argv[2] || 'Builds/WebGL'), which = process.argv[3] || 'weaker';
const RACES = { weaker: 'race=street&vehicle=car_saloon_01&stage=0&hour=16', stronger: 'race=street&vehicle=car_saloon_01&stage=1&hour=16&look=blue,dark,mesh,gold', kings: 'race=kings&vehicle=car_sport_01&stage=0&hour=19.6', trial: 'race=trial&vehicle=car_coupe_01&stage=1&hour=17.5&look=red,,,', menu: 'race=menu&vehicle=car_saloon_01&hour=16', shop: 'race=shop&vehicle=car_hatch_01&hour=16', photos: 'race=photos&vehicle=van_danfo_01&hour=16' };
const PLACE = { weaker: 2, stronger: 1, kings: 1 };       // docs/RACES.md: 200 hp against 230; 240 against 230; 730 against 670
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.png': 'image/png', '.jpg': 'image/jpeg', '.ico': 'image/x-icon' };
const results = []; const check = (n, ok, d) => { results.push({ n, ok: !!ok, d }); console.log(`  ${ok ? 'PASS' : 'FAIL'}  ${n}${d ? ' (' + d + ')' : ''}`); };
const server = http.createServer((q, a) => { let p = decodeURIComponent(q.url.split('?')[0]); if (p.endsWith('/')) p += 'index.html'; const f = path.join(dir, p);
  if (!f.startsWith(dir) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { a.writeHead(404); a.end(); return; } a.writeHead(200, { 'Content-Type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(a); });
(async () => {
  await new Promise(r => server.listen(0, '127.0.0.1', r)); const { chromium } = require('playwright');
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--no-sandbox'] });
  const page = await browser.newPage({ viewport: { width: 1280, height: 720 }, deviceScaleFactor: which === 'photos' ? 1.5 : 1 }); page.setDefaultTimeout(240000); page.setDefaultNavigationTimeout(240000); const logs = [], errors = [], t0 = Date.now(); page.on('console', m => logs.push(m.text())); page.on('pageerror', e => errors.push(String(e)));
  const waitFor = async (re, secs, from = 0) => { for (let i = 0; i < secs * 4; i++) { const l = logs.slice(from).find(x => re.test(x)); if (l) return l; await page.waitForTimeout(250); } return null; };
  const shot = n => page.screenshot({ path: `race-${which}-${n}.png` }), secs = () => Math.round((Date.now() - t0) / 1000) + ' s';
  try {
    await page.goto(`http://127.0.0.1:${server.address().port}/index.html?smoke=drive&route=ng-kano-raceway&quality=medium&${RACES[which]}`); check('the game started', await waitFor(/\[Smoke\] drive scenario/, 200), secs());
    if (which === 'menu') { await waitFor(/\[Drive\] ground ready/, 150); await page.waitForTimeout(45000); await shot('menu'); }
    else if (which === 'photos') {      // every vehicle of the garage in its room, without words: the pictures of the vehicle pages
      await waitFor(/\[Shop\] open page=garage/, 120); await waitFor(/\[Drive\] ground ready/, 150); let from = 0, n = 0, id = 'van_danfo_01';
      while (id) {
        const l = await waitFor(/\[Showroom\] ready vehicle=(\w+)/, 90, from); if (!l) { check('a vehicle came into the room after ' + id, false); break; } id = /vehicle=(\w+)/.exec(l)[1]; await page.waitForTimeout(n ? 7000 : 20000);
        await page.screenshot({ path: `race-photos-${id}.png`, clip: { x: 301.4, y: 93.4, width: 586.6, height: 373.2 } }); n++; from = logs.length; const was = id; id = null;
        for (let k = 0; k < 4 && !id; k++) { await page.keyboard.press('n', { delay: 900 }); const next = await waitFor(/\[Showroom\] ready vehicle=(\w+)/, 20, from); if (next) id = /vehicle=(\w+)/.exec(next)[1]; } if (id === was) break;
      }
      check('every vehicle has its picture', n >= 17, n + ' vehicles');
    }
    else if (which === 'shop') {      // the garage and the coin shop, with real clicks and test coins (positions on the 1920x1080 stage)
      const click = async (x, y, re, what, wait = 25) => { const from = logs.length; for (let k = 0; k < 6; k++) { await page.mouse.move(x / 1.5, y / 1.5); await page.waitForTimeout(400); await page.mouse.down(); await page.waitForTimeout(700); await page.mouse.up(); const l = await waitFor(re, wait, from); if (l) { if (what) check(what, true, l.slice(0, 140)); return l; } } check(what || String(re), false, 'no answer to the click'); return null; };
      const coins = l => +(/coins=(\d+)/.exec(l || '') || [])[1];
      const go = (x, y, re, what, wait) => click(x, y, re, what, wait), settle = async (n, ms = 9000) => { await page.waitForTimeout(ms); await shot(n); };
      check('the garage opened with the starting coins', coins(await waitFor(/\[Shop\] open page=garage/, 120)) === 5000); check('the car is shown in the round', await waitFor(/\[Showroom\] ready vehicle=car_hatch_01 model=production/, 120)); await waitFor(/\[Drive\] ground ready/, 150); await settle('garage', 20000);
      let l = await go(1480, 453, /\[Shop\] ok: Street engine fitted/, 'the starting coins pay for the first engine'); check('and 1,500 coins are gone', coins(l) === 3500, coins(l));
      await go(815, 66, /\[Shop\] page coins/); l = await go(1190, 550, /\[Shop\] ok: 48,000 test coins/, 'a coin pack adds test coins'); check('and nothing else', coins(l) === 51500, coins(l));
      await go(505, 66, /\[Shop\] page cars/); await go(238, 456, /\[Showroom\] ready vehicle=car_saloon_01/, 'another car comes into the room'); l = await go(1614, 956, /\[Shop\] ok: The Zuma Saloon is yours/, 'the car is bought'); check('for its price', coins(l) === 27500, coins(l));
      l = await go(1480, 453, /\[Shop\] ok: Street engine fitted/, 'its engine too'); check('for its price', coins(l) === 25100, coins(l)); await settle('engine-fitted');
      await go(1614, 169, /\[Shop\] part Colour/); await go(1428, 510, /\[Shop\] trying car_saloon_01 blue/, 'a colour is tried on'); await go(1614, 665, /\[Shop\] trying car_saloon_01 blue\/dark/, 'dark windows too'); await settle('colour');
      await go(1782, 169, /\[Shop\] part Wheels/); await go(1733, 389, /\[Shop\] trying car_saloon_01 blue\/dark\/mesh/, 'other wheels'); l = await go(1556, 714, /\[Shop\] trying car_saloon_01 blue\/dark\/mesh\/gold price=2300/, 'and gold ones'); await settle('wheels', 12000);
      l = await go(1614, 956, /\[Shop\] ok: Your new look is on/, 'the look is paid once'); check('for its price', coins(l) === 22800, coins(l)); await go(1446, 169, /\[Shop\] part Engine/); await settle('new-look', 12000);
      await go(1219, 652, /\[Shop\] view inside/); await settle('inside', 12000);
      await go(238, 986, /\[Showroom\] ready vehicle=car_sport_01/, 'the dearest car'); await settle('sport', 12000); await go(1614, 956, /\[Shop\] no: You need 127,200 more coins/, 'it is not sold to an empty purse');
      await go(238, 456, /\[Showroom\] ready vehicle=car_saloon_01/, 'back to the own car'); await go(1790, 836, /\[Shop\] sell car_saloon_01 for 15600/, 'the garage asks before it sells'); await settle('sell'); l = await go(1733, 956, /\[Shop\] ok: Zuma Saloon sold/, 'the car is sold'); check('for its price', coins(l) === 38400, coins(l)); await settle('sold');
      await go(660, 66, /\[Showroom\] ready vehicle=truck_light_01/, 'the free truck'); await settle('truck', 12000); await go(1614, 956, /\[Shop\] test drive truck_light_01/, 'and it can be driven', 60); await settle('truck-drive', 25000);
      logs.filter(l => /\[(Shop|Showroom)\]/.test(l)).slice(0, 80).forEach(l => console.log('   ', l.slice(0, 220)));
    }
    else {
      const grid = await waitFor(/\[Race\] \w+ on kano_raceway/, 60); console.log('   ', grid); const cars = which === 'trial' ? 1 : 4; check(cars + (cars > 1 ? ' cars' : ' car') + ' on the grid', grid && (grid.match(/ hp top /g) || []).length === cars);
      for (const [i, n] of ['grid', 'lights', 'go', 'mid', 'cockpit', 'finish', 'result'].entries()) {
        if (!await waitFor(new RegExp(`\\[Race\\] shot ${n} at`), i === 0 ? 240 : 900)) { check('picture: ' + n, false, 'never came, ' + secs()); await shot(n + '-missing'); break; }
        await page.waitForTimeout(i === 0 ? 12000 : 7000); await shot(n); console.log(`    ${n} taken after ${secs()}`);
        for (let k = 0; k < 12; k++) { const from = logs.length; await page.keyboard.press('n', { delay: 1500 }); if (logs.some(l => l.includes(`[Race] shot ${n} done`)) || await waitFor(new RegExp(`shot ${n} done`), 3, from)) break; }
      }
      const end = logs.find(l => /\[Race\] finish place=/.test(l)) || ''; console.log('   ', end); const m = /finish place=(\d+)/.exec(end); check('the race was run to the end', m); if (cars > 1) check('the place is the one the engines promise', m && +m[1] === PLACE[which], m && `place ${m[1]}, promised ${PLACE[which]}`);
      const hp = [...end.matchAll(/\d:[^:]+:(\d+)hp/g)].map(x => +x[1]); if (cars > 1) check('the order is the order of the engines', hp.length === 4 && hp.every((h, i) => !i || h <= hp[i - 1]), hp.join(' > '));
      const you = +(/YOU:\d+hp:([\d.]+)/.exec(end) || [])[1], model = +(/model finish ([\d.]+)/.exec(logs.find(l => /model finish/.test(l)) || '') || [])[1]; check('the real car is as fast as the race rules say (3%)', you && model && Math.abs(you - model) < model * 0.03, `car ${you} s, rules ${model} s`);
      if (which === 'trial') {      // the time counts: the pay, then the ranking of its class, with a real click
        check('the time is a first best time', await waitFor(/\[Race\] pay 150 record=True/, 20)); const from = logs.length; for (let k = 0; k < 6; k++) { await page.mouse.move(960 / 1.5, 799 / 1.5); await page.waitForTimeout(400); await page.mouse.down(); await page.waitForTimeout(700); await page.mouse.up(); if (await waitFor(/\[Board\] open class=sport/, 15, from)) break; }
        check('the ranking opens at the class of the car', logs.slice(from).some(l => /\[Board\] open class=sport/.test(l))); await page.waitForTimeout(9000); await shot('ranking');
      }
      const lat = logs.map(l => /lat=(-?[\d.]+) lane/.exec(l)).filter(Boolean).map(x => +x[1]); check('the car stayed on the strip', lat.length > 5 && lat.every(x => Math.abs(x) < 9), `furthest from the middle ${Math.max(0, ...lat.map(Math.abs))} m`);
      logs.filter(l => /\[Race\]/.test(l)).slice(0, 120).forEach(l => console.log('   ', l.slice(0, 220)));
    }
  } catch (e) { check('the page held to the end', false, String(e).slice(0, 300)); await shot('broken').catch(() => {}); }
  if (which === 'shop' || which === 'photos') { const rooms = logs.map(l => /inRoom=(\d+)/.exec(l)).filter(Boolean).map(x => +x[1]); check('one vehicle at a time in the room', rooms.length >= 4 && rooms.every(n => n === 1), rooms.join(' ')); }
  const fell = logs.filter(l => /left the world/.test(l)); check('the vehicle stands on the ground', !fell.length, fell.length ? fell.length + ' times: ' + fell[0].slice(0, 160) : '');
  check('nothing threw', !errors.length && !logs.some(l => /Exception/.test(l)), (logs.find(l => /Exception/.test(l)) || errors[0] || '').slice(0, 400));
  fs.writeFileSync(`race-${which}-log.txt`, logs.filter(l => /\[(Race|Shop|Showroom|Vehicles|Camera|Crowd|Perf|Drive|Route|Smoke)\]|rror|xception|arning/.test(l)).map(l => l.slice(0, 500)).slice(0, 2500).join('\n')); fs.writeFileSync(`race-${which}-report.json`, JSON.stringify(results, null, 1));
  await browser.close(); server.close(); process.exit(results.every(r => r.ok) ? 0 : 1);
})();
