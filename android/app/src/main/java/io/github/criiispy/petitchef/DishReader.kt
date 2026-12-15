package io.github.criiispy.petitchef

import java.nio.ByteBuffer
import java.nio.ByteOrder
import kotlin.math.abs
import kotlin.math.roundToInt

/** RGBA_8888 is read in place. Row padding is not part of the picture. */
internal interface Frame {
    val width: Int
    val height: Int
    fun rgb(x: Int, y: Int): Int
}

internal class Plane(
    override val width: Int, override val height: Int,
    private val stride: Int, private val step: Int, bytes: ByteBuffer
) : Frame {
    private val data = bytes.order(ByteOrder.BIG_ENDIAN)
    private val offset = data.position()
    init {
        require(step >= 4 && stride >= width * step)
        require(offset + (height - 1) * stride + (width - 1) * step + 4 <= data.limit())
    }
    override fun rgb(x: Int, y: Int) = data.getInt(offset + y * stride + x * step) ushr 8
}

private val Int.r get() = this ushr 16
private val Int.g get() = (this ushr 8) and 255
private val Int.b get() = this and 255
private fun Int.cream() = r > 216 && g > 204 && b > 170 && r - b in 9..55
private fun Int.teal() = r in 37..142 && g in 133..224 && g - r > 58 && abs(g - b) < 26
private fun Int.ink(light: Boolean) =
    if (light) r > 203 && g > 201 && b > 174 else g < 139 && r in 42..161 && r >= g && g >= b

/**
 * The background strip above a card and the last solid line of the explore ribbon
 * provide independent local rulers. No 16:9 crop, absolute screen x, or system OCR.
 */
internal class DishReader(private val menu: Menu) {
    private val maxLetters = menu.lengths.keys.max()
    private val mask = IntArray(maxLetters * 256)
    private var previous: Dish? = null
    private val stamp = IntArray(48 * 8 + 12 * 12)
    private val positions = IntArray(stamp.size)
    private var lastW = 0
    private var lastH = 0
    var nearStove = false
        private set

    fun reset() {
        previous = null
        nearStove = false
    }

    fun read(f: Frame): Dish? {
        if (previous != null && f.width == lastW && f.height == lastH && unchanged(f)) return previous
        reset()
        if (f.height < 270 || f.width < f.height) return null
        // Search by the size of the landmark, not its position on the display.
        // At 720p the coarse grid is 6 x 4 px. locate() refines both edges
        // at pixel resolution. This also covers off-centre, letterboxed games.
        val dx = (f.height / 120).coerceAtLeast(1)
        val dy = (f.height / 180).coerceAtLeast(1)
        val limit = f.width
        var warm = 0
        var y = 0
        while (y < f.height) {
            var start = 0
            var band = 0
            var x = 0
            while (x <= limit + dx) {
                val c = if (x < limit) f.rgb(x, y) else 0
                val next = when {
                    c.teal() -> 1
                    c.cream() -> 2
                    else -> 0
                }
                if (y < f.height / 6 && c.r > 155 && c.r-c.g > 28 && c.g-c.b > 39) warm++
                if (next != band) {
                    val span = x - start
                    if (band == 2 && span in f.height/8..f.height*3/5 ||
                        band == 1 && span in f.height/4..f.height*5/4) {
                        val found = locate(f, start, x.coerceAtMost(limit), y, band == 1, dx)
                        if (found != null) {
                            previous = found
                            nearStove = true
                            return found
                        }
                    }
                    start = x
                    band = next
                }
                x += dx
            }
            y += dy
        }
        nearStove = warm > f.height * f.height / (dx * dy * 105)
        return null
    }

    private fun locate(f: Frame, start: Int, end: Int, y: Int, light: Boolean, step: Int): Dish? {
        var a = start
        var b = end
        while (a > 0 && f.rgb(a-1, y).let { if (light) it.teal() else it.cream() }) a--
        while (b > end-step && f.rgb(b-1, y).let { if (light) !it.teal() else !it.cream() }) b--
        var scale = (b - a) / (if (light) 554f else 294f)
        if (scale < .26f) return null
        val from = a + (scale * if (light) 155 else 7).toInt()
        val to = a + (scale * if (light) 457 else 293).toInt()
        val edge = y + (scale * if (light) -51 else 61).roundToInt()
        if (edge < 1 || edge >= f.height || to >= f.width) return null

        // Walk away from the solid edge until we hit the title, then find its ink box.
        val inc = if (light) -1 else 1
        var first = -1
        var last = -1
        var left = to
        var right = from
        var row = y
        while (row != edge) {
            var n = 0
            var lo = to
            var hi = from
            for (x in from until to) {
                if (f.rgb(x, row).ink(light)) {
                    if (n++ == 0) lo = x
                    hi = x
                }
            }
            if (n >= 2) {
                if (first < 0) first = row
                last = row
                left = minOf(left, lo)
                right = maxOf(right, hi)
            } else if (first >= 0 && abs(row - last) > scale * 2) break
            if (first < 0 && abs(row-y) > scale * (if (light) 17 else 29)) return null
            row += inc
        }
        val height = abs(last-first)+1
        // On phones the ribbon bleeds under the camera cutout, while the text,
        // portrait and right edge all move together. Remeasure from that edge.
        if (light) {
            val measured = (b - left) / 380f
            if (measured < .26f || measured / scale !in .75f..1.06f) return null
            scale = measured
        }
        if (first < 0 || height !in (20*scale).toInt()..(38*scale).roundToInt()) return null
        val center = (left + right + 1) / 2f
        val cy = (first + last + 1) / 2f
        if (!light && abs((center-a)/scale - 150) > 12) return null
        val cx = if (light) left - 77f * scale else center
        val iy = cy - (if (light) 25f else 95f) * scale
        val iconSize = (if (light) 60f else 86f) * scale
        if (cx < iconSize || iy < iconSize*.72f || cx+iconSize >= f.width) return null

        fun match(count: Int, size: Float): Dish? {
            val candidates = menu.lengths[count] ?: return null
            val origin = center - count * size / 2
            val top = cy - size / 2
            if (origin < 0 || origin + count*size >= f.width || top < 0 || top + size >= f.height) return null
            sample(f, origin, top, size, count, light)
            val dish = compare(candidates, count) ?: return null
            if (!confirm(f, dish, cx, iy, iconSize, scale)) return null
            remember(f, origin, top, size, count, cx, iy, iconSize)
            return dish
        }

        val width = right - left + 1
        val normal = 100f / 3 * scale
        val count = (width / normal).roundToInt()
        if (abs(width - count*normal) <= 10*scale) {
            match(count, normal)?.let { return it }
        }

        // The card shrinks long names to fit, but the portrait keeps its original
        // size and offset. Infer possible character widths from the ink height,
        // not from a fixed length or a specific dish name.
        if (light) return null
        for (letters in count+1..maxLetters) {
            // Restore the small outer bearings omitted by the ink bounds.
            val fitted = (width + 3*scale) / letters
            if (fitted < normal*.68f || height > fitted*1.1f) break
            if (height >= fitted*.75f) match(letters, fitted)?.let { return it }
        }
        return null
    }

    private fun sample(f: Frame, x: Float, y: Float, size: Float, count: Int, light: Boolean) {
        val delta = size / 32
        for (k in 0 until count) for (j in 0..15) for (i in 0..15) {
            val px = x + (k * 32 + i * 2 + .5f) * delta
            val py = y + (j * 2 + .5f) * delta
            fun ink(u: Float, v: Float): Int {
                val color = f.rgb(u.toInt(), v.toInt())
                val value = if (light) color.r - 116 else 214 - color.g
                return (value * 2).coerceIn(0, 255)
            }
            mask[k*256 + j*16 + i] = (ink(px, py) + ink(px+delta, py) +
                ink(px, py+delta) + ink(px+delta, py+delta)) / 4
        }
    }

    private fun compare(choices: List<Dish>, count: Int): Dish? {
        var best = Int.MAX_VALUE
        var second = Int.MAX_VALUE
        var result: Dish? = null
        for (dish in choices) {
            var error = 0
            for (i in dish.glyphs.indices) {
                error += abs((dish.glyphs[i].toInt() and 255) - mask[i])
                if (error >= second) break
            }
            if (error < best) {
                second = best
                best = error
                result = dish
            } else if (error < second) second = error
        }
        return result?.takeIf { best < 62 * 256 * count && second - best >= 5 * 256 * count }
    }

    private fun confirm(f: Frame, d: Dish, x: Float, y: Float, span: Float, scale: Float): Boolean {
        val limit = d.rgb.size * 3 * 31
        for (zoom in zooms) for (dy in offsetsY) for (dx in offsetsX) {
            val w = span * zoom
            val ox = x + dx * scale
            val oy = y + dy * scale
            var sum = 0
            for (i in d.rgb.indices) {
                val p = f.rgb((ox + w * d.x[i]).toInt(), (oy + w * d.y[i]).toInt())
                val q = d.rgb[i]
                sum += minOf(260, abs(p.r-q.r) + abs(p.g-q.g) + abs(p.b-q.b))
                if (sum >= limit) break
            }
            if (sum < limit) return true
        }
        return false
    }

    private fun remember(f: Frame, x: Float, y: Float, size: Float, count: Int,
                         cx: Float, cy: Float, span: Float) {
        lastW = f.width
        lastH = f.height
        var i = 0
        fun add(u: Float, v: Float) {
            positions[i] = v.toInt() * lastW + u.toInt()
            stamp[i++] = f.rgb(u.toInt(), v.toInt())
        }
        for (v in 0..7) for (u in 0..47) {
            add(x + size * count * (u+.5f)/48, y + size*(v+.5f)/8)
        }
        for (v in -6..5) for (u in -6..5) add(cx + u*span/15, cy + v*span/15)
    }

    private fun unchanged(f: Frame): Boolean {
        var changed = 0
        for (i in positions.indices) {
            val p = f.rgb(positions[i] % lastW, positions[i] / lastW)
            val q = stamp[i]
            if (abs(p.r-q.r) + abs(p.g-q.g) + abs(p.b-q.b) > 65 && ++changed > 8) return false
        }
        return true
    }

    private companion object {
        val zooms = floatArrayOf(1.14f, 1.08f, 1.2f, 1f)
        val offsetsX = intArrayOf(0, 2, -2, 4, -4)
        val offsetsY = intArrayOf(3, 5, 1, -1, 7)
    }
}
