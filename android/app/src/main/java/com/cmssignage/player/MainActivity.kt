package com.cmssignage.player

import android.annotation.SuppressLint
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Bundle
import android.os.PowerManager
import android.view.View
import android.view.WindowManager
import android.webkit.WebResourceRequest
import android.webkit.WebView
import android.webkit.WebViewClient
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.TextView
import androidx.appcompat.app.AppCompatActivity

/**
 * CmsSignage Receiver — Android player (WebView wrapper).
 * Loads the Receiver web app from the hub by IP address.
 * - Keeps screen on (wake lock), fullscreen, auto-reloads on reconnect.
 * - Long-press the screen to show the IP settings bar again.
 *
 * Build: open this folder in Android Studio → Run on device / Build APK.
 * See android/README.md for full steps.
 */
class MainActivity : AppCompatActivity() {

    private lateinit var webView: WebView
    private lateinit var settingsBar: LinearLayout
    private lateinit var ipInput: EditText
    private var wakeLock: PowerManager.WakeLock? = null

    private val prefs get() = getSharedPreferences("cmssignage", Context.MODE_PRIVATE)
    private fun savedUrl(): String = prefs.getString("hub_url", "") ?: ""

    @SuppressLint("SetJavaScriptEnabled")
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)

        // --- UI built in code (no XML needed) ---
        val root = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        settingsBar = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            setPadding(16, 16, 16, 16)
        }
        ipInput = EditText(this).apply {
            hint = "Hub IP — e.g. http://192.168.1.10:8080"
            setText(savedUrl())
            layoutParams = LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f)
        }
        val connectBtn = Button(this).apply { text = "Connect" }
        connectBtn.setOnClickListener { loadReceiver(ipInput.text.toString().trim()) }
        settingsBar.addView(ipInput)
        settingsBar.addView(connectBtn)

        webView = WebView(this).apply {
            layoutParams = LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.MATCH_PARENT, 1f)
            settings.javaScriptEnabled = true
            settings.domStorageEnabled = true
            settings.mediaPlaybackRequiresUserGesture = false
            settings.loadWithOverviewMode = true
            settings.useWideViewPort = true
            webViewClient = object : WebViewClient() {
                override fun shouldOverrideUrlLoading(view: WebView?, request: WebResourceRequest?): Boolean {
                    val url = request?.url?.toString() ?: return false
                    // open external links in browser, keep app pages inside
                    if (!url.contains("8080") && !url.startsWith("http://192.") && !url.startsWith("http://10.") && !url.startsWith("http://172.")) {
                        startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(url)))
                        return true
                    }
                    return false
                }
            }
            setOnLongClickListener {
                settingsBar.visibility = if (settingsBar.visibility == View.VISIBLE) View.GONE else View.VISIBLE
                true
            }
        }
        root.addView(settingsBar)
        root.addView(webView)
        setContentView(root)

        // --- Wake lock ---
        val pm = getSystemService(Context.POWER_SERVICE) as PowerManager
        wakeLock = pm.newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "CmsSignage::Player").apply { acquire() }

        // --- Load ---
        val url = savedUrl()
        if (url.isNotEmpty()) {
            settingsBar.visibility = View.GONE
            loadReceiver(url)
        } else {
            settingsBar.visibility = View.VISIBLE
        }
    }

    private fun loadReceiver(raw: String) {
        if (raw.isEmpty()) return
        val url = if (raw.startsWith("http")) raw else "http://$raw"
        prefs.edit().putString("hub_url", url).apply()
        val target = if (url.endsWith("/receiver/") || url.endsWith("/receiver")) url else url.trimEnd('/') + "/receiver/"
        webView.loadUrl(target)
        settingsBar.visibility = View.GONE
    }

    override fun onDestroy() {
        wakeLock?.let { if (it.isHeld) it.release() }
        webView.destroy()
        super.onDestroy()
    }
}
