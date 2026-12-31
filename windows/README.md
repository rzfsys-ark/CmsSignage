# CmsSignage on Windows

Three ways to run it — pick one:

## Option A — Browser (fastest, no install)
1. Start the hub: `cd server && node server.js`
2. Open in Edge/Chrome:
   - Sender: `http://<PC-IP>:8080/sender/`
   - Receiver: `http://<PC-IP>:8080/receiver/`
3. Receiver: press **⛶ Fullscreen** (or `F11`) for kiosk display. Add to Windows startup via a shortcut to the URL.

## Option B — PWA (installable)
In Edge/Chrome open the Sender/Receiver URL → menu → **Install app / Add to taskbar**. It then runs like a native app.

## Option C — Electron desktop app (kiosk player)
```powershell
cd windows\electron
npm install
npm start                 # Receiver, fullscreen kiosk
npm start -- --sender     # Sender CMS
npm start -- --url http://192.168.1.10:8080/receiver/
npm run dist              # builds an .exe installer
```
The Electron wrapper loads the Receiver by default in fullscreen/kiosk mode — ideal for a dedicated signage PC. Point `--url` at your hub IP so the player works even if the hub runs on another PC.

> **Finding the PC IP:** open Command Prompt → `ipconfig` → look for `IPv4 Address` (e.g. `192.168.1.10`). Use `http://192.168.1.10:8080` in both apps.
