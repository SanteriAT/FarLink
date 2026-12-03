package glass.ui

import android.content.Context
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Matrix
import android.graphics.Paint
import android.graphics.RectF
import android.graphics.SweepGradient
import android.view.HapticFeedbackConstants
import android.view.MotionEvent
import android.view.View
import kotlin.math.abs
import kotlin.math.atan2
import kotlin.math.cos
import kotlin.math.min
import kotlin.math.roundToInt
import kotlin.math.sin

/** Pyöreä, hehkuva kiertosäädin (270°). */
class ArcDial(ctx: Context) : View(ctx) {

    var max = 100
        set(v) { field = v.coerceAtLeast(1); invalidate() }
    var value = 0
        set(v) { field = v.coerceIn(0, max); invalidate() }
    var label = ""
        set(v) { field = v; invalidate() }
    var formatter: (Int) -> String = { it.toString() }
    var onChange: ((Int) -> Unit)? = null
    var colors = intArrayOf(Glass.CYAN, Glass.VIOLET)
        set(v) { field = v; updateShader() }

    private val startAngle = 135f
    private val sweep = 270f
    private val stroke = ctx.dp(14f)
    private val oval = RectF()
    private var cx = 0f
    private var cy = 0f
    private var radius = 0f
    private var lastFrac = 0f

    private val trackPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE; strokeWidth = stroke; strokeCap = Paint.Cap.ROUND; color = 0x1AFFFFFF
    }
    private val progressPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE; strokeWidth = stroke; strokeCap = Paint.Cap.ROUND
    }
    private val tickPaint = Paint(Paint.ANTI_ALIAS_FLAG)
    private val thumbPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.WHITE
        setShadowLayer(ctx.dp(8f), 0f, ctx.dp(2f), 0x80000000.toInt())
    }
    private val thumbInner = Paint(Paint.ANTI_ALIAS_FLAG)
    private val valuePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Glass.TEXT; textAlign = Paint.Align.CENTER; textSize = ctx.sp(40f); typeface = Glass.LIGHT
    }
    private val labelPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Glass.TEXT_DIM; textAlign = Paint.Align.CENTER; textSize = ctx.sp(11f)
        typeface = Glass.MEDIUM; letterSpacing = 0.15f
    }

    override fun onMeasure(widthMeasureSpec: Int, heightMeasureSpec: Int) {
        val w = MeasureSpec.getSize(widthMeasureSpec)
        val h = resolveSize(context.dpi(220), heightMeasureSpec)
        setMeasuredDimension(w, h)
    }

    override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
        radius = min(w, h) / 2f - stroke - context.dp(14f)
        cx = w / 2f
        cy = h / 2f + radius * 0.15f
        oval.set(cx - radius, cy - radius, cx + radius, cy + radius)
        updateShader()
    }

    private fun updateShader() {
        if (radius <= 0f) return
        val sg = SweepGradient(
            cx, cy,
            intArrayOf(colors[0], colors[1], colors[1], colors[0]),
            floatArrayOf(0f, 0.75f, 0.9f, 1f)
        )
        sg.setLocalMatrix(Matrix().apply { setRotate(startAngle, cx, cy) })
        progressPaint.shader = sg
        progressPaint.setShadowLayer(context.dp(10f), 0f, 0f, Glass.withAlpha(colors[1], 0x99))
        thumbInner.color = colors[1]
        invalidate()
    }

    override fun onDraw(canvas: Canvas) {
        val frac = value.toFloat() / max
        val ctx = context

        // hehkuvat merkkipisteet kaaren ulkopuolella
        val ticks = 30
        val rr = radius + stroke / 2 + ctx.dp(9f)
        for (k in 0..ticks) {
            val f = k.toFloat() / ticks
            val a = Math.toRadians((startAngle + sweep * f).toDouble())
            tickPaint.color = if (frac > 0f && f <= frac + 0.001f) Glass.withAlpha(colors[0], 0xE6) else 0x33FFFFFF
            canvas.drawCircle(cx + rr * cos(a).toFloat(), cy + rr * sin(a).toFloat(), ctx.dp(1.5f), tickPaint)
        }

        canvas.drawArc(oval, startAngle, sweep, false, trackPaint)
        if (frac > 0f) canvas.drawArc(oval, startAngle, sweep * frac, false, progressPaint)

        val a = Math.toRadians((startAngle + sweep * frac).toDouble())
        val tx = cx + radius * cos(a).toFloat()
        val ty = cy + radius * sin(a).toFloat()
        canvas.drawCircle(tx, ty, stroke * 0.68f, thumbPaint)
        canvas.drawCircle(tx, ty, stroke * 0.3f, thumbInner)

        canvas.drawText(formatter(value), cx, cy + valuePaint.textSize * 0.3f, valuePaint)
        canvas.drawText(label.uppercase(), cx, cy + valuePaint.textSize * 0.3f + ctx.dp(26f), labelPaint)
    }

    override fun onTouchEvent(e: MotionEvent): Boolean {
        if (!isEnabled) return false
        when (e.actionMasked) {
            MotionEvent.ACTION_DOWN -> {
                parent?.requestDisallowInterceptTouchEvent(true)
                lastFrac = value.toFloat() / max
            }
            MotionEvent.ACTION_MOVE -> update(e)
            MotionEvent.ACTION_UP -> {
                update(e)
                parent?.requestDisallowInterceptTouchEvent(false)
            }
            MotionEvent.ACTION_CANCEL -> parent?.requestDisallowInterceptTouchEvent(false)
        }
        return true
    }

    private fun update(e: MotionEvent) {
        val deg = Math.toDegrees(atan2((e.y - cy).toDouble(), (e.x - cx).toDouble())).toFloat()
        var rel = (deg - startAngle + 720f) % 360f
        if (rel > sweep) rel = if (rel - sweep < (360f - sweep) / 2f) sweep else 0f
        val f = rel / sweep
        // estää hypyn suoraan minimistä maksimiin kaaren aukon yli
        if (abs(f - lastFrac) > 0.5f) return
        lastFrac = f
        val v = (f * max).roundToInt()
        if (v != value) {
            value = v
            performHapticFeedback(HapticFeedbackConstants.CLOCK_TICK)
            onChange?.invoke(v)
        }
    }
}
