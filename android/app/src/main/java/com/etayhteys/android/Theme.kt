package com.etayhteys.android

import androidx.compose.ui.graphics.Color

/** Väriteema. Arvot ovat samat kuin Windows-version Themes.All (EQ16-lasityyli). */
class ColorTheme(
    val id: String,
    val name: String,
    val bgTop: Color,
    val bgBottom: Color,
    val accent: Color,
    val accent2: Color,
    val accent3: Color,
    val blobs: List<Color>,
)

val colorThemes: List<ColorTheme> = listOf(
    ColorTheme(
        "aurora", "Revontuli",
        Color(0xFF070B1C), Color(0xFF160A2E),
        Color(0xFF5EE7FF), Color(0xFFA77BFF), Color(0xFFFF6FB1),
        listOf(Color(0xFF22C3FF), Color(0xFF8A4DFF), Color(0xFFFF4FA0), Color(0xFF3D5BFF)),
    ),
    ColorTheme(
        "sunset", "Auringonlasku",
        Color(0xFF170809), Color(0xFF2A0E1E),
        Color(0xFFFFB45E), Color(0xFFFF5E8A), Color(0xFFFF7A59),
        listOf(Color(0xFFFF8A3D), Color(0xFFFF3D6E), Color(0xFFB13DFF), Color(0xFFFF5A2E)),
    ),
    ColorTheme(
        "ocean", "Meri",
        Color(0xFF03121A), Color(0xFF061D33),
        Color(0xFF4DF0D0), Color(0xFF4D8BFF), Color(0xFFFF7A9C),
        listOf(Color(0xFF1FD1C1), Color(0xFF2A6BFF), Color(0xFF00A3FF), Color(0xFF3DFFB0)),
    ),
    ColorTheme(
        "forest", "Metsä",
        Color(0xFF05130C), Color(0xFF0E2016),
        Color(0xFF7CF29C), Color(0xFF3DD6C8), Color(0xFFFF8A6B),
        listOf(Color(0xFF2EE68A), Color(0xFF1F9F7A), Color(0xFFB8E62E), Color(0xFF2E8AE6)),
    ),
    ColorTheme(
        "amethyst", "Ametisti",
        Color(0xFF10061C), Color(0xFF22082C),
        Color(0xFFD08CFF), Color(0xFFFF7AD9), Color(0xFFFF6F8E),
        listOf(Color(0xFFA04DFF), Color(0xFFFF4DC4), Color(0xFF6A4DFF), Color(0xFFE04DFF)),
    ),
    ColorTheme(
        "gold", "Kulta",
        Color(0xFF110C04), Color(0xFF1F1408),
        Color(0xFFFFD36E), Color(0xFFFF9E4D), Color(0xFFFF6F6F),
        listOf(Color(0xFFFFB800), Color(0xFFFF7A00), Color(0xFFFFD84D), Color(0xFFB86E00)),
    ),
    ColorTheme(
        "graphite", "Grafiitti",
        Color(0xFF0A0B0F), Color(0xFF17191F),
        Color(0xFFE4E8F0), Color(0xFF98A3B8), Color(0xFFFF7A85),
        listOf(Color(0xFF6B7488), Color(0xFF3A4255), Color(0xFF8A93A6), Color(0xFF4A5368)),
    ),
)

fun themeById(id: String?): ColorTheme = colorThemes.firstOrNull { it.id == id } ?: colorThemes[0]

/** Manifestin activity-alias -luokan nimi teemalle, esim. "aurora" → "LauncherAurora". */
fun launcherAliasFor(id: String): String = "Launcher" + id.replaceFirstChar { it.uppercase() }
