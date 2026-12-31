# CmsSignage — Control Management System

Digital signage CMS with two apps connected **by IP address** over the LAN:

| App | Role | Open at |
|---|---|---|
| **Sender** (CMS) | Upload content, drag-and-drop layout builder, templates, publish | `http://<PC-IP>:8080/sender/` |
| **Receiver** (Player) | Fullscreen display — shows the published layout, auto-plays playlist | `http://<PC-IP>:8080/receiver/` |
| **Hub** (server) | Zero-dependency Node server: serves both apps + relays content by IP (SSE live push) | `http://<PC-IP>:8080/` |

On **Windows** the primary apps are now native **VB.NET desktop apps** (WPF, modern UI) — see [`desktop/`](desktop/README.md). The web apps remain for **Android** (browser / PWA / native WebView APK) and any browser; all versions connect by IP to the same hub and share the same layout format.

---

## Architecture

```
┌─────────────────┐   HTTP/SSE by IP    ┌──────────────────┐
│  SENDER (CMS)   │ ──────────────────▶ │  HUB (server/)   │
│  sender/        │   publish bundle    │  node server.js  │
│  upload + build │                     │  data.json       │
└─────────────────┘                     └────────┬─────────┘
                                                 │ SSE push
                                    ┌────────────▼─────────┐
                                    │  RECEIVER (Player)   │
                                    │  receiver/           │
                                    │  fullscreen display  │
                                    └──────────────────────┘
```

- **No server?** Both apps fall back to **Demo mode** (BroadcastChannel + localStorage): Sender and Receiver on the *same device* sync instantly. Perfect for testing.
- **Offline:** Receiver caches the last published bundle and keeps playing if the hub goes down.
- **No build step, no dependencies:** plain HTML/CSS/JS + Node built-ins only. Works fully offline on LAN.

## Quick start

**Windows (easiest):** install [Node.js](https://nodejs.org) (LTS), then double-click **`start-cmssignage.bat`** in this folder. Keep that black window open, then open `http://localhost:8080/` in your browser.

Or use the command line:

```bash
cd server
node server.js
# → CmsSignage Hub running
#   Network: http://192.168.1.10:8080/   ← your PC IP
```

1. Find the PC IP — Windows: `ipconfig` → IPv4 (e.g. `192.168.1.10`).
2. **Sender:** open `http://192.168.1.10:8080/sender/`, enter hub IP `http://192.168.1.10:8080`, press **Connect**.
3. Build layouts (drag zones, add widgets, upload media), then press **🚀 Publish**.
4. **Receiver:** open `http://192.168.1.10:8080/receiver/` on the display (PC / Android TV / tablet), enter the same hub IP, press **Connect** → layout appears automatically. Press **⛶ Fullscreen** for kiosk.

> Firewall: allow Node.js on port 8080 (private network) when Windows prompts.

## Sender features

- **Layout builder:** drag zones to move, corner to resize; position/size sliders; grid overlay; 16:9 / 4K / portrait canvases.
- **Widgets:** Text, Image, Video, Clock, Date, Ticker (scrolling), Web URL (iframe), Shape, Weather.
- **Upload:** click or drag-&-drop images/videos/audio → media library → click to assign to a zone. Stored on the hub, synced to all receivers.
- **Templates:** Full Screen, Split 50/50, Header+Content+Ticker, 4-Grid, Clock Board, Video Wall.
- **Playlist:** multiple layouts, each with its own play duration; Receiver rotates automatically.
- **Preview:** see the layout exactly as the Receiver will show it.
- **Live receivers:** header shows connected displays (name + pairing code) via heartbeat.

## Receiver features

- Fullscreen player rendering zones exactly as designed (percent-based, resolution-independent).
- Auto-play playlist, live clock/date, scrolling ticker, muted looping video, wake lock (screen stays on).
- Pairing code + device ID on the welcome screen; auto-hiding control bar (hub IP, reload, fullscreen).
- Offline cache: keeps showing last content if the hub disconnects.

## Windows — VB.NET desktop apps (recommended)

Native **VB.NET + WPF** Sender and Receiver with a modern dark UI:
open [`desktop/CmsSignage.sln`](desktop/README.md) in Visual Studio 2022 and press **F5**,
or run `desktop\build-windows.bat` to produce standalone `CmsSignage.Sender.exe` /
`CmsSignage.Receiver.exe` files (single-file, include the .NET runtime).
Full build/run/use guide: [`desktop/README.md`](desktop/README.md).

Alternatives (browser / PWA / Electron kiosk wrapper) are in [`windows/README.md`](windows/README.md).

## Android

See [`android/README.md`](android/README.md): browser/PWA, or native WebView APK (`android/.../MainActivity.kt`, wake lock + fullscreen + saved hub IP).

## API (hub)

| Method | Endpoint | Purpose |
|---|---|---|
| GET | `/api/health` | Hub status |
| GET | `/api/published` | Latest published bundle |
| POST | `/api/publish` | Publish bundle → SSE push to receivers |
| GET/POST/DELETE | `/api/layouts[/:id]` | Saved layouts |
| POST | `/api/heartbeat` | Receiver registers/pings |
| GET | `/api/receivers` | Online receivers |
| GET | `/api/events` | Server-Sent Events stream |

## Project structure

```
├── index.html            # Launcher (choose Sender / Receiver)
├── sender/               # CMS app (builder + upload + publish)
├── receiver/             # Player app (fullscreen display)
├── shared/cms-core.js    # Shared data model, hub client, demo sync
├── server/server.js      # Hub (zero deps, Node built-ins)
├── desktop/              # VB.NET WPF desktop apps (Sender + Receiver) + shared Core/Rendering
├── windows/electron/     # Windows kiosk wrapper (alternative)
├── android/              # Android WebView player
└── assets/               # Icon + PWA manifests
```

## Data model

```js
Layout = { id, name, width, height, background:{type,value}, duration, zones:[Zone] }
Zone   = { id, type:'text|image|video|clock|date|ticker|url|shape|weather',
           x,y,w,h (%), content, mediaId, style:{fontSize,color,bg,align,opacity,borderRadius,objectFit} }
Media  = { id, name, type:'image|video|audio', dataUrl, size }
Bundle = { layouts:[], media:[], publishedAt }   // what Publish sends
```
