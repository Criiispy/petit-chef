package io.github.criiispy.petitchef

import android.content.Context
import android.graphics.PixelFormat
import android.os.Build
import android.view.Gravity
import android.view.MotionEvent
import android.view.View
import android.view.WindowInsets
import android.view.WindowManager
import android.view.WindowManager.LayoutParams
import kotlin.math.roundToInt

internal class FloatingRecipe(private val context: Context, art: Art, unavailable: () -> Unit) {
    private val wm = context.getSystemService(WindowManager::class.java)
    private val card = RecipeView(context, art)
    private val prefs = context.getSharedPreferences("position", Context.MODE_PRIVATE)
    private val params = LayoutParams(LayoutParams.WRAP_CONTENT, LayoutParams.WRAP_CONTENT,
        LayoutParams.TYPE_APPLICATION_OVERLAY, LayoutParams.FLAG_NOT_FOCUSABLE or
            LayoutParams.FLAG_NOT_TOUCH_MODAL, PixelFormat.TRANSLUCENT).apply {
        gravity = Gravity.TOP or Gravity.LEFT
        title = "星布小厨 · 厨具与食材"
        if (Build.VERSION.SDK_INT >= 30) {
            flags = flags or LayoutParams.FLAG_LAYOUT_IN_SCREEN
            layoutInDisplayCutoutMode = LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_ALWAYS
            setFitInsetsTypes(0)
        }
    }
    private var added = false
    private var minX = 0
    private var minY = 0
    private var maxX = 0
    private var maxY = 0
    private var startX = 0f
    private var startY = 0f
    private var xFraction = prefs.getFloat("x", -1f)
    private var yFraction = prefs.getFloat("y", -1f)

    init {
        card.setOnTouchListener { _, e ->
            when (e.actionMasked) {
                MotionEvent.ACTION_DOWN -> {
                    startX = e.rawX - params.x
                    startY = e.rawY - params.y
                }
                MotionEvent.ACTION_MOVE -> if (added) {
                    params.x = (e.rawX-startX).roundToInt().coerceIn(minX, maxX)
                    params.y = (e.rawY-startY).roundToInt().coerceIn(minY, maxY)
                    xFraction = (params.x-minX).toFloat() / (maxX-minX).coerceAtLeast(1)
                    yFraction = (params.y-minY).toFloat() / (maxY-minY).coerceAtLeast(1)
                    try {
                        wm.updateViewLayout(card, params)
                    } catch (_: RuntimeException) {
                        hide()
                        unavailable()
                    }
                }
                MotionEvent.ACTION_UP -> prefs.edit().putFloat("x", xFraction)
                    .putFloat("y", yFraction).apply()
            }
            true
        }
    }

    fun show(dish: Dish) {
        val dm = context.resources.displayMetrics
        val bounds = if (Build.VERSION.SDK_INT >= 30) {
            val metrics = wm.currentWindowMetrics
            val insets = metrics.windowInsets.getInsetsIgnoringVisibility(
                WindowInsets.Type.systemBars() or WindowInsets.Type.displayCutout() or
                    WindowInsets.Type.mandatorySystemGestures())
            val curve = metrics.windowInsets.displayCutout?.waterfallInsets ?: android.graphics.Insets.NONE
            SafeArea(metrics.bounds.width(), metrics.bounds.height(), dm.density,
                maxOf(curve.left, insets.left), maxOf(curve.top, insets.top),
                maxOf(curve.right, insets.right), maxOf(curve.bottom, insets.bottom))
        } else {
            SafeArea(dm.widthPixels, dm.heightPixels, dm.density, 0, 0, 0, 0)
        }
        val maxWidth = minOf(bounds.w, (bounds.width * .42f).roundToInt(), bounds.h * 2)
        card.bind(dish)
        card.measure(View.MeasureSpec.makeMeasureSpec(maxWidth, View.MeasureSpec.AT_MOST),
            View.MeasureSpec.makeMeasureSpec(0, View.MeasureSpec.UNSPECIFIED))
        params.width = card.measuredWidth
        params.height = card.measuredHeight
        minX = bounds.x
        minY = bounds.y
        maxX = minX + (bounds.w - params.width).coerceAtLeast(0)
        maxY = minY + (bounds.h - params.height).coerceAtLeast(0)
        params.x = if (xFraction < 0) bounds.initialX(params.width)
            else minX + ((maxX-minX)*xFraction).roundToInt()
        params.y = if (yFraction < 0) bounds.initialY(params.height)
            else minY + ((maxY-minY)*yFraction).roundToInt()
        if (added) wm.updateViewLayout(card, params) else {
            wm.addView(card, params)
            added = true
        }
    }

    fun hide() {
        if (!added) return
        added = false
        try { wm.removeViewImmediate(card) } catch (_: RuntimeException) { /* detached or permission revoked */ }
    }
}
