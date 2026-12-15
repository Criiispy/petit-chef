package io.github.criiispy.petitchef

import android.animation.Animator
import android.animation.AnimatorListenerAdapter
import android.animation.ValueAnimator
import android.graphics.Canvas
import android.graphics.Paint
import android.graphics.Path
import android.graphics.Rect
import android.graphics.RectF
import android.view.MotionEvent
import android.view.View
import android.view.ViewTreeObserver
import android.view.accessibility.AccessibilityManager
import android.view.animation.LinearInterpolator
import android.widget.FrameLayout
import kotlin.math.hypot
import kotlin.math.sin

/** The recipe flies out of the book button and lands precisely on the illustrated card. */
internal class SecretReveal(
    ui: KitchenUi,
    private val portrait: View,
    private val originX: Float,
    private val originY: Float
) : FrameLayout(ui.host) {
    private val brush = Paint(Paint.ANTI_ALIAS_FLAG or Paint.FILTER_BITMAP_FLAG)
    private val cake = ui.art.image("dishes_d526.png")
    private val clip = context.getDrawable(R.drawable.ic_secret_clip)!!
    private val region = Rect()
    private val iris = Path()
    private val shape = RectF()
    private var progress = 0f
    private var targetX = 0f
    private var targetY = 0f
    private var cardWidth = 0f
    private var closing = false
    private var animator: ValueAnimator? = null

    private fun motionAllowed() = ValueAnimator.areAnimatorsEnabled() &&
        !context.getSystemService(AccessibilityManager::class.java).isTouchExplorationEnabled

    fun open(first: Boolean) {
        if (!motionAllowed()) {
            progress = 1f
            return
        }
        // Measure the actual image after system bar, cutout and scroll insets have settled.
        viewTreeObserver.addOnPreDrawListener(object : ViewTreeObserver.OnPreDrawListener {
            override fun onPreDraw(): Boolean {
                viewTreeObserver.removeOnPreDrawListener(this)
                if (closing) return true
                portrait.getDrawingRect(region)
                if (region.isEmpty) {
                    progress = 1f
                    return true
                }
                offsetDescendantRectToMyCoords(portrait, region)
                // Normalized center and width of the tilted card in secret_recipe.webp.
                targetX = region.left + region.width() * .237f
                targetY = region.top + region.height() * .644f
                cardWidth = region.width() * .252f
                play(1f, if (first) 800L else 440L) {}
                return true
            }
        })
    }

    fun close(done: () -> Unit) {
        if (closing) return
        closing = true
        animator?.cancel()
        if (!motionAllowed() || progress < 1f) {
            done()
            return
        }
        play(0f, 240L, done)
    }

    private fun play(end: Float, millis: Long, done: () -> Unit) {
        animator = ValueAnimator.ofFloat(progress, end).apply {
            duration = millis
            interpolator = LinearInterpolator()
            addUpdateListener {
                progress = it.animatedValue as Float
                invalidate()
            }
            addListener(object : AnimatorListenerAdapter() {
                override fun onAnimationEnd(animation: Animator) {
                    animator = null
                    done()
                }
            })
            start()
        }
    }

    override fun onDetachedFromWindow() {
        animator?.removeAllListeners()
        animator?.cancel()
        super.onDetachedFromWindow()
    }

    // Ignore a second tap on the book while the close control is still hidden.
    override fun onInterceptTouchEvent(event: MotionEvent): Boolean =
        closing || progress < .82f || super.onInterceptTouchEvent(event)

    private fun fraction(from: Float, to: Float): Float {
        val t = ((progress - from) / (to - from)).coerceIn(0f, 1f)
        return t * t * (3 - 2 * t)
    }

    override fun dispatchDraw(canvas: Canvas) {
        if (progress >= 1f) {
            super.dispatchDraw(canvas)
            return
        }
        if (progress <= 0f) return
        if (closing) {
            reveal(canvas, originX, originY, fraction(0f, 1f))
            return
        }
        val reach = fraction(.38f, .89f)
        if (reach > 0f) reveal(canvas, targetX, targetY, reach)
        val travel = fraction(0f, .49f)
        val arc = sin(travel * Math.PI).toFloat()
        val x = originX + (targetX - originX) * travel
        val y = originY + (targetY - originY) * travel + arc * cardWidth * .66f
        val alpha = fraction(0f, .1f) * (1f - fraction(.49f, .59f))
        if (alpha > 0f) {
            val size = cardWidth * (.24f + .76f * travel + .55f * arc)
            canvas.save()
            canvas.translate(x, y)
            canvas.rotate(20f - 35f * travel - 7f * arc)
            canvas.scale(size, size)
            drawCard(canvas, alpha)
            canvas.restore()
        }
        val glow = fraction(.48f, .65f) * (1 - fraction(.68f, 1f))
        if (glow > 0f) {
            val spread = fraction(.48f, .94f)
            brush.color = 0xffffbc46.toInt()
            canvas.spark(targetX + cardWidth * (.45f + spread * .22f),
                targetY - cardWidth * .44f, cardWidth * glow * .12f, brush)
            brush.color = 0xfffff9ce.toInt()
            canvas.spark(targetX - cardWidth * .1f, targetY - cardWidth * .44f,
                cardWidth * glow * .16f, brush)
            canvas.spark(targetX - cardWidth * (.52f + spread * .14f),
                targetY + cardWidth * .31f, cardWidth * glow * .08f, brush)
        }
    }

    /** Four rounded points open into the whole sheet. No snapshot of the underlying activity. */
    private fun reveal(c: Canvas, x: Float, y: Float, t: Float) {
        if (t >= 1f) {
            super.dispatchDraw(c)
            return
        }
        val r = hypot(maxOf(x, width - x), maxOf(y, height - y)) * 1.16f * t
        val k = r * (.09f + .65f * t)
        iris.rewind()
        iris.moveTo(x, y - r)
        iris.quadTo(x + k, y - k, x + r, y)
        iris.quadTo(x + k, y + k, x, y + r)
        iris.quadTo(x - k, y + k, x - r, y)
        iris.quadTo(x - k, y - k, x, y - r)
        iris.close()
        brush.style = Paint.Style.STROKE
        brush.strokeWidth = context.d(9) * (1f - t)
        brush.color = 0xffffd46a.toInt()
        c.drawPath(iris, brush)
        brush.style = Paint.Style.FILL
        c.save()
        c.clipPath(iris)
        super.dispatchDraw(c)
        c.restore()
    }

    private fun drawCard(c: Canvas, opacity: Float) {
        val a = (255 * opacity).toInt()
        brush.color = 0xffb96b3b.toInt()
        brush.alpha = a
        c.drawRoundRect(-.5f, -.64f, .5f, .65f, .06f, .06f, brush)
        brush.color = 0xfffff1d3.toInt()
        brush.alpha = a
        c.drawRoundRect(-.49f, -.632f, .49f, .626f, .055f, .055f, brush)
        shape.set(-.36f, -.54f, .36f, .56f)
        c.drawBitmap(cake, null, shape, brush)
        c.save()
        c.scale(.01f, .01f)
        clip.setBounds(-41, -78, -18, -42)
        clip.alpha = a
        clip.draw(c)
        c.restore()
    }
}
