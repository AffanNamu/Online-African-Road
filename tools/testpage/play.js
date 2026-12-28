// Added to the game's page on the test site only (tools/testpage): straight into the free drive, the whole screen on Android, a small badge with the pictures per second and the way back.
(() => {
  if (!/[?&]smoke=drive/.test(location.search)) { location.replace('../index.html'); return; }
  const badge = document.createElement('a'); badge.href = '../index.html'; badge.textContent = '‹ Vehicles';
  badge.style.cssText = 'position:fixed;z-index:5;top:max(10px,env(safe-area-inset-top));left:max(10px,env(safe-area-inset-left));padding:9px 13px;border-radius:14px;background:rgba(10,12,17,.62);color:#fff;font:600 13px -apple-system,"Segoe UI",Roboto,sans-serif;text-decoration:none;font-variant-numeric:tabular-nums';
  const say = t => { const d = document.createElement('div'); d.textContent = t; d.style.cssText = 'position:fixed;z-index:6;left:12px;right:12px;bottom:12px;padding:12px 14px;border-radius:14px;background:#5a1512;color:#fff;font:14px -apple-system,Roboto,sans-serif;word-break:break-word'; document.body.appendChild(d); };
  window.alert = t => say('The game stopped: ' + String(t).slice(0, 300));      // Unity says why it stops in an alert; here it stays on the page, so a picture of it can be sent
  addEventListener('DOMContentLoaded', () => document.body.appendChild(badge));
  addEventListener('error', e => { if (e.message) say('The game stopped: ' + String(e.message).slice(0, 300)); }); addEventListener('unhandledrejection', e => say('The game stopped: ' + String(e.reason).slice(0, 300)));
  let n = 0, t0 = performance.now(), driving = false; const log = console.log; console.log = (...a) => { if (!driving && String(a[0]).includes('[Drive] ground ready')) { driving = true; n = 0; t0 = performance.now(); } log.apply(console, a); };
  const loaded = () => { const l = document.getElementById('unity-loading-bar'); return !!l && getComputedStyle(l).display === 'none'; };      // the number shows even where the game's own line never comes
  const tick = t => { n++; if (t - t0 > 1000) { if (driving || loaded()) badge.textContent = `‹ Vehicles   ${Math.round(n * 1000 / (t - t0))}`; n = 0; t0 = t; } requestAnimationFrame(tick); }; requestAnimationFrame(tick);
  const once = async () => { removeEventListener('touchend', once); try { await document.documentElement.requestFullscreen({ navigationUI: 'hide' }); await screen.orientation.lock('landscape'); } catch (x) { } try { await navigator.wakeLock.request('screen'); } catch (x) { } }; addEventListener('touchend', once);
})();
