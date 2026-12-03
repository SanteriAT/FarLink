package glass.ui

import android.app.Activity
import android.app.Dialog
import android.content.Context
import android.content.res.ColorStateList
import android.graphics.Color
import android.graphics.LinearGradient
import android.graphics.Shader
import android.graphics.Typeface
import android.graphics.drawable.ColorDrawable
import android.graphics.drawable.GradientDrawable
import android.graphics.drawable.LayerDrawable
import android.os.Build
import android.text.InputFilter
import android.util.TypedValue
import android.view.Gravity
import android.view.HapticFeedbackConstants
import android.view.View
import android.view.ViewGroup.LayoutParams.MATCH_PARENT
import android.view.ViewGroup.LayoutParams.WRAP_CONTENT
import android.view.Window
import android.view.WindowInsets
import android.view.WindowManager
import android.view.animation.DecelerateInterpolator
import android.view.inputmethod.EditorInfo
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.HorizontalScrollView
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.SeekBar
import android.widget.TextView

/*
 * Lasityylin rakennuspalat koodilla luotaville näkymille (ei XML-asetteluja).
 * Kerätty EQ16:n MainActivitysta yleiskäyttöisiksi. Mitat ovat samat kuin EQ16:ssa.
 */

// ---------------------------------------------------------------- teksti

fun Context.glassText(s: CharSequence, sizeSp: Float, color: Int = Glass.TEXT, tf: Typeface = Typeface.DEFAULT) =
    TextView(this).apply {
        text = s
        textSize = sizeSp
        setTextColor(color)
        typeface = tf
    }

/** Sovelluksen otsikko liukuvärillä (pää -> toinen -> kolmas korostus). */
fun Context.gradientTitle(s: String, sizeSp: Float = 30f) =
    glassText(s, sizeSp, Glass.TEXT, Glass.MEDIUM).apply {
        letterSpacing = 0.04f
        addOnLayoutChangeListener { v, _, _, _, _, _, _, _, _ ->
            (v as TextView).paint.shader = LinearGradient(
                0f, 0f, v.width.toFloat(), 0f,
                intArrayOf(Glass.CYAN, Glass.VIOLET, Glass.PINK), null, Shader.TileMode.CLAMP
            )
            v.invalidate()
        }
    }

/** Ohje-/selitysteksti kortin sisällä. */
fun Context.glassHint(s: CharSequence, sizeSp: Float = 12.5f) =
    glassText(s, sizeSp, Glass.TEXT_DIM).apply { setPadding(0, dpi(10), 0, 0); setLineSpacing(0f, 1.2f) }

// ---------------------------------------------------------------- kortit

/** Lasikortti: pystysuora LinearLayout, säde 26 dp, sisennys 20/18 dp. */
fun Context.glassCard() = LinearLayout(this).apply {
    orientation = LinearLayout.VERTICAL
    background = Glass.panel(context)
    setPadding(dpi(20), dpi(18), dpi(20), dpi(18))
}

/** Korttien väli sivulla: 12 dp. */
fun Context.cardLp() = LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dpi(12) }

/** Kortin otsikko (17 sp medium) + alaotsikko (12.5 sp himmeä). */
fun Context.glassCardTitle(title: String, subtitle: String? = null) = LinearLayout(this).apply {
    orientation = LinearLayout.VERTICAL
    addView(glassText(title, 17f, Glass.TEXT, Glass.MEDIUM))
    if (subtitle != null) addView(glassText(subtitle, 12.5f, Glass.TEXT_DIM).apply { setPadding(0, dpi(2), 0, 0) })
}

/** Rivi: otsikko + kuvaus vasemmalla, kytkin oikealla. Palauttaa rivin ja kytkimen. */
fun Context.toggleRow(title: String, desc: String?, checked: Boolean, onToggle: (Boolean) -> Unit): Pair<LinearLayout, GlassToggle> {
    val row = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL }
    val texts = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
    texts.addView(glassText(title, 14.5f, Glass.TEXT, Glass.MEDIUM))
    if (desc != null) texts.addView(glassText(desc, 12f, Glass.TEXT_DIM).apply { setPadding(0, dpi(4), dpi(12), 0) })
    row.addView(texts, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f))
    val t = GlassToggle(this).apply { toggleTo(checked, animate = false); this.onToggle = onToggle }
    row.addView(t)
    return row to t
}

/** Pieni pyöreä tilapiste (8 dp). Väri: setDotColor(Glass.OK / WARN / ERROR / 0x80FFFFFF). */
fun Context.statusDot() = View(this).apply {
    background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(Color.GRAY) }
    layoutParams = LinearLayout.LayoutParams(dpi(8), dpi(8)).apply { rightMargin = dpi(8) }
}

fun View.setDotColor(color: Int) = (background as GradientDrawable).setColor(color)

/** Tilasiru (otsikkorivin oikea reuna): piste + lyhyt teksti lasipillerissä. */
fun Context.statusChip(onClick: (() -> Unit)? = null): Triple<LinearLayout, View, TextView> {
    val chip = LinearLayout(this).apply {
        orientation = LinearLayout.HORIZONTAL
        gravity = Gravity.CENTER_VERTICAL
        background = Glass.panel(context, 18f)
        setPadding(dpi(12), dpi(7), dpi(14), dpi(7))
        if (onClick != null) setOnClickListener { onClick() }
    }
    Glass.ripple(chip, 18f)
    val dot = statusDot()
    chip.addView(dot)
    val label = glassText("", 12f, Glass.TEXT, Glass.MEDIUM)
    chip.addView(label)
    return Triple(chip, dot, label)
}

// ---------------------------------------------------------------- sirut ja painikkeet

/** Siru (pilleri, säde 20 dp). Valinta: setChipSelected(). */
fun Context.glassChip(label: String, onClick: () -> Unit) = TextView(this).apply {
    text = label
    textSize = 13f
    typeface = Glass.MEDIUM
    setTextColor(Glass.TEXT)
    setPadding(dpi(16), dpi(9), dpi(16), dpi(9))
    background = Glass.panel(context, 20f)
    setOnClickListener {
        it.performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
        onClick()
    }
    Glass.ripple(this, 20f)
}

/** Valittu siru = korostusliukuväri + tumma teksti. Pääpainike = valittu siru. */
fun TextView.setChipSelected(selected: Boolean) {
    background = if (selected) Glass.accentPill(context, 20f) else Glass.panel(context, 20f)
    setTextColor(if (selected) Glass.ON_ACCENT else Glass.TEXT)
}

/** Pääpainike koko leveydeltä (esim. "Aloita testi"). */
fun Context.primaryButton(label: String, onClick: () -> Unit) = glassChip(label, onClick).apply {
    gravity = Gravity.CENTER
    setPadding(dpi(8), dpi(12), dpi(8), dpi(12))
    setChipSelected(true)
}

/** Pieni painike riveihin (Käytä / Nimeä / Poista). */
fun Context.smallButton(label: String, onClick: () -> Unit) = glassChip(label, onClick).apply {
    gravity = Gravity.CENTER
    textSize = 12.5f
    setPadding(dpi(6), dpi(8), dpi(6), dpi(8))
    maxLines = 1
}

/** Vaarallinen toiminto (pysäytä, poista kaikki): kolmannen korostuksen lasi. */
fun Context.dangerButton(label: String, onClick: () -> Unit) = glassText(label, 15f, Glass.TEXT, Glass.MEDIUM).apply {
    gravity = Gravity.CENTER
    background = Glass.dangerPanel(context)
    setPadding(dpi(16), dpi(16), dpi(16), dpi(16))
    setOnClickListener { onClick() }
    Glass.ripple(this, 26f)
}

/** Vaakasuunnassa vieritettävä sirurivi (esiasetukset). Lisää sirut palautettuun riviin. */
fun Context.chipScroller(): Pair<HorizontalScrollView, LinearLayout> {
    val row = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
    val sv = HorizontalScrollView(this).apply {
        isHorizontalScrollBarEnabled = false
        overScrollMode = View.OVER_SCROLL_NEVER
        addView(row)
    }
    return sv to row
}

fun Context.chipLp() = LinearLayout.LayoutParams(WRAP_CONTENT, WRAP_CONTENT).apply { rightMargin = dpi(8) }

/**
 * Segmenttivalinta: tasaleveät sirut, yksi valittuna kerrallaan.
 * Palauttaa rivin ja funktion, jolla valinta asetetaan ohjelmallisesti.
 */
fun Context.choiceRow(labels: List<String>, selected: Int, onPick: (Int) -> Unit): Pair<LinearLayout, (Int) -> Unit> {
    val chips = mutableListOf<TextView>()
    val select: (Int) -> Unit = { s -> chips.forEachIndexed { i, c -> c.setChipSelected(i == s) } }
    val row = LinearLayout(this).apply {
        orientation = LinearLayout.HORIZONTAL
        labels.forEachIndexed { i, l ->
            val ch = glassChip(l) { select(i); onPick(i) }.apply {
                gravity = Gravity.CENTER; maxLines = 1; textSize = 13f
                setPadding(dpi(4), dpi(10), dpi(4), dpi(10))
            }
            chips += ch
            addView(ch, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f).apply { if (i > 0) leftMargin = dpi(6) })
        }
    }
    select(selected)
    return row to select
}

// ---------------------------------------------------------------- liukusäädin

/** Hillitty liukusäädin: 25 % valkoinen ura, valkoinen nuppi, napsahdus joka askeleella. */
fun Context.glassSlider(max: Int, value: Int, onChange: (Int) -> Unit) = SeekBar(this).apply {
    this.max = max
    progress = value
    progressTintList = ColorStateList.valueOf(0x40FFFFFF)
    progressBackgroundTintList = ColorStateList.valueOf(0x40FFFFFF)
    thumbTintList = ColorStateList.valueOf(Color.WHITE)
    var last = progress
    setOnSeekBarChangeListener(object : SeekBar.OnSeekBarChangeListener {
        override fun onProgressChanged(s: SeekBar?, p: Int, fromUser: Boolean) {
            if (!fromUser) return
            if (p != last) performHapticFeedback(HapticFeedbackConstants.CLOCK_TICK)
            last = p
            onChange(p)
        }
        override fun onStartTrackingTouch(s: SeekBar?) {}
        override fun onStopTrackingTouch(s: SeekBar?) {}
    })
}

/** Liukusäädinrivi: nimi (84 dp) | säädin | arvo (64 dp, korostusväri kun ≠ oletus). */
fun Context.sliderRow(label: String, max: Int, value: Int, format: (Int) -> String, neutral: Int = -1,
                      onChange: (Int) -> Unit): LinearLayout {
    val r = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL }
    r.addView(glassText(label, 14f, Glass.TEXT, Glass.MEDIUM), LinearLayout.LayoutParams(dpi(84), WRAP_CONTENT))
    val v = glassText("", 13.5f, Glass.TEXT_DIM).apply { gravity = Gravity.END }
    fun show(x: Int) { v.text = format(x); v.setTextColor(if (x == neutral) Glass.TEXT_DIM else Glass.CYAN) }
    r.addView(glassSlider(max, value) { show(it); onChange(it) }, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f))
    r.addView(v, LinearLayout.LayoutParams(dpi(64), WRAP_CONTENT))
    show(value)
    return r
}

// ---------------------------------------------------------------- ikkuna (dialogi)

/**
 * Lasimainen ikkuna. Jos input != null, siinä on tekstikenttä, jonka sisältö annetaan onOk:lle.
 * Painikkeet oikealla: Peruuta (tavallinen siru) + OK (valittu siru).
 */
fun Context.glassDialog(
    title: String, message: String?, input: String?, okText: String, cancelText: String = "Peruuta",
    hint: String = "", maxLength: Int = 40, onOk: (String) -> Unit,
) {
    val d = Dialog(this)
    d.requestWindowFeature(Window.FEATURE_NO_TITLE)
    val box = LinearLayout(this).apply {
        orientation = LinearLayout.VERTICAL
        background = Glass.dialogPanel(context)
        setPadding(dpi(22), dpi(22), dpi(22), dpi(18))
    }
    box.addView(glassText(title, 18f, Glass.TEXT, Glass.MEDIUM))
    if (message != null) box.addView(glassText(message, 13f, Glass.TEXT_DIM).apply { setPadding(0, dpi(6), 0, 0) })

    val field = if (input != null) EditText(this).apply {
        setText(input)
        setSelectAllOnFocus(true)
        setTextColor(Glass.TEXT)
        setHintTextColor(Glass.TEXT_FAINT)
        this.hint = hint
        textSize = 16f
        isSingleLine = true
        filters = arrayOf(InputFilter.LengthFilter(maxLength))
        imeOptions = EditorInfo.IME_ACTION_DONE
        // tekstikenttä: tummempi lasi, korostusvärinen reuna
        background = Glass.panel(context, 14f, 0x33000000, 0x1A000000, Glass.cyan(0x66))
        setPadding(dpi(14), dpi(12), dpi(14), dpi(12))
    } else null
    field?.let { box.addView(it, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { topMargin = dpi(16) }) }

    val buttons = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL; gravity = Gravity.END }
    val confirm = { onOk(field?.text?.toString() ?: ""); d.dismiss() }
    buttons.addView(glassChip(cancelText) { d.dismiss() })
    val ok = glassChip(okText) { confirm() }.apply { setChipSelected(true) }
    buttons.addView(ok, LinearLayout.LayoutParams(WRAP_CONTENT, WRAP_CONTENT).apply { leftMargin = dpi(8) })
    box.addView(buttons, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { topMargin = dpi(20) })
    field?.setOnEditorActionListener { _, _, _ -> confirm(); true }

    d.setContentView(box)
    d.window?.apply {
        setBackgroundDrawable(ColorDrawable(Color.TRANSPARENT))
        setLayout((resources.displayMetrics.widthPixels * 0.88f).toInt(), WRAP_CONTENT)
        setDimAmount(0.6f)
        if (field != null) setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_STATE_VISIBLE)
    }
    d.show()
    field?.requestFocus()
}

// ---------------------------------------------------------------- sivurakenne

/** Pystyvieritys ilman palkkia ja venytysefektiä (jokainen välilehtisivu). */
fun Context.glassScroll(child: View) = ScrollView(this).apply {
    isVerticalScrollBarEnabled = false
    overScrollMode = View.OVER_SCROLL_NEVER
    addView(child)
}

/** Läpinäkyvät järjestelmäpalkit; sisältö piirretään niiden alle. Kutsu ennen setContentView:tä. */
@Suppress("DEPRECATION")
fun Activity.setupEdgeToEdge() {
    window.setBackgroundDrawable(ColorDrawable(Glass.BG_TOP))
    window.statusBarColor = Color.TRANSPARENT
    window.navigationBarColor = Color.TRANSPARENT
    if (Build.VERSION.SDK_INT >= 29) window.isNavigationBarContrastEnforced = false
    if (Build.VERSION.SDK_INT >= 30) {
        window.setDecorFitsSystemWindows(false)
    } else {
        window.decorView.systemUiVisibility = View.SYSTEM_UI_FLAG_LAYOUT_STABLE or
            View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN or View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION
    }
}

/** Sisennys järjestelmäpalkkien + 16/14/16/12 dp verran. */
@Suppress("DEPRECATION")
fun View.applySystemBarPadding() {
    val c = context
    setOnApplyWindowInsetsListener { v, insets ->
        val (l, t, r, b) = if (Build.VERSION.SDK_INT >= 30) {
            val i = insets.getInsets(WindowInsets.Type.systemBars() or WindowInsets.Type.displayCutout())
            listOf(i.left, i.top, i.right, i.bottom)
        } else listOf(insets.systemWindowInsetLeft, insets.systemWindowInsetTop,
            insets.systemWindowInsetRight, insets.systemWindowInsetBottom)
        v.setPadding(l + c.dpi(16), t + c.dpi(14), r + c.dpi(16), b + c.dpi(12))
        insets
    }
}

/**
 * Koko näkymän runko: animoitu tausta + otsikkorivi + sivut + alavälilehtipalkki.
 * Käyttö: setContentView(GlassScaffold(this, header, pages, tabs).root)
 */
class GlassScaffold(
    private val ctx: Context,
    header: View,
    private val pages: List<View>,
    tabs: List<Pair<String, Int>>,   // nimi + vektorikuvake (24 dp, valkoinen)
    initialTab: Int = 0,
) {
    val root = FrameLayout(ctx)
    var currentTab = initialTab; private set
    var onTabChanged: ((Int) -> Unit)? = null
    private val tabItems = mutableListOf<LinearLayout>()

    init {
        root.addView(GlassBackground(ctx), FrameLayout.LayoutParams(MATCH_PARENT, MATCH_PARENT))
        val content = LinearLayout(ctx).apply { orientation = LinearLayout.VERTICAL }
        content.addView(header, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT))
        val frame = FrameLayout(ctx)
        pages.forEach { it.visibility = View.GONE; frame.addView(it, FrameLayout.LayoutParams(MATCH_PARENT, MATCH_PARENT)) }
        content.addView(frame, LinearLayout.LayoutParams(MATCH_PARENT, 0, 1f).apply {
            topMargin = ctx.dpi(16); bottomMargin = ctx.dpi(14)
        })
        content.addView(buildTabBar(tabs), LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT))
        content.applySystemBarPadding()
        root.addView(content, FrameLayout.LayoutParams(MATCH_PARENT, MATCH_PARENT))
        selectTab(initialTab, animate = false)
    }

    private fun buildTabBar(tabs: List<Pair<String, Int>>): View {
        val bar = LinearLayout(ctx).apply {
            orientation = LinearLayout.HORIZONTAL
            background = Glass.panel(context, 30f, 0x33FFFFFF, 0x14FFFFFF)
            setPadding(ctx.dpi(6), ctx.dpi(6), ctx.dpi(6), ctx.dpi(6))
            elevation = ctx.dp(6f)
        }
        tabs.forEachIndexed { i, (name, icon) ->
            val item = LinearLayout(ctx).apply {
                orientation = LinearLayout.VERTICAL
                gravity = Gravity.CENTER
                setPadding(0, ctx.dpi(8), 0, ctx.dpi(7))
                setOnClickListener {
                    if (i != currentTab) it.performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                    selectTab(i, animate = true)
                }
            }
            Glass.ripple(item, 24f)
            item.addView(ImageView(ctx).apply { setImageResource(icon) }, LinearLayout.LayoutParams(ctx.dpi(22), ctx.dpi(22)))
            item.addView(ctx.glassText(name, 11f, Glass.TEXT_DIM, Glass.MEDIUM).apply {
                setPadding(ctx.dpi(2), ctx.dpi(3), ctx.dpi(2), 0)
                gravity = Gravity.CENTER
                maxLines = 1
                // pitkät nimet pienenevät mahtuakseen (5 välilehteä)
                setAutoSizeTextTypeUniformWithConfiguration(8, 11, 1, TypedValue.COMPLEX_UNIT_SP)
            }, LinearLayout.LayoutParams(MATCH_PARENT, ctx.dpi(18)))
            tabItems += item
            bar.addView(item, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f))
        }
        return bar
    }

    /** Vaihto: vanha häivytetään 120 ms, uusi nousee 20 dp alhaalta 260 ms. */
    fun selectTab(i: Int, animate: Boolean) {
        tabItems.forEachIndexed { j, item ->
            val sel = j == i
            item.background = if (sel) Glass.panel(ctx, 24f, 0x3DFFFFFF, 0x14FFFFFF, 0x26FFFFFF) else null
            (item.getChildAt(0) as ImageView).imageTintList = ColorStateList.valueOf(if (sel) Glass.CYAN else Glass.TEXT_DIM)
            (item.getChildAt(1) as TextView).setTextColor(if (sel) Glass.TEXT else Glass.TEXT_DIM)
        }
        val oldIndex = currentTab
        val old = pages[oldIndex]
        val new = pages[i]
        currentTab = i
        onTabChanged?.invoke(i)
        if (!animate || old === new) {
            pages.forEach {
                it.animate().cancel(); it.alpha = 1f; it.translationY = 0f
                it.visibility = if (it === new) View.VISIBLE else View.GONE
            }
            return
        }
        old.animate().cancel()
        old.animate().alpha(0f).setDuration(120).withEndAction {
            if (currentTab != oldIndex) old.visibility = View.GONE
            old.alpha = 1f
        }.start()
        new.animate().cancel()
        new.alpha = 0f
        new.translationY = ctx.dp(20f)
        new.visibility = View.VISIBLE
        new.animate().alpha(1f).translationY(0f).setDuration(260).setInterpolator(DecelerateInterpolator(1.6f)).start()
    }
}

/** Otsikkorivi: liukuvärinen sovelluksen nimi + alaotsikko vasemmalla, valinnainen näkymä oikealla. */
fun Context.glassHeader(appName: String, subtitle: String?, trailing: View? = null) = LinearLayout(this).apply {
    orientation = LinearLayout.HORIZONTAL
    gravity = Gravity.CENTER_VERTICAL
    val titles = LinearLayout(context).apply { orientation = LinearLayout.VERTICAL }
    titles.addView(gradientTitle(appName))
    if (subtitle != null) titles.addView(glassText(subtitle, 13f, Glass.TEXT_DIM))
    addView(titles, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f))
    if (trailing != null) addView(trailing)
}

// ---------------------------------------------------------------- teemavalitsin

/**
 * Teemakortti: ruudukko pyöreitä värinäytteitä (4 per rivi). Napautus kutsuu onPick(teema);
 * tallenna valinta ja kutsu Activity.recreate(), jolloin näkymät luodaan uusilla väreillä.
 */
fun Context.themePickerCard(title: String, themes: List<ColorTheme>, currentId: String, onPick: (ColorTheme) -> Unit): LinearLayout {
    val c = glassCard()
    c.addView(glassText(title, 16f, Glass.TEXT, Glass.MEDIUM))
    val perRow = 4
    var row: LinearLayout? = null
    themes.forEachIndexed { i, t ->
        val sel = t.id == currentId
        if (i % perRow == 0) {
            row = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
            c.addView(row, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { topMargin = dpi(12) })
        }
        val item = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER_HORIZONTAL
            setPadding(0, dpi(4), 0, dpi(4))
            setOnClickListener {
                if (sel) return@setOnClickListener
                it.performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                onPick(t)
            }
        }
        // näyte: taustan liukuväri ulkona, korostusten liukuväri sisällä; valittu = valkoinen 3 dp reuna
        val swatch = View(this).apply {
            background = LayerDrawable(arrayOf(
                GradientDrawable(GradientDrawable.Orientation.TL_BR, intArrayOf(t.bgTop, t.bgBottom))
                    .apply { shape = GradientDrawable.OVAL },
                GradientDrawable(GradientDrawable.Orientation.TL_BR, intArrayOf(t.accent, t.accent2, t.blobs[2])).apply {
                    shape = GradientDrawable.OVAL
                    if (sel) setStroke(dpi(3), Color.WHITE) else setStroke(dpi(1), 0x40FFFFFF)
                },
            )).apply { if (!sel) setLayerInset(1, dpi(5), dpi(5), dpi(5), dpi(5)) }
        }
        item.addView(swatch, LinearLayout.LayoutParams(dpi(48), dpi(48)))
        item.addView(glassText(t.name, 11.5f, if (sel) Glass.TEXT else Glass.TEXT_DIM,
            if (sel) Glass.MEDIUM else Typeface.DEFAULT).apply {
            setPadding(dpi(2), dpi(6), dpi(2), 0); maxLines = 1; gravity = Gravity.CENTER
            setAutoSizeTextTypeUniformWithConfiguration(8, 12, 1, TypedValue.COMPLEX_UNIT_SP)
        }, LinearLayout.LayoutParams(MATCH_PARENT, dpi(26)))
        Glass.ripple(item, 16f)
        row!!.addView(item, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f))
    }
    val rem = themes.size % perRow
    if (rem != 0) repeat(perRow - rem) { row!!.addView(View(this), LinearLayout.LayoutParams(0, 0, 1f)) }
    return c
}
