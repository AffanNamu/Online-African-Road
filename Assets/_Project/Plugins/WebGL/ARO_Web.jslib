mergeInto(LibraryManager.library, {
  // Same-tab navigation (used for OAuth: works from async code, unlike window.open which popup blockers stop).
  ARO_Redirect: function (url) { window.location.href = UTF8ToString(url); },
  // Remove the #access_token=... fragment from the address bar once the session has been taken from it.
  ARO_ClearUrlHash: function () { try { history.replaceState(null, '', window.location.pathname + window.location.search); } catch (e) {} },
  // The browser's preferred language tag ("en-NG"): only used to suggest a country and a language during onboarding.
  ARO_BrowserLocale: function () {
    var s = ''; try { s = (navigator.languages && navigator.languages[0]) || navigator.language || ''; } catch (e) {}
    var n = lengthBytesUTF8(s) + 1, p = _malloc(n); stringToUTF8(s, p, n); return p;
  },
  // The canvas in CSS pixels and how far the notch, the rounded corners and the home bar reach into the page: width, height, left, right, top, bottom (six floats).
  ARO_Screen: function (p) {
    var o = [0, 0, 0, 0, 0, 0];
    try {
      var c = Module.canvas || document.querySelector('#unity-canvas'); o[0] = c.clientWidth; o[1] = c.clientHeight;
      var d = document.getElementById('aro-safe'); if (!d) { d = document.createElement('div'); d.id = 'aro-safe'; d.style.cssText = 'position:fixed;visibility:hidden;pointer-events:none;width:0;height:0;padding:env(safe-area-inset-top,0px) env(safe-area-inset-right,0px) env(safe-area-inset-bottom,0px) env(safe-area-inset-left,0px)'; document.body.appendChild(d); }
      var s = getComputedStyle(d); o[2] = parseFloat(s.paddingLeft) || 0; o[3] = parseFloat(s.paddingRight) || 0; o[4] = parseFloat(s.paddingTop) || 0; o[5] = parseFloat(s.paddingBottom) || 0;
    } catch (e) {}
    for (var i = 0; i < 6; i++) HEAPF32[(p >> 2) + i] = o[i];
  },
  // Where the player is driving (test pages): kept in the browser, so that a page the phone closed for its memory and loaded again goes on there. Leaving the page on purpose forgets it.
  ARO_KeepPlace: function (text) {
    try {
      if (!window.aroLeaving) { window.aroLeaving = true; window.addEventListener('pagehide', function () { try { localStorage.removeItem('aro.place'); } catch (e) {} }); }
      localStorage.setItem('aro.place', UTF8ToString(text));
    } catch (e) {}
  },
  ARO_KeptPlace: function () {
    var s = ''; try { s = localStorage.getItem('aro.place') || ''; localStorage.removeItem('aro.place'); } catch (e) {}
    var n = lengthBytesUTF8(s) + 1, p = _malloc(n); stringToUTF8(s, p, n); return p;
  },
  // A file beside the game (docs/TOUCH_CONTROLS.md, "The memory of a phone"): the page may have fetched it ahead (window.aroFiles); otherwise it is read here and now, which is quick once the browser has it. Returns its size, 0 = no such file; ARO_FileTake then copies it out.
  ARO_File: function (url) {
    var u = UTF8ToString(url), name = u.split('/').pop(), a = window.aroFiles && window.aroFiles[name]; if (a) delete window.aroFiles[name];
    if (!a) try {
      var x = new XMLHttpRequest(); x.open('GET', u, false); x.overrideMimeType('text/plain; charset=x-user-defined'); x.send(); if (x.status !== 200 && x.status !== 0) return 0;
      var t = x.responseText; a = new Uint8Array(t.length); for (var i = 0; i < t.length; i++) a[i] = t.charCodeAt(i) & 255;
    } catch (e) { return 0; }
    window.aroFile = a; return a.length;
  },
  ARO_FileTake: function (p, n) { var a = window.aroFile; window.aroFile = null; if (a && a.length === n) HEAPU8.set(a, p); }
});
