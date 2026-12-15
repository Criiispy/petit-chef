package io.github.criiispy.petitchef

import android.app.Activity
import android.content.Context
import android.content.res.ColorStateList
import android.graphics.*
import android.graphics.drawable.GradientDrawable
import android.graphics.drawable.RippleDrawable
import android.os.Build
import android.util.TypedValue
import android.view.*
import android.view.accessibility.AccessibilityNodeInfo
import android.widget.*

internal const val INK = 0x513d2b
internal const val MUTED = 0x78634d
internal const val LEAF = 0x17745f
internal const val CREAM = 0xfff9e7

internal fun Int.opaque() = this or Color.BLACK
internal fun Context.d(value: Int) = dp(value).toFloat()
// Keep short controls on one line. Body text still follows the full system scale.
internal fun TextView.fitLine(minDp: Int, maxSp: Int) {
    maxLines = 1
    val maxPx = TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_SP, maxSp.toFloat(),
        resources.displayMetrics).toInt().coerceAtLeast(2)
    setAutoSizeTextTypeUniformWithConfiguration(
        minOf(context.dp(minDp), maxPx - 1), maxPx, 1, TypedValue.COMPLEX_UNIT_PX)
}
internal fun panel(color: Int, radius: Float) = GradientDrawable().apply {
    setColor(color)
    cornerRadius = radius
}

internal fun View.button(action: () -> Unit) {
    isFocusable = true
    accessibilityDelegate = object : View.AccessibilityDelegate() {
        override fun onInitializeAccessibilityNodeInfo(host: View, info: AccessibilityNodeInfo) {
            super.onInitializeAccessibilityNodeInfo(host, info)
            info.className = Button::class.java.name
        }
    }
    setOnClickListener { action() }
}

internal class KitchenUi(val host: Activity) {
    val art = Art(host)
    private val regular = Typeface.createFromAsset(host.assets, "body.ttf")

    fun label(value: String, sp: Float, ink: Int = INK, bold: Boolean = false) = TextView(host).apply {
        text = value
        setTextSize(TypedValue.COMPLEX_UNIT_SP, sp)
        typeface = if (bold) art.face else regular
        gravity = Gravity.CENTER
        setTextColor(ink.opaque())
        includeFontPadding = false
        setLineSpacing(host.d(3), 1f)
        importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_YES
    }

    fun TextView.symbol(id: Int, size: Int) {
        val icon = host.getDrawable(id)!!.mutate()
        icon.setBounds(0, 0, host.dp(size), host.dp(size))
        setCompoundDrawables(icon, null, null, null)
        compoundDrawablePadding = host.dp(6)
    }

    private fun buttonFace(inset: Int) = android.graphics.drawable.InsetDrawable(
        RippleDrawable(ColorStateList.valueOf(0x38ffffff), panel(0xcc2e312a.toInt(), host.d(26)), null),
        inset, host.dp(5), inset, host.dp(5))

    fun close(description: String, onClick: () -> Unit) = ImageButton(host).apply {
        background = buttonFace(host.dp(5))
        setImageResource(R.drawable.ic_cross)
        scaleType = ImageView.ScaleType.CENTER
        contentDescription = description
        setOnClickListener { onClick() }
    }

    fun smallButton(value: String, icon: Int, onClick: () -> Unit) =
        label(value, 14f, 0xfff9e5, true).apply {
            background = buttonFace(0)
            symbol(icon, 17)
            fitLine(11, 14)
            minHeight = host.dp(48)
            setPadding(host.dp(13), 0, host.dp(13), 0)
            button(onClick)
        }

    fun ribbon(value: String) = label(value, 21f, 0x634126, true).apply {
        symbol(R.drawable.ic_pot, 23)
        background = TabRibbon()
        fitLine(12, 21)
        minHeight = host.dp(43)
        setPadding(host.dp(23), host.dp(5), host.dp(25), host.dp(6))
        isAccessibilityHeading = true
    }
}

/** Draw behind bars. Only controls consume the union of visible bars and the physical cutout. */
@Suppress("DEPRECATION")
internal fun Activity.fullPage(page: View, lightNav: Boolean, safe: View = page) {
    if (Build.VERSION.SDK_INT >= 28) {
        window.attributes = window.attributes.apply {
            layoutInDisplayCutoutMode = if (Build.VERSION.SDK_INT >= 30)
                WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_ALWAYS
            else WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES
        }
    }
    if (Build.VERSION.SDK_INT >= 29) {
        window.isStatusBarContrastEnforced = false
        window.isNavigationBarContrastEnforced = false
    }
    if (Build.VERSION.SDK_INT >= 30) {
        window.setDecorFitsSystemWindows(false)
        val nav = WindowInsetsController.APPEARANCE_LIGHT_NAVIGATION_BARS
        window.decorView.windowInsetsController?.setSystemBarsAppearance(if (lightNav) nav else 0,
            nav or WindowInsetsController.APPEARANCE_LIGHT_STATUS_BARS)
    } else {
        window.decorView.systemUiVisibility = View.SYSTEM_UI_FLAG_LAYOUT_STABLE or
            View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN or View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION or
            (if (lightNav) View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR else 0)
    }
    page.setOnApplyWindowInsetsListener { _, insets ->
        val v = safe
        if (Build.VERSION.SDK_INT >= 30) {
            val bars = insets.getInsets(WindowInsets.Type.systemBars() or WindowInsets.Type.displayCutout())
            val waterfall = insets.displayCutout?.waterfallInsets
            v.setPadding(maxOf(bars.left, waterfall?.left ?: 0), maxOf(bars.top, waterfall?.top ?: 0),
                maxOf(bars.right, waterfall?.right ?: 0), maxOf(bars.bottom, waterfall?.bottom ?: 0))
        } else {
            val cut = insets.displayCutout
            v.setPadding(maxOf(insets.systemWindowInsetLeft, cut?.safeInsetLeft ?: 0),
                maxOf(insets.systemWindowInsetTop, cut?.safeInsetTop ?: 0),
                maxOf(insets.systemWindowInsetRight, cut?.safeInsetRight ?: 0),
                maxOf(insets.systemWindowInsetBottom, cut?.safeInsetBottom ?: 0))
        }
        insets
    }
    setContentView(page)
}

internal fun Canvas.spark(x: Float, y: Float, r: Float, paint: Paint) {
    val path = Path().apply {
        moveTo(x, y-r)
        quadTo(x+r*.14f,y-r*.15f,x+r*.8f,y)
        quadTo(x+r*.14f,y+r*.14f,x,y+r)
        quadTo(x-r*.14f,y+r*.14f,x-r*.8f,y)
        quadTo(x-r*.14f,y-r*.15f,x,y-r)
    }
    drawPath(path,paint)
}

/** Folded end and a perforated seam like the cooking station's category tag. */
private class TabRibbon : android.graphics.drawable.Drawable() {
    private val p = Paint(Paint.ANTI_ALIAS_FLAG)
    override fun draw(c: Canvas) {
        val w = bounds.width().toFloat()
        val h = bounds.height().toFloat()
        c.save()
        c.translate(bounds.left.toFloat(), bounds.top.toFloat())
        val shape = Path().apply {
            moveTo(0f, h*.06f)
            lineTo(w-h*.13f, 0f)
            quadTo(w, 0f, w-h*.06f, h*.14f)
            lineTo(w-h*.2f,h*.45f)
            lineTo(w-h*.06f,h*.79f)
            quadTo(w,h*.93f,w-h*.14f,h*.92f)
            lineTo(0f,h*.96f)
            close()
        }
        p.color = 0xb39d5123.toInt()
        c.translate(0f,h*.045f)
        c.drawPath(shape,p)
        c.translate(0f,-h*.045f)
        p.color = 0xfffaca61.toInt()
        c.drawPath(shape,p)
        p.color = 0xffe9a844.toInt()
        c.drawRect(0f,h*.06f,h*.30f,h*.95f,p)
        p.color = 0xffbc8035.toInt()
        for(i in 0..3) c.drawCircle(h*.30f,h*(.19f+i*.2f),h*.039f,p)
        c.restore()
    }
    override fun setAlpha(alpha: Int) { p.alpha = alpha }
    override fun setColorFilter(filter: ColorFilter?) { p.colorFilter = filter }
    @Deprecated("Legacy Drawable contract")
    override fun getOpacity() = PixelFormat.TRANSLUCENT
}
