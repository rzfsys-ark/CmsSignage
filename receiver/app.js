/* CmsSignage Receiver — fullscreen display player */
(function () {
  'use strict';
  var C = window.CmsSignage;
  var $ = function (s) { return document.querySelector(s); };

  var state = {
    bundle: null, layoutIndex: 0, timer: null, mode: 'demo', unsub: null,
    clockTimer: null, lastGoodAt: null
  };

  var toastTimer = null;
  function toast(msg, kind) {
    var t = $('#toast'); t.textContent = msg; t.className = 'show ' + (kind || '');
    clearTimeout(toastTimer); toastTimer = setTimeout(function () { t.className = ''; }, 3200);
  }

  function mediaMap() {
    var map = {};
    (state.bundle && state.bundle.media || []).forEach(function (m) { map[m.id] = m; });
    return map;
  }
  function zoneSrc(z) {
    var map = mediaMap();
    if (z.mediaId && map[z.mediaId]) return map[z.mediaId].dataUrl || map[z.mediaId].url || '';
    return z.content || '';
  }

  /* ---------- Render one layout ---------- */
  function renderLayout(layout) {
    var stage = $('#stage');
    stage.innerHTML = '';
    stage.className = 'fade';
    stage.style.background = layout.background.type === 'gradient' ? layout.background.value : (layout.background.value || '#0f172a');
    $('#layoutPill').textContent = layout.name + ' • ' + layout.duration + 's';

    layout.zones.forEach(function (z) {
      var el = document.createElement('div');
      el.className = 'zone';
      el.style.left = z.x + '%'; el.style.top = z.y + '%';
      el.style.width = z.w + '%'; el.style.height = z.h + '%';
      el.style.background = (z.style && z.style.bg) || 'transparent';
      el.style.opacity = (z.style && z.style.opacity != null ? z.style.opacity : 1);
      el.style.borderRadius = ((z.style && z.style.borderRadius) || 0) + 'px';
      var fs = (z.style && z.style.fontSize) || 28;
      var col = (z.style && z.style.color) || '#ffffff';
      var src = zoneSrc(z);

      if (z.type === 'image') {
        el.innerHTML = src ? '<img src="' + C.esc(src) + '" style="object-fit:' + C.esc((z.style && z.style.objectFit) || 'cover') + '">' : '';
      } else if (z.type === 'video') {
        el.innerHTML = src ? '<video src="' + C.esc(src) + '" autoplay muted loop playsinline style="object-fit:' + C.esc((z.style && z.style.objectFit) || 'contain') + '"></video>' : '<span style="color:#64748b">🎬 No video assigned</span>';
      } else if (z.type === 'clock') {
        el.innerHTML = '<span class="js-clock" style="font-size:' + fs + 'px;color:' + C.esc(col) + ';font-weight:800;line-height:1">' + clockText() + '</span>';
      } else if (z.type === 'date') {
        el.innerHTML = '<span class="js-date" style="font-size:' + fs + 'px;color:' + C.esc(col) + ';font-weight:700;text-align:center">' + dateText() + '</span>';
      } else if (z.type === 'ticker') {
        el.innerHTML = '<div style="overflow:hidden;width:100%"><span class="ticker-track" style="font-size:' + fs + 'px;color:' + C.esc(col) + ';font-weight:600">' + C.esc(z.content || '') + C.esc(z.content || '') + '</span></div>';
      } else if (z.type === 'url') {
        el.innerHTML = src ? '<iframe src="' + C.esc(src) + '" title=""></iframe>' : '<span style="color:#64748b">🌐 No URL set</span>';
      } else if (z.type === 'weather') {
        el.innerHTML = '<span style="font-size:' + fs + 'px;color:' + C.esc(col) + ';font-weight:700">' + C.esc(z.content || '☀️ 28°C Sunny') + '</span>';
      } else if (z.type === 'shape') {
        el.innerHTML = '<span style="font-size:' + fs + 'px;color:' + C.esc(col) + ';font-weight:700">' + C.esc(z.content || '') + '</span>';
      } else {
        el.innerHTML = '<span style="font-size:' + fs + 'px;color:' + C.esc(col) + ';font-weight:' + ((z.style && z.style.fontWeight) || 600) + ';text-align:' + C.esc((z.style && z.style.align) || 'left') + ';white-space:pre-wrap;word-break:break-word;width:100%;padding:0 8px;line-height:1.25">' + C.esc(z.content || '') + '</span>';
      }
      stage.appendChild(el);
    });
    startClock();
  }

  function clockText() { return new Date().toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }); }
  function dateText() { return new Date().toLocaleDateString([], { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }); }
  function startClock() {
    if (state.clockTimer) clearInterval(state.clockTimer);
    state.clockTimer = setInterval(function () {
      document.querySelectorAll('.js-clock').forEach(function (n) { n.textContent = clockText(); });
      document.querySelectorAll('.js-date').forEach(function (n) { n.textContent = dateText(); });
    }, 1000);
  }

  /* ---------- Playlist ---------- */
  function playCurrent() {
    if (!state.bundle || !state.bundle.layouts || !state.bundle.layouts.length) { showWelcome(true); return; }
    showWelcome(false);
    var layouts = state.bundle.layouts;
    state.layoutIndex = ((state.layoutIndex % layouts.length) + layouts.length) % layouts.length;
    var layout = layouts[state.layoutIndex];
    renderLayout(layout);
    if (state.timer) clearTimeout(state.timer);
    state.timer = setTimeout(function () { state.layoutIndex++; playCurrent(); }, (layout.duration || 10) * 1000);
  }

  function applyBundle(bundle, source) {
    if (!bundle || !bundle.layouts) return;
    state.bundle = bundle;
    state.lastGoodAt = Date.now();
    $('#offlineBadge').style.display = 'none';
    // persist for offline playback
    C.lsSet(C.LS.published, bundle);
    playCurrent();
    toast('Content updated (' + (source || 'sync') + ')', 'ok');
  }

  function showWelcome(show) {
    $('#welcome').style.display = show ? 'grid' : 'none';
    if (show) { $('#stage').innerHTML = ''; if (state.timer) clearTimeout(state.timer); }
  }

  /* ---------- Connection ---------- */
  function setConn(mode, text) {
    state.mode = mode;
    $('#connDot').className = 'dot' + (mode === 'hub' ? ' on' : mode === 'demo' ? ' demo' : '');
    $('#connText').textContent = text;
  }

  function heartbeat() {
    if (state.mode !== 'hub') return;
    C.Hub.heartbeat({ id: C.getDeviceId(), name: C.getDeviceName(), code: C.pairingCode(), ua: navigator.userAgent.slice(0, 80), at: Date.now() }).catch(function () {
      $('#offlineBadge').style.display = 'block';
    });
  }

  function connectHub(url) {
    url = (url || $('#hubInput').value || $('#hubInput2').value || '').trim();
    if (!url) { toast('Enter the hub IP first', 'err'); return; }
    if (!/^https?:\/\//i.test(url)) url = 'http://' + url;
    C.setHubUrl(url);
    $('#hubInput').value = C.getHubUrl(); $('#hubInput2').value = C.getHubUrl();
    setConn('connecting', 'Connecting…');
    C.Hub.health().then(function () {
      setConn('hub', 'Connected • ' + C.getHubUrl());
      toast('Connected to hub ' + C.getHubUrl(), 'ok');
      C.Hub.getPublished().then(function (b) { if (b && b.layouts && b.layouts.length) applyBundle(b, 'hub'); else showWelcome(true); }).catch(function () { showWelcome(true); });
      if (state.unsub) state.unsub();
      state.unsub = C.Hub.subscribe(function (ev) {
        if (ev && ev.type === 'published') {
          C.Hub.getPublished().then(function (b) { applyBundle(b, 'hub push'); }).catch(function () {});
        }
      });
      heartbeat(); setInterval(heartbeat, 15000);
    }).catch(function (e) {
      setConn('demo', 'Hub unreachable — demo mode');
      toast('Hub unreachable: ' + e.message, 'err');
      // fall back to cached / demo content so the screen is never blank
      var cached = C.lsGet(C.LS.published, null);
      if (cached && cached.layouts && cached.layouts.length) applyBundle(cached, 'offline cache');
      else showWelcome(true);
    });
  }

  /* ---------- Controls auto-hide ---------- */
  var hideTimer = null;
  function pokeControls() {
    $('#controls').classList.add('show');
    clearTimeout(hideTimer);
    hideTimer = setTimeout(function () { $('#controls').classList.remove('show'); }, 4000);
  }

  function goFullscreen() {
    var el = document.documentElement;
    if (document.fullscreenElement) document.exitFullscreen();
    else if (el.requestFullscreen) el.requestFullscreen().catch(function () {});
  }

  /* ---------- Init ---------- */
  function init() {
    C.DemoSync.init();
    $('#pairCode').textContent = C.pairingCode();
    $('#devName').textContent = C.getDeviceName();
    $('#devId').textContent = C.getDeviceId();
    $('#hubInput').value = C.getHubUrl() || '';
    $('#hubInput2').value = C.getHubUrl() || '';

    // Demo sync (same-device Sender → Receiver)
    C.DemoSync.onPublish(function (bundle) { applyBundle(bundle, 'demo sync'); });

    // Try hub first if configured, else demo content
    if (C.getHubUrl()) {
      setConn('connecting', 'Connecting…');
      connectHub(C.getHubUrl());
    } else {
      setConn('demo', 'Demo mode — open Sender to publish');
      var cached = C.lsGet(C.LS.published, null);
      if (cached && cached.layouts && cached.layouts.length) applyBundle(cached, 'cache');
      else showWelcome(true);
    }

    $('#connectBtn').addEventListener('click', function () { connectHub(); });
    $('#connectBtn2').addEventListener('click', function () { connectHub(); });
    $('#hubInput').addEventListener('keydown', function (e) { if (e.key === 'Enter') connectHub(); });
    $('#hubInput2').addEventListener('keydown', function (e) { if (e.key === 'Enter') connectHub(); });
    $('#demoBtn').addEventListener('click', function () {
      C.setHubUrl(''); $('#hubInput').value = ''; $('#hubInput2').value = '';
      setConn('demo', 'Demo mode');
      applyBundle(C.demoBundle(), 'demo content');
    });
    $('#fsBtn').addEventListener('click', goFullscreen);
    $('#fsBtn2').addEventListener('click', goFullscreen);
    $('#reloadBtn').addEventListener('click', function () { location.reload(); });
    $('#hideBtn').addEventListener('click', function () { $('#controls').classList.remove('show'); });

    document.addEventListener('mousemove', pokeControls);
    document.addEventListener('touchstart', pokeControls, { passive: true });
    pokeControls();

    // Wake lock (Android Chrome) — keep screen on
    if ('wakeLock' in navigator) {
      navigator.wakeLock.request('screen').catch(function () {});
      document.addEventListener('visibilitychange', function () {
        if (document.visibilityState === 'visible') navigator.wakeLock.request('screen').catch(function () {});
      });
    }
  }

  document.addEventListener('DOMContentLoaded', init);
})();
