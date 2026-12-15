package io.github.criiispy.petitchef

import android.graphics.Canvas
import android.graphics.Paint
import android.os.Build
import android.view.View
import android.view.ViewGroup
import android.widget.ImageView
import android.widget.ScrollView

/** The picnic bridges the sky and the page. Reserve room for the action before sizing the art. */
internal class KitchenPage(ui: KitchenUi, toggle: () -> Unit, guide: () -> Unit) : ViewGroup(ui.host) {
    private val sky = Meadow()
    private val brand = ui.ribbon("星布小厨")
    val about = ui.smallButton("关于小厨", R.drawable.ic_book, guide)
    private val picnic = ImageView(context).apply {
        scaleType = ImageView.ScaleType.FIT_CENTER
        setImageResource(R.drawable.feast_picnic)
        importantForAccessibility = IMPORTANT_FOR_ACCESSIBILITY_NO
    }
    private val title = ui.label("", 24f, INK, true).apply {
        accessibilityLiveRegion = ACCESSIBILITY_LIVE_REGION_POLITE
    }
    private val description = ui.label("", 16f, MUTED).apply {
        if (Build.VERSION.SDK_INT >= 29) breakStrategy = android.graphics.text.LineBreaker.BREAK_STRATEGY_BALANCED
        setLineSpacing(context.d(6), 1f)
    }
    private val action = CookAction(ui, toggle)
    private val privacy = ui.label("本机识别  ·  不保存画面  ·  无需联网", 13f, 0x657363).apply {
        with(ui) { symbol(R.drawable.ic_shield, 16) }
    }

    private var viewport = 0
    private var centerX = 0
    private var navH = 0
    private var heroH = 0
    private var space = 0
    private val sparkle = Paint(Paint.ANTI_ALIAS_FLAG)

    val scroll = object : ScrollView(context) {
        init {
            isFillViewport = true
            isVerticalScrollBarEnabled = false
            overScrollMode = OVER_SCROLL_IF_CONTENT_SCROLLS
            addView(this@KitchenPage, LayoutParams.MATCH_PARENT, LayoutParams.WRAP_CONTENT)
        }

        override fun onMeasure(widthMeasureSpec: Int, heightMeasureSpec: Int) {
            val height = MeasureSpec.getSize(heightMeasureSpec)
            if (viewport != height) {
                viewport = height
                this@KitchenPage.forceLayout()
            }
            super.onMeasure(widthMeasureSpec, heightMeasureSpec)
        }
    }

    init {
        background = sky
        listOf(brand, about, picnic, title, description, action, privacy).forEach(::addView)
    }

    fun update(active: Boolean, pending: Boolean) {
        title.text = when {
            active -> "正在识菜"
            pending -> "等待系统确认"
            else -> "杏鲍菇厨神系统！"
        }
        description.text = when {
            active -> "回到烹饪台选菜，浮条可以拖动。\n离开游戏前，记得停止识别。"
            pending -> "按系统提示完成授权。\n取消后可以重新开始。"
            else -> {
                val first = if (Build.VERSION.SDK_INT >= 34)
                    "先打开游戏，然后才可以授权选择星布谷地哦~"
                else "请先打开星布谷地，授权后会共享整个屏幕。"
                "$first\n哪怕是没做过的菜，看一眼脑海里也能浮现出配方...！"
            }
        }
        action.bind(active, pending)
        invalidate()
    }

    private fun exact(n: Int) = MeasureSpec.makeMeasureSpec(n.coerceAtLeast(1), MeasureSpec.EXACTLY)
    private fun limit(n: Int) = MeasureSpec.makeMeasureSpec(n.coerceAtLeast(1), MeasureSpec.AT_MOST)
    private val free = MeasureSpec.makeMeasureSpec(0, MeasureSpec.UNSPECIFIED)
    private fun dp(n: Int) = context.dp(n)

    override fun onMeasure(widthMeasureSpec: Int, heightMeasureSpec: Int) {
        val w = MeasureSpec.getSize(widthMeasureSpec)
        val body = (viewport - paddingTop - paddingBottom).coerceAtLeast(1)
        val avail = (w - paddingLeft - paddingRight).coerceAtLeast(1)
        val inner = (avail - dp(44)).coerceIn(1, dp(380))
        centerX = paddingLeft + avail / 2
        about.measure(limit((avail * .4f).toInt()), free)
        brand.measure(limit(avail - about.measuredWidth - dp(22)), free)
        navH = maxOf(brand.measuredHeight, about.measuredHeight) + dp(10)

        title.measure(limit(inner), free)
        description.measure(limit(inner), free)
        action.measure(limit(inner), free)
        privacy.measure(limit(inner), free)
        val textH = title.measuredHeight + description.measuredHeight + privacy.measuredHeight
        val controls = textH + action.measuredHeight + dp(88)
        val minArt = navH + dp(90)
        val h = maxOf(body, minArt + controls)
        val spare = h - controls
        heroH = minOf(spare, (h * .52f).toInt().coerceAtLeast(minArt), navH + dp(420))
        space = spare - heroH
        // Anchor the cloth to the paper edge even when the window is taller than the illustration.
        val artW = minOf(avail - dp(14), dp(478))
        val aspectH = picnic.drawable.run { artW * intrinsicHeight / intrinsicWidth }
        val artH = minOf(aspectH, heroH - navH - dp(16))
        picnic.measure(exact(artW), exact(artH))
        sky.split = paddingTop + heroH
        setMeasuredDimension(w, paddingTop + h + paddingBottom)
    }

    override fun onLayout(changed: Boolean, l: Int, t: Int, r: Int, b: Int) {
        fun place(v: View, x: Int, y: Int): Int {
            val left = x - v.measuredWidth / 2
            v.layout(left, y, left + v.measuredWidth, y + v.measuredHeight)
            return v.bottom
        }
        val center = paddingTop + navH / 2
        place(brand, paddingLeft + brand.measuredWidth / 2, center - brand.measuredHeight / 2)
        place(about, 2 * centerX - paddingLeft - dp(15) - about.measuredWidth / 2,
            center - about.measuredHeight / 2)
        val artRoom = heroH - navH - picnic.measuredHeight
        val bottom = minOf(dp(12), artRoom / 2)
        place(picnic, centerX, paddingTop + heroH - picnic.measuredHeight - bottom)

        val gap = minOf(dp(42), space / 5)
        val start = paddingTop + heroH
        val lead = (space - 2 * gap) / 4
        var y = place(title, centerX, start + dp(19) + lead)
        y = place(description, centerX, y + dp(12))
        y = place(action, centerX, y + dp(24) + gap)
        place(privacy, centerX, y + dp(15) + gap * 2 / 3)
    }

    override fun dispatchDraw(c: Canvas) {
        if (title.measuredWidth + dp(62) < width - paddingLeft - paddingRight) {
            val mid = title.top + title.height * .5f
            sparkle.color = 0xffedae35.toInt()
            c.spark(title.left - context.d(16), mid, context.d(7), sparkle)
            c.spark(title.right + context.d(16), mid, context.d(7), sparkle)
        }
        super.dispatchDraw(c)
    }
}
