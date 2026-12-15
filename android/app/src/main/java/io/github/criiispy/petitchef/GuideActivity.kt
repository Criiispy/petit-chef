package io.github.criiispy.petitchef

import android.app.Activity
import android.app.Dialog
import android.content.Intent
import android.content.res.ColorStateList
import android.graphics.Color
import android.graphics.drawable.ColorDrawable
import android.graphics.drawable.RippleDrawable
import android.os.Build
import android.os.Bundle
import android.view.*
import android.widget.*
import android.widget.LinearLayout.LayoutParams
import android.view.ViewGroup.LayoutParams.MATCH_PARENT as FILL
import android.view.ViewGroup.LayoutParams.WRAP_CONTENT as WRAP

internal val sharingTip get() = if (Build.VERSION.SDK_INT < 34)
    "此系统会共享整个屏幕。离开游戏前，请停止识别。"
else "建议只共享《星布谷地》。"

internal enum class Leaf(val heading: String, val back: String) {
    ABOUT("关于小厨", "关闭关于小厨"),
    HELP("使用与隐私", "返回关于小厨"),
    SOURCES("完整来源与许可", "返回关于小厨"),
    LICENSE("来源链接与许可原文", "返回完整来源与许可")
}

/** Each leaf retains its own scroll position, including when returning from the full licence. */
class GuideActivity : Activity() {
    companion object {
        private var introduced = false

        fun open(host: Activity, book: View) {
            val pos = IntArray(2)
            book.getLocationInWindow(pos)
            host.startActivity(Intent(host, GuideActivity::class.java)
                .addFlags(Intent.FLAG_ACTIVITY_NO_ANIMATION)
                .putExtra("x", pos[0] + book.paddingLeft + host.dp(9))
                .putExtra("y", pos[1] + book.height / 2))
        }
    }

    private var reveal: SecretReveal? = null

    override fun onCreate(state: Bundle?) {
        val leaf = Leaf.values().firstOrNull { it.name == intent.getStringExtra("leaf") } ?: Leaf.ABOUT
        if (leaf != Leaf.ABOUT) setTheme(R.style.Kitchen)
        super.onCreate(state)
        title = leaf.heading
        val ui = KitchenUi(this)
        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            background = Meadow().apply { parchment = false }
        }
        val nav = LinearLayout(this).apply {
            gravity = Gravity.CENTER_VERTICAL
            setPadding(0, dp(6), dp(13), dp(7))
            val strip = FrameLayout(context).apply {
                addView(ui.ribbon(leaf.heading), FrameLayout.LayoutParams(WRAP, WRAP))
            }
            addView(strip, LayoutParams(0, WRAP, 1f))
            addView(ui.close(leaf.back, ::leave), LayoutParams(dp(48), dp(48)))
        }
        root.addView(nav, LayoutParams(FILL, WRAP))
        val paper = GuidePaper(ui, leaf) { next ->
            startActivity(Intent(this, GuideActivity::class.java).putExtra("leaf", next.name))
        }
        val scroll = object : ScrollView(this) {
            override fun onMeasure(widthMeasureSpec: Int, heightMeasureSpec: Int) {
                val width = minOf(dp(544), MeasureSpec.getSize(widthMeasureSpec))
                super.onMeasure(MeasureSpec.makeMeasureSpec(width, MeasureSpec.EXACTLY), heightMeasureSpec)
            }
        }.apply {
            id = android.R.id.list
            isVerticalScrollBarEnabled = true
            overScrollMode = View.OVER_SCROLL_IF_CONTENT_SCROLLS
            addView(paper, FrameLayout.LayoutParams(FILL, WRAP))
        }
        root.addView(scroll, LayoutParams(FILL, 0, 1f).apply {
            gravity = Gravity.CENTER_HORIZONTAL
            setMargins(dp(14), 0, dp(14), dp(13))
        })
        val hero = paper.portrait
        if (hero != null && state == null && intent.hasExtra("x")) {
            val stage = SecretReveal(ui, hero, intent.getIntExtra("x", 0).toFloat(),
                intent.getIntExtra("y", 0).toFloat())
            stage.addView(root, FrameLayout.LayoutParams(FILL, FILL))
            reveal = stage
            fullPage(stage, lightNav = true, safe = root)
            stage.open(!introduced)
            introduced = true
        } else fullPage(root, lightNav = true)
        if (Build.VERSION.SDK_INT >= 33) {
            onBackInvokedDispatcher.registerOnBackInvokedCallback(
                android.window.OnBackInvokedDispatcher.PRIORITY_DEFAULT, ::leave)
        }
    }

    // API 33+ dispatches gestures to the native OnBackInvokedCallback above.
    @android.annotation.SuppressLint("GestureBackNavigation")
    @Deprecated("System Back before API 33")
    override fun onBackPressed() = leave()

    @Suppress("DEPRECATION")
    private fun leave() {
        val stage = reveal
        if (stage == null) finish() else stage.close {
            finish()
            overridePendingTransition(0, 0)
        }
    }
}

/** Custom explanation only. Both settings and projection consent remain Android's own UI. */
internal fun KitchenUi.overlayGuide(guide:String, xiaomi:Boolean, list:()->Unit, allow:()->Unit) {
    val dialog=Dialog(host)
    dialog.requestWindowFeature(Window.FEATURE_NO_TITLE)
    val page=LinearLayout(host).apply {
        orientation=LinearLayout.VERTICAL
        gravity=Gravity.CENTER_HORIZONTAL
        setPadding(host.dp(20),host.dp(22),host.dp(20),host.dp(14))
        addView(label("允许显示食材浮条",21f,INK,true))
        addView(label(guide,15.5f,LEAF,true).apply {
            setPadding(0,host.dp(16),0,host.dp(12))
        })
        addView(label(sharingTip,14f,MUTED).apply {setPadding(0,0,0,host.dp(13))})
        fun option(value:String, color:Int, fill:Int, callback:()->Unit) {
            addView(label(value,16f,color,true).apply {
                minHeight=host.dp(48)
                background=RippleDrawable(ColorStateList.valueOf(0x2073542c),panel(fill,host.d(26)),null)
                button {dialog.dismiss(); callback()}
            },LayoutParams(FILL,WRAP))
        }
        option("去设置",INK,0xffffcd56.toInt(),allow)
        if(xiaomi) option("系统列表",LEAF,Color.TRANSPARENT,list)
        option("暂不开启",MUTED,Color.TRANSPARENT) {}
    }
    dialog.setContentView(ScrollView(host).apply {
        background=panel(CREAM.opaque(),host.d(24))
        clipToOutline=true
        addView(page,FrameLayout.LayoutParams(FILL,WRAP))
    })
    dialog.window?.setBackgroundDrawable(ColorDrawable(Color.TRANSPARENT))
    dialog.show()
    val width=host.window.decorView.width.takeIf {it>0} ?: host.resources.displayMetrics.widthPixels
    dialog.window?.setLayout((width-host.dp(36)).coerceIn(1,host.dp(382)),WRAP)
}
