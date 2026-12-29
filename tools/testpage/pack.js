// Cuts the big files of a web build into pieces that a phone downloads once and keeps (docs/TOUCH_CONTROLS.md, "The data of a phone"). Usage: node tools/testpage/pack.js <folder of the game's page>
// Every piece is named after what is in it: a new build fetches only the pieces that changed, a download that breaks off goes on where it stopped, and nothing is asked for twice. Pieces are packed with Brotli; the host says so in a header and the browser unpacks them.
const fs = require('fs'), path = require('path'), zlib = require('zlib'), crypto = require('crypto'), os = require('os'), { Worker, isMainThread, parentPort } = require('worker_threads'), PIECE = 4 * 1048576;
if (!isMainThread) { parentPort.on('message', ({ from, to }) => { const b = fs.readFileSync(from); const o = zlib.brotliCompressSync(b, { params: { [zlib.constants.BROTLI_PARAM_QUALITY]: 11, [zlib.constants.BROTLI_PARAM_LGWIN]: 24, [zlib.constants.BROTLI_PARAM_SIZE_HINT]: b.length } }); fs.writeFileSync(to, o); parentPort.postMessage(o.length); }); return; }
const dir = path.resolve(process.argv[2]), out = path.join(dir, 'parts'), tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'aro-pack-')); fs.mkdirSync(out, { recursive: true });
const walk = d => fs.existsSync(d) ? fs.readdirSync(d, { withFileTypes: true }).flatMap(e => e.isDirectory() ? walk(path.join(d, e.name)) : [path.join(d, e.name)]) : [];
const big = f => /\.(data|wasm)\.unityweb$/.test(f), beside = f => /StreamingAssets\/(Vehicles\/.*\.gz|Scanned\/.*\.jpg)$/.test(f);
const files = {}, jobs = new Map();
for (const f of walk(dir).filter(f => big(f) || beside(f))) {
  let b = fs.readFileSync(f); if (b[0] === 0x1f && b[1] === 0x8b) b = zlib.gunzipSync(b); const name = path.relative(dir, f), parts = [];
  for (let at = 0; at < b.length; at += PIECE) { const p = b.subarray(at, at + PIECE), id = crypto.createHash('sha256').update(p).digest('hex').slice(0, 20); parts.push([id, p.length]); if (!jobs.has(id)) { fs.writeFileSync(path.join(tmp, id), p); jobs.set(id, 0); } }
  files[name] = { size: b.length, type: name.endsWith('.wasm.unityweb') ? 'application/wasm' : name.endsWith('.jpg') ? 'image/jpeg' : 'application/octet-stream', parts }; if (big(f)) fs.rmSync(f);      // the small ones stay as they are too: a vehicle that nobody fetched ahead is read directly
}
const todo = [...jobs.keys()], t0 = Date.now();
Promise.all(Array.from({ length: Math.min(os.cpus().length, 8) }, () => new Promise((done, bad) => { const w = new Worker(__filename); let now; const next = () => { now = todo.pop(); if (!now) { w.terminate(); done(); return; } w.postMessage({ from: path.join(tmp, now), to: path.join(out, now + '.br') }); }; w.on('message', n => { jobs.set(now, n); next(); }); w.on('error', bad); next(); }))).then(() => {
  for (const f of Object.values(files)) { f.parts = f.parts.map(([id, n]) => [id, n, jobs.get(id)]); f.down = f.parts.reduce((a, p) => a + p[2], 0); } fs.rmSync(tmp, { recursive: true });
  fs.writeFileSync(path.join(dir, 'files.json'), JSON.stringify({ files })); const mb = n => (n / 1048576).toFixed(1);
  for (const [n, f] of Object.entries(files)) console.log(n.padEnd(60), mb(f.size).padStart(7), 'MB unpacked', mb(f.down).padStart(7), 'MB to download', f.parts.length, 'pieces'); console.log(`${jobs.size} pieces in ${((Date.now() - t0) / 1000).toFixed(0)} s`);
}).catch(e => { console.error(e); process.exit(1); });
