# CmsSignage Desktop Apps — VB.NET (WPF, modern UI)

Native Windows desktop versions of CmsSignage, written in **VB.NET** with a
modern dark WPF interface (rounded controls, gradient accents, soft shadows).

| Project | What it is |
|---|---|
| `src/CmsSignage.Sender` | **Sender CMS** — drag-and-drop layout builder, media upload, templates, Publish by IP |
| `src/CmsSignage.Receiver` | **Receiver player** — fullscreen kiosk display, playlist playback |
| `src/CmsSignage.Rendering` | Shared WPF renderer that draws a layout exactly as the display shows it |
| `src/CmsSignage.Core` | Shared VB.NET library: data models, hub IP client (HTTP + SSE), local storage, templates |

The desktop apps connect to the existing **hub server** (`../server/server.js`)
**by IP address** and use the same JSON format as the web/Android apps, so a
layout published from the desktop Sender can be played by any Receiver
(desktop or web) and vice versa. On the *same PC* the Receiver also picks up
the Sender's publishes instantly from a local file — no hub needed for testing.

## Requirements (Windows)

- Windows 10/11
- One of:
  - **Visual Studio 2022** (free Community edition) with the **.NET desktop development** workload, or
  - the free **.NET 8 SDK** from <https://dotnet.microsoft.com/download>

## Run in Visual Studio

1. Double-click **`CmsSignage.sln`** to open it in Visual Studio 2022.
2. In Solution Explorer, right-click `CmsSignage.Sender` → **Set as Startup Project**, press **F5**.
3. Do the same with `CmsSignage.Receiver` to run the player.

## Build from the command line

Run (development):

```powershell
dotnet run --project src\CmsSignage.Sender
dotnet run --project src\CmsSignage.Receiver
```

Build standalone `.exe` files (single-file, includes the .NET runtime —
the exe runs on a clean Windows PC with nothing installed):

```powershell
.\build-windows.bat
:: → dist\Sender\CmsSignage.Sender.exe
:: → dist\Receiver\CmsSignage.Receiver.exe
```

Or manually:

```powershell
dotnet publish src\CmsSignage.Sender\CmsSignage.Sender.vbproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o dist\Sender
```

## How to use

1. **Start the hub** on a PC: double-click `..\start-cmssignage.bat`.
   It prints the PC IP, e.g. `http://192.168.1.10:8080`.
2. **Sender:** open the Sender app → type the hub IP in the top bar → **Connect**.
   Build layouts (add widgets, drag/resize zones, upload media to the Media tab,
   apply Templates), then press **🚀 Publish**.
3. **Receiver:** copy `CmsSignage.Receiver.exe` to the display PC → run it →
   enter the same hub IP → **Connect to hub** → press **⛶ Fullscreen**.

Sender features: playlist of layouts (name, per-layout seconds, canvas size
16:9 / 4K / portrait, background colour/gradient), widgets (Text, Image,
Video, Clock, Date, Ticker, Web URL, Shape, Weather), drag-to-move and
corner-to-resize zones with grid + snapping, full properties panel (position,
size, font size/weight, text/background colour swatches, alignment, opacity,
corner radius, media fit), layer forward/back, duplicate/delete, media
library (files are copied into `%AppData%\CmsSignage\media`), six templates,
live Receiver list (name + pairing code), Preview window, draft auto-save.

Receiver features: fullscreen kiosk (Esc exits, F11 toggles, F5 reloads),
auto-hiding control bar with hub IP + display-name editing, playlist rotation,
live clock/date, scrolling ticker, looping muted video, pairing code on the
welcome screen, heartbeat + live push (SSE), offline cache and an
"offline — showing last content" badge, screen wake-lock so the display
never sleeps.

> **Note on the Web URL widget:** the *web* Receiver embeds pages in an
> iframe. The desktop Receiver shows the URL text as a placeholder (a
> WebView2 control can be added later without changing the data format).

## Data files (`%AppData%\CmsSignage\`)

| File | Purpose |
|---|---|
| `settings.json` | Device ID, display name, hub IP (shared by both apps) |
| `sender-draft.json` | Sender layouts + media library (auto-saved) |
| `published.json` | Last bundle published by Sender (same-PC Receiver sync) |
| `receiver-cache.json` | Last bundle played by Receiver (offline playback) |
| `media\` | Uploaded media files copied by Sender |

## Android

VB.NET/WPF apps are Windows-only, as .exe files must be. For Android phones,
tablets and TV boxes, keep using the **web Receiver** from the same hub:
`http://<PC-IP>:8080/receiver/` in Chrome (see `../android/README.md`).
Layouts published from the desktop Sender appear there too.
