/* CmsSignage — Windows desktop wrapper (Electron)
   Receiver mode (default): fullscreen kiosk player.
   Sender mode: CMS window.
   Usage:
     npm install
     npm start                 → Receiver (kiosk)
     npm start -- --sender     → Sender CMS
     npm start -- --url http://192.168.1.10:8080/receiver/
   Build installer:  npm run dist   (electron-builder)
*/
const { app, BrowserWindow, shell } = require('electron');
const path = require('path');

const args = process.argv.slice(2);
const isSender = args.includes('--sender');
const urlArg = args.find((a) => a.startsWith('--url='));
const DEFAULT_URL = isSender ? 'http://localhost:8080/sender/' : 'http://localhost:8080/receiver/';

function createWindow() {
  const win = new BrowserWindow({
    width: 1400, height: 900,
    autoHideMenuBar: true,
    fullscreen: !isSender,          // Receiver = fullscreen kiosk
    kiosk: !isSender,
    backgroundColor: '#000000',
    webPreferences: { contextIsolation: true, nodeIntegration: false }
  });
  const target = urlArg ? urlArg.slice('--url='.length) : DEFAULT_URL;
  win.loadURL(target);
  win.webContents.setWindowOpenHandler(({ url }) => { shell.openExternal(url); return { action: 'deny' }; });
  win.on('closed', () => { winRef = null; });
  return win;
}

let winRef = null;
app.whenReady().then(() => {
  winRef = createWindow();
  app.on('activate', () => { if (BrowserWindow.getAllWindows().length === 0) winRef = createWindow(); });
});
app.on('window-all-closed', () => { if (process.platform !== 'darwin') app.quit(); });
