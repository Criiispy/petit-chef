package io.github.criiispy.petitchef

import android.app.Activity
import android.app.AppOpsManager
import android.content.Intent
import android.media.projection.MediaProjectionManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import android.widget.Toast

class MainActivity : Activity() {
    private lateinit var page: KitchenPage
    private lateinit var ui: KitchenUi
    private var awaiting = false
    private var starting = false
    private val xiaomi = listOf(Build.MANUFACTURER, Build.BRAND).any {
        it.lowercase() in setOf("xiaomi", "redmi", "poco")
    }
    override fun onCreate(state: Bundle?) {
        super.onCreate(state)
        awaiting = state?.getBoolean("awaiting") == true
        ui = KitchenUi(this)
        page = KitchenPage(ui, ::toggle) {
            GuideActivity.open(this, page.about)
        }
        fullPage(page.scroll, lightNav = true, safe = page)
    }

    override fun onStart() {
        super.onStart()
        CookingService.statusListener = { refresh() }
        refresh()
    }

    override fun onStop() {
        CookingService.statusListener = null
        super.onStop()
    }

    override fun onSaveInstanceState(outState: Bundle) {
        outState.putBoolean("awaiting", awaiting)
        super.onSaveInstanceState(outState)
    }

    private fun refresh() {
        if (CookingService.running) starting = false
        page.update(CookingService.running, awaiting || starting)
    }

    private fun toggle() {
        if (awaiting || starting) return
        if (CookingService.running) {
            stopService(Intent(this, CookingService::class.java))
        } else if (!Settings.canDrawOverlays(this) && !canUseSessionOverlay()) {
            val guide = when {
                xiaomi -> "星布小厨  →  其他权限  →  显示悬浮窗\n\n只需允许这一项，然后返回小厨。"
                Build.VERSION.SDK_INT < 30 -> "打开「允许显示在其他应用上层」后返回小厨。"
                else -> "在设置里搜索「星布小厨」，允许显示在其他应用上层，然后返回。"
            }
            ui.overlayGuide(guide, xiaomi, ::standardOverlay) {
                if (xiaomi) {
                    ask(Intent("miui.intent.action.APP_PERM_EDITOR")
                        .addCategory(Intent.CATEGORY_DEFAULT).setPackage("com.miui.securitycenter")
                        .putExtra("extra_pkgname", packageName), 3)
                } else standardOverlay()
            }
        } else share()
    }

    private fun standardOverlay() {
        ask(Intent(Settings.ACTION_MANAGE_OVERLAY_PERMISSION, Uri.parse("package:$packageName")), 1)
    }

    // Android 11+ may supply a temporary overlay permission while sharing.
    // Respect an explicit denial. OEMs without the temporary grant get the settings flow.
    private fun canUseSessionOverlay(): Boolean {
        if (Build.VERSION.SDK_INT < 30 || xiaomi || CookingService.needsOverlay) return false
        return runCatching {
            getSystemService(AppOpsManager::class.java).unsafeCheckOpNoThrow(
                AppOpsManager.OPSTR_SYSTEM_ALERT_WINDOW, applicationInfo.uid, packageName
            ) == AppOpsManager.MODE_DEFAULT
        }.getOrDefault(false)
    }

    private fun share() {
        val picker = try {
            getSystemService(MediaProjectionManager::class.java).createScreenCaptureIntent()
        } catch (_: RuntimeException) {
            awaiting = false
            refresh()
            toast("系统无法打开屏幕共享，请检查系统设置后再试。")
            return
        }
        ask(picker, 2)
    }

    @Suppress("DEPRECATION")
    private fun ask(intent: Intent, code: Int) {
        try {
            awaiting = true
            refresh()
            startActivityForResult(intent, code)
        } catch (_: RuntimeException) {
            awaiting = false
            refresh()
            if (code == 3) standardOverlay()
            else if (code == 1 && intent.data != null) ask(Intent(Settings.ACTION_MANAGE_OVERLAY_PERMISSION), 1)
            else toast("系统无法打开此项设置，请检查悬浮窗和屏幕共享权限。")
        }
    }

    @Deprecated("Platform activity result API")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        super.onActivityResult(requestCode, resultCode, data)
        awaiting = false
        if ((requestCode == 1 || requestCode == 3) && Settings.canDrawOverlays(this)) {
            share()
        } else if (requestCode == 3) {
            toast("仍未开启，可到「其他权限」里允许显示悬浮窗。")
        } else if (requestCode == 2 && resultCode == RESULT_OK && data != null) {
            try {
                starting = true
                startForegroundService(Intent(this, CookingService::class.java)
                    .putExtra(CookingService.CONSENT, data))
                page.postDelayed({ starting = false; refresh() }, 1400)
            } catch (_: RuntimeException) {
                starting = false
                toast("启动失败，请回到小厨重新开启。")
            }
        } else if (requestCode == 1) toast("还没有悬浮窗权限，可再次点「开始识别」。")
        refresh()
    }

    private fun toast(msg: String) = Toast.makeText(this, msg, Toast.LENGTH_LONG).show()
}
