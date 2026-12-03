package glass.ui

import android.content.Context
import android.graphics.Canvas
import android.graphics.DashPathEffect
import android.graphics.LinearGradient
import android.graphics.Paint
import android.graphics.Path
import android.graphics.Shader
import android.view.View
import fi.eq16.EqPrefs

/** Pieni esikatselukäyrä profiilille. Tyhjä paikka piirretään katkoviivana. */
class ProfilePreview(ctx: Context) : View(ctx) {

    private var gains: FloatArray? = null
    private val path = Path()

    private val linePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE; strokeWidth = ctx.dp(2.2f)
        strokeCap = Paint.Cap.ROUND; strokeJoin = Paint.Join.ROUND
    }
    private val zeroPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE; strokeWidth = ctx.dp(1f); color = 0x33FFFFFF
        pathEffect = DashPathEffect(floatArrayOf(ctx.dp(3f), ctx.dp(3f)), 0f)
    }

    fun setGains(g: FloatArray?) {
        gains = g
        invalidate()
    }

    override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
        linePaint.shader = LinearGradient(
            0f, 0f, w.toFloat(), 0f,
            intArrayOf(Glass.CYAN, Glass.VIOLET, Glass.PINK), null, Shader.TileMode.CLAMP
        )
    }

    override fun onDraw(canvas: Canvas) {
        val pad = context.dp(3f)
        val w = width - 2 * pad
        val h = height - 2 * pad
        val mid = pad + h / 2
        canvas.drawLine(pad, mid, width - pad, mid, zeroPaint)
        val g = gains ?: return
        val n = g.size
        path.reset()
        var px = 0f
        var py = 0f
        for (i in 0 until n) {
            val x = pad + w * i / (n - 1)
            val y = pad + (EqPrefs.MAX_GAIN_DB - g[i]) / (2 * EqPrefs.MAX_GAIN_DB) * h
            if (i == 0) path.moveTo(x, y) else path.quadTo(px, py, (px + x) / 2, (py + y) / 2)
            px = x; py = y
        }
        path.lineTo(px, py)
        canvas.drawPath(path, linePaint)
    }
}
