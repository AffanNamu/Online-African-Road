// The test site on this machine as the host serves it (the headers of tools/testpage/vercel.json in short), counting what goes over the line. const { serve } = require('./serve'); s = await serve(dir); s.base, s.sent (bytes), s.by (bytes by file), s.close()
const http = require('http'), fs = require('fs'), path = require('path'), crypto = require('crypto');
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.wasm': 'application/wasm', '.webp': 'image/webp', '.png': 'image/png', '.jpg': 'image/jpeg', '.webmanifest': 'application/manifest+json', '.br': 'application/octet-stream' };
exports.serve = async dir => {
  dir = path.resolve(dir); const tags = {}, s = { sent: 0, by: {} }, count = (n, b) => { s.sent += b; s.by[n] = (s.by[n] || 0) + b; };
  const server = http.createServer((q, a) => {
    let p = decodeURIComponent(q.url.split('?')[0]); if (p.endsWith('/')) p += 'index.html'; const f = path.join(dir, p); if (!f.startsWith(dir) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { a.writeHead(404); a.end(); return; }
    const b = fs.readFileSync(f), tag = tags[f] || (tags[f] = '"' + crypto.createHash('md5').update(b).digest('hex') + '"'), h = { 'Content-Type': /\.wasm\.unityweb$/.test(f) ? 'application/wasm' : MIME[path.extname(f)] || 'application/octet-stream', ETag: tag, 'Cache-Control': /\/parts\//.test(p) ? 'public, max-age=31536000, immutable' : 'public, max-age=0, must-revalidate' };
    if (/\.unityweb$/.test(f)) h['Content-Encoding'] = 'gzip'; if (/\/parts\/.*\.br$/.test(p)) h['Content-Encoding'] = 'br'; if (q.headers['if-none-match'] === tag) { a.writeHead(304, h); a.end(); count(p, 200); return; }
    h['Content-Length'] = b.length; a.writeHead(200, h); let at = 0; const more = () => { while (at < b.length) { const c = b.subarray(at, at + 65536); at += c.length; count(p, c.length); if (!a.write(c)) { a.once('drain', more); return; } } a.end(); }; a.on('error', () => { }); more();
  });
  await new Promise(r => server.listen(0, '127.0.0.1', r)); s.base = `http://127.0.0.1:${server.address().port}/`; s.close = () => { server.closeAllConnections && server.closeAllConnections(); server.close(); }; return s;
};
