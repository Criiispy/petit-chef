package io.github.criiispy.petitchef

import android.content.res.ColorStateList
import android.graphics.drawable.LayerDrawable
import android.graphics.drawable.RippleDrawable
import android.text.SpannableString
import android.text.Spanned
import android.text.style.ForegroundColorSpan
import android.text.style.RelativeSizeSpan
import android.view.Gravity
import android.view.View
import android.view.ViewGroup.LayoutParams.MATCH_PARENT as FILL
import android.view.ViewGroup.LayoutParams.WRAP_CONTENT as WRAP
import android.widget.*

internal class GuidePaper(
    private val ui: KitchenUi,
    leaf: Leaf,
    private val open: (Leaf) -> Unit
) : LinearLayout(ui.host) {
    val portrait: ImageView? = if (leaf != Leaf.ABOUT) null else ImageView(context).apply {
        setImageResource(R.drawable.secret_recipe)
        adjustViewBounds = true
        maxWidth = context.dp(364)
        importantForAccessibility = IMPORTANT_FOR_ACCESSIBILITY_NO
    }
    private fun dp(n: Int) = context.dp(n)
    private val page = LinearLayout(context).apply {
        orientation = VERTICAL
        gravity = Gravity.CENTER_HORIZONTAL
        setPadding(dp(19), dp(19), dp(19), dp(15))
        background = panel(CREAM.opaque(), context.d(25))
    }

    init {
        orientation = VERTICAL
        gravity = Gravity.CENTER_HORIZONTAL
        portrait?.let { addView(it, LayoutParams(WRAP, WRAP).apply { topMargin = dp(4) }) }
        addView(page, LayoutParams(FILL, WRAP).apply { if (portrait != null) topMargin = -dp(3) })
        when (leaf) {
            Leaf.ABOUT -> about()
            Leaf.HELP -> help()
            Leaf.SOURCES -> sources()
            Leaf.LICENSE -> page.addView(ui.label(notice(), 14f).apply {
                gravity = Gravity.START
                setLineSpacing(context.d(5), 1f)
                setTextIsSelectable(true)
            }, LayoutParams(FILL, WRAP))
        }
    }

    @Suppress("DEPRECATION")
    private fun about() {
        val version = context.packageManager.getPackageInfo(context.packageName, 0).versionName.orEmpty()
        val (checked, dishes, ingredients) = context.assets.open("about.txt").bufferedReader().use { it.readLines() }
        val product = ui.label("星布小厨", 25f, INK, true).apply {
            isAccessibilityHeading = true
            setPadding(dp(4), 0, dp(4), 0)
            maxWidth = dp(148)
            fitLine(17, 25)
            // The stroke follows the measured name. It must never take width from the version.
            background = LayerDrawable(arrayOf(panel(0xffffe19a.toInt(), context.d(6)))).apply {
                setLayerHeight(0, dp(10))
                setLayerGravity(0, Gravity.BOTTOM or Gravity.FILL_HORIZONTAL)
                setLayerInsetBottom(0, dp(2))
            }
        }
        val badge = ui.label("v$version", 13f, LEAF, true).apply {
            background = panel(0xffddf0df.toInt(), context.d(15))
            setPadding(dp(10), dp(3), dp(10), dp(3))
            maxWidth = dp(90)
            fitLine(10, 13)
        }
        page.addView(LinearLayout(context).apply {
            gravity = Gravity.CENTER
            isBaselineAligned = false
            addView(product, LayoutParams(WRAP, WRAP))
            addView(badge, LayoutParams(WRAP, WRAP).apply { leftMargin = dp(9) })
        }, LayoutParams(FILL, WRAP))
        note("希望小厨能帮助您做出更多的奇迹盛宴！", centered = true, size = 16f, color = INK, top = 10)
        note("Criiispy", centered = true, size = 15f, color = LEAF, top = 12)

        section("资料复核", checked)
        val counts = SpannableString("$dishes 道菜谱    ·    $ingredients 种食材")
        for (m in Regex("[0-9]+").findAll(counts)) {
            for (style in listOf(RelativeSizeSpan(1.32f), ForegroundColorSpan(0xa46120.opaque()))) {
                counts.setSpan(style, m.range.first, m.range.last + 1, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
            }
        }
        page.addView(ui.label("", 16f, INK, true).apply {
            text = counts
            gravity = Gravity.START
        }, row(9))
        note("配方如有变动，请以游戏内为准。")
        note("离线也能用，画面只在本机识别，不保存、不上传。")

        section("资料与致谢")
        credit("菜谱、食材与配图", "木木攻略")
        credit("厨具图标", "Starcove")
        credit("资料核对", "星布谷星笺 · CozyGameData")
        credit("内置字体", "资源圆体 CN · Cyano Hao")
        note("小厨是非官方工具，免费分享，不以营利为目的。\n游戏名称和美术素材归原权利人所有。", true, 14f, top = 16)
        // Give both destinations equal prominence, even on phones that almost fit the whole page.
        page.addView(LinearLayout(context).apply {
            gravity = Gravity.CENTER_VERTICAL
            isBaselineAligned = false
            background = panel(0xffe4f1e3.toInt(), context.d(24))
            addView(link(Leaf.SOURCES), LayoutParams(0, WRAP, 1f))
            addView(View(context).apply { setBackgroundColor(0xffb2d7bf.toInt()) }, LayoutParams(dp(1), dp(17)))
            addView(link(Leaf.HELP), LayoutParams(0, WRAP, 1f))
        }, row(10))
    }

    private fun help() {
        section("怎么用", top = 0)
        step(1, "先打开《星布谷地》，再回到小厨点「开始识别」。如需悬浮窗权限，请按提示开启。")
        step(2, "在系统提示中确认共享画面。$sharingTip")
        step(3, "回到游戏，在烹饪台选菜或进入「探索菜肴」，配方就会浮在游戏上。拖动浮条可以挪位置。")
        section("怎么看配方")
        note("菜名旁标出所需厨具，下方是食材和份数。紫、金表示食材品质。类别配图只作示意，选食材时以文字要求为准。")
        note("厨艺 4 级起，做菜时有机会获得同类的奇迹盛宴。")
        section("画面与隐私")
        note("画面只在本机处理，不保存、不上传。未选菜或无法确认菜名时，浮条会自动收起。")
        note("收起浮条后仍在共享。离开游戏前，回到小厨点「停止识别」，或锁屏结束共享。", color = INK)
    }

    private fun step(index: Int, value: String) {
        page.addView(LinearLayout(context).apply {
            isBaselineAligned = false
            addView(ui.label(index.toString(), 15f, INK, true).apply {
                background = panel(0xffffe19a.toInt(), context.d(12))
                fitLine(12, 15)
            }, LayoutParams(dp(24), dp(24)).apply { rightMargin = dp(10) })
            addView(ui.label(value, 15f, INK).apply {
                gravity = Gravity.START
                setPadding(0, dp(2), 0, 0)
                setLineSpacing(context.d(5), 1f)
            }, LayoutParams(0, WRAP, 1f))
        }, row(13))
    }

    private fun notice() = context.assets.open("notice.txt").bufferedReader().use { it.readText() }

    private fun sources() {
        val rows = notice().substringBefore("【字体许可原文】").lineSequence().drop(1)
        for (line in rows) {
            if (line.isBlank() || line.startsWith("https://")) continue
            when {
                line.startsWith("【") -> section(line.substringAfter('【').substringBefore('】'),
                    line.substringAfter('】'), if (page.childCount == 0) 0 else 18)
                " · " in line -> credit(line.substringBefore(" · "), line.substringAfter(" · "), true)
                else -> note(line)
            }
        }
        page.addView(link(Leaf.LICENSE, "查看链接与许可原文"), row(13))
    }

    private fun row(top: Int) = LayoutParams(FILL, WRAP).apply { topMargin = dp(top) }

    private fun note(value: String, centered: Boolean = false, size: Float = 15f, color: Int = MUTED,
                     top: Int = 7) {
        page.addView(ui.label(value, size, color).apply {
            gravity = if (centered) Gravity.CENTER_HORIZONTAL else Gravity.START
            setLineSpacing(context.d(5), 1f)
        }, row(top))
    }

    private fun section(name: String, detail: String = "", top: Int = 20) {
        val title = ui.label(name, 17f, LEAF, true).apply { isAccessibilityHeading = true }
        val detailView = ui.label(detail, 13.5f, MUTED).apply { fitLine(11, 14) }
        val line = View(context).apply { setBackgroundColor(0xffe4d9b9.toInt()) }
        page.addView(LinearLayout(context).apply {
            gravity = Gravity.CENTER_VERTICAL
            addView(title)
            addView(line, LayoutParams(0, dp(1), 1f).apply { setMargins(dp(12), 0, dp(10), 0) })
            if (detail.isNotEmpty()) addView(detailView)
        }, row(top))
    }

    /** Keep a pair together even on small screens with very large accessibility text. */
    private fun credit(kind: String, value: String, sourceFirst: Boolean = false) {
        val key = ui.label(kind, 15f, if (sourceFirst) INK else MUTED, sourceFirst).apply { gravity = Gravity.START }
        val source = ui.label(value, 15f, if (sourceFirst) MUTED else INK, !sourceFirst)
        val pair = object : LinearLayout(context) {
            override fun onMeasure(w: Int, h: Int) {
                val stacked = key.paint.measureText(kind) + source.paint.measureText(value) + dp(12) >
                    MeasureSpec.getSize(w)
                orientation = if (stacked) VERTICAL else HORIZONTAL
                source.gravity = if (stacked) Gravity.START else Gravity.END
                super.onMeasure(w, h)
            }
        }
        pair.addView(key, LayoutParams(WRAP, WRAP))
        pair.addView(source, LayoutParams(FILL, WRAP))
        page.addView(pair, row(if (sourceFirst) 12 else 10))
    }

    private fun link(target: Leaf, title: String = target.heading) =
        ui.label("$title  ›", 15f, LEAF, true).apply {
            minHeight = dp(48)
            fitLine(11, 15)
            setPadding(dp(6), 0, dp(6), 0)
            background = RippleDrawable(ColorStateList.valueOf(0x23218362),
                panel(0xffe4f1e3.toInt(), context.d(23)), null)
            button { open(target) }
        }
}
