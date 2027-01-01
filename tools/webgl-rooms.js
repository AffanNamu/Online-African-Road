// Players make a room of their own and play in it together: the REAL WebGL build, a REAL throw-away backend (tools/e2e/up.sh) and the real online service, one browser for each player.
// Usage: source /tmp/aro-e2e.env && node tools/webgl-rooms.js [prefix] [job|drive|race|quick|together ...]      Nothing of the live game is touched: the database is made for this run, and the sessions are private.
// Everything a player does is clicked; what comes of it is read from the database and from what each player's own game says it sees. Whether it LOOKS right is for a person to judge from the pictures.
const fs = require('fs'), { execFileSync } = require('child_process'); const { chromium } = require('playwright');
const BASE = process.env.E2E_URL, ANON = process.env.E2E_ANON_KEY, DB_URL = process.env.E2E_DB_URL; if (!BASE || !ANON || !DB_URL) { console.error('source /tmp/aro-e2e.env first (tools/e2e/up.sh)'); process.exit(2); }
const prefix = process.argv[2] || 'webgl-rooms', which = process.argv.slice(3); const results = [], all = [], t0 = Date.now(), open = [];
const say = l => all.push(`${((Date.now() - t0) / 1000).toFixed(0)}s ${l}`), sleep = ms => new Promise(r => setTimeout(r, ms));
const check = (n, ok, d) => { results.push({ n, ok: !!ok, d: d && String(d).slice(0, 400) }); console.log(`  ${((Date.now() - t0) / 1000).toFixed(0)}s ${ok ? 'PASS' : 'FAIL'}  ${n}${d ? ' (' + String(d).slice(0, 220) + ')' : ''}`); return !!ok; };
const db = q => execFileSync('psql', [DB_URL, '-X', '-q', '-At', '-v', 'ON_ERROR_STOP=1', '-c', q], { encoding: 'utf8' }).trim();
const until = async (f, secs) => { for (let i = 0; i < secs * 2; i++) { const v = await f(); if (v) return v; await sleep(500); } return null; };

async function signup(name) {
  const email = name.toLowerCase() + '@e2e.test', password = 'pw-' + name + '-123'; const r = await fetch(BASE + '/auth/v1/signup', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ email, password, data: { display_name: name } }) });
  const j = await r.json(); if (r.status !== 200) throw new Error('signup ' + name + ': ' + JSON.stringify(j)); db(`update profiles set onboarded_at = now() where id = '${j.user.id}'`); return { name, email, password, id: j.user.id };
}
async function player(name, known) {
  const u = known || await signup(name), browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--no-sandbox'] }); open.push(browser);
  const page = await browser.newPage({ viewport: { width: 1024, height: 576 } }); page.setDefaultTimeout(120000); const logs = [], stamps = [], errors = [];
  page.on('console', m => { logs.push(m.text()); stamps.push(Date.now()); say(`${name} ${m.text()}`); }); page.on('pageerror', e => { errors.push(String(e)); say(`${name} PAGEERROR ${e}`); });
  page.on('response', async r => { const k = r.url(); if (k.includes('127.0.0.1') && r.status() < 400 || k.endsWith('.data') || k.endsWith('.wasm')) return; let b = ''; if (r.status() >= 400) try { b = (await r.text()).slice(0, 200); } catch (e) { } say(`${name} HTTP ${r.status()} ${r.request().method()} ${k.split('?')[0]} ${b}`); });
  const p = { ...u, page, browser, logs, stamps, errors };
  p.wait = async (re, secs = 60, from = 0) => until(() => logs.slice(from).find(l => re.test(l)), secs);
  p.targets = () => { const l = [...logs].reverse().find(x => x.startsWith('[WorldMap] targets')) || ''; return Object.fromEntries([...l.matchAll(/TARGET (\S+) x=([\d.]+) y=([\d.]+)/g)].map(m => [m[1], { x: +m[2], y: +m[3] }])); };
  p.quiet = async () => { const end = Date.now() + 9000; while (Date.now() < end) { let last = 0; for (let i = logs.length - 1; i >= 0 && i > logs.length - 600; i--) if (/^\[UIDiag\] rebuild |^\[WorldMap\] targets/.test(logs[i])) { last = stamps[i]; break; } if (!last || Date.now() - last > 2000) return; await sleep(150); } };
  /** Clicks a button when the game says where it is, and again while `re` does not turn up in the log. */
  p.click = async (btn, re, secs = 25, tries = 3) => {
    for (let k = 0; k < tries; k++) {
      const t = await until(() => p.targets()[btn], 30); if (!t) { say(`${name} NO TARGET ${btn}: ${Object.keys(p.targets()).join(' ').slice(0, 700)}`); continue; } await p.quiet(); const at = p.targets()[btn] || t, from = logs.length;
      const b = await page.locator('#unity-canvas').boundingBox(); await page.mouse.move(b.x + at.x * b.width, b.y + at.y * b.height); await sleep(250); await page.mouse.down(); await sleep(150); await page.mouse.up(); say(`${name} CLICK ${btn}`); if (!re) return true;
      const hit = await p.wait(re, secs, from); if (hit) return hit;
    }
    return null;
  };
  p.shot = n => page.screenshot({ path: `${prefix}-${n}.png`, timeout: 90000 }).catch(e => check(`${name}: picture ${n}`, false, String(e).slice(0, 120)));
  await page.goto(`${BASE}/index.html?backend=${encodeURIComponent(BASE)}&anon=${encodeURIComponent(ANON)}&autologin=${encodeURIComponent(u.email + '|' + u.password)}&quality=low&hour=11&raceauto=1`);
  check(`${name} is in the menu`, await p.wait(new RegExp(`\\[Dashboard\\] built for ${name}`), 180)); return p;
}
const seen = (p, other) => p.wait(new RegExp(`\\[Online\\] at=\\d+ sees ${other} in \\w+ .* drawn=True`), 150, p.mark || 0);

/** The leader makes a room and says what it does; the friend finds it, joins and is ready; the leader starts; both are on the road together. */
async function room(label, leaderName, friendName, plan, place) {
  console.log(`--- ${label}`); const [a, b] = await Promise.all([player(leaderName), player(friendName)]); const convoy = `(select id from convoys where leader_id = '${a.id}' and disbanded_at is null)`;
  await a.click('Nav_Multiplayer', /\[Multiplayer\] convoys state=/, 60); await a.click('Btn_CreateConvoy2', null); await a.click('Btn_CreateConfirm', /\[Multiplayer\] created .* ok=True/); check('the leader made a room', db(`select count(*) from convoys where leader_id = '${a.id}' and disbanded_at is null`) === '1');
  await a.click('Btn_LobbyRoute', null); await sleep(2500); await a.shot(`${label}-1-plan`); await plan(a); await sleep(2500);
  await b.click('Nav_Multiplayer', /\[Multiplayer\] convoys state=ready/, 60); await b.shot(`${label}-2-friend-finds-the-room`); check('the friend joins', await b.click(`Btn_JoinConvoy_${leaderName}sConvoy`, /\[Multiplayer\] join convoy=.* ok=True/));
  check('the friend is ready', await b.click('Btn_LobbyReady', /\[Multiplayer\] ready=True ok=True/)); await sleep(5000); await Promise.all([a.shot(`${label}-3-room-leader`), b.shot(`${label}-3-room-friend`)]);
  for (const p of [a, b]) p.mark = p.logs.length;
  check('the leader starts', await a.click('Btn_LobbyStart', /\[Room\] on the road/, place ? 240 : 90, 2), a.logs.filter(l => /\[Session\]|\[Room\]/.test(l)).slice(-2).join(' | ')); check('the server says the room is on the road, with a live session', db(`select phase || '/' || (session_code is not null)::text from convoys where id = ${convoy}`) === 'driving/true');
  check('the friend comes onto the road', await b.click('Btn_LobbyJoinRoad', /\[Room\] on the road/, place ? 240 : 90, 2), b.logs.filter(l => /\[Session\]|\[Room\]/.test(l)).slice(-2).join(' | '));
  if (place) for (const p of [a, b]) check(`${p.name} is in ${place}`, p.logs.some(l => l.includes(`[Route] the player chose`) && l.includes(place)));
  for (const p of [a, b]) await p.page.setViewportSize({ width: 720, height: 405 });
  const [sa, sb] = await Promise.all([seen(a, friendName), seen(b, leaderName)]); check(`${leaderName} sees ${friendName}`, sa, sa); check(`${friendName} sees ${leaderName}`, sb, sb); return { a, b, convoy };
}
/** "RACE REAL PLAYERS", pressed in the race menu on the race ground, as a player does. Returns what the game says came of it. */
async function quick(p) {
  check(`${p.name} opens Races`, await p.click('Nav_Races', /\[Drive\] ground ready/, 240, 2)); await sleep(9000); await p.shot(`quick-${p.name.toLowerCase()}-1-menu`); const from = p.logs.length;
  for (let k = 0; k < 6; k++) {      // the button's place on the 1920x1080 stage; the race menu does not write its buttons to the log
    const b = await p.page.locator('#unity-canvas').boundingBox(); await p.page.mouse.move(b.x + 0.615 * b.width, b.y + 0.1417 * b.height); await sleep(400); await p.page.mouse.down(); await sleep(500); await p.page.mouse.up(); say(`${p.name} CLICK race real players`);
    if (await p.wait(/\[Multiplayer\] convoys state=/, 20, from)) break;
  }
  return p.wait(/\[QuickRace\] (joined|opened ok=\w+)/, 60, from);
}
async function drive(p, other, secs) {      // the leader drives off; the friend watches
  await p.page.mouse.click(360, 200); await p.page.keyboard.down('w'); await sleep(secs * 1000); await p.page.keyboard.up('w'); const re = new RegExp(`sees ${p.name} in \\w+ pos=\\((-?[\\d.]+),(-?[\\d.]+),(-?[\\d.]+)\\)`);
  const track = other.logs.slice(other.mark).map(l => re.exec(l)).filter(Boolean).map(m => [+m[1], +m[3]]); const far = track.length ? Math.hypot(track[track.length - 1][0] - track[0][0], track[track.length - 1][1] - track[0][1]) : 0; check(`${other.name} saw ${p.name} drive`, far > 10, `${far.toFixed(0)} m`);
}
// ---- talking, meeting and making friends on the road (the People page of the car's screen, RoadPeople)
/** Presses a place of the 1920 x 1080 stage. A slow page misses a short press, so it is held a little, and pressed again while `re` does not turn up in the log. */
async function press(p, x, y, re, secs = 12, tries = 3) {
  for (let i = 0; i < tries; i++) { const n = p.logs.length, b = await p.page.locator('#unity-canvas').boundingBox(); await p.page.mouse.move(b.x + x / 1920 * b.width, b.y + y / 1080 * b.height); await sleep(400); await p.page.mouse.down(); await sleep(1500); await p.page.mouse.up(); if (!re) return true; const l = await p.wait(re, secs, n); if (l) return l; } return null;
}
const PAGE = [330, 70], CARD_YES = [1148, 292], WORD1 = [PAGE[0] + 1019, PAGE[1] + 330], MEET = [PAGE[0] + 1145, PAGE[1] + 190], FRIEND1 = [PAGE[0] + 617, PAGE[1] + 198], SHUT = [245, 896];
const people = async p => { for (let i = 0; i < 3; i++) { const n = p.logs.length; await p.page.keyboard.press('p', { delay: 1200 }); if (await p.wait(/\[CarScreen\] open people/, 10, n)) return true; } return false; };
async function social(a, b, label) {
  console.log(`--- ${label}: talking, meeting, friends`); await a.page.keyboard.down('Space'); await sleep(7000); await a.page.keyboard.up('Space'); for (const p of [a, b]) await p.page.setViewportSize({ width: 1024, height: 576 }); check('the People page opens', await people(a)); await sleep(4000); await a.shot(`${label}-6-people-page`);
  let n = b.logs.length; check(`${a.name} says hello`, await press(a, ...WORD1, /\[People\] says: You: Hello!/)); const heard = await b.wait(new RegExp(`\\[People\\] says: ${a.name}: Hello!`), 15, n); check(`${b.name} hears it`, heard, heard); await b.shot(`${label}-7-the-word-over-the-car`);
  n = b.logs.length; const asked = await press(a, ...FRIEND1, new RegExp(`\\[People\\] says: You ask ${b.name} to be friends`)); check(`${a.name} asks ${b.name} to be friends`, asked, asked); const card = await b.wait(new RegExp(`\\[People\\] asks: ${a.name} wants to be your friend`), 15, n); check(`${b.name} is asked`, card, card); await sleep(1500); await b.shot(`${label}-8-friend-question`);
  check('before the yes the server knows nothing', db(`select count(*) from friendships where '${a.id}' in (requester_id, addressee_id) and '${b.id}' in (requester_id, addressee_id)`) === '0'); const m = a.logs.length; check(`${b.name} says yes`, await press(b, ...CARD_YES, /\[People\] card: Yes/));
  const both = [await a.wait(new RegExp(`You and ${b.name} are friends now`), 30, m), await b.wait(new RegExp(`You and ${a.name} are friends now`), 30, n)]; check('both hear that they are friends', both[0] && both[1], both.join(' | ')); check('and on the server they are', await until(() => db(`select count(*) from friendships where status = 'accepted' and '${a.id}' in (requester_id, addressee_id) and '${b.id}' in (requester_id, addressee_id)`) === '1', 15));
  await sleep(2500); await a.shot(`${label}-9-friends-now`);
  n = b.logs.length; const meet = await press(a, ...MEET, /\[People\] meeting by/); check(`${a.name} asks everybody to come`, meet, meet); const place = await b.wait(new RegExp(`\\[People\\] meeting by ${a.name} at .*`), 15, n); check(`${b.name} has the same place`, place && meet && /\((-?\d+,-?\d+)\)/.exec(place)[1] === /\((-?\d+,-?\d+)\)/.exec(meet)[1], place);
  const q = await b.wait(new RegExp(`\\[People\\] asks: ${a.name} wants to meet you`), 5, n); check(`${b.name} is asked to come`, q, q || b.logs.slice(n).find(l => /\[People\]/.test(l))); await sleep(1500); await b.shot(`${label}-10-meeting-question`); if (q) { const go = await press(b, ...CARD_YES, /\[CarNav\] the player goes to/); check(`${b.name} goes there, and the car's map knows the way`, go, go); }
  await press(a, ...SHUT, /\[CarScreen\] closed/); await sleep(3000); await b.shot(`${label}-11-on-the-way`); await people(b); await sleep(3000); await b.shot(`${label}-12-meeting-card`); await press(b, ...SHUT, /\[CarScreen\] closed/);
  // the friend drives there: the same street, straight on; with the cameras shut, so that the game runs at full speed
  for (const p of [a, b]) await p.page.setViewportSize({ width: 720, height: 405 }); const pos = l => { const x = /pos=\((-?[\d.]+),(-?[\d.]+),(-?[\d.]+)\)/.exec(l || ''); return x && [+x[1], +x[3]]; }, last = (p, re) => pos([...p.logs].reverse().find(l => re.test(l))), gap = () => { const s = last(b, /\[Online\] at=\d+ self/), o = last(b, new RegExp(`sees ${a.name} in`)); return s && o ? Math.hypot(s[0] - o[0], s[1] - o[1]) : 1e9; };
  await b.page.keyboard.press('F9', { delay: 1500 }); const g0 = gap(); n = b.logs.length; await b.page.keyboard.down('w'); let near = null; for (let i = 0; i < 120 && !(near = b.logs.slice(n).find(l => /You are at the meeting place/.test(l))); i++) await sleep(250); await b.page.keyboard.up('w'); await b.page.keyboard.down('Space'); await sleep(4000);
  check(`${b.name} arrives at the meeting place`, near, `from ${g0.toFixed(0)} m away to ${gap().toFixed(0)} m`); const all = [await a.wait(/\[People\] there=2 of 2/, 10), await b.wait(/\[People\] there=2 of 2/, 10)]; check('both games count both of them there', all[0] && all[1], all.join(' | ')); await b.page.keyboard.press('F9', { delay: 1500 }); await sleep(6000); await Promise.all([a.shot(`${label}-13-together-${a.name.toLowerCase()}`), b.shot(`${label}-13-together-${b.name.toLowerCase()}`)]); await b.page.keyboard.up('Space');
}
/** The leader drives out of the city: the convoy goes on together in the next one. */
async function journey(a, b) {
  console.log('--- the convoy goes on to the next city'); for (const p of [a, b]) { await p.page.setViewportSize({ width: 1024, height: 576 }); p.mark = p.logs.length; } await a.page.keyboard.press('F10', { delay: 1500 });
  const lead = await a.wait(/\[Journey\] the leader goes on to (\S+)/, 20, a.mark); check('the leader drives out of Kano', lead, lead || a.logs.slice(a.mark).filter(l => /\[Gate\]/.test(l)).pop()); if (!lead) return; const to = /goes on to (\S+)/.exec(lead)[1];
  const card = await b.wait(/\[People\] asks: The convoy drives on to/, 30, b.mark); check('the friend hears where the convoy goes', card, card); await sleep(1200); await b.shot('drive-20-the-convoy-goes-on'); const along = await b.wait(/\[Journey\] coming along to/, 40, b.mark); check('and comes along', along, along);
  await sleep(4000); await b.shot('drive-21-travelling'); const there = await Promise.all([a, b].map(p => p.wait(/\[Journey\] together again/, 240, p.mark))); check('both go on together in the next city', there[0] && there[1], there.join(' | ') + ' ' + [a, b].map(p => p.logs.slice(p.mark).filter(l => /\[Journey\]/.test(l)).pop()).join(' | '));
  const road = await Promise.all([a, b].map(p => p.wait(/\[Gate\] arrived from/, 120, p.mark))); check('both came in by the road', road[0] && road[1], road.join(' | ')); check('the server has the convoy there, on the road', db(`select place || ' ' || phase from convoys where leader_id = '${a.id}' and disbanded_at is null`) === `${to} driving`, db(`select place || ' ' || phase from convoys where leader_id = '${a.id}'`));
  const s = await Promise.all([seen(a, b.name), seen(b, a.name)]); check('they see each other there', s[0] && s[1], s.join(' | ')); await Promise.all([a, b].map(p => p.wait(/\[Area\] loading map \d+ was up for/, 150, p.mark))); await sleep(9000); await Promise.all([a.shot('drive-22-in-the-next-city-leader'), b.shot('drive-22-in-the-next-city-friend')]);
}
/** A friend who drives alone is invited to the convoy: the question comes while they drive. */
async function invited(leader, name) {
  console.log('--- an invitation while driving'); const p = await player(name); await p.click('Btn_RoutesMap', /\[WorldMap\] opened/, 40); const far = await p.click('City_abuja', /\[WorldMap\] selected city=abuja/, 30, 2); if (!far) await p.click('City_kano', /\[WorldMap\] selected city=kano/, 30); await p.click(far ? 'Btn_Drive_ng_abuja_central' : 'Btn_Drive_ng_kano_city', null); const on = await p.wait(/\[Drive\] ground ready/, 240); check(`${name} drives alone`, on, on); if (!on) return; await sleep(5000);
  db(`insert into friendships(requester_id, addressee_id, status, responded_at) values ('${leader.id}', '${p.id}', 'accepted', now())`); db(`begin; select set_config('request.jwt.claim.sub', '${leader.id}', true); select invite_friend_to_convoy('${p.id}'); commit`); const l = await p.wait(new RegExp(`\\[People\\] asks: ${leader.name} invites you to a convoy`), 80); check(`${name} sees the invitation while driving`, l, l); await sleep(1500); await p.shot('drive-14-invited-while-driving');
  await leader.page.setViewportSize({ width: 1024, height: 576 }); const f0 = leader.logs.length; await people(leader); await press(leader, PAGE[0] + 780, PAGE[1] + 75, null); const f = await leader.wait(new RegExp(`\\[People\\] friends online=\\d+ .*${name}: Driving in \\w+`), 45, f0) || leader.logs.find(x => new RegExp(`friends online=\\d+ .*${name}: Driving in`).test(x)); check(`${leader.name} sees where ${name} drives`, f, f || leader.logs.filter(x => /friends online/.test(x)).pop()); await sleep(4000); await leader.shot('drive-16-friends-online');
  if (l) { const o = await press(p, ...CARD_YES, /\[Multiplayer\] convoys state=/, 20); check('Open leads to the convoys', o, o || p.logs.filter(x => /\[(People|Multiplayer|Game)\]/.test(x)).slice(-2).join(' | ')); await sleep(5000); await p.shot('drive-15-the-convoys'); } check(`${name}: no exception`, !p.errors.length && !p.logs.some(x => /Exception|NullReference/.test(x) && !/\[Session\]/.test(x)), p.logs.find(x => /Exception/.test(x)));
}
/** The leader's browser closes in the middle of the drive. The convoy goes on on its own street, and the leader finds the friend there on coming back. */
async function leaderGone(r) {
  console.log("--- the leader's game goes and comes back"); const n = r.b.logs.length, pos = p => { const l = [...p.logs].reverse().find(x => /\[Online\] at=\d+ self/.test(x)), m = /pos=\((-?[\d.]+),/.exec(l || ''); return m && +m[1]; }, x0 = pos(r.b); await r.a.browser.close();
  const own = await r.b.wait(/\[Online\] the convoy's session has ended: it drives on/, 90, n); check('the friend is not thrown out: the convoy drives on', own, own); const street = await r.b.wait(/\[Online\] on street p\d+:[a-z0-9-]+:c-[0-9a-f]+ as/, 90, n); check('on a street of its own', street, street); check('the friend is still where they were', Math.abs(pos(r.b) - x0) < 60, `${x0} -> ${pos(r.b)}`);
  check('the server still has the convoy on the road', db(`select phase from convoys where leader_id = '${r.a.id}' and disbanded_at is null`) === 'driving'); await r.b.shot('job-6-the-convoy-drives-on'); const m = r.b.logs.length; const a = r.a = await player(r.a.name, r.a); a.mark = 0;
  await a.click('Nav_Multiplayer', /\[Multiplayer\] convoys state=/, 60); check('the leader comes back onto the road', await a.click('Btn_LobbyJoinRoad', /\[Room\] on the road/, 90, 2)); await a.page.setViewportSize({ width: 720, height: 405 });
  r.b.mark = m; const [sa, sb] = await Promise.all([seen(a, r.b.name), seen(r.b, a.name)]); check('the leader sees the friend again', sa, sa); check('and the friend sees the leader', sb, sb); await sleep(6000); await Promise.all([a.shot('job-7-the-leader-is-back'), r.b.shot('job-7-the-friend')]);
}
/** Two friends write to each other in the menu; the list follows a finger; one who is not looking has a number on the button. */
async function letters() {
  console.log('--- messages between friends'); const [a, b] = await Promise.all([player('Amina'), player('Kelechi')]); db(`insert into friendships(requester_id, addressee_id, status, responded_at) values ('${a.id}', '${b.id}', 'accepted', now())`);
  const open = async (p, other) => { await p.click('Nav_Friends', /\[Friends\] chats ok=/, 60); await sleep(2500); await p.shot(`chat-1-friends-${p.name.toLowerCase()}`); return p.click(`Btn_FriMessage_${other.name.toLowerCase()}`, /\[Friends\] chat opened with/); };
  const write = async (p, text, enter) => { await p.click('Fri_Chat_Input', null); await sleep(2500); await p.page.keyboard.type(text, { delay: 140 }); await sleep(800); const n = p.logs.length; if (enter) { await p.page.keyboard.press('Enter', { delay: 200 }); return p.wait(/\[Friends\] message to \w+ ok=/, 30, n); } return p.click('Btn_FriChatSend', /\[Friends\] message to \w+ ok=/); };
  check('Amina opens the conversation', await open(a, b)); const one = await write(a, 'Hello! Shall we drive to Kano?', false); check('she writes, with the Send button', /ok=True/.test(one || ''), one); const two = await write(a, 'I wait at the city gate', true); check('and with the Enter key', /ok=True/.test(two || ''), two);
  check('the server has both lines, unread', db(`select string_agg(body, ' | ' order by id) || ' ' || count(read_at) from friend_messages`) === 'Hello! Shall we drive to Kano? | I wait at the city gate 0', db(`select string_agg(body, ' | ' order by id) || ' ' || count(read_at) from friend_messages`)); await a.shot('chat-2-amina-wrote');
  check('Kelechi opens it', await open(b, a)); check('and sees both lines', await b.wait(/\[Friends\] lines=2/, 40)); await sleep(2000); await b.shot('chat-3-kelechi-reads'); const n = a.logs.length; const ans = await write(b, 'Yes, 5 minutes', false); check('Kelechi answers', /ok=True/.test(ans || ''), ans); check('the answer comes to Amina by itself', await a.wait(/\[Friends\] lines=3 new=1/, 40, n)); await sleep(2500); await Promise.all([a.shot('chat-4-amina-has-the-answer'), b.shot('chat-4-kelechi')]);
  db(`insert into friend_messages(sender_id, receiver_id, body, created_at) select case when i % 3 = 0 then '${a.id}'::uuid else '${b.id}'::uuid end, case when i % 3 = 0 then '${b.id}'::uuid else '${a.id}'::uuid end, 'Line ' || i || case when i % 4 = 0 then ' and this one is a longer line, so that it needs more than one row in the window of the game' else '' end, now() from generate_series(1, 30) i`);
  check('30 more lines arrive', await a.wait(/\[Friends\] lines=33/, 60)); await sleep(2500); const box = await a.page.locator('#unity-canvas').boundingBox(), at = y => [box.x + box.width / 2, box.y + y * box.height], m = a.logs.length; await a.page.mouse.move(...at(0.3)); await a.page.mouse.down(); for (let i = 1; i <= 12; i++) { await a.page.mouse.move(...at(0.3 + i * 0.03)); await sleep(150); } await a.page.mouse.up();
  const moved = await a.wait(/\[Fingers\] moved ([\d.]+)/, 15, m); check('the list follows the finger', moved && +/moved ([\d.]+)/.exec(moved)[1] > 150, moved); check('and the line under the finger is not pressed', !a.logs.slice(m).some(l => /Btn_FriLine/.test(l) && /click/i.test(l))); await sleep(2500); await a.shot('chat-5-after-the-drag'); await over({ a, b });
}
const over = async r => { for (const p of [r.a, r.b]) check(`${p.name}: no exception`, !p.errors.length && !p.logs.some(l => /Exception|NullReference/.test(l) && !/\[Session\]/.test(l)), p.errors[0] || p.logs.find(l => /Exception/.test(l))); await Promise.all([r.a.browser.close(), r.b.browser.close()]); };

(async () => {
  const want = k => !which.length || which.includes(k);
  try {
    db(`select admin_set_route('lagos-ibadan', 'OPEN', 1)`);
    if (want('chat')) await letters();
    if (want('job')) {
      db(`select testkit.mk_job('RM-1', 1, 700)`); db(`update jobs set cargo_type = 'Cement Bags' where code = 'RM-1'`);
      const r = await room('job', 'Musa', 'Ada', async a => { await a.click('Btn_Plan_job', /\[Multiplayer\] plan jobs ok=True/); await sleep(2000); await a.shot('job-1b-choose-job'); check('the leader chose a job', await a.click('Btn_PlanJob_RM1', /\[Multiplayer\] plan=job .* ok=True/)); });
      check('both have the one job', await until(() => db(`select count(*) from job_assignments a join jobs j on j.id = a.job_id where j.code = 'RM-1' and a.status in ('accepted','in_progress')`) === '2', 60), db(`select string_agg(p.display_name || ':' || a.status, ', ') from job_assignments a join profiles p on p.id = a.player_id join jobs j on j.id = a.job_id where j.code = 'RM-1'`));
      await sleep(6000); await Promise.all([r.a.shot('job-4-musa-on-the-road'), r.b.shot('job-4-ada-on-the-road')]); await drive(r.a, r.b, 20); await r.b.shot('job-5-ada-sees-musa-go'); await leaderGone(r); await over(r);
    }
    if (want('drive')) {
      const r = await room('drive', 'Bola', 'Chidi', async a => { check('the leader chose Kano', await a.click('Btn_PlanPick_ngkanocity', /\[Multiplayer\] plan=drive place=ng-kano-city .* ok=True/)); }, 'ng-kano-city');
      await sleep(6000); await Promise.all([r.a.shot('drive-4-bola'), r.b.shot('drive-4-chidi')]); await drive(r.a, r.b, 15); await social(r.a, r.b, 'drive'); await journey(r.a, r.b); await r.b.browser.close(); await invited(r.a, 'Dayo'); await over(r);
    }
    if (want('race')) {
      const r = await room('race', 'Emeka', 'Zainab', async a => { await a.click('Btn_Plan_race', null); await sleep(2000); await a.shot('race-1b-choose-race'); check('the leader chose a race', await a.click('Btn_PlanPick_street', /\[Multiplayer\] plan=race place=ng-kano-raceway race=street .* ok=True/)); }, 'ng-kano-raceway');
      // as soon as they stand on the grid the cameras are shut (F9, OnlineTestEyes): a page without a graphics card draws one picture a second, and nobody can start together or crash at that
      const go = await Promise.all([r.a, r.b].map(async p => { await p.wait(/\[RoomRace\] on the grid/, 200); await p.page.keyboard.press('F9', { delay: 2500 }); return await p.wait(/\[Race\] grid ready, 2 players/, 200); })); check('both are on the grid of one race', go[0] && go[1], go.join(' | '));
      const said = (await Promise.all([r.a, r.b].map(p => p.wait(/\[Race\] go t=[\d.]+ shared=[\d.]+/, 90)))).map(l => l && +/shared=([\d.]+)/.exec(l)[1]); check('the signal is the same for both', said[0] && said[1] && Math.abs(said[0] - said[1]) < 1, `${Math.abs(said[0] - said[1]).toFixed(2)} s apart on the clock they share`);
      // soon after the start the second car drives into the first one by itself (RaceDriver.Chase)
      const hit = /\[Bump\] hit with \w+ closing=.*/;
      const bump = [await r.b.wait(hit, 100), await r.a.wait(hit, 10)]; check('in the race, too, the cars hit each other, and both feel it', bump[0] && bump[1], bump.join(' | ')); for (const p of [r.a, r.b]) await p.page.keyboard.press('F9', { delay: 1500 });
      await sleep(6000); await Promise.all([r.a.shot('race-5-emeka'), r.b.shot('race-5-zainab')]); for (const p of [r.a, r.b]) await p.page.keyboard.press('F9', { delay: 1500 });
      const fin = await Promise.all([r.a, r.b].map(p => p.wait(/\[RoomRace\] home after/, 420))); check('both finish', fin[0] && fin[1], fin.join(' | ')); check('each hears when the other was home', await r.a.wait(/\[RoomRace\] Zainab is home after/, 60) && await r.b.wait(/\[RoomRace\] Emeka is home after/, 60)); for (const p of [r.a, r.b]) await p.page.keyboard.press('F9', { delay: 1500 }); await sleep(6000); await Promise.all([r.a.shot('race-6-result-emeka'), r.b.shot('race-6-result-zainab')]); await over(r);
    }
    // only by name: a build older than "Race real players" does not have the button. quick: one waits, the other finds them. together: both press at the same moment, so both open a race, and one of them has to move.
    for (const kind of ['quick', 'together'].filter(k => which.includes(k))) {
      console.log(`--- ${kind}`); const [an, bn] = kind === 'quick' ? ['Tunde', 'Halima'] : ['Sani', 'Ngozi'], [a, b] = await Promise.all([player(an), player(bn)]), low = p => `${kind}-${p.name.toLowerCase()}`;
      if (kind === 'quick') {
        const one = await quick(a); check('nobody waits, so the first player opens a race', /opened ok=True/.test(one || ''), one); await sleep(4000); await a.shot(`${low(a)}-2-waits`);
        const two = await quick(b); check('the second player finds it, joins and is ready', /joined/.test(two || ''), two);
      } else { const both = await Promise.all([quick(a), quick(b)]); check('both have a race', both[0] && both[1], both.join(' | ')); }
      const company = `select count(*) from convoy_members m join convoys c on c.id = m.convoy_id where c.disbanded_at is null and c.activity = 'race' and m.player_id in ('${a.id}','${b.id}') group by c.id order by 1 desc limit 1`;
      check('both are in one convoy for one race', await until(() => db(company) === '2', 90), db(company)); await sleep(3500); await Promise.all([a.shot(`${low(a)}-3-together`), b.shot(`${low(b)}-3-together`)]);
      const starts = await until(() => [a, b].map(p => p.logs.find(l => /\[QuickRace\] starts with 2/.test(l))).find(Boolean), 90); check('it starts by itself', starts, starts);
      const road = await Promise.all([a, b].map(p => p.wait(/\[Room\] on the road/, 240))); check('both come onto the road by themselves', road[0] && road[1], road.join(' | ')); for (const p of [a, b]) await p.page.setViewportSize({ width: 720, height: 405 });
      const go = await Promise.all([a, b].map(async p => { const l = await p.wait(/\[Race\] grid ready, 2 players/, 240); await p.page.keyboard.press('F9', { delay: 1500 }); return l; })); check('both are on the grid of one race', go[0] && go[1], go.join(' | '));
      if (!go[0] || !go[1]) { await Promise.all([a, b].map(p => p.shot(`${low(p)}-4-no-grid`))); await over({ a, b }); continue; }      // nothing more can come of it
      const said = (await Promise.all([a, b].map(p => p.wait(/\[Race\] go t=[\d.]+ shared=[\d.]+/, 90)))).map(l => l && +/shared=([\d.]+)/.exec(l)[1]); check('the signal is the same for both', said[0] && said[1] && Math.abs(said[0] - said[1]) < 1, `${Math.abs(said[0] - said[1]).toFixed(2)} s apart`);
      const fin = await Promise.all([a, b].map(p => p.wait(/\[RoomRace\] home after/, 420))); check('both finish', fin[0] && fin[1], fin.join(' | ')); check('each hears when the other was home', await a.wait(new RegExp(`\\[RoomRace\\] ${bn} is home after`), 60) && await b.wait(new RegExp(`\\[RoomRace\\] ${an} is home after`), 60));
      for (const p of [a, b]) { await p.page.keyboard.press('F9', { delay: 1500 }); await p.page.setViewportSize({ width: 1024, height: 576 }); } await sleep(7000); await Promise.all([a, b].map(p => p.shot(`${low(p)}-4-result`))); await over({ a, b });
    }
  } catch (e) { check('the test ran to its end', false, String(e).slice(0, 400)); }
  const keep = all.filter(l => /\[(Online|Session|Room|RoomRace|QuickRace|Race|Multiplayer|Route|Drive|Perf|Smoke|Bump|Eyes|People|CarScreen|CarNav|Journey|Gate|Start|Friends|Fingers|Help|Trouble)\]|\[UIDiag\] (pointer|onClick)|HTTP|PAGEERROR|CLICK|TARGET \w+:|rror|xception|arning/.test(l)).map(l => l.slice(0, 420)); fs.writeFileSync(`${prefix}-log.txt`, keep.slice(0, 6000).join('\n')); fs.writeFileSync(`${prefix}-report.json`, JSON.stringify(results, null, 1));
  if (results.some(r => !r.ok)) { console.log('--- what the games said'); keep.filter(l => !/ at=\d|\[Perf\]|\[Drive\] t=/.test(l)).slice(-160).forEach(l => console.log(l.slice(0, 300))); }
  for (const b of open) await b.close().catch(() => { }); process.exit(results.length && results.every(r => r.ok) ? 0 : 1);
})();
