package io.github.criiispy.petitchef

import android.content.Context
import android.graphics.*
import android.view.View
import kotlin.math.ceil
import kotlin.math.min
import kotlin.math.roundToInt

internal fun Context.dp(value: Int) = (value * resources.displayMetrics.density).roundToInt()

/** Keep only the artwork used by the current session, never a game frame. */
internal class Art(private val context: Context) {
    val face: Typeface = Typeface.createFromAsset(context.assets, "round.ttf")
    private val cache = mutableMapOf<String, Bitmap>()
    fun image(file: String) = cache.getOrPut(file) {
        context.assets.open("icons/$file").use { BitmapFactory.decodeStream(it)!! }
    }
    fun draw(canvas: Canvas, file: String, x: Float, y: Float, span: Float, p: Paint) {
        if (file.isEmpty()) return
        val bitmap = image(file)
        val factor = span / maxOf(bitmap.width, bitmap.height) / 2
        val w = bitmap.width * factor
        val h = bitmap.height * factor
        canvas.drawBitmap(bitmap, null, RectF(x-w, y-h, x+w, y+h), p)
    }
}

/** Mounted only when a real recipe has been recognized in the game. */
internal class RecipeView(context: Context, private val art: Art) : View(context) {
    private val p = Paint(Paint.ANTI_ALIAS_FLAG or Paint.FILTER_BITMAP_FLAG).apply { typeface = art.face }
    private var current: Dish? = null
    private var units = 262f
    private var nameWidth = 0f
    private var badgeWidth = 0f
    private val headerWidth get() = nameWidth + 8f + badgeWidth
    private val widths = FloatArray(4)
    private val logicalHeight get() = if (current?.parts?.isEmpty() == true) 63f else 99f

    fun bind(dish: Dish) {
        if (current === dish) return
        current = dish
        p.textSize = 14.3f
        nameWidth = p.measureText(dish.name)
        p.textSize = 11.8f
        badgeWidth = p.measureText(dish.toolLabel) + if (dish.toolArt.isEmpty()) 14f else 33f
        if (dish.toolArt.isNotEmpty()) art.image(dish.toolArt)
        p.textSize = 11.5f
        var total = 0f
        dish.parts.forEachIndexed { index, part ->
            val label = p.measureText(part.label + " ×" + part.count)
            widths[index] = maxOf(45f, label + 7 + if (part.grade.isEmpty()) 0 else 15)
            total += widths[index]
            if (part.artwork.isNotEmpty()) art.image(part.artwork)
        }
        if (dish.feastArt.isNotEmpty()) art.image(dish.feastArt)
        // Reserve 26 units on both sides of the centered header for the drag handle.
        units = maxOf(222f, total + 18f, headerWidth + 52f)
        contentDescription = dish.description
        requestLayout()
        invalidate()
    }

    override fun onMeasure(widthMeasureSpec: Int, heightMeasureSpec: Int) {
        val target = context.dp(ceil(units).toInt())
        val w = resolveSize(target, widthMeasureSpec)
        setMeasuredDimension(w, resolveSize(ceil(w * logicalHeight / units).toInt(), heightMeasureSpec))
    }

    override fun onDraw(c: Canvas) {
        val dish = current ?: return
        val scale = min(width / units, height / logicalHeight)
        c.save()
        c.scale(scale, scale)
        val mid = units/2
        fun color(value: Int) { p.color = value or 0xff000000.toInt() }
        fun text(s: String, x: Float, y: Float, size: Float, ink: Int) {
            color(ink)
            p.textSize = size
            p.textAlign = Paint.Align.CENTER
            c.drawText(s, x, y, p)
        }
        color(0xe8debf)
        c.drawRoundRect(1f, 3f, units-1f, logicalHeight-1, 18f, 18f, p)
        color(0xfffdf4)
        c.drawRoundRect(1f, 1f, units-1f, logicalHeight-3, 18f, 18f, p)
        val headerLeft = mid - headerWidth/2
        val badgeLeft = headerLeft + nameWidth + 8f
        text(dish.name, headerLeft + nameWidth/2, 19.5f, 14.3f, 0x3f352a)
        color(0xdef2e7)
        c.drawRoundRect(badgeLeft, 5f, badgeLeft + badgeWidth, 24f, 9.5f, 9.5f, p)
        val hasToolArt = dish.toolArt.isNotEmpty()
        if (hasToolArt) art.draw(c, dish.toolArt, badgeLeft + 12f, 14.5f, 18f, p)
        val toolX = badgeLeft + badgeWidth/2 + if (hasToolArt) 9.5f else 0f
        text(dish.toolLabel, toolX, 18.8f, 11.8f, 0x205f51)
        color(0xbeb59d)
        for (i in 0..1) for (j in 0..2) c.drawCircle(14+i*4f, 11+j*4f, 1.1f, p)
        if (dish.parts.isEmpty()) {
            text("没有固定配方", mid, 45f, 12f, 0x796b55)
            c.restore()
            return
        }

        val gap = (units - 18 - widths.take(dish.parts.size).sum()) / dish.parts.size
        var left = 9f
        dish.parts.forEachIndexed { index, part ->
            val w = widths[index] + gap
            val x = left + w/2
            if (index > 0) text("+", left, 47f, 11f, 0xbaac90)
            if (part.artwork.isNotEmpty()) {
                art.draw(c, part.artwork, x, 39f, 27f, p)
            } else {
                text("任选", x, 43f, 10f, 0x7b6b55)
            }
            val mark = part.grade.isNotEmpty()
            val label = part.label + " ×" + part.count
            p.textSize = 11.5f
            if (mark) {
                val gradeX = x - p.measureText(label)/2 - 1
                color(if (part.grade == "金") 0xa0650d else 0x8752ad)
                c.drawRoundRect(gradeX-6.6f, 53f, gradeX+6.6f, 66f, 5f, 5f, p)
                text(part.grade, gradeX, 63.3f, 9.6f, 0xffffff)
            }
            text(label, x + if (mark) 7.5f else 0f, 64f, 11.5f, 0x493e32)
            left += w
        }
        color(0xffefc4)
        c.drawRoundRect(6f, 71f, units-6, 92f, 10.5f, 10.5f, p)
        p.textSize = 11.4f
        val info = "厨艺 4 级起有机会出"
        val infoWidth = p.measureText(info)
        val titleWidth = p.measureText(dish.feast)
        val start = mid - (infoWidth + titleWidth + 26)/2
        art.draw(c, dish.feastArt, start+9, 81f, 19f, p)
        text(info, start+21+infoWidth/2, 85.5f, 11.4f, 0x80602f)
        text(dish.feast, start+26+infoWidth+titleWidth/2, 85.5f, 11.4f, 0x91500e)
        c.restore()
    }
}
