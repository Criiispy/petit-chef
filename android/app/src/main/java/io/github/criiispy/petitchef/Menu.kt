package io.github.criiispy.petitchef

import java.io.DataInputStream
import java.io.InputStream

internal data class Part(val slot: String, val artwork: String, val count: Int) {
    val grade = when {
        slot.startsWith("紫色稀有品质") -> "紫"
        slot.startsWith("金色特等品质") -> "金"
        else -> ""
    }
    val label = slot.substringAfter("品质").replace(" / ", "/")
}

internal class Dish(
    val id: String, val name: String, val tool: String, val toolArt: String,
    val feast: String, val feastArt: String,
    val parts: List<Part>, val glyphs: ByteArray,
    val x: FloatArray, val y: FloatArray, val rgb: IntArray
) {
    val toolLabel = if (tool == "通用") "厨具通用" else tool
    val description: String get() {
        val recipe = if (parts.isEmpty()) "没有固定配方" else
            parts.joinToString("，") { it.slot + " ×" + it.count } +
                "。厨艺 4 级起有机会做出" + feast
        return "$name，厨具$tool，$recipe"
    }
}

internal class Menu(stream: InputStream) {
    val dishes = DataInputStream(stream.buffered()).use { src ->
        require(src.readInt() == 0x504b3033) // PK03 includes cookware for every dish.
        List(src.readUnsignedShort()) {
            val id = src.readUTF()
            val name = src.readUTF()
            val tool = src.readUTF()
            val toolArt = src.readUTF()
            val feast = src.readUTF()
            val art = src.readUTF()
            val parts = List(src.readUnsignedByte()) {
                Part(src.readUTF(), src.readUTF(), src.readUnsignedByte())
            }
            val letters = ByteArray(256 * name.length).also(src::readFully)
            val count = src.readUnsignedShort()
            val x = FloatArray(count)
            val y = FloatArray(count)
            val rgb = IntArray(count) { i ->
                x[i] = src.readFloat()
                y[i] = src.readFloat()
                (src.readUnsignedByte() shl 16) or (src.readUnsignedByte() shl 8) or src.readUnsignedByte()
            }
            Dish(id, name, tool, toolArt, feast, art, parts, letters, x, y, rgb)
        }.also { require(src.read() == -1) }
    }
    val lengths = dishes.groupBy { it.name.length }
}
