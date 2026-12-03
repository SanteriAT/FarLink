package glass.ui

import android.content.Context
import android.content.res.ColorStateList
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.graphics.drawable.RippleDrawable
import android.util.TypedValue
import android.view.View

/**
 * Väriteema. Kaikki teemat ovat tummia, joten valkoinen teksti ja lasipinnat toimivat kaikissa.
 * Teemojen arvot: kansion teemat JSON-tiedostot ja Themes.kt.
 */
class ColorTheme(
    val id: String,
    /** Näytettävä nimi. Monikielisessä sovelluksessa käytä nameRes-arvoa ja hae nimi resursseista. */
    val name: String,
    val bgTop: Int, val bgBottom: Int,
    /** Pääkorostus (käyrät, valinnat), toinen korostus (liukuvärin loppu) ja kolmas (varoitus/poisto). */
    val accent: Int, val accent2: Int, val accent3: Int,
    /** Taustalla leijuvat neljä värivaloa. blobs[2] on myös käyrien liukuvärin loppupää. */
    val blobs: IntArray,
    val dialogTop: Int, val dialogBottom: Int,
    val nameRes: Int = 0,
)

/**
 * Lasityylin värit ja perusmuodot. Kutsu Glass.apply(teema) ENNEN näkymien luontia:
 * näkymät lukevat värit luodessaan. Teeman vaihto = tallenna valinta + Activity.recreate().
 */
object Glass {
    // Nimet ovat alkuperäisen Revontuli-teeman mukaan: CYAN = pääkorostus, VIOLET = toinen, PINK = kolmas.
    var BG_TOP = 0xFF070B1C.toInt(); private set
    var BG_BOTTOM = 0xFF160A2E.toInt(); private set
    var CYAN = 0xFF5EE7FF.toInt(); private set
    var VIOLET = 0xFFA77BFF.toInt(); private set
    var PINK = 0xFFFF6FB1.toInt(); private set
    var BLOBS = intArrayOf(0xFF22C3FF.toInt(), 0xFF8A4DFF.toInt(), 0xFFFF4FA0.toInt(), 0xFF3D5BFF.toInt()); private set
    /** Käyrän liukuvärin loppupää (teeman kolmas värivalo). */
    var CURVE_END = BLOBS[2]; private set
    var DIALOG_TOP = 0xFF271D47.toInt(); private set
    var DIALOG_BOTTOM = 0xFF120E2A.toInt(); private set
    var current: ColorTheme? = null; private set

    /** Tumma teksti kirkkaan korostusvärin päällä (valittu siru, OK-painike, kupla). */
    const val ON_ACCENT = 0xFF0A0E1F.toInt()

    fun apply(t: ColorTheme) {
        current = t
        BG_TOP = t.bgTop; BG_BOTTOM = t.bgBottom
        CYAN = t.accent; VIOLET = t.accent2; PINK = t.accent3
        BLOBS = t.blobs
        CURVE_END = t.blobs[2]
        DIALOG_TOP = t.dialogTop; DIALOG_BOTTOM = t.dialogBottom
    }

    /** Korostusvärien läpikuultavat versiot. */
    fun cyan(alpha: Int) = withAlpha(CYAN, alpha)
    fun violet(alpha: Int) = withAlpha(VIOLET, alpha)
    fun pink(alpha: Int) = withAlpha(PINK, alpha)

    // Teksti: aina valkoinen kolmella läpinäkyvyydellä
    const val TEXT = 0xFFFFFFFF.toInt()
    const val TEXT_DIM = 0xB3FFFFFF.toInt()     // 70 %
    const val TEXT_FAINT = 0x66FFFFFF           // 40 %

    // Lasipinta: valkoinen liukuväri 18 % -> 5 % + 20 % reuna
    const val GLASS_HI = 0x2EFFFFFF
    const val GLASS_LO = 0x0DFFFFFF
    const val GLASS_STROKE = 0x33FFFFFF

    // Tilavärit (samat kaikissa teemoissa)
    const val OK = 0xFF4CE3A0.toInt()
    const val WARN = 0xFFFFC857.toInt()
    const val ERROR = 0xFFFF6F7D.toInt()

    val MEDIUM: Typeface = Typeface.create("sans-serif-medium", Typeface.NORMAL)
    val LIGHT: Typeface = Typeface.create("sans-serif-light", Typeface.NORMAL)

    /** Läpikuultava lasipaneeli: vino valoliuku (vasen ylä -> oikea ala), ohut vaalea reuna. */
    fun panel(
        ctx: Context,
        radiusDp: Float = 26f,
        hi: Int = GLASS_HI,
        lo: Int = GLASS_LO,
        stroke: Int = GLASS_STROKE
    ) = GradientDrawable(GradientDrawable.Orientation.TL_BR, intArrayOf(hi, lo)).apply {
        cornerRadius = ctx.dp(radiusDp)
        setStroke(ctx.dpi(1).coerceAtLeast(1), stroke)
    }

    /** Korostettu (valittu) pilleri: vaakaliukuväri pääkorostus -> toinen korostus. */
    fun accentPill(ctx: Context, radiusDp: Float, from: Int = cyan(0xD9), to: Int = violet(0xD9)) =
        GradientDrawable(GradientDrawable.Orientation.LEFT_RIGHT, intArrayOf(from, to)).apply {
            cornerRadius = ctx.dp(radiusDp)
        }

    /** Varoitus-/poistopinta kolmannella korostuksella. */
    fun dangerPanel(ctx: Context, radiusDp: Float = 26f) =
        panel(ctx, radiusDp, pink(0x40), pink(0x1A), pink(0x66))

    /** Ikkunan (dialogin) pinta: teeman dialogivärit lähes peittävinä. */
    fun dialogPanel(ctx: Context) =
        panel(ctx, 28f, withAlpha(DIALOG_TOP, 0xF2), withAlpha(DIALOG_BOTTOM, 0xF2), 0x4DFFFFFF)

    /** Kosketusaalto pyöristetyllä maskilla (20 % valkoinen). */
    fun ripple(view: View, radiusDp: Float) {
        val mask = GradientDrawable().apply {
            cornerRadius = view.context.dp(radiusDp)
            setColor(0xFFFFFFFF.toInt())
        }
        view.foreground = RippleDrawable(ColorStateList.valueOf(0x33FFFFFF), null, mask)
    }

    fun withAlpha(color: Int, alpha: Int) = (color and 0x00FFFFFF) or (alpha shl 24)
}

fun Context.dp(v: Float): Float = v * resources.displayMetrics.density
fun Context.dpi(v: Int): Int = (v * resources.displayMetrics.density + 0.5f).toInt()
fun Context.sp(v: Float): Float =
    TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_SP, v, resources.displayMetrics)
