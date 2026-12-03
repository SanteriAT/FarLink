package glass.example

import android.app.Activity
import android.os.Bundle
import android.view.Gravity
import android.view.ViewGroup.LayoutParams.MATCH_PARENT
import android.view.ViewGroup.LayoutParams.WRAP_CONTENT
import android.widget.LinearLayout
import glass.ui.*

/**
 * Pienin kokonainen sovellus lasityylillä: teema, tausta, otsikko, kaksi välilehteä,
 * kortit, sirut, kytkin, segmenttivalinta, liukusäädin, ikkuna, teemavalitsin ja vaarapainike.
 * Vaatii kuvakkeet res/drawable/ic_tab_eq.xml ja ic_tab_settings.xml (kansiosta android/res).
 */
class ExampleActivity : Activity() {

    private val prefs by lazy { getSharedPreferences("app", MODE_PRIVATE) }
    private var scaffold: GlassScaffold? = null

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        // 1) teema ENNEN näkymiä
        Glass.apply(Themes.byId(prefs.getString("theme", null)))
        // 2) järjestelmäpalkit läpinäkyviksi
        setupEdgeToEdge()

        val (status, dot, statusText) = statusChip { scaffold?.selectTab(1, animate = true) }
        dot.setDotColor(Glass.OK); statusText.text = "Käytössä"

        val s = GlassScaffold(
            this,
            header = glassHeader("Sovellus", "Lyhyt alaotsikko", status),
            pages = listOf(glassScroll(mainPage()), glassScroll(settingsPage())),
            tabs = listOf("Pää" to R.drawable.ic_tab_eq, "Asetukset" to R.drawable.ic_tab_settings),
            initialTab = savedInstanceState?.getInt("tab") ?: 0,
        )
        scaffold = s
        setContentView(s.root)
    }

    override fun onSaveInstanceState(outState: Bundle) {
        super.onSaveInstanceState(outState)
        scaffold?.let { outState.putInt("tab", it.currentTab) }   // teeman vaihto (recreate) säilyttää välilehden
    }

    private fun page() = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }

    private fun mainPage() = page().apply {
        // kortti, jossa otsikko ja pääkytkin
        val top = glassCard().apply { orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL }
        top.addView(glassCardTitle("Pääkytkin", "Kortti, jossa otsikko ja kytkin"), LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f))
        top.addView(GlassToggle(context).apply { toggleTo(true, animate = false) })
        addView(top, cardLp())

        // vaakasuuntaiset sirut, yksi valittuna
        val (scroller, row) = chipScroller()
        val chips = listOf("Valittu", "Siru", "★ Oma", "Esiasetus").map { name -> glassChip(name) {} }
        chips.forEachIndexed { i, c ->
            c.setOnClickListener { chips.forEachIndexed { j, o -> o.setChipSelected(i == j) } }
            row.addView(c, chipLp())
        }
        chips[0].setChipSelected(true)
        addView(scroller, cardLp())

        // säätimet
        val c = glassCard()
        c.addView(glassCardTitle("Säätimet", "Segmenttivalinta ja liukusäädin"))
        val (seg, _) = choiceRow(listOf("Pois", "Kevyt", "Normaali", "Voimakas"), selected = 1) { }
        c.addView(seg, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { topMargin = dpi(14) })
        c.addView(sliderRow("Basso", max = 12, value = 6, neutral = 6, format = { "%+d dB".format(it - 6) }) { },
            LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { topMargin = dpi(12) })
        c.addView(primaryButton("Avaa ikkuna") {
            glassDialog("Nimeä", "Enintään 40 merkkiä", input = "Olohuone", okText = "Tallenna") { }
        }, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { topMargin = dpi(14) })
        c.addView(glassHint("Ohjeteksti on himmeää ja 12,5 sp."))
        addView(c, cardLp())

        // pyöreä säädin
        val d = glassCard()
        d.addView(glassCardTitle("Kiertosäädin"))
        d.addView(ArcDial(context).apply { max = 60; value = 20; label = "Hiljennys"; formatter = { "−$it dB" } })
        addView(d, cardLp())
    }

    private fun settingsPage() = page().apply {
        val current = Themes.byId(prefs.getString("theme", null)).id
        addView(themePickerCard("Väriteema", Themes.ALL, current) { t ->
            prefs.edit().putString("theme", t.id).apply()
            recreate()
        }, cardLp())

        val c = glassCard()
        c.addView(toggleRow("Asetus", "Selitys kytkimen alla", checked = false) { }.first)
        addView(c, cardLp())

        addView(dangerButton("Pysäytä ja sulje") { finish() }, cardLp())
    }
}
