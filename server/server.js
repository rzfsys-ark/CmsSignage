/* ============================================================
   CmsSignage Hub Server — zero dependencies (Node built-ins only)
   Run:  node server.js          (listens on 0.0.0.0:8080)
         PORT=8080 node server.js

   Serves:
     GET  /                      → launcher (choose Sender / Receiver)
     GET  /sender/               → Sender CMS app
     GET  /receiver/             → Receiver player app
     GET  /shared/cms-core.js    → shared code
     GET  /assets/*              → icons / manifests

   API (JSON):
     GET    /api/health
     GET    /api/published       → latest published bundle
     POST   /api/publish         → publish bundle (pushes to receivers via SSE)
     GET    /api/layouts         → saved layouts
     POST   /api/layouts         → upsert layout
     DELETE /api/layouts/:id
     POST   /api/heartbeat       → receiver registers / pings
     GET    /api/receivers       → online receivers
     GET    /api/events          → Server-Sent Events (live push)

   Data persists to server/data.json (created automatically).
   ============================================================ */
'use strict';
const http = require('http');
const fs = require('fs');
const path = require('path');
const url = require('url');

const PORT = parseInt(process.env.PORT || '8080', 10);
const HOST = process.env.HOST || '0.0.0.0';
const ROOT = path.join(__dirname, '..');
const DATA_FILE = path.join(__dirname, 'data.json');
const MAX_BODY = 60 * 1024 * 1024; // 60 MB (media uploads as base64)

let store = { published: null, layouts: [], receivers: {} };
try {
  if (fs.existsSync(DATA_FILE)) store = JSON.parse(fs.readFileSync(DATA_FILE, 'utf8'));
} catch (e) { console.warn('Could not load data.json:', e.message); }

function persist() {
  try { fs.writeFileSync(DATA_FILE, JSON.stringify(store, null, 2)); } catch (e) { console.warn('Persist failed:', e.message); }
}

/* ---------- SSE clients ---------- */
const sseClients = new Set();
function broadcast(obj) {
  const msg = 'data: ' + JSON.stringify(obj) + '\n\n';
  for (const res of sseClients) { try { res.write(msg); } catch (e) {} }
}
setInterval(() => { // keep-alive + prune stale receivers (>45s)
  const now = Date.now();
  for (const id of Object.keys(store.receivers)) {
    if (now - (store.receivers[id].at || 0) > 45000) delete store.receivers[id];
  }
  for (const res of sseClients) { try { res.write(': ping\n\n'); } catch (e) {} }
}, 15000);

/* ---------- Helpers ---------- */
function sendJson(res, code, obj) {
  const body = JSON.stringify(obj);
  res.writeHead(code, { 'Content-Type': 'application/json; charset=utf-8', 'Access-Control-Allow-Origin': '*', 'Access-Control-Allow-Methods': 'GET,POST,DELETE,OPTIONS', 'Access-Control-Allow-Headers': 'Content-Type' });
  res.end(body);
}
function readBody(req) {
  return new Promise((resolve, reject) => {
    let size = 0; const chunks = [];
    req.on('data', (c) => { size += c.length; if (size > MAX_BODY) { reject(new Error('Body too large (max 60MB)')); req.destroy(); } else chunks.push(c); });
    req.on('end', () => {
      const text = Buffer.concat(chunks).toString('utf8');
      if (!text) return resolve({});
      try { resolve(JSON.parse(text)); } catch (e) { reject(new Error('Invalid JSON')); }
    });
    req.on('error', reject);
  });
}
const MIME = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.json': 'application/json; charset=utf-8', '.svg': 'image/svg+xml', '.png': 'image/png', '.ico': 'image/x-icon', '.webmanifest': 'application/manifest+json' };
function serveStatic(req, res, pathname) {
  let filePath;
  if (pathname === '/' || pathname === '/index.html') filePath = path.join(ROOT, 'index.html');
  else if (pathname === '/sender' || pathname === '/sender/') filePath = path.join(ROOT, 'sender', 'index.html');
  else if (pathname === '/receiver' || pathname === '/receiver/') filePath = path.join(ROOT, 'receiver', 'index.html');
  else filePath = path.join(ROOT, pathname);
  // prevent directory traversal
  const rel = path.relative(ROOT, filePath);
  if (rel.startsWith('..') || path.isAbsolute(rel)) { res.writeHead(403); return res.end('Forbidden'); }
  fs.readFile(filePath, (err, data) => {
    if (err) { res.writeHead(404, { 'Content-Type': 'text/plain' }); return res.end('Not found: ' + pathname); }
    res.writeHead(200, { 'Content-Type': MIME[path.extname(filePath)] || 'application/octet-stream', 'Cache-Control': 'no-cache', 'Access-Control-Allow-Origin': '*' });
    res.end(data);
  });
}

/* ---------- Server ---------- */
const server = http.createServer(async (req, res) => {
  const parsed = url.parse(req.url, true);
  const pathname = parsed.pathname || '/';
  const method = req.method || 'GET';

  if (method === 'OPTIONS') {
    res.writeHead(204, { 'Access-Control-Allow-Origin': '*', 'Access-Control-Allow-Methods': 'GET,POST,DELETE,OPTIONS', 'Access-Control-Allow-Headers': 'Content-Type' });
    return res.end();
  }

  // --- API ---
  if (pathname === '/api/health') {
    return sendJson(res, 200, { ok: true, service: 'CmsSignage Hub', time: Date.now(), receivers: Object.keys(store.receivers).length, hasPublished: !!store.published });
  }
  if (pathname === '/api/events' && method === 'GET') {
    res.writeHead(200, { 'Content-Type': 'text/event-stream', 'Cache-Control': 'no-cache', 'Connection': 'keep-alive', 'Access-Control-Allow-Origin': '*' });
    res.write('data: ' + JSON.stringify({ type: 'hello', at: Date.now() }) + '\n\n');
    sseClients.add(res);
    req.on('close', () => sseClients.delete(res));
    return;
  }
  if (pathname === '/api/published' && method === 'GET') {
    return sendJson(res, 200, store.published || { layouts: [], media: [], publishedAt: null });
  }
  if (pathname === '/api/publish' && method === 'POST') {
    try {
      const bundle = await readBody(req);
      if (!bundle || !Array.isArray(bundle.layouts)) return sendJson(res, 400, { error: 'Bundle must include layouts[]' });
      bundle.publishedAt = Date.now();
      store.published = bundle;
      store.layouts = bundle.layouts;
      persist();
      broadcast({ type: 'published', publishedAt: bundle.publishedAt, layouts: bundle.layouts.length });
      console.log(`[publish] ${bundle.layouts.length} layout(s), ${(bundle.media || []).length} media, from ${req.socket.remoteAddress}`);
      return sendJson(res, 200, { ok: true, publishedAt: bundle.publishedAt });
    } catch (e) { return sendJson(res, 400, { error: e.message }); }
  }
  if (pathname === '/api/layouts' && method === 'GET') return sendJson(res, 200, { layouts: store.layouts });
  if (pathname === '/api/layouts' && method === 'POST') {
    try {
      const layout = await readBody(req);
      if (!layout || !layout.id) return sendJson(res, 400, { error: 'Layout must include id' });
      const i = store.layouts.findIndex((l) => l.id === layout.id);
      if (i >= 0) store.layouts[i] = layout; else store.layouts.push(layout);
      persist();
      return sendJson(res, 200, { ok: true, layout });
    } catch (e) { return sendJson(res, 400, { error: e.message }); }
  }
  if (pathname.startsWith('/api/layouts/') && method === 'DELETE') {
    const id = decodeURIComponent(pathname.slice('/api/layouts/'.length));
    store.layouts = store.layouts.filter((l) => l.id !== id);
    persist();
    return sendJson(res, 200, { ok: true });
  }
  if (pathname === '/api/heartbeat' && method === 'POST') {
    try {
      const info = await readBody(req);
      if (!info || !info.id) return sendJson(res, 400, { error: 'Heartbeat must include id' });
      store.receivers[info.id] = { id: info.id, name: info.name || 'Display', code: info.code || '', ua: info.ua || '', at: Date.now(), ip: req.socket.remoteAddress };
      broadcast({ type: 'receivers', count: Object.keys(store.receivers).length });
      return sendJson(res, 200, { ok: true });
    } catch (e) { return sendJson(res, 400, { error: e.message }); }
  }
  if (pathname === '/api/receivers' && method === 'GET') {
    const now = Date.now();
    const list = Object.values(store.receivers).filter((r) => now - r.at < 45000);
    return sendJson(res, 200, { receivers: list });
  }

  // --- Static ---
  if (method === 'GET') return serveStatic(req, res, pathname);
  res.writeHead(405); res.end('Method not allowed');
});

server.listen(PORT, HOST, () => {
  const nets = require('os').networkInterfaces();
  const ips = [];
  for (const name of Object.keys(nets)) for (const n of nets[name] || []) if (n.family === 'IPv4' && !n.internal) ips.push(n.address);
  console.log('');
  console.log('  CmsSignage Hub running');
  console.log('  ─────────────────────────────────────────────');
  console.log('  Local:    http://localhost:' + PORT + '/');
  ips.forEach((ip) => console.log('  Network:  http://' + ip + ':' + PORT + '/   ← share this IP'));
  console.log('  Sender:   http://<IP>:' + PORT + '/sender/');
  console.log('  Receiver: http://<IP>:' + PORT + '/receiver/');
  console.log('  ─────────────────────────────────────────────');
  console.log('  Enter the Network IP in both apps, then Publish from Sender.');
  console.log('');
});
