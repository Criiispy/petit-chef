package io.github.criiispy.petitchef

import kotlin.math.min
import kotlin.math.roundToInt

/** In physical pixels. Some curved displays report zero waterfall insets. */
internal class SafeArea(val width: Int, val height: Int, density: Float,
                        left: Int, top: Int, right: Int, bottom: Int) {
    private val short = min(width, height)
    private val rim = maxOf((12 * density).roundToInt(), (short * .048f).roundToInt())
    private val pad = (4 * density).roundToInt()
    val x = maxOf(left + pad, rim)
    val y = maxOf(top + pad, rim)
    val w = (width - x - maxOf(right + pad, rim)).coerceAtLeast(1)
    val h = (height - y - maxOf(bottom + pad, rim)).coerceAtLeast(1)

    fun initialX(cardWidth: Int) = min(width*.537f, width*.87f-cardWidth).roundToInt()
        .coerceIn(x, x + maxOf(0, w-cardWidth))
    fun initialY(cardHeight: Int) = min(height*.475f, height*.79f-cardHeight).roundToInt()
        .coerceIn(y, y + maxOf(0, h-cardHeight))
}
