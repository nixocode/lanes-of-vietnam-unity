// The camera's hands, in the browser. Unity's own wheel reading arrives in
// whatever units the browser sends and leaves the page free to scroll, bounce
// and swipe back under the game; a trackpad made the camera unusable (the
// owner, twice). So the canvas's wheel and pointer are read here:
//   two fingers up and down   zoom (a mouse wheel too)
//   pinch                     zoom (Chrome sends it as a wheel with ctrlKey)
//   two fingers sideways      pan
//   one finger, button down   drag the line
//   pointer at an edge        C# pans (LovInput_Pointer says where it is)
//   Option (or Cmd) held      moving the pointer steers where the zoom points
// And by touch (PLAN §12.105), read from the pointers' own positions (a touch's movementX is not given everywhere):
//   one finger, moved         drag the line (a finger that does not move is a tap, Unity's click)
//   two fingers apart         zoom, toward the point between them
//   two fingers along         pan
//   a finger lifted           nowhere: a finger at the edge does not pan the line
// C# takes what has accumulated once a frame; nothing here knows the game.
mergeInto(LibraryManager.library, {

  LovInput_Init: function () {
    if (typeof window === 'undefined' || window.LovInput) return;
    var I = window.LovInput = { zoom: 0, pan: 0, drag: 0, x: 0.5, y: 0.5, inside: 0, down: false, moved: 0, dragging: false, steerX: 0, steerY: 0, steering: false,
                                touch: false, fingers: {}, count: 0, spread: 0, midX: 0,
                                wantLock: false, lookX: 0, lookY: 0, lockLost: false, lockedAt: 0, dragY: 0, pad: null, padIds: {} };
    var canvas = Module.canvas;
    var isTouch = function (e) { return e.pointerType === 'touch' || e.pointerType === 'pen'; };
    // The fingers' spread and the point between them, in CSS pixels (two fingers, the first two down).
    var pair = function () {
      var ids = Object.keys(I.fingers);
      if (ids.length < 2) return null;
      var a = I.fingers[ids[0]], b = I.fingers[ids[1]];
      return { spread: Math.max(1, Math.hypot(a.x - b.x, a.y - b.y)), x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 };
    };
    canvas.addEventListener('wheel', function (e) {
      e.preventDefault();
      var k = e.deltaMode === 1 ? 16 : e.deltaMode === 2 ? 400 : 1;      // lines and pages, as pixels
      var dx = e.deltaX * k, dy = e.deltaY * k;
      if (e.ctrlKey) I.zoom += -dy / 90;                                 // a pinch
      else if (Math.abs(dy) >= Math.abs(dx)) I.zoom += -dy / 420;        // 420 px of swipe is the whole range
      else I.pan += dx;
    }, { passive: false });
    var at = function (e) {
      var r = canvas.getBoundingClientRect();
      I.x = (e.clientX - r.left) / r.width; I.y = 1 - (e.clientY - r.top) / r.height;
    };
    canvas.addEventListener('pointerdown', function (e) {
      if (isTouch(e)) {
        I.touch = true;
        // (A thumb on the soldier pad's stick or buttons is the HUD's: it is not a finger on the field, LovInput_Pad.)
        if (I.pad) {
          var r0 = canvas.getBoundingClientRect(), fx = (e.clientX - r0.left) / r0.width, fy = (e.clientY - r0.top) / r0.height;
          for (var z = 0; z < I.pad.length; z++) { var q = I.pad[z]; if (fx >= q[0] && fx <= q[2] && fy >= q[1] && fy <= q[3]) { I.padIds[e.pointerId] = 1; return; } }
        }
        I.fingers[e.pointerId] = { x: e.clientX, y: e.clientY };
        I.count = Object.keys(I.fingers).length;
        try { canvas.setPointerCapture(e.pointerId); } catch (x) {}
        if (I.count === 1) { at(e); I.inside = 1; I.down = true; I.moved = 0; I.dragging = false; }
        else {
          // A second finger: never a tap now. The zoom goes toward the point between them.
          I.dragging = true;
          var p = pair(); if (p) { I.spread = p.spread; I.midX = p.x; at({ clientX: p.x, clientY: p.y }); }
        }
        return;
      }
      I.touch = false;
      if (I.wantLock && document.pointerLockElement !== canvas) { try { var q = canvas.requestPointerLock(); if (q && q.catch) q.catch(function () {}); } catch (x) {} }
      if (document.pointerLockElement === canvas) return;     // (locked, a click is the trigger: Unity reads the button)
      at(e); I.inside = 1;
      if (e.button === 0) { I.down = true; I.moved = 0; I.dragging = false; try { canvas.setPointerCapture(e.pointerId); } catch (x) {} }
    });
    canvas.addEventListener('pointermove', function (e) {
      if (isTouch(e)) {
        var f = I.fingers[e.pointerId];
        if (!f) return;
        var dx = e.clientX - f.x, dy = e.clientY - f.y;
        f.x = e.clientX; f.y = e.clientY;
        if (I.count === 1) {
          at(e);
          I.moved += Math.abs(dx) + Math.abs(dy);
          if (I.moved > 10) I.dragging = true;
          if (I.dragging) { I.drag += dx; I.dragY += dy; }
        } else {
          var p = pair();
          if (!p) return;
          // Spread twice as wide, the whole of the dolly's range (as 420 px of a trackpad's swipe is).
          I.zoom += Math.log(p.spread / I.spread) / Math.LN2;
          I.drag += p.x - I.midX;
          I.spread = p.spread; I.midX = p.x;
          at({ clientX: p.x, clientY: p.y });
        }
        return;
      }
      // Walking a man with the pointer locked (LovInput_Lock): the mouse turns the camera, and is nothing else.
      if (document.pointerLockElement === canvas) { I.lookX += e.movementX; I.lookY += e.movementY; return; }
      at(e); I.inside = 1;
      I.steering = e.altKey || e.metaKey;
      if (I.steering && !I.down) { I.steerX += e.movementX; I.steerY += e.movementY; return; }
      if (!I.down) return;
      I.moved += Math.abs(e.movementX) + Math.abs(e.movementY);
      if (I.moved > 8) I.dragging = true;
      if (I.dragging) I.drag += e.movementX;
    });
    var up = function (e) {
      if (isTouch(e)) {
        if (I.padIds[e.pointerId]) { delete I.padIds[e.pointerId]; return; }
        delete I.fingers[e.pointerId];
        I.count = Object.keys(I.fingers).length;
        var p = pair(); if (p) { I.spread = p.spread; I.midX = p.x; }
        if (I.count > 0) return;                     // (a finger still down: the gesture goes on, and is still no tap)
        I.inside = 0;                                // a lifted finger is nowhere: no edge pan where it was
      }
      I.down = false; I.dragging = false;
    };
    canvas.addEventListener('pointerup', up);
    canvas.addEventListener('pointercancel', up);
    canvas.addEventListener('pointerleave', function () { if (!I.down) I.inside = 0; });
    // The lock let go while it was wanted: Escape (which the browser keeps for itself), or the window left.
    document.addEventListener('pointerlockchange', function () {
      // (A lock let go the moment it was given is the browser's refusal, not the player: it is asked again on a click.)
      if (document.pointerLockElement === canvas) { I.lockedAt = performance.now(); return; }
      if (I.wantLock && I.lockedAt && performance.now() - I.lockedAt > 300) { I.wantLock = false; I.lockLost = true; }
      I.lockedAt = 0;
    });
    // (A long press would open the page's menu or a magnifier over the game.)
    // A right click on the game is the game's (the sights): the page's menu took the press, and the button's release with it
    // (the owner's Mac, 2026-12-11: aiming down the sights failed). A Mac's Control and click is a right click too.
    canvas.addEventListener('contextmenu', function (e) { e.preventDefault(); });
    // F11 is the game's (Controls, PLAN §12.132): the page full screen through FullScreen.cs, not the browser's own window
    // full screen, which leaves the page unable to ask for the keyboard. And full screen, Escape is asked for (the Keyboard
    // Lock API, Chrome's): a press reaches the game, which opens its menu and keeps the man walked; held, the browser leaves
    // full screen as ever. Elsewhere Escape is the browser's, and lets the pointer go (the game pauses: a click carries on).
    document.addEventListener('keydown', function (e) { if (e.code === 'F11' || e.key === 'F11') e.preventDefault(); }, true);
    var keys = function () {
      try {
        var kb = navigator.keyboard;
        if (!kb || !kb.lock) return;
        if (document.fullscreenElement || document.webkitFullscreenElement) { var p = kb.lock(['Escape']); if (p && p.catch) p.catch(function () {}); }
        else if (kb.unlock) kb.unlock();
      } catch (x) {}
    };
    document.addEventListener('fullscreenchange', keys);
    document.addEventListener('webkitfullscreenchange', keys);
    // Safari's own pinch gesture would zoom the page.
    ['gesturestart', 'gesturechange', 'gestureend'].forEach(function (n) {
      document.addEventListener(n, function (e) { e.preventDefault(); }, { passive: false });
    });
  },

  // What has accumulated since the last call; each call empties it.
  LovInput_Zoom: function () { var I = window.LovInput; if (!I) return 0; var v = I.zoom; I.zoom = 0; return v; },
  LovInput_Pan: function () { var I = window.LovInput; if (!I) return 0; var v = I.pan; I.pan = 0; return v; },
  LovInput_Drag: function () { var I = window.LovInput; if (!I) return 0; var v = I.drag; I.drag = 0; return v; },
  // One finger's travel up and down (CSS pixels, down), as the drag's sideways: a walked man looks up and down by it.
  LovInput_DragY: function () { var I = window.LovInput; if (!I) return 0; var v = I.dragY; I.dragY = 0; return v; },
  // The page's pointer over the game put out, or back (down the sights with the pointer not locked, CameraRig.HidePointer).
  // (A class and a rule marked important, not the canvas's own style: Unity sets that again on a click, and the arrow came back
  // in the sights after a shot, the Mac's Chrome, 2026-12-11.)
  LovInput_HidePointer: function (hide) {
    try {
      if (!document.getElementById('lov-nocursor')) {
        var st = document.createElement('style'); st.id = 'lov-nocursor';
        st.textContent = 'canvas.lov-nocursor, canvas.lov-nocursor:hover, canvas.lov-nocursor:active { cursor: none !important; }';
        document.head.appendChild(st);
      }
      Module.canvas.classList.toggle('lov-nocursor', !!hide);
    } catch (x) {}
  },
  // The soldier pad on a phone (SoldierPad.cs): two rectangles of the canvas, 0..1 from its top left, where a finger is the pad's.
  LovInput_Pad: function (on, x0, y0, x1, y1, x2, y2, x3, y3) {
    var I = window.LovInput; if (!I) return;
    I.pad = on ? [[x0, y0, x1, y1], [x2, y2, x3, y3]] : null;
    if (!on) I.padIds = {};
  },
  // Where the pointer is over the game, 0..1 from the left (and from the bottom); -1 when it is not over it.
  LovInput_PointerX: function () { var I = window.LovInput; return I && I.inside ? I.x : -1; },
  LovInput_PointerY: function () { var I = window.LovInput; return I && I.inside ? I.y : -1; },
  LovInput_Dragging: function () { var I = window.LovInput; return I && I.dragging ? 1 : 0; },
  // Pointer travel (CSS pixels, right and down) with Option or Cmd held, since the last call; and whether it is held.
  LovInput_SteerX: function () { var I = window.LovInput; if (!I) return 0; var v = I.steerX; I.steerX = 0; return v; },
  LovInput_SteerY: function () { var I = window.LovInput; if (!I) return 0; var v = I.steerY; I.steerY = 0; return v; },
  LovInput_Steering: function () { var I = window.LovInput; return I && I.steering ? 1 : 0; },
  // The pointer locked to the game while the player walks a man (on), and let go (off). Asked from the frame after a
  // key or a click, inside the moment a page may; refused (or a finger), the drag turns the camera as before.
  LovInput_Lock: function (on) {
    var I = window.LovInput; if (!I) return;
    var canvas = Module.canvas;
    I.wantLock = !!on && !I.touch; I.lockLost = false; I.lookX = I.lookY = 0;
    try {
      if (I.wantLock && document.pointerLockElement !== canvas) { var q = canvas.requestPointerLock(); if (q && q.catch) q.catch(function () {}); }
      else if (!on && document.pointerLockElement === canvas) document.exitPointerLock();
    } catch (x) {}
  },
  LovInput_Locked: function () { return document.pointerLockElement === Module.canvas ? 1 : 0; },
  // Mouse travel while locked (CSS pixels, right and down) since the last call.
  LovInput_LookX: function () { var I = window.LovInput; if (!I) return 0; var v = I.lookX; I.lookX = 0; return v; },
  LovInput_LookY: function () { var I = window.LovInput; if (!I) return 0; var v = I.lookY; I.lookY = 0; return v; },
  // Whether the lock was let go by the browser (Escape) since the last call.
  LovInput_LockLost: function () { var I = window.LovInput; if (!I) return 0; var v = I.lockLost ? 1 : 0; I.lockLost = false; return v; },
  LovInput_CanvasWidth: function () { return Module.canvas.getBoundingClientRect().width; },
  LovInput_CanvasHeight: function () { return Module.canvas.getBoundingClientRect().height; },
  // Whether the last pointer was a finger (or a pen); and whether the page found a phone or a tablet (index.html).
  LovInput_Touch: function () { var I = window.LovInput; return I && I.touch ? 1 : 0; },
  LovInput_Mobile: function () { return window.lovMobile ? 1 : 0; },
  // Whether the page fetched the data packed for a phone's graphics (ASTC, index.html): the theatres' art the same.
  LovInput_Astc: function () { return window.lovAstc ? 1 : 0; },
  // The screen's own rate in frames a second, as the page counts it (index.html, PLAN §12.142): AutoQuality aims at it.
  LovInput_Hz: function () { return window.lovHz || 60; },

  // A frame of the game every n-th of the screen's (FrameLimit.cs, PLAN §12.168): Unity's main loop kept on
  // requestAnimationFrame (emscripten's EM_TIMING_RAF, 1) and run on every n-th of them. Never a timer, whose frames
  // fall between the screen's.
  LovInput_Every__deps: ['emscripten_set_main_loop_timing'],
  LovInput_Every: function (n) {
    try { return _emscripten_set_main_loop_timing(1, Math.max(1, n | 0)); } catch (e) { console.log('[LOV] frames: the main loop could not be timed: ' + e); return -1; }
  },

  // The whole page full screen, or back (FullScreen.cs). Called from the game's own frame, which is inside
  // the moment after a click or a key in which a page may ask; refused, nothing happens.
  LovInput_Fullscreen: function (on) {
    try {
      var d = document, e = d.documentElement;
      var now = d.fullscreenElement || d.webkitFullscreenElement;
      if (on && !now) {
        var ask = e.requestFullscreen || e.webkitRequestFullscreen;
        var p = ask ? ask.call(e, { navigationUI: 'hide' }) : null;
        // A phone, full screen, keeps the line across it (Android's Chrome; an iPhone has neither).
        var turn = function () { try { var o = screen.orientation; if (o && o.lock) o.lock('landscape').catch(function () {}); } catch (x) {} };
        if (p && p.then) p.then(turn, function () {}); else turn();
      } else if (!on && now) {
        var leave = d.exitFullscreen || d.webkitExitFullscreen;
        var q = leave ? leave.call(d) : null;
        if (q && q.catch) q.catch(function () {});
      }
    } catch (x) {}
  },
  // Whether Escape reaches the game in full screen (the keyboard locked to it), for the tests and the sheet.
  LovInput_KeyboardLocked: function () { return (navigator.keyboard && navigator.keyboard.lock && (document.fullscreenElement || document.webkitFullscreenElement)) ? 1 : 0; },
  LovInput_IsFullscreen: function () { return (document.fullscreenElement || document.webkitFullscreenElement) ? 1 : 0; },

  // The page (Page.cs, PLAN §12.81). The game has drawn once what a match will draw, behind the page's cover: the
  // page takes the cover off (index.html's lovReady), whichever of the two is first.
  LovInput_Ready: function () {
    window.lovReadyCalled = true;
    if (typeof window.lovReady === 'function') window.lovReady();
  },
  // How many shader programs the browser has been asked to build, counted from the first call (the frame-time probe):
  // a program built during a match is a frame that waits for it. -1 with no WebGL context.
  LovInput_Programs: function () {
    if (typeof GLctx === 'undefined' || !GLctx) return -1;
    if (!GLctx.lovLinks) {
      var gl = GLctx, link = gl.linkProgram;
      gl.lovLinks = { n: 0 };
      gl.linkProgram = function (p) { gl.lovLinks.n++; return link.call(gl, p); };
      // A program built after the game was shown is a frame that waits for it (PLAN §12.142): the browser compiles a
      // shader when it is first asked whether it compiled, and that frame stops there (glGetShaderiv, 148 ms in the owner's
      // trace of 2026-12-23). Each one is said in the console with what names its shader, so a player's own run lists what
      // the warm-up (Warmup.cs) missed: the variant's keywords (the #defines Unity writes at the head of each stage) and the
      // first of its own properties (_Albedo0 is the ground, _LovThin the plants), and how long the frame waited.
      var source = gl.shaderSource, attach = gl.attachShader, ask = gl.getShaderParameter, askP = gl.getProgramParameter;
      var named = function (src) {
        // (A keyword is a #define of a name that begins with _ (URP's) or LOV (ours); the rest are the compiler's own.)
        var defs = (src.match(/^#define (_|LOV)[A-Z0-9_]*/gm) || []).map(function (d) { return d.slice(8); });
        var props = (src.match(/uniform [^;]* (_[A-Z][A-Za-z0-9]+)/g) || []).map(function (u) { return u.split(' ').pop(); })
                   .filter(function (u) { return !/^_(Time|ProjectionParams|ScreenParams|ZBufferParams|WorldSpaceCameraPos|MainLight|AdditionalLight|Glossy|Ambient)/.test(u); });
        return { defs: defs.slice(0, 8), props: props.slice(0, 4) };
      };
      gl.shaderSource = function (sh, src) { try { sh.lovName = named(src); } catch (e) {} return source.call(gl, sh, src); };
      gl.attachShader = function (p, sh) { (p.lovStages = p.lovStages || []).push(sh); return attach.call(gl, p, sh); };
      gl.getShaderParameter = function (sh, what) {
        var t = performance.now(), r = ask.call(gl, sh, what);
        var ms = performance.now() - t;
        if (window.lovReadyCalled && ms > 1) sh.lovWait = (sh.lovWait || 0) + ms;
        return r;
      };
      gl.getProgramParameter = function (p, what) {
        var t = performance.now(), r = askP.call(gl, p, what);
        if (window.lovReadyCalled && what === gl.LINK_STATUS && !p.lovSaid) {
          p.lovSaid = true;
          var wait = performance.now() - t, defs = [], props = [];
          (p.lovStages || []).forEach(function (sh) {
            wait += sh.lovWait || 0;
            if (sh.lovName) { defs = defs.concat(sh.lovName.defs); props = props.concat(sh.lovName.props); }
          });
          defs = defs.filter(function (d, i) { return defs.indexOf(d) === i; });
          props = props.filter(function (d, i) { return props.indexOf(d) === i; });
          window.lovLate = (window.lovLate || 0) + 1;
          console.log('[LOV] shader built in play #' + window.lovLate + ': waited ' + wait.toFixed(1) + ' ms; ' +
                      (props.join(' ') || '(no properties)') + ' | ' + (defs.join(' ') || '(no keywords)'));
        }
        return r;
      };
    }
    return GLctx.lovLinks.n;
  },
  // The game's memory as the browser holds it, in MB (the frame-time probe): when it grows, the browser may copy all of
  // it, and the frame it grows in waits. -1 if it cannot be read.
  LovInput_HeapMb: function () {
    var b = (typeof HEAPU8 !== 'undefined' && HEAPU8) ? HEAPU8.buffer : (typeof wasmMemory !== 'undefined' ? wasmMemory.buffer : null);
    return b ? Math.round(b.byteLength / 1048576) : -1;
  }
});
