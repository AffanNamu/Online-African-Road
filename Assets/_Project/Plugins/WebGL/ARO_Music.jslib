// The music player of the car (Game/CarMusic.cs, docs/CAR_SCREEN.md). One <audio> element of the page plays everything, so a song is streamed only when it is played and the phone's own decoder does the work.
// A browser lets a page make sound only after a touch, and an iPhone only from inside the touch itself: the first touch wakes the element with a moment of silence, and a song that was refused starts at the next touch.
// The player's own songs come from the phone's own file picker. They are never uploaded: the page only gets an address of its own for them, which ends with the page.
mergeInto(LibraryManager.library, {
  $AroMusic: {
    a: null, who: '', want: false, awake: false, state: 0, label: null, input: null, rect: null,
    silence: 'data:audio/wav;base64,UklGRiQAAABXQVZFZm10IBAAAAABAAEARKwAAIhYAQACABAAZGF0YQAAAAA=',
    start: function () {
      var m = AroMusic, p = m.a.play(); m.want = true;
      if (p && p.catch) p.then(function () { m.awake = true; }).catch(function (e) { if (e && e.name === 'NotAllowedError') m.state = 4; else if (!e || e.name !== 'AbortError') m.state = 3; });
    },
    touch: function () {
      var m = AroMusic; if (!m.a) return;
      if (m.want && m.a.paused && m.state === 4) { m.state = 1; m.start(); return; }
      if (!m.awake && !m.want && !m.a.getAttribute('src')) { m.a.src = m.silence; var p = m.a.play(); if (p && p.then) p.then(function () { m.awake = true; if (!m.want) { m.a.pause(); m.a.removeAttribute('src'); } }).catch(function () { if (!m.want) m.a.removeAttribute('src'); }); }
    },
    place: function () {
      var m = AroMusic, c = Module['canvas'], r = m.rect; if (!m.label || !c || !r) return; var b = c.getBoundingClientRect(), s = m.label.style;
      s.left = (b.left + r[0] * b.width) + 'px'; s.top = (b.top + r[1] * b.height) + 'px'; s.width = (r[2] * b.width) + 'px'; s.height = (r[3] * b.height) + 'px';
    }
  },

  ARO_MusicInit__deps: ['$AroMusic'],
  ARO_MusicInit: function (who) {
    var m = AroMusic; m.who = UTF8ToString(who); if (m.a) return; var a = m.a = document.createElement('audio'); a.preload = 'auto'; a.setAttribute('playsinline', '');
    a.addEventListener('ended', function () { if (m.want) m.state = 2; }); a.addEventListener('playing', function () { if (m.want) m.state = 1; }); a.addEventListener('error', function () { if (m.want && a.getAttribute('src')) m.state = 3; });
    ['pointerup', 'touchend', 'click', 'keydown'].forEach(function (e) { document.addEventListener(e, m.touch, true); });
    window.addEventListener('resize', m.place);
  },
  ARO_MusicPlay__deps: ['$AroMusic'],
  ARO_MusicPlay: function (url) { var m = AroMusic; if (!m.a) return; m.state = 1; m.a.src = UTF8ToString(url); m.start(); },
  ARO_MusicResume__deps: ['$AroMusic'],
  ARO_MusicResume: function () { var m = AroMusic; if (m.a && m.a.getAttribute('src')) { m.state = 1; m.start(); } },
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
  ARO_MusicPick__deps: ['$AroMusic'],
  ARO_MusicPick: function (x, y, w, h) {
    var m = AroMusic; if (w <= 0) { m.rect = null; if (m.label) m.label.style.display = 'none'; return; }
    if (!m.label) {
      var l = m.label = document.createElement('label'), i = m.input = document.createElement('input'); l.id = 'aro-own-songs'; l.setAttribute('aria-label', 'Choose songs from this device'); l.style.cssText = 'position:fixed;z-index:20;cursor:pointer;opacity:0;overflow:hidden;touch-action:manipulation';
      i.type = 'file'; i.multiple = true; i.accept = 'audio/*,.mp3,.m4a,.aac,.wav,.ogg,.opus,.flac'; i.style.cssText = 'position:absolute;left:0;top:0;width:100%;height:100%;opacity:0;cursor:pointer;font-size:60px'; l.appendChild(i); document.body.appendChild(l);
      i.addEventListener('change', function () {
        var out = []; for (var k = 0; k < i.files.length && k < 200; k++) { var f = i.files[k]; if (f.type && f.type.indexOf('audio') !== 0 && f.type.indexOf('video') !== 0) continue; out.push({ name: f.name || 'Song', url: URL.createObjectURL(f) }); }
        i.value = ''; if (m.who) SendMessage(m.who, 'OnOwnSongs', JSON.stringify({ songs: out }));
      });
    }
    m.rect = [x, y, w, h]; m.label.style.display = 'block'; m.place();
  }
});
