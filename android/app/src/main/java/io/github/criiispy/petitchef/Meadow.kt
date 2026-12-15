package io.github.criiispy.petitchef

import android.graphics.*
import android.graphics.drawable.Drawable
import kotlin.math.min

/** Backdrop for the home and help screens. No frame timer or full-screen bitmap. */
internal class Meadow : Drawable() {
    var split = 0
    var parchment = true
    private val ink = Paint(Paint.ANTI_ALIAS_FLAG)
    private val path = Path()
    private var shade: Shader? = null
    private var oldHeight = 0f

    override fun draw(canvas: Canvas) {
        val w = bounds.width().toFloat()
        val h = bounds.height().toFloat()
        val edge = split.toFloat()
        val skyH = if (parchment) edge else h
        if (skyH < 1f || w < 1f) return
        val unit = min(skyH, w)
        if (oldHeight != skyH) {
            oldHeight = skyH
            shade = LinearGradient(0f, 0f, 0f, skyH,
                intArrayOf(0xff328cb0.toInt(), 0xff76cfdd.toInt(), 0xffceefd2.toInt()),
                floatArrayOf(0f, .47f, .88f), Shader.TileMode.CLAMP)
        }
        ink.color = Color.WHITE
        ink.shader = shade
        canvas.drawRect(0f, 0f, w, h, ink)
        ink.shader = null

        fun cloud(x: Float, y: Float, size: Float) {
            canvas.save()
            canvas.translate(x * w, y * skyH)
            canvas.scale(size * unit, size * unit)
            path.rewind()
            path.moveTo(-1f, 0f)
            path.quadTo(-.87f, -.23f, -.54f, -.18f)
            path.cubicTo(-.47f, -.69f, .17f, -.78f, .30f, -.25f)
            path.quadTo(.56f, -.32f, .68f, -.12f)
            path.quadTo(.92f, -.14f, 1f, 0f)
            path.quadTo(.11f, .04f, -1f, 0f)
            canvas.drawPath(path, ink)
            canvas.restore()
        }

        fun hill(x: Float, y: Float, rx: Float, color: Int) {
            ink.color = color
            canvas.drawOval(x - rx, y, x + rx, y + unit * .85f, ink)
        }

        if (!parchment) {
            ink.color = 0x69ffffed
            cloud(.01f, .23f, .18f)
            cloud(.97f, .31f, .14f)
            cloud(.17f, .83f, .12f)
            cloud(.88f, .79f, .18f)
            ink.color = 0xfffff6bf.toInt()
            canvas.spark(.12f * w, .16f * skyH, .018f * unit, ink)
            canvas.spark(.17f * w, .15f * skyH, .008f * unit, ink)
            canvas.spark(.9f * w, .18f * skyH, .013f * unit, ink)
            hill(.05f * w, h - .26f * unit, w * .71f, 0xffa6daba.toInt())
            hill(w, h - .31f * unit, w * .72f, 0xff91d5b5.toInt())
            hill(.12f * w, h - .15f * unit, w * .75f, 0xff71c8a7.toInt())
            return
        }

        ink.color = 0x88ffffed.toInt()
        cloud(.03f, .47f, .23f)
        cloud(.95f, .36f, .19f)
        cloud(.76f, .40f, .057f)
        ink.color = 0xe7fffaca.toInt()
        canvas.spark(w * .23f, skyH * .30f, unit * .021f, ink)
        canvas.spark(w * .68f, skyH * .32f, unit * .017f, ink)
        canvas.spark(w * .73f, skyH * .28f, unit * .009f, ink)

        hill(.1f * w, skyH * .65f, w * .65f, 0xffa6daba.toInt())
        hill(w, skyH * .61f, w * .68f, 0xff91d5b5.toInt())
        hill(-.1f * w, skyH * .74f, w * .68f, 0xff71c8a7.toInt())
        hill(1.2f * w, skyH * .72f, w * .76f, 0xff6bc2a3.toInt())

        path.rewind()
        val table = edge - unit * .19f
        path.moveTo(0f, table)
        path.cubicTo(w * .29f, table - unit * .08f, w * .63f, table + unit * .09f, w, table - unit * .013f)
        path.lineTo(w, h)
        path.lineTo(0f, h)
        path.close()
        canvas.save()
        canvas.translate(0f, -unit * .022f)
        ink.color = 0x5afff7c1
        canvas.drawPath(path, ink)
        canvas.restore()
        ink.color = CREAM.opaque()
        canvas.drawPath(path, ink)
    }

    override fun setAlpha(alpha: Int) { ink.alpha = alpha }
    override fun setColorFilter(filter: ColorFilter?) { ink.colorFilter = filter }
    @Deprecated("Legacy Drawable contract")
    override fun getOpacity() = PixelFormat.TRANSLUCENT
}
