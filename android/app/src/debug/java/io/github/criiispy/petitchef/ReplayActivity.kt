package io.github.criiispy.petitchef

import android.app.Activity
import android.graphics.BitmapFactory
import android.os.Build
import android.os.Bundle
import android.os.SystemClock
import android.util.Log
import android.view.View
import android.view.inspector.WindowInspector
import android.view.WindowInsets
import android.widget.ImageView
import java.io.File

/** Debug builds on an isolated emulator only. Frames must be supplied locally via run-as. */
internal class ReplayActivity : Activity() {
    @Suppress("DEPRECATION")
    override fun onCreate(state: Bundle?) {
        super.onCreate(state)
        if (Build.VERSION.SDK_INT >= 30) {
            window.setDecorFitsSystemWindows(false)
        } else {
            window.decorView.systemUiVisibility = View.SYSTEM_UI_FLAG_FULLSCREEN or
                View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY or View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
        }
        val frames = listOf("sea1", "sea2", "try1", "phone1", "sea6").map {
            File(filesDir, it + ".png")
        }.filter { it.isFile }
        if (frames.isEmpty()) {
            finish()
            return
        }
        var index = 0
        val picture = ImageView(this).apply {
            scaleType = ImageView.ScaleType.FIT_CENTER
            setBackgroundColor(0xff000000.toInt())
        }
        fun render() {
            picture.setImageBitmap(BitmapFactory.decodeFile(frames[index].absolutePath))
            index = (index + 1) % frames.size
        }
        picture.setOnClickListener { render() }
        if (Build.VERSION.SDK_INT >= 29 && frames.size == 5) {
            picture.setOnLongClickListener {
                it.isLongClickable = false
                val sequence = listOf(0, 1, 2, 3, 4)
                val samples = sequence.map { BitmapFactory.decodeFile(frames[it].absolutePath) }
                val expected = listOf("海胆龙虾汤", "果香鱼壶", "菠萝烩饭", "", "菠萝烩饭")
                val delays = mutableListOf<Long>()
                var trial = 0
                fun change() {
                    if (isDestroyed || isFinishing) return
                    if (trial >= 100) {
                        val ordered = delays.sorted()
                        Log.i("KitchenReplay", "complete n=" + ordered.size + " median=" +
                            ordered.getOrNull(49) + " p95=" + ordered.getOrNull(94))
                        it.isLongClickable = true
                        return
                    }
                    val id = (++trial) % samples.size
                    picture.setImageBitmap(samples[id])
                    val start = SystemClock.elapsedRealtime()
                    fun inspect() {
                        if (isDestroyed || isFinishing) return
                        val elapsed = SystemClock.elapsedRealtime() - start
                        val card = WindowInspector.getGlobalWindowViews().filterIsInstance<RecipeView>()
                            .firstOrNull { it.isShown && !it.isLayoutRequested }
                        val name = card?.contentDescription?.toString()?.substringBefore('，').orEmpty()
                        if (expected[id] == name && (id != 3 || WindowInspector.getGlobalWindowViews()
                                .none { it is RecipeView })) {
                            delays.add(elapsed)
                        } else if (elapsed < 1100) {
                            picture.postOnAnimation { inspect() }
                            return
                        } else Log.i("KitchenReplay", "miss trial=" + trial)
                        if (trial % 20 == 0) Log.i("KitchenReplay", "trials=" + trial)
                        picture.postDelayed({ change() }, 150L + trial % 4 * 23)
                    }
                    picture.postOnAnimation { inspect() }
                }
                change()
                true
            }
        }
        setContentView(picture)
        if (Build.VERSION.SDK_INT >= 30) window.insetsController?.hide(WindowInsets.Type.systemBars())
        render()
    }
}
