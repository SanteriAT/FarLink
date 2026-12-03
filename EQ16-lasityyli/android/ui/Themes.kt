package glass.ui

/**
 * Seitsemän tummaa väriteemaa. Samat arvot ovat kansion teemat tiedostoissa NN-nimi.json
 * (pidä ne samoina, jos muutat jotain). Ensimmäinen on oletus.
 *
 * Kentät: id, nimi, bgTop, bgBottom, accent, accent2, accent3, blobs[4], dialogTop, dialogBottom.
 */
object Themes {
    private fun c(v: Long) = v.toInt()

    val AURORA = ColorTheme("aurora", "Revontuli",
        c(0xFF070B1C), c(0xFF160A2E),
        c(0xFF5EE7FF), c(0xFFA77BFF), c(0xFFFF6FB1),
        intArrayOf(c(0xFF22C3FF), c(0xFF8A4DFF), c(0xFFFF4FA0), c(0xFF3D5BFF)),
        c(0xFF271D47), c(0xFF120E2A))

    val SUNSET = ColorTheme("sunset", "Auringonlasku",
        c(0xFF170809), c(0xFF2A0E1E),
        c(0xFFFFB45E), c(0xFFFF5E8A), c(0xFFFF7A59),
        intArrayOf(c(0xFFFF8A3D), c(0xFFFF3D6E), c(0xFFB13DFF), c(0xFFFF5A2E)),
        c(0xFF3A1A24), c(0xFF1E0B12))

    val OCEAN = ColorTheme("ocean", "Meri",
        c(0xFF03121A), c(0xFF061D33),
        c(0xFF4DF0D0), c(0xFF4D8BFF), c(0xFFFF7A9C),
        intArrayOf(c(0xFF1FD1C1), c(0xFF2A6BFF), c(0xFF00A3FF), c(0xFF3DFFB0)),
        c(0xFF102C3D), c(0xFF07161F))

    val FOREST = ColorTheme("forest", "Metsä",
        c(0xFF05130C), c(0xFF0E2016),
        c(0xFF7CF29C), c(0xFF3DD6C8), c(0xFFFF8A6B),
        intArrayOf(c(0xFF2EE68A), c(0xFF1F9F7A), c(0xFFB8E62E), c(0xFF2E8AE6)),
        c(0xFF16301F), c(0xFF0A1710))

    val AMETHYST = ColorTheme("amethyst", "Ametisti",
        c(0xFF10061C), c(0xFF22082C),
        c(0xFFD08CFF), c(0xFFFF7AD9), c(0xFFFF6F8E),
        intArrayOf(c(0xFFA04DFF), c(0xFFFF4DC4), c(0xFF6A4DFF), c(0xFFE04DFF)),
        c(0xFF2E1640), c(0xFF170A21))

    val GOLD = ColorTheme("gold", "Kulta",
        c(0xFF110C04), c(0xFF1F1408),
        c(0xFFFFD36E), c(0xFFFF9E4D), c(0xFFFF6F6F),
        intArrayOf(c(0xFFFFB800), c(0xFFFF7A00), c(0xFFFFD84D), c(0xFFB86E00)),
        c(0xFF33260F), c(0xFF1A1208))

    val GRAPHITE = ColorTheme("graphite", "Grafiitti",
        c(0xFF0A0B0F), c(0xFF17191F),
        c(0xFFE4E8F0), c(0xFF98A3B8), c(0xFFFF7A85),
        intArrayOf(c(0xFF6B7488), c(0xFF3A4255), c(0xFF8A93A6), c(0xFF4A5368)),
        c(0xFF262A33), c(0xFF14161B))

    val ALL = listOf(AURORA, SUNSET, OCEAN, FOREST, AMETHYST, GOLD, GRAPHITE)

    fun byId(id: String?) = ALL.firstOrNull { it.id == id } ?: AURORA
}
