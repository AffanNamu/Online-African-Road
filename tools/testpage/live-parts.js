// Every piece of the game at the site's own address, asked for and unpacked as a phone does: node tools/testpage/live-parts.js <https address>. It says which build is online and what a phone downloads.
const base = process.argv[2], crypto = require('crypto'); let bad = 0; const fail = s => { bad++; console.log('FAIL', s); };
(async () => {
  const { files } = await (await fetch(base + 'play/files.json', { cache: 'no-store' })).json(), ids = new Map(); for (const [n, f] of Object.entries(files)) for (const [id, size] of f.parts) ids.set(id, { n, size });
  const list = [...ids], sum = {}; let kept = 0; await Promise.all([...Array(12)].map(async () => {
    for (let x; (x = list.pop());) {
      const [id, { n, size }] = x, r = await fetch(`${base}play/parts/${id}.br`, { headers: { 'Accept-Encoding': 'br' } }), b = Buffer.from(await r.arrayBuffer()), h = r.headers;
      if (!r.ok) fail(`${n} ${id} ${r.status}`); else if (b.length !== size || crypto.createHash('sha256').update(b).digest('hex').slice(0, 20) !== id) fail(`${n} ${id} is not what it should be (${b.length} of ${size}, ${h.get('content-encoding')})`);
      if (/max-age=31536000/.test(h.get('cache-control'))) kept++; else fail(`${n} ${id} may not be kept: ${h.get('cache-control')}`); sum[n] = (sum[n] || 0) + (+h.get('content-length') || 0);
    }
  }));
  for (const n of Object.keys(sum).filter(n => /^Build/.test(n))) console.log(n, (sum[n] / 1048576).toFixed(1), 'MB'); console.log(`${ids.size} pieces, ${kept} may be kept, robots: ${(await fetch(base)).headers.get('x-robots-tag')}`); console.log(bad ? 'FAIL' : 'PASS', 'every piece comes whole'); process.exit(bad ? 1 : 0);
})();
