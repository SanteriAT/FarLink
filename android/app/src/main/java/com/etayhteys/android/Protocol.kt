package com.etayhteys.android

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import org.json.JSONArray
import org.json.JSONObject
import java.io.BufferedInputStream
import java.io.BufferedOutputStream
import java.io.DataInputStream
import java.io.DataOutputStream
import java.io.IOException
import java.net.Inet4Address
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.Socket
import java.security.MessageDigest
import java.security.SecureRandom
import java.security.cert.X509Certificate
import javax.net.ssl.SSLContext
import javax.net.ssl.SSLSocket
import javax.net.ssl.X509TrustManager

/*
 * Sama protokolla kuin Python- ja Windows-versioissa:
 *  - kehys: [tyyppi 1 tavu][pituus 4 tavua big-endian][data]
 *  - JSON-viestit (tyyppi 1), JPEG-kuvat (2), tiedostot (4), ääni (5), leikepöytä teksti (6) ja kuva (7)
 *  - TLS 1.3, varmenne tarkistetaan sormenjäljen perusteella (pinning)
 *  - salasanan todiste: HMAC-SHA256("etayhteys-v1|" + nonce + palvelimen varmenteen sormenjälki)
 */

const val PROTOCOL_VERSION = 1
const val DEFAULT_PORT = 47900

private const val MSG_JSON = 1
private const val MSG_FRAME = 2
internal const val MSG_FILE = 4
internal const val MSG_AUDIO = 5
internal const val MSG_CLIP = 6
internal const val MSG_IMAGE = 7
private const val MAX_JSON = 64 * 1024
private const val MAX_FRAME = 64 * 1024 * 1024

class ConnectException(message: String) : Exception(message)

class Connection internal constructor(
    private val socket: SSLSocket,
    private val input: DataInputStream,
    private val output: DataOutputStream,
    val width: Int,
    val height: Int,
    val route: String,
    val fingerprint: String,
    /** Palvelin lähettää äänen (neuvoteltu ready-viestissä). */
    val audioOn: Boolean,
    /** Leikepöydän synkronointi on käytössä (neuvoteltu ready-viestissä). */
    val clipboardOn: Boolean,
    /** Palvelin hyväksyy kirjoitetun tekstin ("text"-viesti, FarLink 2.17.2 ja uudemmat). */
    val textInput: Boolean = false,
) {
    private val writeLock = Any()

    fun sendJson(obj: JSONObject) {
        synchronized(writeLock) { writeJson(output, obj) }
    }

    /** Lähettää binääriviestin. [length] on lähetettävien tavujen määrä [data]:n alusta. */
    fun sendMessage(type: Int, data: ByteArray, length: Int = data.size) {
        synchronized(writeLock) {
            output.writeByte(type)
            output.writeInt(length)
            output.write(data, 0, length)
            output.flush()
        }
    }

    /**
     * Lukee palvelimelta viestejä kunnes yhteys katkeaa. Kutsutaan taustasäikeestä.
     * [onBinary] saa tyypin (MSG_FILE, MSG_AUDIO, MSG_CLIP, MSG_IMAGE) ja datan.
     */
    fun receiveLoop(
        onFrame: (Bitmap) -> Unit,
        onJson: (JSONObject) -> Unit,
        onBinary: (Int, ByteArray) -> Unit,
    ) {
        while (true) {
            val (type, data) = readMessage(input)
            when (type) {
                MSG_FRAME -> BitmapFactory.decodeByteArray(data, 0, data.size)?.let { onFrame(it) }
                MSG_JSON -> onJson(JSONObject(String(data, Charsets.UTF_8)))
                // Tiledata (3) ei ole neuvoteltu, joten sitä ei käsitellä
                else -> onBinary(type, data)
            }
        }
    }

    fun close() {
        try {
            socket.close()
        } catch (e: IOException) {
            // yhteys on jo katkaistu
        }
    }
}

/**
 * Avaa yhteyden palvelimeen. Tarkistaa IP-säännöt ennen TLS-yhteyttä, varmistaa sormenjäljen
 * ja suorittaa salasanaan perustuvan tunnistautumisen.
 *
 * [knownFingerprint] on aiemmin hyväksytty sormenjälki (tai null, jos palvelin on uusi).
 * [confirmNew] kysyy käyttäjältä uuden palvelimen hyväksymistä.
 * [user] on valinnainen käyttäjätunnus; tyhjä = oletuskäyttäjä.
 */
suspend fun openConnection(
    rules: List<Rule>,
    host: String,
    port: Int,
    password: String,
    width: Int,
    height: Int,
    hz: Int,
    fps: Int,
    quality: Int,
    physical: Boolean,
    user: String = "",
    audio: Boolean = false,
    clipboard: Boolean = false,
    knownFingerprint: String?,
    confirmNew: suspend (String) -> Boolean,
): Connection = withContext(Dispatchers.IO) {
    if (rules.isEmpty()) {
        throw ConnectException("Asiakkaalla ei ole IP-sääntöjä – kaikki yhteydet estetään.")
    }
    val target = InetAddress.getAllByName(host).firstOrNull { it is Inet4Address }
        ?: throw ConnectException("Osoitetta $host ei löytynyt (IPv4)")
    val dstIp = target.hostAddress

    val raw = Socket()
    try {
        raw.connect(InetSocketAddress(target, port), 10_000)
        val srcIp = (raw.localAddress as? Inet4Address)?.hostAddress
            ?: throw ConnectException("Paikallinen osoite ei ole IPv4")
        if (!isAllowed(rules, srcIp, dstIp)) {
            throw ConnectException("Yhteys $srcIp → $dstIp ei ole sallittu asiakkaan IP-säännöillä.")
        }

        val tls = SSLContext.getInstance("TLS")
        tls.init(null, arrayOf<X509TrustManager>(TrustAllManager), SecureRandom())
        val ssl = tls.socketFactory.createSocket(raw, dstIp, port, true) as SSLSocket
        ssl.enabledProtocols = arrayOf("TLSv1.3")
        ssl.tcpNoDelay = true
        ssl.soTimeout = 10_000
        ssl.startHandshake()

        val fp = sha256Hex(ssl.session.peerCertificates[0].encoded)
        val hostKey = "$dstIp:$port"
        if (knownFingerprint != null && knownFingerprint != fp) {
            throw ConnectException(
                "VAROITUS: palvelimen varmenne on muuttunut!\n" +
                    "Tallennettu: ${prettyFingerprint(knownFingerprint)}\n" +
                    "Nyt: ${prettyFingerprint(fp)}\n" +
                    "Jos muutos on odotettu, poista $hostKey muistetuista palvelimista."
            )
        }
        if (knownFingerprint == null && !confirmNew(fp)) {
            throw ConnectException("Varmennetta ei hyväksytty.")
        }

        val input = DataInputStream(BufferedInputStream(ssl.inputStream))
        val output = DataOutputStream(BufferedOutputStream(ssl.outputStream))

        // Ominaisuudet: tiedostot ja kuvaleikepöytä tuetaan aina; ääni ja leikepöytä vain jos käyttäjä on ne valinnut.
        // Kuvavirtaa (tiles/ack) ei neuvotella, joten palvelin lähettää JPEG-kokokuvat.
        val features = JSONArray().put("files").put("clipimg")
        if (audio) features.put("audio")
        if (clipboard) features.put("clipboard")
        val hello = JSONObject()
            .put("type", "hello")
            .put("version", PROTOCOL_VERSION)
            .put("features", features)
        if (user.isNotEmpty()) hello.put("user", user)
        writeJson(output, hello)
        val challenge = readJson(input)
        if (challenge.optString("type") == "error") {
            throw ConnectException(challenge.optString("message", "Palvelin hylkäsi yhteyden"))
        }
        val key = pbkdf2Sha256(
            password.toByteArray(Charsets.UTF_8),
            hexToBytes(challenge.getString("salt")),
            challenge.getInt("iterations"),
        )
        val nonce = hexToBytes(challenge.getString("nonce"))
        val proof = hmacSha256(key, "etayhteys-v1|".toByteArray(Charsets.UTF_8) + nonce + hexToBytes(fp)).toHex()

        writeJson(
            output,
            JSONObject()
                .put("type", "auth")
                .put("proof", proof)
                .put("width", width)
                .put("height", height)
                .put("hz", hz)
                .put("fps", fps)
                .put("quality", quality)
                .put("physical", physical)
                .put("audio", audio)
                .put("clipboard", clipboard),
        )
        ssl.soTimeout = 30_000 // virtuaalinäytön luonti voi kestää hetken
        val ready = readJson(input)
        if (ready.optString("type") != "ready") {
            throw ConnectException(ready.optString("message", "Palvelin hylkäsi yhteyden"))
        }
        ssl.soTimeout = 0

        Connection(
            socket = ssl,
            input = input,
            output = output,
            width = ready.getInt("width"),
            height = ready.getInt("height"),
            route = "$srcIp → $dstIp",
            fingerprint = fp,
            audioOn = ready.optBoolean("audio", false),
            clipboardOn = ready.optBoolean("clipboard", false),
            textInput = ready.optBoolean("text", false),
        )
    } catch (e: Exception) {
        raw.close()
        throw e
    }
}

fun prettyFingerprint(fp: String): String = fp.chunked(2).joinToString(":").uppercase()

private object TrustAllManager : X509TrustManager {
    // Varmenne tarkistetaan sormenjäljen perusteella openConnection-funktiossa.
    override fun checkClientTrusted(chain: Array<X509Certificate>?, authType: String?) {}
    override fun checkServerTrusted(chain: Array<X509Certificate>?, authType: String?) {}
    override fun getAcceptedIssuers(): Array<X509Certificate> = emptyArray()
}

private fun writeJson(out: DataOutputStream, obj: JSONObject) {
    val payload = obj.toString().toByteArray(Charsets.UTF_8)
    out.writeByte(MSG_JSON)
    out.writeInt(payload.size)
    out.write(payload)
    out.flush()
}

private fun readMessage(input: DataInputStream): Pair<Int, ByteArray> {
    val type = input.readUnsignedByte()
    val length = input.readInt()
    val limit = if (type == MSG_JSON) MAX_JSON else MAX_FRAME
    val known = type in MSG_JSON..MSG_IMAGE
    if (!known || length < 0 || length > limit) {
        throw IOException("Virheellinen viesti (tyyppi $type, pituus $length)")
    }
    val data = ByteArray(length)
    input.readFully(data)
    return type to data
}

private fun readJson(input: DataInputStream): JSONObject {
    val (type, data) = readMessage(input)
    if (type != MSG_JSON) throw IOException("Odotettiin JSON-viestiä")
    return JSONObject(String(data, Charsets.UTF_8))
}

// --- salaus ---

private fun sha256Hex(data: ByteArray): String =
    MessageDigest.getInstance("SHA-256").digest(data).toHex()

/** HMAC-SHA256 toteutettuna itse, koska javax.crypto ei hyväksy tyhjää avainta. */
private fun hmacSha256(key: ByteArray, data: ByteArray): ByteArray {
    val md = MessageDigest.getInstance("SHA-256")
    val k = if (key.size > 64) md.digest(key) else key
    val block = k.copyOf(64)
    val ipad = ByteArray(64) { (block[it].toInt() xor 0x36).toByte() }
    val opad = ByteArray(64) { (block[it].toInt() xor 0x5c).toByte() }
    md.update(ipad)
    md.update(data)
    val inner = md.digest()
    md.update(opad)
    md.update(inner)
    return md.digest()
}

/** PBKDF2-HMAC-SHA256, 32 tavun avain (yksi lohko). */
private fun pbkdf2Sha256(password: ByteArray, salt: ByteArray, iterations: Int): ByteArray {
    var u = hmacSha256(password, salt + byteArrayOf(0, 0, 0, 1))
    val result = u.copyOf()
    repeat(iterations - 1) {
        u = hmacSha256(password, u)
        for (i in result.indices) {
            result[i] = (result[i].toInt() xor u[i].toInt()).toByte()
        }
    }
    return result
}

internal fun ByteArray.toHex(): String = joinToString("") { "%02x".format(it) }

private fun hexToBytes(hex: String): ByteArray =
    ByteArray(hex.length / 2) { hex.substring(it * 2, it * 2 + 2).toInt(16).toByte() }
