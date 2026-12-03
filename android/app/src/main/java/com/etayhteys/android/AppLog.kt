package com.etayhteys.android

import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

/**
 * Sovelluksen diagnostiikkaloki: viimeiset rivit muistissa. Loki viedään tiedostoon Asetukset-välilehdeltä.
 * Salasanoja ei kirjata. Kirjoitus on säikeiden välillä lukittu.
 */
object AppLog {
    private const val MAX_LINES = 4000
    private val lines = ArrayDeque<String>()
    private val time = SimpleDateFormat("HH:mm:ss.SSS", Locale.US)

    @Synchronized
    fun d(msg: String) {
        lines.addLast("${time.format(Date())}  $msg")
        while (lines.size > MAX_LINES) lines.removeFirst()
    }

    @Synchronized
    fun dump(): String {
        val header = "FarLink Android – diagnostiikkaloki (${lines.size} riviä)\n"
        return header + lines.joinToString("\n", postfix = "\n")
    }

    @Synchronized
    fun clear() {
        lines.clear()
    }
}
