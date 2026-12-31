/* CmsSignage Sender — CMS + Layout Builder */
(function () {
  'use strict';
  var C = window.CmsSignage;
  var $ = function (s) { return document.querySelector(s); };
  var $$ = function (s) { return Array.prototype.slice.call(document.querySelectorAll(s)); };

  var state = {
    layouts: [], media: [], currentId: null, selectedZoneId: null,
    mode: 'demo', // 'hub' | 'demo'
    receivers: [], unsub: null, lastPublished: null
  };

  /* ---------- Toast ---------- */
  var toastTimer = null;
  function toast(msg, kind) {
    var t = $('#toast');
    t.textContent = msg;
    t.className = 'show ' + (kind || '');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { t.className = ''; }, 3200);
  }

  /* ---------- State helpers ---------- */
  function currentLayout() {
    return state.layouts.find(function (l) { return l.id === state.currentId; }) || state.layouts[0] || null;
  }
  function selectedZone() {
    var l = currentLayout(); if (!l) return null;
    return l.zones.find(function (z) { return z.id === state.selectedZoneId; }) || null;
  }
  function resolveMedia(zone) {
    if (!zone) return null;
    if (zone.mediaId) {
      var m = state.media.find(function (x) { return x.id === zone.mediaId; });
      if (m) return m;
    }
    return null;
  }
  function zoneSrc(zone) {
    var m = resolveMedia(zone);
    if (m) return m.dataUrl || m.url || '';
    return zone.content || '';
  }

  function saveDraft() {
    C.lsSet(C.LS.senderDraft, { layouts: state.layouts, media: state.media, currentId: state.currentId, savedAt: Date.now() });
    C.lsSet(C.LS.layouts, state.layouts);
    // media may be large — try, ignore quota errors
    C.lsSet(C.LS.media, state.media);
    renderCounts();
  }

  function loadDraft() {
    var d = C.lsGet(C.LS.senderDraft, null);
    if (d && d.layouts && d.layouts.length) {
      state.layouts = d.layouts; state.media = d.media || []; state.currentId = d.currentId || d.layouts[0].id;
      return true;
    }
    var demo = C.demoBundle();
    state.layouts = demo.layouts; state.media = demo.media; state.currentId = demo.layouts[0].id;
    return false;
  }

  /* ---------- Rendering: lists ---------- */
  function renderLayoutList() {
    var el = $('#layoutList'); el.innerHTML = '';
    state.layouts.forEach(function (l) {
      var div = document.createElement('div');
      div.className = 'layout-item' + (l.id === state.currentId ? ' active' : '');
      div.innerHTML = '<div style="flex:1;min-width:0"><div class="name">' + C.esc(l.name) + '</div><div class="meta">' + l.zones.length + ' zones • ' + l.duration + 's</div></div>' +
        '<button class="icon-btn" title="Duplicate">⧉</button><button class="icon-btn" title="Delete">🗑</button>';
      div.addEventListener('click', function () { state.currentId = l.id; state.selectedZoneId = null; saveDraft(); renderAll(); });
      var btns = div.querySelectorAll('button');
      btns[0].addEventListener('click', function (e) {
        e.stopPropagation();
        var copy = C.deepClone(l); copy.id = C.uid('layout'); copy.name = l.name + ' copy';
        copy.zones.forEach(function (z) { z.id = C.uid('zone'); });
        state.layouts.push(copy); state.currentId = copy.id; saveDraft(); renderAll(); toast('Layout duplicated', 'ok');
      });
      btns[1].addEventListener('click', function (e) {
        e.stopPropagation();
        if (state.layouts.length <= 1) { toast('Keep at least one layout', 'err'); return; }
        state.layouts = state.layouts.filter(function (x) { return x.id !== l.id; });
        if (state.currentId === l.id) state.currentId = state.layouts[0].id;
        saveDraft(); renderAll(); toast('Layout deleted');
      });
      el.appendChild(div);
    });
    var sel = $('#layoutSelect'); sel.innerHTML = '';
    state.layouts.forEach(function (l) {
      var o = document.createElement('option'); o.value = l.id; o.textContent = l.name; sel.appendChild(o);
    });
    sel.value = state.currentId;
    renderCounts();
  }

  function renderCounts() {
    $('#kvLayouts').textContent = state.layouts.length;
    $('#kvMedia').textContent = state.media.length;
    $('#kvPublished').textContent = state.lastPublished ? C.fmtTime(state.lastPublished) : '—';
  }

  function renderMedia() {
    var el = $('#mediaGrid'); el.innerHTML = '';
    if (!state.media.length) { el.innerHTML = '<p style="color:var(--muted);font-size:13px;grid-column:1/-1">No media yet. Upload images or videos above.</p>'; return; }
    var sel = selectedZone();
    state.media.forEach(function (m) {
      var card = document.createElement('div');
      card.className = 'media-card' + (sel && sel.mediaId === m.id ? ' selected' : '');
      var thumb = m.type === 'video'
        ? '<video src="' + C.esc(m.dataUrl || m.url || '') + '" muted preload="metadata"></video>'
        : (m.type === 'image' ? '<img src="' + C.esc(m.dataUrl || m.url || '') + '" alt="">' : '<div style="height:74px;display:grid;place-items:center;font-size:26px;background:#16233f">🎵</div>');
      card.innerHTML = thumb + '<div class="mname">' + C.esc(m.name) + '</div>';
      card.title = 'Click to assign to selected zone';
      card.addEventListener('click', function () {
        var z = selectedZone();
        if (!z) { toast('Select a zone first (or add Image/Video)', 'err'); return; }
        z.mediaId = m.id; z.content = '';
        saveDraft(); renderAll(); toast('Assigned "' + m.name + '" to zone', 'ok');
      });
      el.appendChild(card);
    });
  }

  function renderTemplates() {
    var el = $('#templateList'); el.innerHTML = '';
    C.templates().forEach(function (t) {
      var d = document.createElement('div');
      d.className = 'tpl-card';
      d.innerHTML = '<b>' + C.esc(t.name) + '</b><span>' + C.esc(t.desc) + ' — click to apply</span>';
      d.addEventListener('click', function () {
        var l = currentLayout(); if (!l) return;
        l.zones = t.build().map(function (z) { z.id = C.uid('zone'); return z; });
        state.selectedZoneId = l.zones[0] ? l.zones[0].id : null;
        saveDraft(); renderAll(); toast('Template "' + t.name + '" applied', 'ok');
      });
      el.appendChild(d);
    });
  }

  /* ---------- Rendering: canvas ---------- */
  function renderCanvas() {
    var canvas = $('#canvas');
    var l = currentLayout();
    // clear zones
    Array.prototype.slice.call(canvas.querySelectorAll('.zone')).forEach(function (n) { n.remove(); });
    if (!l) { $('#emptyCanvas').style.display = 'grid'; return; }
    // background
    if (l.background.type === 'gradient') canvas.style.background = l.background.value;
    else if (l.background.type === 'image') canvas.style.background = '#0f172a';
    else canvas.style.background = l.background.value || '#0f172a';
    $('#emptyCanvas').style.display = l.zones.length ? 'none' : 'grid';
    // canvas size label
    var cs = $('#canvasSize');
    var want = l.width + 'x' + l.height;
    if (Array.prototype.some.call(cs.options, function (o) { return o.value === want; })) cs.value = want;

    l.zones.forEach(function (z) {
      var el = document.createElement('div');
      el.className = 'zone' + (z.id === state.selectedZoneId ? ' selected' : '');
      el.dataset.id = z.id;
      el.style.left = z.x + '%'; el.style.top = z.y + '%';
      el.style.width = z.w + '%'; el.style.height = z.h + '%';
      el.style.background = (z.style && z.style.bg) || 'transparent';
      el.style.opacity = (z.style && z.style.opacity != null ? z.style.opacity : 1);
      el.style.borderRadius = ((z.style && z.style.borderRadius) || 0) + 'px';

      var inner = '';
      var src = zoneSrc(z);
      if (z.type === 'image') {
        inner = src ? '<img src="' + C.esc(src) + '" style="object-fit:' + C.esc((z.style && z.style.objectFit) || 'cover') + '">' : '<span style="color:#64748b;font-size:13px">🖼 Image — assign media →</span>';
      } else if (z.type === 'video') {
        inner = src ? '<video src="' + C.esc(src) + '" muted loop autoplay playsinline style="object-fit:' + C.esc((z.style && z.style.objectFit) || 'contain') + '"></video>' : '<span style="color:#94a3b8;font-size:13px">🎬 Video — assign media →</span>';
      } else if (z.type === 'clock') {
        inner = '<span style="font-size:' + ((z.style && z.style.fontSize) || 48) + 'px;color:' + C.esc((z.style && z.style.color) || '#fff') + ';font-weight:800">' + new Date().toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) + '</span>';
      } else if (z.type === 'date') {
        inner = '<span style="font-size:' + ((z.style && z.style.fontSize) || 24) + 'px;color:' + C.esc((z.style && z.style.color) || '#0f172a') + ';font-weight:700">' + new Date().toLocaleDateString([], { weekday: 'long', day: 'numeric', month: 'long' }) + '</span>';
      } else if (z.type === 'url') {
        inner = src ? '<iframe src="' + C.esc(src) + '" style="width:100%;height:100%;border:0;background:#fff" title=""></iframe>' : '<span style="color:#64748b;font-size:13px">🌐 Web URL — set in properties →</span>';
      } else if (z.type === 'weather') {
        inner = '<span style="font-size:' + ((z.style && z.style.fontSize) || 28) + 'px;color:' + C.esc((z.style && z.style.color) || '#fff') + ';font-weight:700">☀️ 28°C Sunny</span>';
      } else if (z.type === 'ticker') {
        inner = '<span style="font-size:' + ((z.style && z.style.fontSize) || 20) + 'px;color:' + C.esc((z.style && z.style.color) || '#fff') + ';font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">' + C.esc(z.content || 'Ticker') + '</span>';
      } else if (z.type === 'shape') {
        inner = '<span style="color:' + C.esc((z.style && z.style.color) || '#fff') + ';font-weight:700;font-size:14px">' + C.esc(z.content || '') + '</span>';
      } else {
        inner = '<span style="font-size:' + ((z.style && z.style.fontSize) || 28) + 'px;color:' + C.esc((z.style && z.style.color) || '#fff') + ';font-weight:' + ((z.style && z.style.fontWeight) || 600) + ';text-align:' + C.esc((z.style && z.style.align) || 'left') + ';white-space:pre-wrap;word-break:break-word;width:100%">' + C.esc(z.content || 'Text') + '</span>';
      }
      el.innerHTML = '<div class="zlabel">' + C.esc(z.type.toUpperCase()) + (z.content && z.type === 'text' ? ' • ' + C.esc(z.content.slice(0, 24)) : '') + '</div>' +
        '<div class="zcontent">' + inner + '</div>' +
        '<button class="del" title="Delete zone">×</button><div class="resize">↘</div>';

      el.addEventListener('pointerdown', function (e) {
        if (e.target.classList.contains('del')) return;
        state.selectedZoneId = z.id;
        renderCanvas(); renderProps(); renderMedia();
        startDrag(e, z, el, e.target.classList.contains('resize'));
      });
      el.querySelector('.del').addEventListener('click', function (e) {
        e.stopPropagation();
        var lay = currentLayout();
        lay.zones = lay.zones.filter(function (x) { return x.id !== z.id; });
        if (state.selectedZoneId === z.id) state.selectedZoneId = null;
        saveDraft(); renderAll(); toast('Zone deleted');
      });
      canvas.appendChild(el);
    });
  }

  /* Drag + resize (percent-based, works with touch) */
  function startDrag(e, zone, el, isResize) {
    e.preventDefault();
    var canvas = $('#canvas');
    var rect = canvas.getBoundingClientRect();
    var startX = e.clientX, startY = e.clientY;
    var orig = { x: zone.x, y: zone.y, w: zone.w, h: zone.h };
    function move(ev) {
      var dx = (ev.clientX - startX) / rect.width * 100;
      var dy = (ev.clientY - startY) / rect.height * 100;
      if (isResize) {
        zone.w = C.clamp(orig.w + dx, 4, 100 - zone.x);
        zone.h = C.clamp(orig.h + dy, 4, 100 - zone.y);
      } else {
        zone.x = C.clamp(orig.x + dx, 0, 100 - zone.w);
        zone.y = C.clamp(orig.y + dy, 0, 100 - zone.h);
      }
      el.style.left = zone.x + '%'; el.style.top = zone.y + '%';
      el.style.width = zone.w + '%'; el.style.height = zone.h + '%';
      syncPosInputs(zone);
    }
    function up() {
      window.removeEventListener('pointermove', move);
      window.removeEventListener('pointerup', up);
      saveDraft(); renderProps();
    }
    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', up);
  }
  function syncPosInputs(zone) {
    var set = function (id, v) { var n = document.getElementById(id); if (n) { n.value = Math.round(v); var s = n.nextElementSibling; if (s && s.classList.contains('range-val')) s.textContent = Math.round(v) + '%'; } };
    set('p_x', zone.x); set('p_y', zone.y); set('p_w', zone.w); set('p_h', zone.h);
  }

  /* ---------- Rendering: properties ---------- */
  function renderProps() {
    var body = $('#propsBody');
    var l = currentLayout();
    if (!l) { body.innerHTML = '<p style="color:var(--muted)">No layout.</p>'; return; }
    var z = selectedZone();
    var html = '';

    html += '<h3>Layout settings</h3>';
    html += '<div class="field"><label>Name</label><input type="text" id="l_name" value="' + C.esc(l.name) + '"></div>';
    html += '<div class="field"><label>Background type</label><select id="l_bgtype">' +
      '<option value="color"' + (l.background.type === 'color' ? ' selected' : '') + '>Solid color</option>' +
      '<option value="gradient"' + (l.background.type === 'gradient' ? ' selected' : '') + '>Gradient</option></select></div>';
    html += '<div class="field"><label>Background value</label><input type="text" id="l_bg" value="' + C.esc(l.background.value) + '"></div>';
    html += '<div class="field"><label>Play duration (seconds)</label><input type="number" id="l_dur" min="2" max="300" value="' + l.duration + '"></div>';

    if (!z) {
      html += '<h3>Zone</h3><p style="color:var(--muted);font-size:13px;line-height:1.6">No zone selected. Click a zone on the canvas, or add a widget below the canvas.</p>';
      body.innerHTML = html;
      bindLayoutProps(l);
      return;
    }

    html += '<h3>Zone — ' + C.esc(z.type) + '</h3>';
    if (z.type === 'text' || z.type === 'ticker' || z.type === 'shape') {
      html += '<div class="field"><label>Text content</label><textarea id="p_content">' + C.esc(z.content) + '</textarea></div>';
    }
    if (z.type === 'url') {
      html += '<div class="field"><label>Web URL</label><input type="text" id="p_content" value="' + C.esc(z.content) + '" placeholder="https://…"></div>';
    }
    if (z.type === 'image' || z.type === 'video') {
      var m = resolveMedia(z);
      html += '<div class="field"><label>Assigned media</label><input type="text" value="' + C.esc(m ? m.name : '(none — pick in Media tab)') + '" disabled></div>';
      html += '<div class="field"><label>Fit</label><select id="p_fit"><option value="cover"' + ((z.style.objectFit === 'cover') ? ' selected' : '') + '>Cover (fill)</option><option value="contain"' + ((z.style.objectFit === 'contain') ? ' selected' : '') + '>Contain (fit)</option></select></div>';
    }
    if (z.type === 'weather') {
      html += '<div class="field"><label>Weather text (demo)</label><input type="text" id="p_content" value="' + C.esc(z.content || '☀️ 28°C Sunny') + '"></div>';
    }

    html += '<div class="field"><label>Position &amp; size (%)</label>' +
      '<div class="row"><div><input type="range" id="p_x" min="0" max="100" value="' + Math.round(z.x) + '"><span class="range-val">' + Math.round(z.x) + '%</span></div>' +
      '<div><input type="range" id="p_y" min="0" max="100" value="' + Math.round(z.y) + '"><span class="range-val">' + Math.round(z.y) + '%</span></div></div>' +
      '<div class="row"><div><input type="range" id="p_w" min="4" max="100" value="' + Math.round(z.w) + '"><span class="range-val">' + Math.round(z.w) + '%</span></div>' +
      '<div><input type="range" id="p_h" min="4" max="100" value="' + Math.round(z.h) + '"><span class="range-val">' + Math.round(z.h) + '%</span></div></div></div>';

    html += '<div class="field"><label>Font size</label><input type="range" id="p_fs" min="10" max="160" value="' + ((z.style && z.style.fontSize) || 28) + '"><span class="range-val">' + ((z.style && z.style.fontSize) || 28) + 'px</span></div>';
    html += '<div class="field"><label>Text color</label><input type="color" id="p_color" value="' + C.esc((z.style && z.style.color) || '#ffffff') + '"></div>';
    html += '<div class="field"><label>Background</label><input type="text" id="p_bg" value="' + C.esc((z.style && z.style.bg) || 'transparent') + '" placeholder="transparent, #0ea5e9, rgba(...)"></div>';
    html += '<div class="field"><label>Align</label><select id="p_align">' +
      ['left', 'center', 'right'].map(function (a) { return '<option value="' + a + '"' + (((z.style && z.style.align) || 'center') === a ? ' selected' : '') + '>' + a + '</option>'; }).join('') + '</select></div>';
    html += '<div class="field"><label>Opacity</label><input type="range" id="p_op" min="0" max="100" value="' + Math.round(((z.style && z.style.opacity != null ? z.style.opacity : 1)) * 100) + '"><span class="range-val">' + Math.round(((z.style && z.style.opacity != null ? z.style.opacity : 1)) * 100) + '%</span></div>';
    html += '<div class="field"><label>Corner radius (px)</label><input type="range" id="p_rad" min="0" max="40" value="' + ((z.style && z.style.borderRadius) || 0) + '"><span class="range-val">' + ((z.style && z.style.borderRadius) || 0) + 'px</span></div>';
    html += '<button class="btn danger" id="p_delete" style="width:100%">🗑 Delete zone</button>';

    body.innerHTML = html;
    bindLayoutProps(l);
    bindZoneProps(z);
  }

  function bindLayoutProps(l) {
    var on = function (id, ev, fn) { var n = document.getElementById(id); if (n) n.addEventListener(ev, fn); };
    on('l_name', 'input', function () { l.name = this.value; l.updatedAt = Date.now(); saveDraft(); renderLayoutList(); });
    on('l_bgtype', 'change', function () { l.background.type = this.value; l.updatedAt = Date.now(); saveDraft(); renderCanvas(); });
    on('l_bg', 'input', function () { l.background.value = this.value; l.updatedAt = Date.now(); saveDraft(); renderCanvas(); });
    on('l_dur', 'input', function () { l.duration = C.clamp(parseInt(this.value, 10) || 10, 2, 300); l.updatedAt = Date.now(); saveDraft(); renderLayoutList(); });
  }

  function bindZoneProps(z) {
    var on = function (id, ev, fn) { var n = document.getElementById(id); if (n) n.addEventListener(ev, fn); };
    var upd = function () { z.updatedAt = Date.now(); saveDraft(); renderCanvas(); };
    on('p_content', 'input', function () { z.content = this.value; upd(); });
    on('p_fit', 'change', function () { z.style.objectFit = this.value; upd(); });
    [['p_x', 'x'], ['p_y', 'y'], ['p_w', 'w'], ['p_h', 'h']].forEach(function (pair) {
      on(pair[0], 'input', function () { z[pair[1]] = parseInt(this.value, 10); this.nextElementSibling.textContent = this.value + '%'; upd(); });
    });
    on('p_fs', 'input', function () { z.style.fontSize = parseInt(this.value, 10); this.nextElementSibling.textContent = this.value + 'px'; upd(); });
    on('p_color', 'input', function () { z.style.color = this.value; upd(); });
    on('p_bg', 'input', function () { z.style.bg = this.value; upd(); });
    on('p_align', 'change', function () { z.style.align = this.value; upd(); });
    on('p_op', 'input', function () { z.style.opacity = parseInt(this.value, 10) / 100; this.nextElementSibling.textContent = this.value + '%'; upd(); });
    on('p_rad', 'input', function () { z.style.borderRadius = parseInt(this.value, 10); this.nextElementSibling.textContent = this.value + 'px'; upd(); });
    on('p_delete', 'click', function () {
      var l = currentLayout();
      l.zones = l.zones.filter(function (x) { return x.id !== z.id; });
      state.selectedZoneId = null; saveDraft(); renderAll(); toast('Zone deleted');
    });
  }

  function renderAll() { renderLayoutList(); renderMedia(); renderCanvas(); renderProps(); }

  /* ---------- Upload ---------- */
  function handleFiles(files) {
    if (!files || !files.length) return;
    var pending = files.length;
    Array.prototype.forEach.call(files, function (file) {
      C.fileToDataUrl(file).then(function (dataUrl) {
        state.media.push({ id: C.uid('media'), name: file.name, type: C.mediaTypeOf(file), dataUrl: dataUrl, size: file.size, uploadedAt: Date.now() });
        if (--pending === 0) { saveDraft(); renderMedia(); toast(files.length + ' file(s) uploaded', 'ok'); }
      }).catch(function () { toast('Could not read ' + file.name, 'err'); if (--pending === 0) { saveDraft(); renderMedia(); } });
    });
  }

  /* ---------- Connection / Publish ---------- */
  function setMode(mode, hint) {
    state.mode = mode;
    var dot = $('#connDot');
    dot.className = 'dot' + (mode === 'hub' ? ' on' : mode === 'demo' ? ' demo' : '');
    $('#connHint').textContent = hint;
  }

  function connectHub() {
    var url = $('#hubInput').value.trim();
    if (!url) { toast('Enter the hub IP first', 'err'); return; }
    if (!/^https?:\/\//i.test(url)) url = 'http://' + url;
    C.setHubUrl(url);
    $('#hubInput').value = C.getHubUrl();
    setMode('connecting', 'Connecting…');
    C.Hub.health().then(function (h) {
      setMode('hub', 'Connected to hub ' + C.getHubUrl() + ' • ' + (h.receivers || 0) + ' receiver(s)');
      toast('Connected to hub at ' + C.getHubUrl(), 'ok');
      startLive();
      refreshReceivers();
    }).catch(function (e) {
      setMode('demo', 'Hub unreachable — demo mode still works');
      toast('Hub unreachable: ' + e.message, 'err');
    });
  }

  function startLive() {
    if (state.unsub) state.unsub();
    state.unsub = C.Hub.subscribe(function (ev) {
      if (ev && ev.type === 'receivers') refreshReceivers();
      if (ev && ev.type === 'published') { state.lastPublished = ev.publishedAt; renderCounts(); }
    });
  }

  function refreshReceivers() {
    if (state.mode !== 'hub') { $('#receiverPill').textContent = 'Receivers: demo (same device)'; return; }
    C.Hub.getReceivers().then(function (r) {
      state.receivers = r.receivers || [];
      $('#receiverPill').textContent = 'Receivers: ' + state.receivers.length + (state.receivers.length ? ' (' + state.receivers.map(function (x) { return x.name; }).join(', ') + ')' : '');
    }).catch(function () {});
  }
  setInterval(refreshReceivers, 5000);

  function buildBundle() {
    return { layouts: C.deepClone(state.layouts), media: C.deepClone(state.media), publishedAt: Date.now(), version: (state.lastPublished || Date.now()) };
  }

  function publish() {
    var bundle = buildBundle();
    state.lastPublished = bundle.publishedAt;
    if (state.mode === 'hub') {
      C.Hub.publish(bundle).then(function () {
        saveDraft(); renderCounts();
        toast('🚀 Published to ' + state.receivers.length + ' receiver(s) via ' + C.getHubUrl(), 'ok');
      }).catch(function (e) { toast('Publish failed: ' + e.message, 'err'); });
    } else {
      C.DemoSync.publish(bundle);
      saveDraft(); renderCounts();
      toast('🚀 Published (demo mode) — open the Receiver app to see it', 'ok');
    }
  }

  /* ---------- Preview ---------- */
  function openPreview() {
    var l = currentLayout(); if (!l) return;
    $('#previewTitle').textContent = 'Preview — ' + l.name;
    var frame = $('#previewFrame');
    frame.innerHTML = '';
    frame.style.background = l.background.type === 'gradient' ? l.background.value : (l.background.value || '#0f172a');
    frame.style.position = 'relative'; frame.style.overflow = 'hidden'; frame.style.display = 'block';
    l.zones.forEach(function (z) {
      var d = document.createElement('div');
      d.style.cssText = 'position:absolute;left:' + z.x + '%;top:' + z.y + '%;width:' + z.w + '%;height:' + z.h + '%;background:' + (z.style.bg || 'transparent') + ';border-radius:' + (z.style.borderRadius || 0) + 'px;opacity:' + (z.style.opacity != null ? z.style.opacity : 1) + ';display:flex;align-items:center;justify-content:center;overflow:hidden;padding:6px';
      var src = zoneSrc(z);
      if (z.type === 'image' && src) d.innerHTML = '<img src="' + C.esc(src) + '" style="width:100%;height:100%;object-fit:' + (z.style.objectFit || 'cover') + '">';
      else if (z.type === 'video' && src) d.innerHTML = '<video src="' + C.esc(src) + '" autoplay muted loop style="width:100%;height:100%;object-fit:' + (z.style.objectFit || 'contain') + '"></video>';
      else if (z.type === 'clock') d.innerHTML = '<span style="font-size:28px;color:' + (z.style.color || '#fff') + ';font-weight:800">' + new Date().toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) + '</span>';
      else d.innerHTML = '<span style="font-size:' + Math.min((z.style.fontSize || 24) / 2, 28) + 'px;color:' + (z.style.color || '#fff') + ';text-align:' + (z.style.align || 'center') + ';white-space:pre-wrap">' + C.esc(z.content || z.type) + '</span>';
      frame.appendChild(d);
    });
    $('#previewModal').classList.add('open');
  }

  /* ---------- Wiring ---------- */
  function init() {
    C.DemoSync.init();
    loadDraft();
    $('#hubInput').value = C.getHubUrl() || '';
    if (C.getHubUrl()) { setMode('connecting', 'Connecting…'); C.Hub.health().then(function () { setMode('hub', 'Connected to hub ' + C.getHubUrl()); startLive(); refreshReceivers(); }).catch(function () { setMode('demo', 'Demo mode (hub unreachable)'); }); }
    else setMode('demo', 'Demo mode — no hub IP set');

    renderAll(); renderTemplates();

    // tabs
    $$('.tabs button').forEach(function (b) {
      b.addEventListener('click', function () {
        $$('.tabs button').forEach(function (x) { x.classList.remove('active'); });
        b.classList.add('active');
        ['layouts', 'media', 'templates'].forEach(function (t) { document.getElementById('tab-' + t).style.display = t === b.dataset.tab ? '' : 'none'; });
      });
    });

    $('#newLayoutBtn').addEventListener('click', function () {
      var l = C.defaultLayout('Layout ' + (state.layouts.length + 1));
      state.layouts.push(l); state.currentId = l.id; state.selectedZoneId = null;
      saveDraft(); renderAll(); toast('New layout created', 'ok');
    });
    $('#layoutSelect').addEventListener('change', function () { state.currentId = this.value; state.selectedZoneId = null; saveDraft(); renderAll(); });
    $('#gridToggle').addEventListener('change', function () { $('#canvas').classList.toggle('show-grid', this.checked); });
    $('#canvasSize').addEventListener('change', function () {
      var l = currentLayout(); if (!l) return;
      var p = this.value.split('x'); l.width = parseInt(p[0], 10); l.height = parseInt(p[1], 10);
      $('#canvas').style.aspectRatio = l.width + '/' + l.height;
      saveDraft(); toast('Canvas ' + this.value);
    });
    $('#dupZoneBtn').addEventListener('click', function () {
      var z = selectedZone(); if (!z) { toast('Select a zone first', 'err'); return; }
      var copy = C.deepClone(z); copy.id = C.uid('zone'); copy.x = C.clamp(copy.x + 3, 0, 100 - copy.w); copy.y = C.clamp(copy.y + 3, 0, 100 - copy.h);
      currentLayout().zones.push(copy); state.selectedZoneId = copy.id; saveDraft(); renderAll();
    });
    $('#clearZonesBtn').addEventListener('click', function () {
      var l = currentLayout(); if (!l) return;
      if (!confirm('Clear all zones in "' + l.name + '"?')) return;
      l.zones = []; state.selectedZoneId = null; saveDraft(); renderAll();
    });

    // add widgets
    $$('#addBar [data-add]').forEach(function (b) {
      b.addEventListener('click', function () {
        var l = currentLayout(); if (!l) return;
        var z = C.newZone(b.dataset.add);
        // stagger new zones so they don't stack exactly
        var n = l.zones.length; z.x = C.clamp(8 + (n % 4) * 6, 0, 100 - z.w); z.y = C.clamp(8 + (n % 4) * 6, 0, 100 - z.h);
        l.zones.push(z); state.selectedZoneId = z.id;
        saveDraft(); renderAll();
        if (z.type === 'image' || z.type === 'video') {
          $$('.tabs button').forEach(function (x) { x.classList.toggle('active', x.dataset.tab === 'media'); });
          ['layouts', 'media', 'templates'].forEach(function (t) { document.getElementById('tab-' + t).style.display = t === 'media' ? '' : 'none'; });
          toast('Zone added — now pick media in the Media tab', 'ok');
        }
      });
    });

    // upload
    var dz = $('#dropzone'), fi = $('#fileInput');
    dz.addEventListener('click', function () { fi.click(); });
    fi.addEventListener('change', function () { handleFiles(this.files); fi.value = ''; });
    ['dragenter', 'dragover'].forEach(function (ev) { dz.addEventListener(ev, function (e) { e.preventDefault(); dz.classList.add('drag'); }); });
    ['dragleave', 'drop'].forEach(function (ev) { dz.addEventListener(ev, function (e) { e.preventDefault(); dz.classList.remove('drag'); }); });
    dz.addEventListener('drop', function (e) { handleFiles(e.dataTransfer.files); });

    // header actions
    $('#connectBtn').addEventListener('click', connectHub);
    $('#hubInput').addEventListener('keydown', function (e) { if (e.key === 'Enter') connectHub(); });
    $('#demoBtn').addEventListener('click', function () { C.setHubUrl(''); $('#hubInput').value = ''; setMode('demo', 'Demo mode — same-device sync'); toast('Demo mode on. Publish syncs to Receiver on this device.'); });
    $('#saveBtn').addEventListener('click', function () { saveDraft(); toast('Draft saved locally', 'ok'); });
    $('#publishBtn').addEventListener('click', publish);
    $('#previewBtn').addEventListener('click', openPreview);
    $('#previewClose').addEventListener('click', function () { $('#previewModal').classList.remove('open'); });
    $('#helpBtn').addEventListener('click', function () { $('#helpModal').classList.add('open'); });
    $('#helpClose').addEventListener('click', function () { $('#helpModal').classList.remove('open'); });
    $$('.modal-back').forEach(function (m) { m.addEventListener('click', function (e) { if (e.target === m) m.classList.remove('open'); }); });

    // live clock in canvas zones
    setInterval(function () { renderCanvas(); }, 30000);
  }

  document.addEventListener('DOMContentLoaded', init);
})();
