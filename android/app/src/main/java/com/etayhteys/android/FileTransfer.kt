package com.etayhteys.android

import android.content.ContentResolver
import android.content.ContentValues
import android.net.Uri
import android.provider.MediaStore
import org.json.JSONObject
import java.io.IOException
import java.io.OutputStream
import java.security.MessageDigest

/** Suurin sallittu tiedostokoko (sama kuin Windows-versiossa). */
const val MAX_FILE_SIZE = 20L * 1024 * 1024 * 1024

/** Tiedostonsiirron vastaanotto palvelimelta. Tallentaa Lataukset-kansioon ja tarkistaa SHA-256:n. */
class FileReceiver(
    private val resolver: ContentResolver,
    private val notify: (String) -> Unit,
) {
    private class Incoming(
        val name: String,
        val uri: Uri,
        val out: OutputStream,
        val digest: MessageDigest,
        val expected: Long,
    ) {
        var received = 0L
    }

    // Kaikki kutsut tulevat vastaanottosäikeeltä, joten ei tarvitse lukitusta.
    private val incoming = HashMap<Long, Incoming>()

    /** Käsittelee file_start-, file_end- ja file_done-viestit. [reply] lähettää vastauksen palvelimelle. */
    fun handleJson(msg: JSONObject, reply: (JSONObject) -> Unit) {
        when (msg.optString("type")) {
            "file_start" -> start(msg, reply)
            "file_end" -> end(msg, reply)
            "file_done" -> {
                val name = msg.optString("name", "tiedosto")
                if (msg.optBoolean("ok", false)) {
                    notify("Tiedosto lähetetty: $name")
                } else {
                    notify("Tiedoston lähetys epäonnistui: ${msg.optString("error", "tuntematon virhe")}")
                }
            }
        }
    }

    /** Käsittelee tiedostodatan: [id u32 BE][data]. */
    fun handleChunk(data: ByteArray, reply: (JSONObject) -> Unit) {
        if (data.size < 4) return
        val id = readId(data)
        val inc = incoming[id] ?: return
        val n = data.size - 4
        try {
            if (inc.received + n > inc.expected) throw IOException("tiedosto on odotettua suurempi")
            inc.out.write(data, 4, n)
            inc.digest.update(data, 4, n)
            inc.received += n
        } catch (e: Exception) {
            incoming.remove(id)
            discard(inc)
            replyTo(reply, id, false, inc.name, e.message ?: "tuntematon virhe")
        }
    }

    /** Keskeyttää kesken olevat vastaanotot ja poistaa osittaiset tiedostot. */
    fun close() {
        for (inc in incoming.values) discard(inc)
        incoming.clear()
    }

    private fun start(m: JSONObject, reply: (JSONObject) -> Unit) {
        val id = m.optLong("id", 0)
        val size = m.optLong("size", -1)
        val name = sanitizeFileName(m.optString("name", ""))
        if (size < 0 || size > MAX_FILE_SIZE) {
            replyTo(reply, id, false, name, "tiedosto on liian suuri")
            return
        }
        try {
            incoming.remove(id)?.let { discard(it) }
            val values = ContentValues().apply {
                put(MediaStore.Downloads.DISPLAY_NAME, name)
                put(MediaStore.Downloads.MIME_TYPE, "application/octet-stream")
                put(MediaStore.Downloads.IS_PENDING, 1)
            }
            val uri = resolver.insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI, values)
                ?: throw IOException("tallennuspaikkaa ei saatu")
            val out = resolver.openOutputStream(uri)
                ?: throw IOException("tiedostoa ei voi avata kirjoitettavaksi")
            incoming[id] = Incoming(name, uri, out, MessageDigest.getInstance("SHA-256"), size)
            notify("Vastaanotetaan tiedostoa $name (${formatSize(size)})…")
        } catch (e: Exception) {
            replyTo(reply, id, false, name, e.message ?: "tuntematon virhe")
        }
    }

    private fun end(m: JSONObject, reply: (JSONObject) -> Unit) {
        val id = m.optLong("id", 0)
        val inc = incoming.remove(id) ?: return
        try {
            inc.out.close()
            val actual = inc.digest.digest().toHex()
            if (inc.received != inc.expected || !actual.equals(m.optString("sha256"), ignoreCase = true)) {
                discard(inc)
                replyTo(reply, id, false, inc.name, "tiedosto vioittui siirrossa (tarkistussumma ei täsmää)")
                return
            }
            val done = ContentValues().apply { put(MediaStore.Downloads.IS_PENDING, 0) }
            resolver.update(inc.uri, done, null, null)
            replyTo(reply, id, true, inc.name, null)
            notify("Vastaanotettu: ${inc.name} (${formatSize(inc.expected)}) → Lataukset")
        } catch (e: Exception) {
            discard(inc)
            replyTo(reply, id, false, inc.name, e.message ?: "tuntematon virhe")
        }
    }

    private fun discard(inc: Incoming) {
        try { inc.out.close() } catch (e: IOException) { /* ohitetaan */ }
        try { resolver.delete(inc.uri, null, null) } catch (e: Exception) { /* ohitetaan */ }
    }

    private fun replyTo(reply: (JSONObject) -> Unit, id: Long, ok: Boolean, name: String, error: String?) {
        val o = JSONObject()
            .put("type", "file_done")
            .put("id", id)
            .put("ok", ok)
            .put("name", name)
        if (error != null) o.put("error", error)
        try {
            reply(o)
        } catch (e: Exception) {
            // yhteys on jo poikki
        }
        if (!ok) notify("Tiedoston $name vastaanotto epäonnistui: $error")
    }

    private fun readId(data: ByteArray): Long =
        ((data[0].toLong() and 0xFF) shl 24) or
            ((data[1].toLong() and 0xFF) shl 16) or
            ((data[2].toLong() and 0xFF) shl 8) or
            (data[3].toLong() and 0xFF)

    private fun formatSize(bytes: Long): String = when {
        bytes < 1024 -> "$bytes t"
        bytes < 1024L * 1024 -> String.format("%.1f kt", bytes / 1024.0)
        bytes < 1024L * 1024 * 1024 -> String.format("%.1f Mt", bytes / 1048576.0)
        else -> String.format("%.2f Gt", bytes / 1073741824.0)
    }
}

/** Siivoaa tiedostonimen: ei polkuja eikä kiellettyjä merkkejä. */
fun sanitizeFileName(raw: String): String {
    var name = raw.substringAfterLast('/').substringAfterLast('\\')
    name = name.map { c -> if (c < ' ' || c in "<>:\"|?*") '_' else c }.joinToString("").trim().trimEnd('.')
    return if (name.isEmpty() || name == "." || name == "..") "tiedosto" else name
}
