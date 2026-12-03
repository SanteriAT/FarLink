package glass.ui

import android.content.Context
import android.graphics.Canvas
import android.graphics.LinearGradient
import android.graphics.Paint
import android.graphics.RadialGradient
import android.graphics.Shader
import android.os.SystemClock
import android.view.View
import kotlin.math.cos
import kotlin.math.sin

/**
 * Tumma liukuväritausta, jonka päällä leijuu hitaasti liikkuvia pehmeitä värivaloja.
 * Lasikortit näyttävät tämän läpi kuultavan, mikä luo lasimaisen vaikutelman.
 */
class GlassBackground(ctx: Context) : View(ctx) {

    private class Blob(
        val color: Int, val fx: Float, val fy: Float,
        val radius: Float, val speed: Float, val phase: Float
    ) {
        val paint = Paint(Paint.ANTI_ALIAS_FLAG)
    }

    private val blobs = listOf(
        Blob(Glass.BLOBS[0], 0.10f, 0.10f, 0.85f, 0.11f, 0.0f),
        Blob(Glass.BLOBS[1], 0.95f, 0.38f, 0.90f, 0.08f, 2.1f),
        Blob(Glass.BLOBS[2], 0.20f, 0.80f, 0.75f, 0.09f, 4.2f),
        Blob(Glass.BLOBS[3], 0.90f, 0.98f, 0.70f, 0.07f, 1.3f),
    )
    private val bgPaint = Paint()
    private val start = SystemClock.uptimeMillis()

    override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
        bgPaint.shader = LinearGradient(
            0f, 0f, 0f, h.toFloat(), Glass.BG_TOP, Glass.BG_BOTTOM, Shader.TileMode.CLAMP
        )
        for (b in blobs) {
            val r = b.radius * w
            b.paint.shader = RadialGradient(
                0f, 0f, r,
                intArrayOf(Glass.withAlpha(b.color, 0x8C), Glass.withAlpha(b.color, 0x2E), Glass.withAlpha(b.color, 0)),
                floatArrayOf(0f, 0.45f, 1f),
                Shader.TileMode.CLAMP
            )
        }
    }

    override fun onDraw(canvas: Canvas) {
        val w = width.toFloat()
        val h = height.toFloat()
        canvas.drawRect(0f, 0f, w, h, bgPaint)

        val t = (SystemClock.uptimeMillis() - start) / 1000f
        for (b in blobs) {
            val cx = w * (b.fx + 0.12f * sin(t * b.speed + b.phase))
            val cy = h * (b.fy + 0.07f * cos(t * b.speed * 1.3f + b.phase))
            canvas.save()
            canvas.translate(cx, cy)
            canvas.drawCircle(0f, 0f, b.radius * w, b.paint)
            canvas.restore()
        }
        // Valot liikkuvat vain ~13 px/s: 10 fps näyttää samalta ja kuormittaa paljon vähemmän
        // (jokainen ruutu piirtää myös kaikki lasikortit uudelleen)
        postInvalidateDelayed(100)
    }
}
