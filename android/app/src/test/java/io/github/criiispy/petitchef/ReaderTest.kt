package io.github.criiispy.petitchef

import org.junit.Assert.*
import org.junit.Assume.assumeTrue
import org.junit.Test
import java.awt.Color
import java.awt.Font
import java.awt.RenderingHints
import java.awt.image.BufferedImage
import java.io.File
import java.nio.ByteBuffer
import javax.imageio.ImageIO

class ReaderTest {
    private val menu = Menu(File(System.getProperty("kitchen.catalog"), "menu.bin").inputStream())
    private val work = File(requireNotNull(System.getProperty("kitchen.work")))
    private val demo = menu.dishes.size == 12 && menu.dishes.first().id == "d9000"

    @Test fun recipes() {
        assertEquals(if (demo) 12 else 165, menu.dishes.map { it.id }.toSet().size)
        val fixed = menu.dishes.filter { it.parts.isNotEmpty() }
        assertEquals(if (demo) 4 else 153, fixed.size)
        assertEquals(if (demo) 10 else 421, fixed.sumOf { it.parts.sumOf { p -> p.count } })
        assertEquals(if (demo) 4 else 8, fixed.map { it.feast }.toSet().size)
        assertTrue(fixed.all { it.feast.startsWith("奇迹盛宴") && it.feastArt.isNotEmpty() })
        assertTrue(menu.dishes.none { it.parts.isEmpty() && it.feast.isNotEmpty() })
        val pancake = menu.dishes.single { it.id == (if (demo) "d9001" else "d2448") }
        assertEquals("奇迹盛宴甜点塔", pancake.feast)
        assertEquals("奇迹盛宴丰年饭", menu.dishes.single { it.name == "菠萝烩饭" }.feast)
        if (demo) assertEquals(2, fixed.single { it.name == "苹果汁" }.parts.single().count)
        else assertEquals("紫", pancake.parts[0].grade)
        assertTrue(menu.dishes.flatMap { it.parts }.all {
            it.artwork.isEmpty() || File(System.getProperty("kitchen.catalog"), "icons/" + it.artwork).isFile
        })
    }

    @Test fun cookwareOnEveryRecipe() {
        val icons = File(System.getProperty("kitchen.catalog"), "icons")
        val cookware = mapOf("煮锅" to "starcove-2000021.webp", "烤箱" to "starcove-2000022.webp",
            "榨汁机" to "starcove-2000023.webp", "通用" to "")
        val expected = if (demo) mapOf("煮锅" to 2, "烤箱" to 1, "榨汁机" to 1, "通用" to 8)
            else mapOf("煮锅" to 83, "烤箱" to 49, "榨汁机" to 24, "通用" to 9)
        assertEquals(expected, menu.dishes.groupingBy { it.tool }.eachCount())
        for (dish in menu.dishes) {
            assertEquals(dish.name, cookware.getValue(dish.tool), dish.toolArt)
            if (dish.toolArt.isNotEmpty()) assertTrue(icons.resolve(dish.toolArt).isFile)
            assertTrue(dish.description.startsWith("${dish.name}，厨具${dish.tool}，"))
        }
        fun recipe(name: String) = menu.dishes.single { it.name == name }
        if (demo) {
            assertEquals("烤箱", recipe("草莓奶蛋糕").toolLabel)
            assertEquals("榨汁机", recipe("苹果汁").toolLabel)
            return
        }
        assertEquals("烤箱", recipe("梦幻水果烤虾拼盘").toolLabel)
        assertEquals("煮锅", recipe("天然沙拉").toolLabel)
        assertEquals("榨汁机", recipe("梦幻甜瓜莓梦汁").toolLabel)
        assertEquals("厨具通用", recipe("奇迹盛宴甜点塔").toolLabel)
        assertEquals("神秘的烘焙，厨具烤箱，没有固定配方", recipe("神秘的烘焙").description)
    }

    @Test fun aboutUsesSharedCatalogueAndFullLicence() {
        val assets = File(requireNotNull(System.getProperty("kitchen.catalog")))
        val (date, recipes, ingredients) = assets.resolve("about.txt").readLines()
        java.time.LocalDate.parse(date, java.time.format.DateTimeFormatter.ofPattern("uuuu.MM.dd"))
        assertEquals(menu.dishes.size, recipes.toInt())
        assertEquals(if (demo) 7 else 463, ingredients.toInt())
        val cake = menu.dishes.first { it.feast == "奇迹盛宴甜点塔" }.feastArt
        assertEquals(if (demo) "dishes_d9008.png" else "dishes_d526.png", cake)
        assertTrue(assets.resolve("icons/$cake").isFile)
        val notice = assets.resolve("notice.txt").readText()
        assertTrue(notice.contains("【文字许可】CC BY-SA 4.0"))
        assertTrue(notice.contains("非商业使用许可") && notice.contains("Criiispy"))
        assertTrue(notice.substringAfter("【字体许可原文】", "").contains("SIL OPEN FONT LICENSE"))
    }

    @Test fun hiddenOrResizedGameDiscardsPendingResults() {
        val view = CaptureView()
        val first = view.ticket
        assertTrue(view.accepts(first))
        val hidden = view.change(false)
        assertFalse(view.accepts(first))
        assertFalse(view.accepts(hidden))
        val resumed = view.change(true)
        assertFalse(view.accepts(first))
        assertFalse(view.accepts(hidden))
        assertTrue(view.accepts(resumed))
        val resized = view.change(true)
        assertFalse(view.accepts(resumed))
        assertTrue(view.accepts(resized))
    }

    @Test fun paddedRgba() {
        val b = ByteBuffer.allocate(32).apply { putInt(20, 0x7f470199) }
        assertEquals(0x7f4701, Plane(2, 2, 16, 4, b).rgb(1, 1))
    }

    @Test fun curvedScreenAndCutout() {
        for (cutoutOnLeft in listOf(true, false)) {
            val area = SafeArea(2400, 1080, 2.8125f, if (cutoutOnLeft) 127 else 0,
                0, if (cutoutOnLeft) 0 else 127, 42)
            assertTrue(area.y >= 50 && area.y + area.h < 1030)
            if (cutoutOnLeft) assertTrue(area.x > 127) else assertTrue(area.x + area.w < 2273)
            for (w in listOf(624, 756, 880)) {
                assertTrue(area.initialX(w) + w <= 2090)
                assertTrue(area.initialY(280) in 490..550)
            }
        }
    }

    @Test fun noDishOnUnrelatedFrames() {
        val reader = DishReader(menu)
        for (color in listOf(0x000000, 0xffffff, 0x44a6a5, 0xf2edda)) {
            val background = object : Frame {
                override val width = 1600
                override val height = 720
                override fun rgb(x: Int, y: Int) = color
            }
            assertNull(reader.read(background))
        }
    }

    private fun frame(image: BufferedImage, w: Int, h: Int, left: Int, drawnWidth: Int = h*16/9,
                      top: Int = 0, drawnHeight: Int = h): Frame {
        val copy = BufferedImage(w, h, BufferedImage.TYPE_INT_RGB)
        val g = copy.createGraphics()
        g.setRenderingHint(RenderingHints.KEY_INTERPOLATION, RenderingHints.VALUE_INTERPOLATION_BILINEAR)
        g.drawImage(image, left, top, drawnWidth, drawnHeight, null)
        g.dispose()
        val stride = w * 4 + 24
        val buf = ByteBuffer.allocateDirect(stride * h)
        for (y in 0 until h) for (x in 0 until w) {
            buf.putInt(y * stride + x * 4, (copy.getRGB(x, y) shl 8) or 255)
        }
        return Plane(w, h, stride, 4, buf)
    }

    @Test fun desktopReplay() {
        val lab = File(work, "window-ocr-lab")
        assumeTrue(File(lab, "card.png").exists())
        val scene = listOf("card" to "d2446", "detail" to "d2446", "soup" to "d581",
            "no-selection" to null, "outside" to null)
        val reader = DishReader(menu)
        val errors = mutableListOf<String>()
        val times = mutableListOf<Long>()
        for ((key, expected) in scene) {
            val pic = ImageIO.read(File(lab, key + ".png"))
            for ((w,h,left) in listOf(Triple(1280,720,0), Triple(1600,720,0),
                    Triple(1600,720,98), Triple(1200,540,120), Triple(1728,810,14),
                    Triple(960,540,0), Triple(1440,900,0))) {
                val data = frame(pic,w,h,left)
                reader.reset()
                val start = System.nanoTime()
                val got = reader.read(data)?.id
                times.add((System.nanoTime()-start)/1000)
                if (got != expected) errors.add("$key $w x $h +$left -> $got")
                assertEquals(got, reader.read(data)?.id)
            }
        }
        println("Desktop replay: " + times.size + " frames, median JVM read (us) " + times.sorted()[times.size/2])
        println(errors)
        assertTrue(errors.toString(), errors.isEmpty())
    }

    @Test fun handsetReplay() {
        val dir = File(work, "android")
        assumeTrue(File(dir, "sea1.png").exists())
        val reader = DishReader(menu)
        val samples = dir.listFiles()!!.filter { it.name.matches(Regex("(sea|phone|try)[0-9]+[.]png")) }
        val expected = mapOf("phone1" to null, "sea1" to "海胆龙虾汤", "sea2" to "果香鱼壶",
            "sea3" to "果酥烤鱼", "sea4" to "花果罐罐奶", "sea5" to "番茄烤薯饼",
            "sea6" to "菠萝烩饭", "try1" to "菠萝烩饭")
        for (file in samples.sortedBy { it.name }) {
            val pic = ImageIO.read(file)
            for (h in listOf(720, 810, 1080)) {
                val w = h*pic.width/pic.height
                val copy = BufferedImage(w, h, BufferedImage.TYPE_INT_RGB)
                val g = copy.createGraphics()
                g.setRenderingHint(RenderingHints.KEY_INTERPOLATION, RenderingHints.VALUE_INTERPOLATION_BILINEAR)
                g.drawImage(pic, 0, 0, w, h, null)
                g.dispose()
                val view = object : Frame {
                    override val width = w
                    override val height = h
                    override fun rgb(x: Int, y: Int) = copy.getRGB(x, y) and 0xffffff
                }
                val result = reader.read(view)?.name
                val value = file.name + " @" + h + " " + result
                println(value)
                if (expected.containsKey(file.nameWithoutExtension))
                    assertEquals(value, expected[file.nameWithoutExtension], result)
            }
        }
    }

    @Test fun sameWidthDifferentLengths() {
        // Reproducible without private screenshots. Both lines occupy about 232 px.
        val font = Font.createFont(Font.TRUETYPE_FONT, File(System.getProperty("kitchen.catalog"), "round.ttf"))
        fun card(title: String, size: Float, icon: String): Frame {
            val pic = BufferedImage(1600, 900, BufferedImage.TYPE_INT_RGB)
            val g = pic.createGraphics()
            g.color = Color(0xf7f3dd)
            g.fillRect(558, 110, 294, 400)
            g.setRenderingHint(RenderingHints.KEY_TEXT_ANTIALIASING, RenderingHints.VALUE_TEXT_ANTIALIAS_ON)
            val text = font.deriveFont(size).createGlyphVector(g.fontRenderContext, title)
            g.color = Color(0x5c442c)
            g.drawGlyphVector(text, 708f - text.visualBounds.centerX.toFloat(), 248f - text.visualBounds.centerY.toFloat())
            val art = ImageIO.read(File(work.parentFile, "data/icons/dishes_$icon.png"))
            val height = 98 * art.height / art.width
            g.setRenderingHint(RenderingHints.KEY_INTERPOLATION, RenderingHints.VALUE_INTERPOLATION_BILINEAR)
            g.drawImage(art, 659, 156 - height/2, 98, height, null)
            g.dispose()
            return frame(pic, 1600, 900, 0)
        }
        val reader = DishReader(menu)
        if (demo) {
            assertEquals("d9003", reader.read(card("菠萝烩饭", 33f, "d9003"))?.id)
            assertNull(reader.read(card("菠萝烩饭", 33f, "d9002")))
            return
        }
        assertEquals("d2428", reader.read(card("梦幻蒜蓉海鲜咖", 33f, "d2428"))?.id)
        for (size in listOf(27f, 28f, 29f, 30f, 31f, 33f)) {
            assertEquals("size=$size", "d2419", reader.read(card("梦幻水果烤虾拼盘", size, "d2419"))?.id)
        }
        assertNull(reader.read(card("梦幻水果烤虾拼盘", 29f, "d2428")))
    }

    @Test fun longTitleReplay() {
        val dir = File(work, "android")
        val files = listOf("shrimp1.png", "shrimpExplore.png").map { File(dir, it) }
        assumeTrue(files.all { it.isFile })
        val reader = DishReader(menu)
        val errors = mutableListOf<String>()
        for (file in files) {
            val pic = ImageIO.read(file)
            for (h in listOf(540, 648, 720, 810, 1080)) {
                val w = h * pic.width / pic.height
                val view = frame(pic, w, h, 0, w)
                reader.reset()
                val dish = reader.read(view)
                if (dish?.name != "梦幻水果烤虾拼盘" || dish.feast != "奇迹盛宴大烤串")
                    errors += "${file.name} @ $h -> ${dish?.name}"
                assertSame(dish, reader.read(view))
            }
        }
        assertTrue(errors.toString(), errors.isEmpty())
    }

    @Test fun phoneLayoutReplay() {
        val dir = File(work, "android")
        val cases = listOf("shrimp1" to "d2419", "shrimpExplore" to "d2419",
            "sea6" to "d2446", "try1" to "d2446", "phone1" to null)
        assumeTrue(cases.all { File(dir, "${it.first}.png").isFile })
        // Scale the game without stretching its UI. Some devices crop the scene
        // to the right; others pad it or shift it to accommodate system insets.
        data class Layout(val w: Int, val h: Int, val x: Int, val y: Int, val gameHeight: Int)
        val layouts = listOf(
            Layout(1280,720,0,0,720), Layout(1440,720,36,0,720),
            Layout(1560,720,-26,0,720), Layout(1600,720,0,0,720),
            Layout(1680,720,80,0,720), Layout(1760,720,160,0,720),
            Layout(1760,550,269,0,550), Layout(960,540,25,0,540),
            Layout(1600,720,62,44,648), Layout(1280,720,0,72,576),
            Layout(1152,720,0,101,518), Layout(1080,720,0,117,486),
            Layout(960,720,0,144,432), Layout(800,720,0,180,360),
            Layout(1440,720,46,150,540), Layout(1200,720,30,193,504),
            Layout(1600,720,638,272,432), Layout(1600,720,640,0,432),
            Layout(1360,680,0,294,380), Layout(1520,700,42,20,656)
        )
        val reader = DishReader(menu)
        val errors = mutableListOf<String>()
        for ((key, expected) in cases) {
            val pic = ImageIO.read(File(dir, "$key.png"))
            for ((index, layout) in layouts.withIndex()) with(layout) {
                val view = frame(pic, w, h, x, gameHeight * pic.width / pic.height, y, gameHeight)
                val got = reader.read(view)?.id
                if (got != expected) errors += "$key [$index] -> $got"
                assertEquals(got, reader.read(view)?.id)
            }
        }
        println("Mobile replay: ${cases.size * layouts.size} frames; mismatches: $errors")
        assertTrue(errors.toString(), errors.isEmpty())
    }

    @Test fun liveReplay() {
        val dir = File(work, "lens-live")
        assumeTrue(dir.exists())
        val reader = DishReader(menu)
        dir.listFiles()!!.filter { it.name.startsWith("sample-") || it.name in
            setOf("explore.png","menu.png","on-speed.png","veg.png","initial.png","lower.png","pre-live.png") }
            .forEach { file ->
                val pic = ImageIO.read(file)
                val read = reader.read(frame(pic,pic.width,pic.height,0))
                println(file.name + " : " + read?.name)
                if (file.name == "menu.png") assertNull(read)
                if (file.name == "explore.png") assertEquals("菠萝烩饭", read?.name)
            }
    }
}
