package glass.ui

import android.animation.ValueAnimator
import android.content.Context
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.LinearGradient
import android.graphics.Paint
import android.graphics.RectF
import android.graphics.Shader
import android.view.HapticFeedbackConstants
import android.view.View
import android.view.animation.DecelerateInterpolator

/** Lasimainen on/off-kytkin liukuvärillä. */
class GlassToggle(ctx: Context) : View(ctx) {

    var checked = false
        private set
    var onToggle: ((Boolean) -> Unit)? = null

    private var pos = 0f
    private var anim: ValueAnimator? = null
    private val rect = RectF()

    private val offPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = 0x26FFFFFF }
    private val strokePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE; strokeWidth = ctx.dp(1f); color = 0x40FFFFFF
    }
    private val onPaint = Paint(Paint.ANTI_ALIAS_FLAG)
    private val knobPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.WHITE
        setShadowLayer(ctx.dp(4f), 0f, ctx.dp(1f), 0x66000000)
    }

    init {
        isClickable = true
        setOnClickListener {
            toggleTo(!checked, animate = true)
            performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
            onToggle?.invoke(checked)
        }
    }

    fun toggleTo(on: Boolean, animate: Boolean) {
        checked = on
        anim?.cancel()
        val target = if (on) 1f else 0f
        if (!animate) {
            pos = target
            invalidate()
            return
        }
        anim = ValueAnimator.ofFloat(pos, target).apply {
            duration = 220
            interpolator = DecelerateInterpolator()
            addUpdateListener { pos = it.animatedValue as Float; invalidate() }
            start()
        }
    }

    override fun onMeasure(widthMeasureSpec: Int, heightMeasureSpec: Int) {
        setMeasuredDimension(context.dpi(56), context.dpi(34))
    }

    override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
        onPaint.shader = LinearGradient(0f, 0f, w.toFloat(), 0f, Glass.CYAN, Glass.VIOLET, Shader.TileMode.CLAMP)
    }

    override fun onDraw(canvas: Canvas) {
        val inset = context.dp(2f)
        rect.set(inset, inset, width - inset, height - inset)
        val r = rect.height() / 2
        canvas.drawRoundRect(rect, r, r, offPaint)
        onPaint.alpha = (pos * 255).toInt()
        canvas.drawRoundRect(rect, r, r, onPaint)
        canvas.drawRoundRect(rect, r, r, strokePaint)
        val kr = r - context.dp(3.5f)
        val kx = rect.left + r + (rect.width() - 2 * r) * pos
        canvas.drawCircle(kx, height / 2f, kr, knobPaint)
    }
}
