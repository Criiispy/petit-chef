package io.github.criiispy.petitchef

import android.util.TypedValue
import android.view.Gravity
import android.widget.TextView

/** Size to the illustrated button, clamped by the space left in the window. */
internal class CookAction(ui: KitchenUi, onClick: () -> Unit) : TextView(ui.host) {
    private val start = context.getDrawable(R.drawable.action_mocha)!!

    init {
        typeface = ui.art.face
        setTextSize(TypedValue.COMPLEX_UNIT_SP, 20f)
        includeFontPadding = false
        gravity = Gravity.CENTER
        letterSpacing = .02f
        fitLine(16, 20)
        minWidth = start.intrinsicWidth
        maxWidth = start.intrinsicWidth
        minHeight = start.intrinsicHeight
        button(onClick)
    }

    fun bind(running: Boolean, pending: Boolean) {
        isEnabled = !pending
        text = when {
            pending -> "等待确认"
            running -> "停止识别"
            else -> "开始识别"
        }
        background = when {
            pending -> panel(0xffebe1c9.toInt(), context.d(26))
            running -> panel(0xff267665.toInt(), context.d(26))
            else -> start
        }
        setTextColor(when {
            pending -> 0x776650
            running -> 0xfffcef
            else -> 0xfff6d8
        }.opaque())
        setCompoundDrawablesWithIntrinsicBounds(if (running) R.drawable.ic_stop else 0, 0, 0, 0)
        compoundDrawablePadding = if (running) context.dp(8) else 0
        // Keep the label aligned when the spoon changes to the stop symbol.
        val left = when {
            pending -> 26
            running -> 6
            else -> 38
        }
        setPadding(context.dp(left), 0, context.dp(26), 0)
    }

    override fun dispatchSetPressed(pressed: Boolean) {
        super.dispatchSetPressed(pressed)
        val scale = if (pressed) .965f else 1f
        animate().scaleX(scale).scaleY(scale).setDuration(if (pressed) 65 else 125).start()
    }
}
