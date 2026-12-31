# CmsSignage on Android

## Option A — Browser / PWA (fastest, no build)
1. Start the hub on the PC: `cd server && node server.js`
2. On the Android device (same Wi-Fi), open Chrome:
   - Receiver: `http://<PC-IP>:8080/receiver/`
   - Sender (optional, manage from phone): `http://<PC-IP>:8080/sender/`
3. Enter the hub IP, press **Connect**, then **⛶ Fullscreen**. Chrome menu → **Add to Home screen** installs it as an app. The player requests a **wake lock** so the screen stays on.

## Option B — Native APK (WebView wrapper)
`MainActivity.kt` in this folder is a ready-to-build Android player:

1. Open **Android Studio** → **Open** → select the `android/` folder (or create a new project and paste `MainActivity.kt` into `app/src/main/java/com/cmssignage/player/`).
2. `AndroidManifest.xml` needs: `INTERNET` + `ACCESS_NETWORK_STATE` permissions, `MainActivity` as launcher.
3. `build.gradle (app)` needs: `implementation 'androidx.appcompat:appcompat:1.7.0'`.
4. **Run** on the device (or **Build → Build APK(s)** to get an installable `.apk`).
5. On first launch, enter the hub IP (e.g. `http://192.168.1.10:8080`) and tap **Connect**. The IP is saved; long-press the screen to show the settings bar again.

The native player keeps the screen on, runs fullscreen, and loads the same Receiver web app — so Android TV boxes, tablets, and phones all work identically.
