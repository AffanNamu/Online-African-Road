// The music player of the car (Game/CarMusic.cs, docs/CAR_SCREEN.md). One <audio> element of the page plays everything, and the phone's own decoder does the work.
// Players pay for their data: a song of the game is fetched only when it is first played, once, and then kept by the browser (Cache Storage), so that neither the next round nor the next visit fetches it again.
// A browser lets a page make sound only after a touch, and an iPhone only from inside the touch itself: the first touch wakes the element with a moment of silence, and a song that was refused starts at the next touch.
// The player's own songs come from the phone's own file picker. They are never uploaded. The browser keeps a copy in its own storage on this device (IndexedDB), so that they are there next time; where it refuses (a private window, no room) they last until the page is closed.
mergeInto(LibraryManager.library, {
  $AroMusic: {
    a: null, who: '', want: false, awake: false, state: 0, label: null, input: null, rect: null,
    silence: 'data:audio/wav;base64,UklGRiQAAABXQVZFZm10IBAAAAABAAEARKwAAIhYAQACABAAZGF0YQAAAAA=',
    turn: 0, waiting: false, lent: '', had: {},
    // the song as the browser has it, from its own store or else from the net; `then(url)` gets an address inside the page, or null when neither works
    song: function (u, then) {
      var m = AroMusic, ok = function (b) { m.had[u] = null; then(URL.createObjectURL(b)); }, kept = m.had[u]; if (kept) { then(URL.createObjectURL(kept)); return; }
      var net = function (store) {
        return fetch(u).then(function (r) { if (!r.ok) throw new Error('song ' + r.status); return r.blob(); }).then(function (b) {
          if (!store) { ok(b); m.had[u] = b; return; } ok(b);
          return store.put(u, new Response(b, { headers: { 'Content-Type': b.type || 'audio/mpeg' } })).then(function () { return store.keys(); }).then(function (k) { for (var i = 0; i < k.length - 12; i++) store.delete(k[i]); }).catch(function () { m.had[u] = b; });
        });
      };
      var shop = window.caches ? caches.open('aro-car-songs').catch(function () { return null; }) : Promise.resolve(null);
      shop.then(function (store) { return store ? store.match(u).then(function (r) { return r ? r.blob().then(ok) : net(store); }) : net(null); }).catch(function () { then(null); });
    },
    start: function () {
      var m = AroMusic, p = m.a.play(); m.want = true;
      if (p && p.catch) p.then(function () { m.awake = true; }).catch(function (e) { if (e && e.name === 'NotAllowedError') m.state = 4; else if (!e || e.name !== 'AbortError') m.state = 3; });
    },
    touch: function () {
      var m = AroMusic; if (!m.a) return;
      if (m.want && m.a.paused && m.state === 4) { m.state = 1; m.start(); return; }
      if (!m.awake && !m.want && !m.a.getAttribute('src')) { m.a.src = m.silence; var p = m.a.play(); if (p && p.then) p.then(function () { m.awake = true; if (!m.want) { m.a.pause(); m.a.removeAttribute('src'); } }).catch(function () { if (!m.want) m.a.removeAttribute('src'); }); }
    },
    // the shelf: the player's songs kept on this device
    shelf: function (mode, work) {
      if (!window.indexedDB) return; try {
        var q = indexedDB.open('aro-car-music', 1); q.onupgradeneeded = function () { q.result.createObjectStore('songs', { keyPath: 'id' }); };
        q.onsuccess = function () { var db = q.result; try { var t = db.transaction('songs', mode); t.oncomplete = t.onabort = t.onerror = function () { db.close(); }; work(t.objectStore('songs')); } catch (e) { db.close(); } };
      } catch (e) {}
    },
    tell: function (list, kept) { var m = AroMusic; if (m.who) SendMessage(m.who, 'OnOwnSongs', JSON.stringify({ kept: kept, songs: list })); },
    keep: function (files) {      // at most 60 songs and 400 MB, so that the game never fills somebody's phone
      AroMusic.shelf('readwrite', function (st) { var all = st.getAll(); all.onsuccess = function () { var n = all.result.length, size = all.result.reduce(function (a, x) { return a + (x.file && x.file.size || 0); }, 0); files.forEach(function (x) { if (n < 60 && size + x.file.size < 4e8) { st.put({ id: x.id, name: x.name, file: x.file }); n++; size += x.file.size; } }); }; });
    },
    place: function () {
      var m = AroMusic, c = Module['canvas'], r = m.rect; if (!m.label || !c || !r) return; var b = c.getBoundingClientRect(), s = m.label.style;
      s.left = (b.left + r[0] * b.width) + 'px'; s.top = (b.top + r[1] * b.height) + 'px'; s.width = (r[2] * b.width) + 'px'; s.height = (r[3] * b.height) + 'px';
    }
  },

  ARO_MusicInit__deps: ['$AroMusic'],
  ARO_MusicInit: function (who) {
    var m = AroMusic; m.who = UTF8ToString(who); if (m.a) return; var a = m.a = document.createElement('audio'); a.preload = 'auto'; a.setAttribute('playsinline', '');
    a.addEventListener('ended', function () { if (m.want && !m.waiting) m.state = 2; }); a.addEventListener('playing', function () { if (m.want && !m.waiting) m.state = 1; }); a.addEventListener('error', function () { if (m.want && !m.waiting && a.getAttribute('src')) m.state = 3; });
    ['pointerup', 'touchend', 'click', 'keydown'].forEach(function (e) { document.addEventListener(e, m.touch, true); });
    window.addEventListener('resize', m.place);
    m.shelf('readonly', function (st) { var all = st.getAll(); all.onsuccess = function () { var out = all.result.filter(function (x) { return x && x.file; }).map(function (x) { return { id: x.id, name: x.name, url: URL.createObjectURL(x.file) }; }); if (out.length) m.tell(out, true); }; });
  },
  ARO_MusicPlay__deps: ['$AroMusic'],
  ARO_MusicPlay: function (url) {
    var m = AroMusic, u = UTF8ToString(url), t = ++m.turn; if (!m.a) return; m.state = 1; m.want = true; m.waiting = false;
    var play = function (src, mine) { var old = m.lent; m.waiting = false; m.lent = mine ? src : ''; m.a.src = src; if (old) URL.revokeObjectURL(old); if (m.want) m.start(); };
    if (/^(blob|data|file):/.test(u) || !window.fetch) { play(u, false); return; }
    u = new URL(u, document.baseURI).href; m.waiting = true; if (m.awake) { m.a.pause(); m.a.removeAttribute('src'); }      // still asleep: the touch is waking it with silence this very moment
    m.song(u, function (src) { if (t !== m.turn) { if (src) URL.revokeObjectURL(src); return; } if (src) play(src, true); else play(u, false); });
  },
  ARO_MusicResume__deps: ['$AroMusic'],
  ARO_MusicResume: function () { var m = AroMusic; if (m.waiting) { m.want = true; m.state = 1; } else if (m.a && m.a.getAttribute('src')) { m.state = 1; m.start(); } },
  ARO_MusicPause__deps: ['$AroMusic'],
  ARO_MusicPause: function () { var m = AroMusic; m.want = false; m.state = 0; if (m.a) m.a.pause(); },
  // Returns 1 when the browser takes the volume, 0 when it does not (an iPhone keeps it on its own buttons).
  ARO_MusicVolume__deps: ['$AroMusic'],
  ARO_MusicVolume: function (v) { var m = AroMusic; if (!m.a) return 0; try { m.a.volume = v; } catch (e) { return 0; } return Math.abs(m.a.volume - v) < 0.02 ? 1 : 0; },
  ARO_MusicTime__deps: ['$AroMusic'],
  ARO_MusicTime: function () { var m = AroMusic; return m.a && m.want ? m.a.currentTime || 0 : m.a ? m.a.currentTime || 0 : 0; },
  ARO_MusicLength__deps: ['$AroMusic'],
  ARO_MusicLength: function () { var m = AroMusic, d = m.a ? m.a.duration : 0; return isFinite(d) ? d : 0; },
  // 0 stopped, 1 playing or on its way, 2 the song is over, 3 it cannot be played, 4 the browser waits for a touch.
  ARO_MusicState__deps: ['$AroMusic'],
  ARO_MusicState: function () { return AroMusic.state; },

  // Lays the phone's own "choose files" control, unseen, over a button of the game (fractions of the picture, from the top left), so that the player's touch lands on it: an iPhone opens the picker in no other way. w = 0 takes it away.
  // Takes one of the player's songs off this device's shelf again.
  ARO_MusicForget__deps: ['$AroMusic'],
  ARO_MusicForget: function (id, url) { var i = UTF8ToString(id); try { URL.revokeObjectURL(UTF8ToString(url)); } catch (e) {} AroMusic.shelf('readwrite', function (st) { st.delete(i); }); },

  ARO_MusicPick__deps: ['$AroMusic'],
  ARO_MusicPick: function (x, y, w, h) {
    var m = AroMusic; if (w <= 0) { m.rect = null; if (m.label) m.label.style.display = 'none'; return; }
    if (!m.label) {
      var l = m.label = document.createElement('label'), i = m.input = document.createElement('input'); l.id = 'aro-own-songs'; l.setAttribute('aria-label', 'Choose songs from this device'); l.style.cssText = 'position:fixed;z-index:20;cursor:pointer;opacity:0;overflow:hidden;touch-action:manipulation';
      i.type = 'file'; i.multiple = true; i.accept = 'audio/*,.mp3,.m4a,.aac,.wav,.ogg,.opus,.flac'; i.style.cssText = 'position:absolute;left:0;top:0;width:100%;height:100%;opacity:0;cursor:pointer;font-size:60px'; l.appendChild(i); document.body.appendChild(l);
      i.addEventListener('change', function () {
        var out = [], keep = [], now = Date.now(); for (var k = 0; k < i.files.length && k < 200; k++) { var f = i.files[k]; if (f.type && f.type.indexOf('audio') !== 0 && f.type.indexOf('video') !== 0) continue; var id = now + '-' + k; keep.push({ id: id, name: f.name || 'Song', file: f }); out.push({ id: id, name: f.name || 'Song', url: URL.createObjectURL(f) }); }
        i.value = ''; m.tell(out, false); m.keep(keep);
      });
    }
    m.rect = [x, y, w, h]; m.label.style.display = 'block'; m.place();
  }
});
