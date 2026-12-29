// The game's big files on the player's own phone (docs/TOUCH_CONTROLS.md, "The data of a phone"): cut into pieces (pack.js), downloaded once, kept in the browser's storage, and read from there at every start, also when the phone closes the page and loads it again.
// Used by the start page (which shows the size, downloads and says how far it is) and by the game's page (where the game's own requests for these files are answered from the storage).
(() => {
  const inGame = /\/play\/(index\.html)?$/.test(location.pathname), base = new URL(inGame ? './' : 'play/', location.href).href, KEEP = 'aro-game', MB = 1048576; let shelf = null, list = null; const wait = ms => new Promise(r => setTimeout(r, ms));
  const open = () => shelf || (shelf = window.caches ? caches.open(KEEP).catch(() => null) : Promise.resolve(null)), address = id => base + 'parts/' + id + '.br';
  // the list of the files of this build; without a network the one kept from last time
  const manifest = () => list || (list = (async () => { const at = base + 'files.json', c = await open(); try { const r = await fetch0(at, { cache: 'no-cache' }); if (!r.ok) throw new Error('files.json ' + r.status); const t = await r.text(); if (c) c.put(at, new Response(t)).catch(() => { }); return JSON.parse(t).files; } catch (e) { const r = c && await c.match(at); if (r) return (await r.json()).files; list = null; throw e; } })());
  const fetch0 = window.fetch.bind(window), S = window.aroStore = { downloaded: 0, fromHere: 0 };
  // one piece: from the storage, or from the network and then into the storage
  const piece = async ([id, size, down], keepOnly) => {
    const c = await open(), at = address(id); if (c) { const r = await c.match(at); if (r) { if (keepOnly) return null; const b = await r.arrayBuffer(); if (b.byteLength === size) { S.fromHere += size; return new Uint8Array(b); } await c.delete(at); } }
    for (let k = 0; ; k++) try { const r = await fetch0(at); if (!r.ok) throw new Error('piece ' + r.status); const b = await r.arrayBuffer(); if (b.byteLength !== size) throw new Error('a piece came in half'); S.downloaded += down; if (c) await c.put(at, new Response(b, { headers: { 'Content-Type': 'application/octet-stream', 'Content-Length': String(size) } })).catch(e => { S.full = String(e); }); return new Uint8Array(b); } catch (e) { if (k >= 4) throw e; await wait(800 * (k + 1)); }
  };
  // a computer reads one form of pictures, a phone's graphics chip another: the page that Unity makes asks the same question
  const phone = (() => { if (/[?&]textures=phone/.test(location.search)) return true; try { const g = document.createElement('canvas').getContext('webgl2'), has = n => !!g.getExtension(n), yes = has('WEBGL_compressed_texture_astc') && !has('WEBGL_compressed_texture_s3tc'), l = g.getExtension('WEBGL_lose_context'); if (l) l.loseContext(); return yes; } catch (e) { return false; } })();
  /** The files a start needs: `vehicles` is one id, or a head and the bodies it can pull. */
  S.need = async vehicles => { const mine = [].concat(vehicles).map(v => '/' + v + '.bytes.gz'); const f = await manifest(), names = Object.keys(f), two = names.some(n => /_Phone\.data/.test(n)); return names.filter(n => /\.data\.unityweb$/.test(n) ? !two || /_Phone\.data/.test(n) === phone : /Vehicles\//.test(n) ? /_traffic\.bytes/.test(n) || mine.some(m => n.endsWith(m)) : true); };
  const missing = async names => { const f = await manifest(), c = await open(), have = new Set(c ? (await c.keys()).map(r => r.url) : []), out = new Map(); for (const n of names) for (const p of f[n].parts) if (!have.has(address(p[0]))) out.set(p[0], p); return [...out.values()]; };
  /** What a start with these vehicles still has to download, in bytes. */
  S.toDownload = async vehicles => (await missing(await S.need(vehicles))).reduce((a, p) => a + p[2], 0);
  /** Downloads it, three pieces at a time; tell(bytes done, bytes in all). What has arrived stays, so a broken download goes on where it stopped. */
  S.download = async (vehicles, tell) => { const todo = await missing(await S.need(vehicles)), all = todo.reduce((a, p) => a + p[2], 0); let done = 0; tell(0, all); await Promise.all([0, 1, 2].map(async () => { for (let p; (p = todo.shift());) { await piece(p, true); done += p[2]; tell(done, all); } })); if (navigator.storage && navigator.storage.persist) navigator.storage.persist().catch(() => { }); S.tidy(); };
  /** Pieces of older builds leave the phone. */
  S.tidy = async () => { try { const f = await manifest(), c = await open(), now = new Set([base + 'files.json']); for (const x of Object.values(f)) for (const p of x.parts) now.add(address(p[0])); for (const r of await c.keys()) if (r.url.startsWith(base) && !now.has(r.url)) await c.delete(r); } catch (e) { } };
  S.kept = async () => { const c = await open(); return !!(c && S.full === undefined); };
  if (!inGame) return;
  // in the game: its requests for the big files are answered from here, piece by piece, so that no second copy of a file lies in memory
  window.fetch = (what, how) => {
    const url = new URL(typeof what === 'string' ? what : what.url || String(what), location.href).href.split(/[?#]/)[0]; if (!url.startsWith(base) || how && how.method && how.method !== 'GET') return fetch0(what, how); const name = decodeURIComponent(url.slice(base.length)); if (!/^(Build|StreamingAssets)\//.test(name)) return fetch0(what, how);
    return manifest().catch(() => ({})).then(f => { const x = f[name]; if (!x) return fetch0(what, how); let i = 0; const body = new ReadableStream({ async pull(c) { if (i >= x.parts.length) { c.close(); return; } try { c.enqueue(await piece(x.parts[i++])); } catch (e) { c.error(e); } } }, { highWaterMark: 0 }); return new Response(body, { status: 200, headers: { 'Content-Type': x.type, 'Content-Length': String(x.size) } }); });
  };
})();
