/* ============================================================
   CmsSignage — Shared Core
   Used by BOTH Sender (CMS) and Receiver (Player).
   - Data model (Layout / Zone / Media)
   - Hub client (IP-based connection to server/server.js)
   - Demo fallback (BroadcastChannel + localStorage) so the
     apps work instantly on one device without a server.
   No external dependencies — works offline on LAN.
   ============================================================ */
(function (global) {
  'use strict';

  var CHANNEL = 'cms_signage_v1';
  var LS = {
    hubUrl: 'cms_hub_url',
    published: 'cms_published_v1',
    layouts: 'cms_layouts_v1',
    media: 'cms_media_v1',
    deviceId: 'cms_device_id',
    deviceName: 'cms_device_name',
    senderDraft: 'cms_sender_draft_v1'
  };

  function uid(prefix) {
    return (prefix || 'id') + '_' + Date.now().toString(36) + '_' + Math.random().toString(36).slice(2, 8);
  }
  function clamp(n, min, max) { return Math.max(min, Math.min(max, n)); }
  function esc(s) {
    return String(s == null ? '' : s).replace(/[&<>"']/g, function (c) {
      return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
    });
  }
  function fmtBytes(b) {
    if (!b && b !== 0) return '';
    if (b < 1024) return b + ' B';
    if (b < 1024 * 1024) return (b / 1024).toFixed(1) + ' KB';
    return (b / (1024 * 1024)).toFixed(1) + ' MB';
  }
  function fmtTime(ts) {
    try { return new Date(ts).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }); } catch (e) { return ''; }
  }
  function deepClone(o) { return JSON.parse(JSON.stringify(o)); }

  /* ---------------- Default / demo content ---------------- */
  function defaultLayout(name) {
    return {
      id: uid('layout'),
      name: name || 'Untitled Layout',
      width: 1920, height: 1080,
      background: { type: 'color', value: '#0f172a' },
      duration: 10,
      zones: [],
      updatedAt: Date.now()
    };
  }

  function demoBundle() {
    var now = Date.now();
    var layouts = [
      {
        id: 'demo_layout_1', name: 'Welcome Screen', width: 1920, height: 1080,
        background: { type: 'gradient', value: 'linear-gradient(135deg,#0f172a 0%,#1e3a5f 55%,#0ea5e9 130%)' },
        duration: 12,
        zones: [
          { id: 'z1', type: 'text', x: 5, y: 8, w: 90, h: 18, content: 'WELCOME', style: { fontSize: 72, color: '#ffffff', bg: 'transparent', align: 'center', fontWeight: 800, opacity: 1, borderRadius: 0 } },
          { id: 'z2', type: 'text', x: 10, y: 28, w: 80, h: 12, content: 'Digital Signage • Live from CmsSignage', style: { fontSize: 32, color: '#bae6fd', bg: 'transparent', align: 'center', fontWeight: 500, opacity: 1, borderRadius: 0 } },
          { id: 'z3', type: 'clock', x: 38, y: 45, w: 24, h: 14, content: '', style: { fontSize: 64, color: '#ffffff', bg: 'rgba(255,255,255,0.08)', align: 'center', fontWeight: 700, opacity: 1, borderRadius: 16 } },
          { id: 'z4', type: 'ticker', x: 0, y: 92, w: 100, h: 8, content: 'CmsSignage  •  Sender → Receiver over LAN IP  •  Upload content in the Sender app and publish to this screen  •  Works on Windows & Android  •  ', style: { fontSize: 22, color: '#ffffff', bg: '#0284c7', align: 'left', fontWeight: 600, opacity: 1, borderRadius: 0 } }
        ],
        updatedAt: now
      },
      {
        id: 'demo_layout_2', name: 'Info Split', width: 1920, height: 1080,
        background: { type: 'color', value: '#ffffff' },
        duration: 12,
        zones: [
          { id: 'z5', type: 'text', x: 4, y: 6, w: 52, h: 14, content: 'Today’s Schedule', style: { fontSize: 44, color: '#0f172a', bg: 'transparent', align: 'left', fontWeight: 800, opacity: 1, borderRadius: 0 } },
          { id: 'z6', type: 'text', x: 4, y: 22, w: 52, h: 60, content: '09:00  —  Opening & Welcome\n10:30  —  Keynote Session\n13:00  —  Lunch Break\n14:00  —  Product Showcase\n16:30  —  Q&A and Closing', style: { fontSize: 30, color: '#334155', bg: '#f1f5f9', align: 'left', fontWeight: 500, opacity: 1, borderRadius: 12 } },
          { id: 'z7', type: 'date', x: 60, y: 6, w: 36, h: 10, content: '', style: { fontSize: 28, color: '#ffffff', bg: '#0f172a', align: 'center', fontWeight: 700, opacity: 1, borderRadius: 12 } },
          { id: 'z8', type: 'shape', x: 60, y: 20, w: 36, h: 62, content: '', style: { fontSize: 20, color: '#ffffff', bg: '#0ea5e9', align: 'center', fontWeight: 700, opacity: 1, borderRadius: 16 } }
        ],
        updatedAt: now
      }
    ];
    return { layouts: layouts, media: [], publishedAt: now, version: 1 };
  }

  function templates() {
    return [
      { id: 'tpl_full', name: 'Full Screen', desc: 'One big zone', build: function () {
        return [{ type: 'image', x: 0, y: 0, w: 100, h: 100, content: '', style: { fontSize: 24, color: '#fff', bg: 'transparent', align: 'center', fontWeight: 600, opacity: 1, borderRadius: 0, objectFit: 'cover' } }];
      }},
      { id: 'tpl_split', name: 'Split 50/50', desc: 'Text left, media right', build: function () {
        return [
          { type: 'text', x: 4, y: 10, w: 44, h: 80, content: 'Headline', style: { fontSize: 48, color: '#0f172a', bg: '#f1f5f9', align: 'left', fontWeight: 800, opacity: 1, borderRadius: 12 } },
          { type: 'image', x: 52, y: 10, w: 44, h: 80, content: '', style: { fontSize: 24, color: '#fff', bg: '#e2e8f0', align: 'center', fontWeight: 600, opacity: 1, borderRadius: 12, objectFit: 'cover' } }
        ];
      }},
      { id: 'tpl_header', name: 'Header + Content + Ticker', desc: 'Classic signage', build: function () {
        return [
          { type: 'text', x: 0, y: 0, w: 100, h: 14, content: 'HEADER', style: { fontSize: 40, color: '#ffffff', bg: '#0f172a', align: 'center', fontWeight: 800, opacity: 1, borderRadius: 0 } },
          { type: 'image', x: 4, y: 18, w: 92, h: 70, content: '', style: { fontSize: 24, color: '#fff', bg: '#e2e8f0', align: 'center', fontWeight: 600, opacity: 1, borderRadius: 12, objectFit: 'cover' } },
          { type: 'ticker', x: 0, y: 92, w: 100, h: 8, content: 'Breaking news • ', style: { fontSize: 22, color: '#ffffff', bg: '#dc2626', align: 'left', fontWeight: 600, opacity: 1, borderRadius: 0 } }
        ];
      }},
      { id: 'tpl_grid4', name: '4-Grid', desc: 'Four equal tiles', build: function () {
        var zs = [];
        [[2, 4], [51, 4], [2, 51], [51, 51]].forEach(function (p, i) {
          zs.push({ type: 'image', x: p[0], y: p[1], w: 47, h: 45, content: '', style: { fontSize: 24, color: '#fff', bg: ['#0ea5e9', '#8b5cf6', '#10b981', '#f59e0b'][i], align: 'center', fontWeight: 700, opacity: 1, borderRadius: 12, objectFit: 'cover' } });
        });
        return zs;
      }},
      { id: 'tpl_clock', name: 'Clock Board', desc: 'Clock + date + text', build: function () {
        return [
          { type: 'clock', x: 25, y: 15, w: 50, h: 30, content: '', style: { fontSize: 96, color: '#ffffff', bg: '#0f172a', align: 'center', fontWeight: 800, opacity: 1, borderRadius: 20 } },
          { type: 'date', x: 25, y: 50, w: 50, h: 12, content: '', style: { fontSize: 36, color: '#0f172a', bg: '#e2e8f0', align: 'center', fontWeight: 700, opacity: 1, borderRadius: 12 } },
          { type: 'text', x: 15, y: 68, w: 70, h: 20, content: 'Welcome — please check in at reception', style: { fontSize: 30, color: '#334155', bg: 'transparent', align: 'center', fontWeight: 600, opacity: 1, borderRadius: 0 } }
        ];
      }},
      { id: 'tpl_video', name: 'Video Wall', desc: 'Full-screen video', build: function () {
        return [{ type: 'video', x: 0, y: 0, w: 100, h: 100, content: '', style: { fontSize: 24, color: '#fff', bg: '#000000', align: 'center', fontWeight: 600, opacity: 1, borderRadius: 0, objectFit: 'contain' } }];
      }}
    ];
  }

  /* ---------------- Storage helpers ---------------- */
  function lsGet(key, fallback) {
    try { var v = localStorage.getItem(key); return v ? JSON.parse(v) : fallback; } catch (e) { return fallback; }
  }
  function lsSet(key, val) {
    try { localStorage.setItem(key, JSON.stringify(val)); return true; } catch (e) { return false; }
  }

  function getDeviceId() {
    var id = lsGet(LS.deviceId, null);
    if (!id) { id = uid('dev'); lsSet(LS.deviceId, id); }
    return id;
  }
  function getDeviceName() { return lsGet(LS.deviceName, 'Display-' + getDeviceId().slice(-4).toUpperCase()); }
  function setDeviceName(n) { lsSet(LS.deviceName, n); }
  function pairingCode() {
    var id = getDeviceId();
    var h = 0; for (var i = 0; i < id.length; i++) h = (h * 31 + id.charCodeAt(i)) >>> 0;
    return String(1000 + (h % 9000));
  }

  function getHubUrl() {
    var u = lsGet(LS.hubUrl, '');
    if (u) return u.replace(/\/$/, '');
    // If served by the hub itself, use same origin
    if (location.port === '8080' || location.hostname === 'localhost' || /^\d+\.\d+\.\d+\.\d+$/.test(location.hostname) ||
        (location.protocol.indexOf('http') === 0 && /\/(sender|receiver)(\/|$)/.test(location.pathname))) {
      return location.origin;
    }
    return '';
  }
  function setHubUrl(u) { lsSet(LS.hubUrl, u || ''); }

  /* ---------------- Hub client (IP connection) ---------------- */
  var Hub = {
    base: function () { return getHubUrl(); },
    request: function (method, path, body) {
      var base = this.base();
      if (!base) return Promise.reject(new Error('No hub IP set. Enter the PC IP:port (e.g. http://192.168.1.10:8080).'));
      var opts = { method: method, headers: { 'Content-Type': 'application/json' } };
      if (body !== undefined) opts.body = JSON.stringify(body);
      return fetch(base + path, opts).then(function (r) {
        return r.text().then(function (t) {
          var data; try { data = JSON.parse(t); } catch (e) { data = { raw: t }; }
          if (!r.ok) throw new Error((data && data.error) || ('HTTP ' + r.status));
          return data;
        });
      });
    },
    health: function () { return this.request('GET', '/api/health'); },
    getPublished: function () { return this.request('GET', '/api/published'); },
    publish: function (bundle) { return this.request('POST', '/api/publish', bundle); },
    heartbeat: function (info) { return this.request('POST', '/api/heartbeat', info); },
    getReceivers: function () { return this.request('GET', '/api/receivers'); },
    getLayouts: function () { return this.request('GET', '/api/layouts'); },
    saveLayout: function (layout) { return this.request('POST', '/api/layouts', layout); },
    deleteLayout: function (id) { return this.request('DELETE', '/api/layouts/' + encodeURIComponent(id)); },
    // Server-Sent Events live push; returns an unsubscribe function
    subscribe: function (onEvent) {
      var base = this.base();
      if (!base) return function () {};
      var es = new EventSource(base + '/api/events');
      es.onmessage = function (e) {
        try { onEvent(JSON.parse(e.data)); } catch (err) {}
      };
      es.onerror = function () { /* browser auto-reconnects */ };
      return function () { try { es.close(); } catch (e) {} };
    }
  };

  /* ---------------- Demo sync (no server needed) ---------------- */
  var DemoSync = {
    bc: null,
    listeners: [],
    init: function () {
      var self = this;
      if ('BroadcastChannel' in window) {
        this.bc = new BroadcastChannel(CHANNEL);
        this.bc.onmessage = function (e) { self._emit(e.data); };
      }
      window.addEventListener('storage', function (e) {
        if (e.key === LS.published && e.newValue) {
          try { self._emit(JSON.parse(e.newValue)); } catch (err) {}
        }
      });
    },
    _emit: function (bundle) { this.listeners.slice().forEach(function (fn) { fn(bundle); }); },
    onPublish: function (fn) { this.listeners.push(fn); },
    publish: function (bundle) {
      lsSet(LS.published, bundle);
      if (this.bc) this.bc.postMessage(bundle);
      this._emit(bundle);
    },
    getPublished: function () {
      return lsGet(LS.published, null) || demoBundle();
    }
  };

  /* ---------------- Zone factory ---------------- */
  function newZone(type) {
    var base = {
      id: uid('zone'), type: type, x: 10, y: 10, w: 40, h: 30,
      content: '', mediaId: '',
      style: { fontSize: 32, color: '#ffffff', bg: '#0ea5e9', align: 'center', fontWeight: 700, opacity: 1, borderRadius: 12, objectFit: 'cover' }
    };
    if (type === 'text') { base.content = 'Double-click to edit text'; base.style.bg = 'transparent'; base.style.color = '#0f172a'; base.style.align = 'left'; base.w = 60; base.h = 20; }
    if (type === 'image') { base.w = 50; base.h = 50; base.style.bg = '#e2e8f0'; }
    if (type === 'video') { base.w = 60; base.h = 60; base.style.bg = '#000000'; base.style.objectFit = 'contain'; }
    if (type === 'clock') { base.w = 30; base.h = 15; base.style.fontSize = 56; base.style.bg = '#0f172a'; }
    if (type === 'date') { base.w = 30; base.h = 10; base.style.fontSize = 28; base.style.bg = '#e2e8f0'; base.style.color = '#0f172a'; }
    if (type === 'ticker') { base.x = 0; base.y = 92; base.w = 100; base.h = 8; base.content = 'Ticker text — edit me • '; base.style.fontSize = 22; base.style.bg = '#dc2626'; base.style.align = 'left'; base.style.borderRadius = 0; }
    if (type === 'url') { base.w = 60; base.h = 60; base.content = 'https://example.com'; base.style.bg = '#ffffff'; }
    if (type === 'shape') { base.w = 30; base.h = 30; base.style.bg = '#8b5cf6'; }
    if (type === 'weather') { base.w = 30; base.h = 20; base.style.fontSize = 28; base.style.bg = '#0ea5e9'; }
    return base;
  }

  /* ---------------- File → dataURL ---------------- */
  function fileToDataUrl(file) {
    return new Promise(function (resolve, reject) {
      var r = new FileReader();
      r.onload = function () { resolve(r.result); };
      r.onerror = reject;
      r.readAsDataURL(file);
    });
  }
  function mediaTypeOf(file) {
    if (file.type.indexOf('video') === 0) return 'video';
    if (file.type.indexOf('audio') === 0) return 'audio';
    if (file.type.indexOf('image') === 0) return 'image';
    return 'file';
  }

  global.CmsSignage = {
    uid: uid, clamp: clamp, esc: esc, fmtBytes: fmtBytes, fmtTime: fmtTime, deepClone: deepClone,
    LS: LS, defaultLayout: defaultLayout, demoBundle: demoBundle, templates: templates,
    lsGet: lsGet, lsSet: lsSet, getDeviceId: getDeviceId, getDeviceName: getDeviceName,
    setDeviceName: setDeviceName, pairingCode: pairingCode,
    getHubUrl: getHubUrl, setHubUrl: setHubUrl, Hub: Hub, DemoSync: DemoSync,
    newZone: newZone, fileToDataUrl: fileToDataUrl, mediaTypeOf: mediaTypeOf
  };
})(window);
