package glass.ui

import android.content.Context
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.DashPathEffect
import android.graphics.LinearGradient
import android.graphics.Paint
import android.graphics.Path
import android.graphics.RectF
import android.graphics.Shader
import android.view.GestureDetector
import android.view.HapticFeedbackConstants
import android.view.MotionEvent
import android.view.View
import fi.eq16.EqPrefs
import kotlin.math.roundToInt

/**
 * 16 pystysuoraa säädintä ja niiden läpi kulkeva hehkuva taajuusvastekäyrä.
 * Vedä pistettä ylös/alas, kaksoisnapautus nollaa kaistan.
 */
class EqGraphView(ctx: Context) : View(ctx) {

    var onBandChanged: ((band: Int, db: Float) -> Unit)? = null

    var active = true
        set(v) { field = v; invalidate() }

    /** Tarkan tilan todellinen vaste (EqCurve.HI_CENTERS-taajuuksilla), piirretään ohuena viivana. */
    var overlay: FloatArray? = null
        set(v) { field = v; invalidate() }

    private val n = EqPrefs.BANDS
    private val gains = FloatArray(n)
    private val maxDb = EqPrefs.MAX_GAIN_DB

    private var touched = -1
    private var startY = 0f
    private var startGain = 0f

    private val labels = arrayOf(
        "20", "32", "50", "80", "125", "200", "315", "500",
        "800", "1.2k", "2k", "3.1k", "5k", "8k", "12k", "16k"
    )

    private val padTop = ctx.dp(50f)
    private val padBottom = ctx.dp(26f)
    private val padSide = ctx.dp(4f)

    private val trackPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE; strokeWidth = ctx.dp(3f); strokeCap = Paint.Cap.ROUND; color = 0x1FFFFFFF
    }
    private val gridPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE; strokeWidth = ctx.dp(1f); color = 0x12FFFFFF
    }
    private val zeroPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE; strokeWidth = ctx.dp(1f); color = 0x40FFFFFF
        pathEffect = DashPathEffect(floatArrayOf(ctx.dp(4f), ctx.dp(4f)), 0f)
    }
    private val curvePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE; strokeWidth = ctx.dp(3f)
        strokeCap = Paint.Cap.ROUND; strokeJoin = Paint.Join.ROUND
        setShadowLayer(ctx.dp(10f), 0f, 0f, Glass.cyan(0xB3))
    }
    private val fillPaint = Paint(Paint.ANTI_ALIAS_FLAG)
    private val dotPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.WHITE }
    private val ringPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE; strokeWidth = ctx.dp(3f); color = Glass.CYAN
    }
    private val columnPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = 0x1AFFFFFF }
    private val labelPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        textAlign = Paint.Align.CENTER; textSize = ctx.sp(9.5f)
    }
    private val bubblePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = 0xF2FFFFFF.toInt()
        setShadowLayer(ctx.dp(8f), 0f, ctx.dp(2f), 0x66000000)
    }
    private val bubbleText = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Glass.ON_ACCENT; textAlign = Paint.Align.CENTER
        textSize = ctx.sp(12.5f); typeface = Glass.MEDIUM
    }

    private val overlayPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE; strokeWidth = ctx.dp(1.6f)
        strokeJoin = Paint.Join.ROUND; color = 0xB3FFFFFF.toInt()
    }
    private val overlayPath = Path()
    private val curve = Path()
    private val fill = Path()
    private val rect = RectF()
    private val xs = FloatArray(n + 2)
    private val ys = FloatArray(n + 2)

    private val gestures = GestureDetector(ctx, object : GestureDetector.SimpleOnGestureListener() {
        override fun onDown(e: MotionEvent) = true
        override fun onDoubleTap(e: MotionEvent): Boolean {
            setBand(bandAt(e.x), 0f, fromUser = true)
            performHapticFeedback(HapticFeedbackConstants.VIRTUAL_KEY)
            return true
        }
    })

    fun setGains(values: FloatArray) {
        values.copyInto(gains)
        invalidate()
    }

    private fun colW() = (width - 2 * padSide) / n
    private fun xOf(i: Int) = padSide + colW() * (i + 0.5f)
    private fun yOf(db: Float) = padTop + (maxDb - db) / (2 * maxDb) * (height - padTop - padBottom)
    /** Taajuuden x-koordinaatti: kaistojen keskitaajuuksien välillä log-interpoloituna. */
    private fun xOfFreq(f: Float): Float {
        val fr = EqPrefs.FREQS
        val lf = kotlin.math.ln(f)
        val idx = when {
            f <= fr[0] -> (lf - kotlin.math.ln(fr[0])) / (kotlin.math.ln(fr[1]) - kotlin.math.ln(fr[0]))
            f >= fr[n - 1] -> (n - 1) + (lf - kotlin.math.ln(fr[n - 1])) / (kotlin.math.ln(fr[n - 1]) - kotlin.math.ln(fr[n - 2]))
            else -> {
                var i = 0
                while (f > fr[i + 1]) i++
                i + (lf - kotlin.math.ln(fr[i])) / (kotlin.math.ln(fr[i + 1]) - kotlin.math.ln(fr[i]))
            }
        }
        return padSide + colW() * (idx + 0.5f)
    }

    private fun bandAt(x: Float) = ((x - padSide) / colW()).toInt().coerceIn(0, n - 1)

    override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
        curvePaint.shader = LinearGradient(
            0f, 0f, w.toFloat(), 0f,
            intArrayOf(Glass.CYAN, Glass.VIOLET, Glass.CURVE_END), null, Shader.TileMode.CLAMP
        )
        fillPaint.shader = LinearGradient(
            0f, padTop, 0f, h - padBottom,
            intArrayOf(Glass.cyan(0x55), Glass.violet(0x26), Glass.violet(0)), null, Shader.TileMode.CLAMP
        )
    }

    override fun onDraw(canvas: Canvas) {
        val top = padTop
        val bottom = height - padBottom
        val cw = colW()
        val ctx = context

        val layer = if (!active) canvas.saveLayerAlpha(0f, 0f, width.toFloat(), height.toFloat(), 90) else -1

        // ruudukko
        for (db in floatArrayOf(12f, 6f, -6f, -12f)) {
            val y = yOf(db)
            canvas.drawLine(padSide, y, width - padSide, y, gridPaint)
        }
        val y0 = yOf(0f)
        canvas.drawLine(padSide, y0, width - padSide, y0, zeroPaint)

        // valitun kaistan korostus
        if (touched >= 0) {
            val x = xOf(touched)
            rect.set(x - cw / 2 + ctx.dp(1f), top - ctx.dp(10f), x + cw / 2 - ctx.dp(1f), bottom + ctx.dp(6f))
            canvas.drawRoundRect(rect, cw / 2, cw / 2, columnPaint)
        }

        // säädinten urat
        for (i in 0 until n) {
            val x = xOf(i)
            canvas.drawLine(x, top, x, bottom, trackPaint)
        }

        // käyrä (Catmull-Rom -> Bezier)
        xs[0] = padSide; ys[0] = yOf(gains[0])
        for (i in 0 until n) { xs[i + 1] = xOf(i); ys[i + 1] = yOf(gains[i]) }
        xs[n + 1] = width - padSide; ys[n + 1] = yOf(gains[n - 1])

        curve.reset()
        curve.moveTo(xs[0], ys[0])
        val last = n + 1
        for (i in 0 until last) {
            val p0 = maxOf(i - 1, 0)
            val p3 = minOf(i + 2, last)
            val c1x = xs[i] + (xs[i + 1] - xs[p0]) / 6f
            val c1y = ys[i] + (ys[i + 1] - ys[p0]) / 6f
            val c2x = xs[i + 1] - (xs[p3] - xs[i]) / 6f
            val c2y = ys[i + 1] - (ys[p3] - ys[i]) / 6f
            curve.cubicTo(c1x, c1y, c2x, c2y, xs[i + 1], ys[i + 1])
        }
        fill.set(curve)
        fill.lineTo(xs[last], bottom)
        fill.lineTo(xs[0], bottom)
        fill.close()
        canvas.drawPath(fill, fillPaint)
        canvas.drawPath(curve, curvePaint)

        overlay?.let { ov ->
            overlayPath.reset()
            for (k in ov.indices) {
                val x = xOfFreq(fi.eq16.EqCurve.HI_CENTERS[k]).coerceIn(padSide, width - padSide)
                val y = yOf(ov[k].coerceIn(-maxDb, maxDb))
                if (k == 0) overlayPath.moveTo(x, y) else overlayPath.lineTo(x, y)
            }
            canvas.drawPath(overlayPath, overlayPaint)
        }

        // pisteet
        for (i in 0 until n) {
            val x = xs[i + 1]
            val y = ys[i + 1]
            if (i == touched) {
                canvas.drawCircle(x, y, ctx.dp(9f), dotPaint)
                canvas.drawCircle(x, y, ctx.dp(9f), ringPaint)
            } else {
                canvas.drawCircle(x, y, ctx.dp(4.5f), dotPaint)
            }
        }

        // taajuudet
        for (i in 0 until n) {
            labelPaint.color = if (i == touched) Glass.TEXT else Glass.TEXT_FAINT
            canvas.drawText(labels[i], xOf(i), height - ctx.dp(8f), labelPaint)
        }

        if (layer >= 0) canvas.restoreToCount(layer)

        if (touched >= 0) drawBubble(canvas)
    }

    private fun drawBubble(canvas: Canvas) {
        val ctx = context
        val text = "${EqPrefs.label(EqPrefs.FREQS[touched])}   ${EqPrefs.formatDb(gains[touched])}"
        val bw = bubbleText.measureText(text) + ctx.dp(24f)
        val bh = ctx.dp(28f)
        val cx = xOf(touched).coerceIn(bw / 2 + ctx.dp(2f), width - bw / 2 - ctx.dp(2f))
        val dotY = ys[touched + 1]
        var by = dotY - ctx.dp(18f) - bh
        if (by < ctx.dp(2f)) by = dotY + ctx.dp(18f)
        rect.set(cx - bw / 2, by, cx + bw / 2, by + bh)
        canvas.drawRoundRect(rect, bh / 2, bh / 2, bubblePaint)
        canvas.drawText(text, cx, by + bh / 2 - (bubbleText.descent() + bubbleText.ascent()) / 2, bubbleText)
    }

    override fun onTouchEvent(e: MotionEvent): Boolean {
        if (!isEnabled) return false
        gestures.onTouchEvent(e)
        when (e.actionMasked) {
            MotionEvent.ACTION_DOWN -> {
                touched = bandAt(e.x)
                startY = e.y
                startGain = gains[touched]
                parent?.requestDisallowInterceptTouchEvent(true)
                invalidate()
            }
            MotionEvent.ACTION_MOVE -> if (touched >= 0) {
                val pxPerDb = (height - padTop - padBottom) / (2 * maxDb)
                val raw = startGain + (startY - e.y) / pxPerDb
                setBand(touched, (raw * 2).roundToInt() / 2f, fromUser = true)
            }
            MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                touched = -1
                parent?.requestDisallowInterceptTouchEvent(false)
                invalidate()
            }
        }
        return true
    }

    private fun setBand(i: Int, db: Float, fromUser: Boolean) {
        val v = db.coerceIn(-maxDb, maxDb)
        if (v == gains[i]) return
        gains[i] = v
        if (v % 1f == 0f) performHapticFeedback(HapticFeedbackConstants.CLOCK_TICK)
        invalidate()
        if (fromUser) onBandChanged?.invoke(i, v)
    }
}
