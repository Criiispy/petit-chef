package io.github.criiispy.petitchef

import android.app.*
import android.content.*
import android.content.pm.ServiceInfo
import android.content.res.Configuration
import android.graphics.PixelFormat
import android.hardware.display.DisplayManager
import android.hardware.display.VirtualDisplay
import android.media.ImageReader
import android.media.projection.MediaProjection
import android.media.projection.MediaProjectionManager
import android.os.*
import android.provider.Settings
import android.view.WindowManager
import android.widget.Toast
import kotlin.math.roundToInt

/** Main-thread ticket for results posted by the reader. A hidden game invalidates old work. */
internal class CaptureView {
    var ticket = 0L
        private set
    var visible = true
        private set

    fun change(shown: Boolean): Long {
        visible = shown
        return ++ticket
    }

    fun accepts(result: Long) = visible && ticket == result
}

/** One consent token, one VirtualDisplay for its entire lifetime, including rotations. */
class CookingService : Service() {
    companion object {
        private const val CHANNEL = "kitchen"
        private const val STOP = "io.github.criiispy.petitchef.STOP"
        const val CONSENT = "projection"
        var running = false
            private set
        var statusListener: (() -> Unit)? = null
        var needsOverlay = false
            private set
    }

    private val main = Handler(Looper.getMainLooper())
    private val thread = HandlerThread("KitchenFrames")
    private lateinit var worker: Handler
    private lateinit var overlay: FloatingRecipe
    private var projection: MediaProjection? = null
    private var display: VirtualDisplay? = null
    private var input: ImageReader? = null
    private lateinit var recognizer: DishReader
    private var lastDish: Dish? = null
    private val capture = CaptureView()
    private var frameTicket = 0L
    private var visible = true
    private var idle = 0
    @Volatile private var closing = false

    private val callbacks = object : MediaProjection.Callback() {
        override fun onStop() = finishSession()
        override fun onCapturedContentResize(width: Int, height: Int) {
            if (width > 0 && height > 0) changeView { configure(width, height) }
        }
        override fun onCapturedContentVisibilityChanged(isVisible: Boolean) {
            if (capture.visible != isVisible) changeView(isVisible)
        }
    }

    private fun changeView(shown: Boolean = capture.visible, resize: () -> Unit = {}) {
        if (closing) return
        val ticket = capture.change(shown)
        overlay.hide()
        worker.post {
            if (closing) return@post
            frameTicket = ticket
            visible = shown
            if (!::recognizer.isInitialized) return@post
            clear()
            resize()
            // Do not wait out the idle interval after returning to a visible game.
            if (visible) {
                worker.removeCallbacks(tick)
                worker.post(tick)
            }
        }
    }

    // An unchanged recipe produces no more render calls. Check revocation independently.
    private val overlayPermission = object : Runnable {
        override fun run() {
            if (closing) return
            if (!Settings.canDrawOverlays(this@CookingService)) return overlayUnavailable()
            main.postDelayed(this, 2000)
        }
    }

    private fun overlayUnavailable() {
        if (closing) return
        needsOverlay = true
        finishSession("无法显示配方，请允许星布小厨显示悬浮窗。")
    }

    private val locked = object : BroadcastReceiver() {
        override fun onReceive(context: Context, intent: Intent) = finishSession()
    }

    override fun onCreate() {
        super.onCreate()
        thread.start()
        worker = Handler(thread.looper)
        overlay = FloatingRecipe(this, Art(this), ::overlayUnavailable)
        @Suppress("UnspecifiedRegisterReceiverFlag")
        registerReceiver(locked, IntentFilter(Intent.ACTION_SCREEN_OFF))
    }

    override fun onBind(intent: Intent?) = null

    @Suppress("DEPRECATION")
    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (intent == null || intent.action == STOP) {
            finishSession()
            return START_NOT_STICKY
        }
        if (running || closing) return START_NOT_STICKY
        try {
            val grant = intent.getParcelableExtra<Intent>(CONSENT) ?: error("missing grant")
            val notification = notification()
            if (Build.VERSION.SDK_INT >= 29) {
                startForeground(1, notification, ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION)
            } else startForeground(1, notification)
            val token = getSystemService(MediaProjectionManager::class.java)
                .getMediaProjection(Activity.RESULT_OK, grant) ?: error("invalid grant")
            projection = token
            token.registerCallback(callbacks, main)
            needsOverlay = !Settings.canDrawOverlays(this)
            if (needsOverlay) {
                finishSession("手机需要单独允许悬浮窗，请返回小厨再点「开始识别」。")
                return START_NOT_STICKY
            }
            running = true
            statusListener?.invoke()
            main.postDelayed(overlayPermission, 2000)
            worker.post {
                if (closing) return@post
                try {
                    recognizer = DishReader(Menu(assets.open("menu.bin")))
                    screenSize()
                    tick.run()
                } catch (_: Exception) {
                    main.post { finishSession("识别未能启动，请重新打开小厨。") }
                }
            }
        } catch (e: RuntimeException) {
            finishSession("未能开启识别，请检查悬浮窗权限并重新选择游戏。")
        }
        return START_NOT_STICKY
    }

    private fun notification(): Notification {
        val nm = getSystemService(NotificationManager::class.java)
        nm.createNotificationChannel(NotificationChannel(CHANNEL, "自动识菜", NotificationManager.IMPORTANCE_LOW))
        val open = PendingIntent.getActivity(this, 1, Intent(this, MainActivity::class.java),
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        val stop = PendingIntent.getService(this, 2, Intent(this, CookingService::class.java).setAction(STOP),
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        return Notification.Builder(this, CHANNEL).setSmallIcon(R.drawable.ic_kitchen_mono)
            .setContentTitle("星布小厨正在识菜").setContentText("在烹饪台选菜即可查看配方")
            .setOngoing(true).setContentIntent(open)
            .addAction(Notification.Action.Builder(null, "停止识别", stop).build()).build()
    }

    override fun onConfigurationChanged(newConfig: Configuration) {
        super.onConfigurationChanged(newConfig)
        changeView {
            // On 14+ the captured app may rotate independently of the display.
            if (Build.VERSION.SDK_INT < 34) screenSize()
        }
    }

    @Suppress("DEPRECATION")
    private fun screenSize() {
        val wm = getSystemService(WindowManager::class.java)
        if (Build.VERSION.SDK_INT >= 30) {
            val rect = wm.maximumWindowMetrics.bounds
            configure(rect.width(), rect.height())
        } else {
            val size = android.graphics.Point()
            wm.defaultDisplay.getRealSize(size)
            configure(size.x, size.y)
        }
    }

    private fun configure(width: Int, height: Int) {
        if (closing || !::recognizer.isInitialized || width <= 0 || height <= 0) return
        // Let the system compositor downscale before pixels ever reach the CPU.
        val scale = minOf(1f, 720f/minOf(width, height), 1760f/maxOf(width, height))
        val w = (width * scale / 2).roundToInt().coerceAtLeast(1) * 2
        val h = (height * scale / 2).roundToInt().coerceAtLeast(1) * 2
        if (input?.width == w && input?.height == h) return
        val dpi = resources.displayMetrics.densityDpi
        var next: ImageReader? = null
        try {
            next = ImageReader.newInstance(w, h, PixelFormat.RGBA_8888, 3)
            val current = display
            if (current == null) {
                display = projection?.createVirtualDisplay("星布小厨", w, h, dpi,
                    DisplayManager.VIRTUAL_DISPLAY_FLAG_AUTO_MIRROR, next.surface, null, worker)
                    ?: error("no display")
            } else {
                current.resize(w, h, dpi)
                current.surface = next.surface
            }
            input?.close()
            input = next
        } catch (_: RuntimeException) {
            next?.close()
            main.post { finishSession("系统未提供可识别的游戏画面，请重新开启。") }
        }
    }

    // Poll the newest buffer only. A delayed analysis never queues up past frames.
    private val tick = object : Runnable {
        override fun run() {
            if (closing) return
            try {
                val source = input
                if (source != null && visible && source.width >= source.height) {
                    source.acquireLatestImage()?.use { image ->
                        val plane = image.planes[0]
                        val next = recognizer.read(Plane(image.width, image.height,
                            plane.rowStride, plane.pixelStride, plane.buffer))
                        if (next !== lastDish) {
                            idle = 0
                            lastDish = next
                            val ticket = frameTicket
                            main.post { if (capture.accepts(ticket)) render(next) }
                        } else idle = minOf(120, idle + 1)
                    }
                }
            } catch (_: RuntimeException) {
                main.post { finishSession("无法读取当前画面，请停止其他录屏后重试。") }
                return
            }
            val delay = when {
                !visible || (input?.width ?: 0) < (input?.height ?: 1) -> 320L
                !recognizer.nearStove -> 210L
                idle > 60 -> 88L
                else -> 44L
            }
            worker.postDelayed(this, delay)
        }
    }

    private fun clear() {
        lastDish = null
        idle = 0
        recognizer.reset()
    }

    private fun render(dish: Dish?) {
        if (closing) return
        if (dish == null) {
            overlay.hide()
            return
        }
        try {
            check(Settings.canDrawOverlays(this))
            overlay.show(dish)
        } catch (_: RuntimeException) {
            overlayUnavailable()
        }
    }

    private fun finishSession(message: String? = null) {
        if (closing) return
        closing = true
        overlay.hide()
        if (message != null) Toast.makeText(this, message, Toast.LENGTH_LONG).show()
        stopSelf()
    }

    override fun onDestroy() {
        closing = true
        running = false
        statusListener?.invoke()
        main.removeCallbacks(overlayPermission)
        runCatching { unregisterReceiver(locked) }
        overlay.hide()
        runCatching { projection?.unregisterCallback(callbacks) }
        worker.removeCallbacksAndMessages(null)
        worker.post {
            // A failed surface release must never prevent stopping the system projection.
            runCatching { display?.release() }
            runCatching { input?.close() }
            runCatching { projection?.stop() }
            thread.quitSafely()
        }
        stopForeground(STOP_FOREGROUND_REMOVE)
        super.onDestroy()
    }
}
