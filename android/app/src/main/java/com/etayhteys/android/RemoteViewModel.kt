package com.etayhteys.android

import android.app.Application
import android.content.ClipData
import android.content.ClipboardManager
import android.content.ComponentName
import android.content.Context
import android.content.pm.PackageManager
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.net.Uri
import android.os.Handler
import android.os.Looper
import android.provider.OpenableColumns
import android.view.WindowManager
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.core.content.FileProvider
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import org.json.JSONArray
import org.json.JSONObject
import java.io.ByteArrayOutputStream
import java.io.File
import java.io.IOException
import java.security.MessageDigest
import java.util.concurrent.ExecutorService
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicLong
import kotlin.math.roundToInt

/** Käyttäjältä kysyttävä uuden palvelimen varmenteen hyväksyntä. */
class TrustRequest(
    val hostKey: String,
    val fingerprint: String,
    val answer: CompletableDeferred<Boolean>,
)

/** Tallennettava yhteysprofiili. Salasanaa ei tallenneta. */
data class ConnectionProfile(
    val name: String,
    val host: String,
    val port: String,
    val width: String,
    val height: String,
    val hz: String,
    val fps: Int,
    val quality: Int,
    val physical: Boolean,
    val user: String,
)

const val FPS_MIN = 10
const val QUALITY_MIN = 30
const val QUALITY_MAX = 100

private const val MAX_RECONNECT = 8
private val RECONNECT_DELAYS_S = listOf(2L, 4L, 8L, 15L)
private const val MAX_CLIP_BYTES = 8 * 1024 * 1024

/** Yhteyden parametrit uudelleenyhteyttä varten. Salasana pidetään vain muistissa. */
internal class ConnectParams(
    val rules: List<Rule>,
    val host: String,
    val port: Int,
    val password: String,
    val width: Int,
    val height: Int,
    val hz: Int,
    val fps: Int,
    val quality: Int,
    val physical: Boolean,
    val user: String,
    val audio: Boolean,
    val clipboard: Boolean,
) {
    val hostKey: String get() = "$host:$port"
}

private fun clientRefreshHz(app: Application): Int = try {
    @Suppress("DEPRECATION")
    (app.getSystemService(Context.WINDOW_SERVICE) as WindowManager).defaultDisplay.refreshRate.roundToInt()
} catch (e: Exception) {
    60
}

private fun sha256Hex(data: ByteArray): String =
    MessageDigest.getInstance("SHA-256").digest(data).toHex()

class RemoteViewModel(app: Application) : AndroidViewModel(app) {
    private val prefs = app.getSharedPreferences("etayhteys", Application.MODE_PRIVATE)
    private val main = Handler(Looper.getMainLooper())
    private val sender: ExecutorService = Executors.newSingleThreadExecutor()
    private var lastMoveMs = 0L

    /** Tämän laitteen näytön virkistystaajuus; kuvanopeuden enimmäisarvo. */
    val clientHz: Int = clientRefreshHz(app).coerceAtLeast(30)

    // Yhteysasetukset. Salasanaa ei tallenneta.
    var host by mutableStateOf(prefs.getString("host", "") ?: "")
    var port by mutableStateOf(prefs.getString("port", DEFAULT_PORT.toString()) ?: "")
    var password by mutableStateOf("")
    var user by mutableStateOf(prefs.getString("user", "") ?: "")
    var width by mutableStateOf(prefs.getString("width", "1920") ?: "")
    var height by mutableStateOf(prefs.getString("height", "1080") ?: "")
    var hz by mutableStateOf(prefs.getString("hz", "60") ?: "60")
    var fps by mutableStateOf(prefs.getInt("fps2", 30).coerceIn(FPS_MIN, clientHz))
    var quality by mutableStateOf(prefs.getInt("quality", 70).coerceIn(QUALITY_MIN, QUALITY_MAX))
    /** true = kohdekoneen oma näyttö, false = virtuaalinäyttö. */
    var physical by mutableStateOf(prefs.getBoolean("physical", false))
    /** Ääni kohdekoneelta toistetaan tällä laitteella. */
    var audioEnabled by mutableStateOf(prefs.getBoolean("audio", true))
    /** Leikepöytä synkronoidaan kohdekoneen kanssa. */
    var clipEnabled by mutableStateOf(prefs.getBoolean("clip", true))

    // Wake-on-LAN: MAC-osoite näytetään kohdeosoitteen mukaan
    var wakeMac by mutableStateOf(macFor(host))

    // Profiilit
    var profiles by mutableStateOf(loadProfiles())
    var profileName by mutableStateOf("")

    var themeId by mutableStateOf(prefs.getString("theme", "aurora") ?: "aurora")

    /** Etänäkymän valikkopainikkeen paikka (0..1 näkymän leveydestä ja korkeudesta); käyttäjä voi vetää sitä. */
    var menuX by mutableStateOf(prefs.getFloat("menuX", 1f))
    var menuY by mutableStateOf(prefs.getFloat("menuY", 0.35f))

    fun saveMenuPosition() {
        prefs.edit().putFloat("menuX", menuX).putFloat("menuY", menuY).apply()
    }

    init {
        applyLauncherIcon(themeId)
    }

    fun setTheme(id: String) {
        themeId = id
        prefs.edit().putString("theme", id).apply()
        applyLauncherIcon(id)
    }

    /**
     * Vaihtaa sovelluskuvakkeen teeman mukaan. Jokaisella teemalla on oma activity-alias
     * (LauncherAurora, LauncherSunset, …) manifestissa; vain yksi on kerrallaan käytössä.
     */
    private fun applyLauncherIcon(id: String) {
        val app = getApplication<Application>()
        val pm = app.packageManager
        val wanted = launcherAliasFor(id)
        val wantedName = ComponentName(app.packageName, "${app.packageName}.$wanted")
        if (pm.getComponentEnabledSetting(wantedName) != PackageManager.COMPONENT_ENABLED_STATE_ENABLED) {
            pm.setComponentEnabledSetting(
                wantedName,
                PackageManager.COMPONENT_ENABLED_STATE_ENABLED,
                PackageManager.DONT_KILL_APP,
            )
        }
        for (t in colorThemes) {
            val alias = launcherAliasFor(t.id)
            if (alias == wanted) continue
            val cn = ComponentName(app.packageName, "${app.packageName}.$alias")
            if (pm.getComponentEnabledSetting(cn) == PackageManager.COMPONENT_ENABLED_STATE_ENABLED) {
                pm.setComponentEnabledSetting(
                    cn,
                    PackageManager.COMPONENT_ENABLED_STATE_DISABLED,
                    PackageManager.DONT_KILL_APP,
                )
            }
        }
    }

    // IP-säännöt: pari (lähde, kohde), molemmat IP tai CIDR
    var rules by mutableStateOf(loadRules())
    var newFrom by mutableStateOf("")
    var newTo by mutableStateOf("")

    var status by mutableStateOf("Valmis.")
    var connecting by mutableStateOf(false)
    /** true, kun yhteys katkesi ja yritetään palauttaa; etänäkymä pysyy auki. */
    var reconnecting by mutableStateOf(false)
    var trustRequest by mutableStateOf<TrustRequest?>(null)

    // Yhteys ja kuva. Kun connection != null, näytetään etänäkymä.
    var connection by mutableStateOf<Connection?>(null)
    var frame by mutableStateOf<Bitmap?>(null)
    var remoteWidth by mutableStateOf(0)
    var remoteHeight by mutableStateOf(0)

    private var lastParams: ConnectParams? = null
    private var reconnectJob: Job? = null
    @Volatile private var audioPlayer: PcmPlayer? = null

    // Tiedostot: vastaanotto kuuluu vastaanottosäikeelle, lähetysten id:t kasvavat
    private val fileReceiver = FileReceiver(app.contentResolver) { msg -> say(msg) }
    private val fileIds = AtomicLong(1)

    // Leikepöytä: muistetaan viimeksi asetettu sisältö, ettei sama lähde takaisin
    private val clipManager = app.getSystemService(ClipboardManager::class.java)
    private val clipListener = ClipboardManager.OnPrimaryClipChangedListener { onLocalClipChanged() }
    private var lastClipText: String? = null
    private var lastRemoteImageHash: String? = null
    private var lastLocalImageHash: String? = null

    init {
        clipManager?.addPrimaryClipChangedListener(clipListener)
    }

    fun connect() {
        if (connecting) return
        reconnectJob?.cancel()
        reconnectJob = null
        reconnecting = false
        val portNum = port.trim().toIntOrNull()
        val physNow = physical
        // Oman näytön tilassa resoluutio ei päde, joten kenttiä ei tarvita
        val w = width.trim().toIntOrNull() ?: if (physNow) 0 else null
        val h = height.trim().toIntOrNull() ?: if (physNow) 0 else null
        val hzNum = hz.trim().toIntOrNull()
        val hostText = host.trim()
        if (hostText.isEmpty() || portNum == null || w == null || h == null || hzNum == null) {
            status = "Tarkista kentät: osoite, portti, resoluutio ja virkistystaajuus."
            return
        }
        val parsedRules = try {
            expandRules(rules)
        } catch (e: IllegalArgumentException) {
            status = e.message ?: "Virheellinen IP-sääntö"
            return
        }
        if (parsedRules.isEmpty()) {
            status = "Lisää ensin IP-sääntö. Ilman sääntöjä yhteys estetään."
            return
        }

        saveSettings()
        if (parseMac(wakeMac) != null) saveWakeMac(hostText, wakeMac.trim())

        val params = ConnectParams(
            rules = parsedRules,
            host = hostText,
            port = portNum,
            password = password,
            width = w,
            height = h,
            hz = hzNum,
            fps = fps,
            quality = quality,
            physical = physNow,
            user = user.trim(),
            audio = audioEnabled,
            clipboard = clipEnabled,
        )
        lastParams = params
        status = if (physNow) {
            "Yhdistetään $hostText:$portNum – kohdekoneen oma näyttö…"
        } else {
            "Yhdistetään $hostText:$portNum – luodaan virtuaalinäyttö ${w}x${h}…"
        }
        connectWith(params, 0)
    }

    /** Yrittää yhteyttä. [attempt] on 0 ensimmäisellä yrityksellä, muuten uudelleenyhteyden numero. */
    private fun connectWith(p: ConnectParams, attempt: Int) {
        connecting = true
        reconnectJob = viewModelScope.launch {
            try {
                AppLog.d("Yhdistetään ${p.host}:${p.port} (virtuaali=${!p.physical}, ${p.width}x${p.height}@${p.hz} Hz, ${p.fps} fps, laatu ${p.quality}, ääni=${p.audio}, leikepöytä=${p.clipboard}, yritys $attempt)")
                val conn = openConnection(
                    rules = p.rules,
                    host = p.host,
                    port = p.port,
                    password = p.password,
                    width = p.width,
                    height = p.height,
                    hz = p.hz,
                    fps = p.fps,
                    quality = p.quality,
                    physical = p.physical,
                    user = p.user,
                    audio = p.audio,
                    clipboard = p.clipboard,
                    knownFingerprint = knownFingerprint(p.hostKey),
                ) { fp -> askTrust(p.hostKey, fp) }
                remoteWidth = conn.width
                remoteHeight = conn.height
                frame = null
                reconnecting = false
                audioPlayer?.release()
                audioPlayer = if (conn.audioOn) runCatching { PcmPlayer() }.getOrNull() else null
                connection = conn
                AppLog.d("Yhdistetty ${conn.route}, ${conn.width}x${conn.height}, ääni=${conn.audioOn}, leikepöytä=${conn.clipboardOn}")
                status = "Yhdistetty (${conn.route})."
                startReceiving(conn)
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                AppLog.d("Yhteysyritys epäonnistui: ${e.message}")
                // Palvelimen hylkäys tai sormenjälkivirhe ei parane uudelleenyrityksillä
                if (attempt > 0 && e !is ConnectException) {
                    reconnect(p, attempt + 1)
                } else {
                    reconnecting = false
                    status = "Yhteys epäonnistui: ${e.message}"
                }
            } finally {
                connecting = false
            }
        }
    }

    /** Odottaa viiveen ja yrittää yhdistää uudelleen samoilla asetuksilla. */
    private fun reconnect(p: ConnectParams, attempt: Int) {
        if (attempt > MAX_RECONNECT) {
            reconnecting = false
            frame = null
            status = "Yhteyttä ei saatu palautettua."
            return
        }
        reconnecting = true
        frame = null
        val delaySec = RECONNECT_DELAYS_S.getOrElse(attempt - 1) { 15L }
        status = "Yhteys katkesi. Yhdistetään uudelleen ($attempt/$MAX_RECONNECT) $delaySec s kuluttua…"
        AppLog.d("Uudelleenyhteys $attempt/$MAX_RECONNECT $delaySec s kuluttua")
        reconnectJob = viewModelScope.launch {
            delay(delaySec * 1000L)
            connectWith(p, attempt)
        }
    }

    fun answerTrust(accepted: Boolean) {
        trustRequest?.answer?.complete(accepted)
    }

    /** Kutsutaan taustasäikeestä; odottaa käyttäjän vastausta dialogissa. */
    private suspend fun askTrust(hostKey: String, fingerprint: String): Boolean {
        val answer = CompletableDeferred<Boolean>()
        withContext(Dispatchers.Main) {
            trustRequest = TrustRequest(hostKey, fingerprint, answer)
        }
        val accepted = answer.await()
        withContext(Dispatchers.Main) {
            trustRequest = null
        }
        if (accepted) saveKnownFingerprint(hostKey, fingerprint)
        return accepted
    }

    private fun startReceiving(conn: Connection) {
        viewModelScope.launch(Dispatchers.IO) {
            val reason = try {
                conn.receiveLoop(
                    onFrame = { bmp ->
                        main.post {
                            if (connection === conn) {
                                frame = bmp
                            }
                        }
                    },
                    onJson = { msg ->
                        if (msg.optString("type").startsWith("file_")) {
                            // tiedostot käsitellään tässä säikeessä, koska datan kanssa on pidettävä järjestys
                            fileReceiver.handleJson(msg) { conn.sendJson(it) }
                        } else {
                            main.post {
                                if (connection === conn) {
                                    handleMessage(msg)
                                }
                            }
                        }
                    },
                    onBinary = { type, data -> handleBinary(conn, type, data) },
                )
                "Palvelin sulki yhteyden"
            } catch (e: Exception) {
                e.message ?: "tuntematon virhe"
            }
            main.post { connectionLost(conn, reason) }
        }
    }

    /** Binääriviestit (vastaanottosäie): tiedostodata, ääni, leikepöydän teksti ja kuva. */
    private fun handleBinary(conn: Connection, type: Int, data: ByteArray) {
        when (type) {
            MSG_FILE -> fileReceiver.handleChunk(data) { conn.sendJson(it) }
            MSG_AUDIO -> audioPlayer?.play(data)
            MSG_CLIP -> {
                if (!clipEnabled) return
                val text = String(data, Charsets.UTF_8)
                main.post { if (connection === conn) applyRemoteText(text) }
            }
            MSG_IMAGE -> {
                if (!clipEnabled) return
                main.post { if (connection === conn) applyRemoteImage(data) }
            }
        }
    }

    /** Katkesi yhteys itsestään (ei käyttäjän katkaisema): yritetään palauttaa. */
    private fun connectionLost(conn: Connection, reason: String) {
        if (connection !== conn) return
        AppLog.d("Yhteys katkesi: $reason")
        endSession("Yhteys katkesi: $reason")
        lastParams?.let { reconnect(it, 1) }
    }

    private fun handleMessage(msg: JSONObject) {
        when (msg.optString("type")) {
            "resize" -> {
                remoteWidth = msg.optInt("width", remoteWidth)
                remoteHeight = msg.optInt("height", remoteHeight)
            }
            "error" -> {
                status = msg.optString("message", "Virhe palvelimella")
            }
        }
    }

    fun endSession(reason: String? = null) {
        AppLog.d("Istunto päättyy: ${reason ?: "käyttäjän toimesta"}")
        reconnectJob?.cancel()
        reconnectJob = null
        reconnecting = false
        audioPlayer?.release()
        audioPlayer = null
        val conn = connection
        if (conn == null) {
            status = reason ?: "Yhteys suljettu."
            return
        }
        connection = null
        frame = null
        status = reason ?: "Yhteys suljettu."
        fileReceiver.close()
        sender.execute {
            try {
                conn.sendJson(JSONObject().put("type", "bye"))
            } catch (e: Exception) {
                // palvelin on voinut jo katkaista yhteyden
            }
            conn.close()
        }
    }

    // --- tiedostot: lähetys kohdekoneelle ---

    /** Lähettää valitun tiedoston kohdekoneelle taustasäikeessä. */
    fun sendFile(uri: Uri) {
        val conn = connection
        if (conn == null) {
            status = "Ei yhteyttä: tiedostoa ei voi lähettää."
            return
        }
        val app = getApplication<Application>()
        viewModelScope.launch(Dispatchers.IO) {
            try {
                var name = "tiedosto"
                var size = -1L
                app.contentResolver.query(uri, arrayOf(OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE), null, null, null)
                    ?.use { c ->
                        if (c.moveToFirst()) {
                            name = c.getString(0) ?: name
                            if (!c.isNull(1)) size = c.getLong(1)
                        }
                    }
                if (size < 0) throw IOException("tiedoston kokoa ei tiedetä")
                if (size > MAX_FILE_SIZE) throw IOException("tiedosto on liian suuri (enintään 20 Gt)")
                val id = fileIds.getAndIncrement()
                say("Lähetetään $name…")
                conn.sendJson(
                    JSONObject().put("type", "file_start").put("id", id).put("name", name).put("size", size),
                )
                val digest = MessageDigest.getInstance("SHA-256")
                val chunk = 256 * 1024
                val buf = ByteArray(4 + chunk)
                buf[0] = (id ushr 24).toByte()
                buf[1] = (id ushr 16).toByte()
                buf[2] = (id ushr 8).toByte()
                buf[3] = id.toByte()
                val input = app.contentResolver.openInputStream(uri)
                    ?: throw IOException("tiedostoa ei voi avata")
                input.use { stream ->
                    while (true) {
                        val n = stream.read(buf, 4, chunk)
                        if (n <= 0) break
                        digest.update(buf, 4, n)
                        conn.sendMessage(MSG_FILE, buf, 4 + n)
                    }
                }
                conn.sendJson(
                    JSONObject().put("type", "file_end").put("id", id).put("sha256", digest.digest().toHex()),
                )
                say("Tiedosto $name lähetetty, odotetaan vastausta…")
            } catch (e: Exception) {
                say("Tiedoston lähetys epäonnistui: ${e.message}")
            }
        }
    }

    // --- leikepöytä ---

    /** Paikallinen leikepöydän muutos: teksti tai kuva lähetetään kohdekoneelle. Kutsutaan pääsäikeestä. */
    private fun onLocalClipChanged() {
        val conn = connection ?: return
        if (!clipEnabled || !conn.clipboardOn) return
        val clip = clipManager?.primaryClip ?: return
        if (clip.itemCount == 0) return
        val item = clip.getItemAt(0)
        val uri = item.uri
        if (uri != null && clip.description.hasMimeType("image/*")) {
            viewModelScope.launch(Dispatchers.IO) {
                val png = readPng(uri) ?: return@launch
                val key = sha256Hex(png)
                if (key == lastRemoteImageHash || key == lastLocalImageHash) return@launch
                lastLocalImageHash = key
                try {
                    conn.sendMessage(MSG_IMAGE, png)
                    AppLog.d("leikepöydän kuva lähetetty (${png.size} t)")
                } catch (e: Exception) {
                    AppLog.d("kuvan lähetys epäonnistui: ${e.message}")
                }
            }
            return
        }
        val text = item.coerceToText(getApplication())?.toString() ?: return
        if (text.isEmpty() || text == lastClipText) return
        val bytes = text.toByteArray(Charsets.UTF_8)
        if (bytes.size > MAX_CLIP_BYTES) return
        lastClipText = text
        viewModelScope.launch(Dispatchers.IO) {
            try {
                conn.sendMessage(MSG_CLIP, bytes)
                AppLog.d("leikepöydän teksti lähetetty (${bytes.size} t)")
            } catch (e: Exception) {
                AppLog.d("leikepöydän lähetys epäonnistui: ${e.message}")
            }
        }
    }

    /** Lukee kuvan PNG-muodossa; PNG käytetään sellaisenaan, muut muunnetaan. */
    private fun readPng(uri: Uri): ByteArray? {
        val resolver = getApplication<Application>().contentResolver
        val raw = resolver.openInputStream(uri)?.use { it.readBytes() } ?: return null
        if (raw.size > MAX_CLIP_BYTES) return null
        val isPng = raw.size >= 8 && raw[0] == 0x89.toByte() && raw[1] == 0x50.toByte() &&
            raw[2] == 0x4E.toByte() && raw[3] == 0x47.toByte()
        if (isPng) return raw
        val bmp = BitmapFactory.decodeByteArray(raw, 0, raw.size) ?: return null
        return ByteArrayOutputStream().use { bos ->
            bmp.compress(Bitmap.CompressFormat.PNG, 100, bos)
            bos.toByteArray()
        }
    }

    private fun applyRemoteText(text: String) {
        lastClipText = text
        clipManager?.setPrimaryClip(ClipData.newPlainText("FarLink", text))
    }

    /** Kirjoittaa PNG:n välimuistiin ja asettaa sen leikepöydälle FileProviderin kautta. */
    private fun applyRemoteImage(png: ByteArray) {
        val app = getApplication<Application>()
        viewModelScope.launch(Dispatchers.IO) {
            val key = sha256Hex(png)
            val dir = File(app.cacheDir, "clip").apply { mkdirs() }
            val file = File(dir, "clip.png")
            file.writeBytes(png)
            val uri = FileProvider.getUriForFile(app, "${app.packageName}.fileprovider", file)
            withContext(Dispatchers.Main) {
                lastRemoteImageHash = key
                clipManager?.setPrimaryClip(ClipData.newUri(app.contentResolver, "FarLink", uri))
            }
        }
    }

    /** Viesti pääsäikeelle tilariville (vastaanottosäikeeltä tai taustalta). */
    private fun say(msg: String) {
        AppLog.d(msg)
        main.post { status = msg }
    }

    /** Vie diagnostiikkalokin valittuun tiedostoon. */
    fun exportLog(uri: Uri) {
        val app = getApplication<Application>()
        viewModelScope.launch(Dispatchers.IO) {
            try {
                val text = AppLog.dump()
                app.contentResolver.openOutputStream(uri)?.use { it.write(text.toByteArray(Charsets.UTF_8)) }
                    ?: throw IOException("tiedostoa ei voi avata")
                say("Loki viety.")
            } catch (e: Exception) {
                say("Lokin vienti epäonnistui: ${e.message}")
            }
        }
    }

    fun clearLog() {
        AppLog.clear()
        status = "Loki tyhjennetty."
    }

    // --- Wake-on-LAN ---

    fun wake() {
        val text = wakeMac.trim()
        val mac = parseMac(text)
        if (mac == null) {
            status = "Virheellinen MAC-osoite (esim. AA:BB:CC:DD:EE:FF)."
            return
        }
        val hostText = host.trim()
        if (hostText.isNotEmpty()) saveWakeMac(hostText, text)
        status = "Lähetetään Wake-on-LAN -paketti…"
        viewModelScope.launch {
            try {
                withContext(Dispatchers.IO) { sendMagicPacket(mac) }
                status = "Herätyspaketti lähetetty. Odota hetki ja yhdistä."
            } catch (e: Exception) {
                status = "Herätys epäonnistui: ${e.message}"
            }
        }
    }

    fun macFor(hostText: String): String = try {
        val o = JSONObject(prefs.getString("wakemacs", "{}") ?: "{}")
        if (o.has(hostText)) o.getString(hostText) else ""
    } catch (e: Exception) {
        ""
    }

    private fun saveWakeMac(hostText: String, mac: String) {
        val o = JSONObject(prefs.getString("wakemacs", "{}") ?: "{}")
        o.put(hostText, mac)
        prefs.edit().putString("wakemacs", o.toString()).apply()
    }

    // --- profiilit ---

    fun saveProfile() {
        val name = profileName.trim()
        if (name.isEmpty()) {
            status = "Anna profiilille nimi."
            return
        }
        val p = ConnectionProfile(
            name = name,
            host = host.trim(),
            port = port.trim(),
            width = width.trim(),
            height = height.trim(),
            hz = hz.trim(),
            fps = fps,
            quality = quality,
            physical = physical,
            user = user.trim(),
        )
        profiles = profiles.filterNot { it.name == name } + p
        saveProfiles()
        profileName = ""
        status = "Profiili \"$name\" tallennettu."
    }

    fun loadProfile(p: ConnectionProfile) {
        host = p.host
        port = p.port
        width = p.width
        height = p.height
        hz = p.hz
        fps = p.fps.coerceIn(FPS_MIN, clientHz)
        quality = p.quality.coerceIn(QUALITY_MIN, QUALITY_MAX)
        physical = p.physical
        user = p.user
        wakeMac = macFor(p.host)
        status = "Profiili \"${p.name}\" ladattu. Salasana syötetään uudelleen."
    }

    fun deleteProfile(name: String) {
        profiles = profiles.filterNot { it.name == name }
        saveProfiles()
    }

    private fun loadProfiles(): List<ConnectionProfile> = try {
        val arr = JSONArray(prefs.getString("profiles", "[]") ?: "[]")
        List(arr.length()) { i ->
            val o = arr.getJSONObject(i)
            ConnectionProfile(
                name = o.getString("name"),
                host = o.optString("host"),
                port = o.optString("port", DEFAULT_PORT.toString()),
                width = o.optString("width", "1920"),
                height = o.optString("height", "1080"),
                hz = o.optString("hz", "60"),
                fps = o.optInt("fps", 30),
                quality = o.optInt("quality", 70),
                physical = o.optBoolean("physical", false),
                user = o.optString("user"),
            )
        }
    } catch (e: Exception) {
        emptyList()
    }

    private fun saveProfiles() {
        val arr = JSONArray()
        for (p in profiles) {
            arr.put(
                JSONObject()
                    .put("name", p.name)
                    .put("host", p.host)
                    .put("port", p.port)
                    .put("width", p.width)
                    .put("height", p.height)
                    .put("hz", p.hz)
                    .put("fps", p.fps)
                    .put("quality", p.quality)
                    .put("physical", p.physical)
                    .put("user", p.user),
            )
        }
        prefs.edit().putString("profiles", arr.toString()).apply()
    }

    // --- syöte: normalisoidut koordinaatit 0..1 virtuaalinäytöllä ---

    /** Rullaus: delta on WHEEL_DELTA-yksikköinä (120 = yksi askel), horizontal = vaakasuunta. */
    fun scroll(delta: Int, horizontal: Boolean) {
        send(JSONObject().put("type", "wheel").put("delta", delta).put("horizontal", horizontal))
    }

    fun moveTo(nx: Double, ny: Double) {
        if (connection == null) AppLog.d("liike ohitettu: ei yhteyttä")
        val now = System.currentTimeMillis()
        if (now - lastMoveMs < 8) return // rajoita liikkeitä noin 120/s
        lastMoveMs = now
        send(JSONObject().put("type", "move").put("x", nx).put("y", ny))
    }

    fun click(nx: Double, ny: Double, button: String) {
        val state = if (connection == null) "OHITETTU: ei yhteyttä" else "lähetetään"
        AppLog.d("kosketus $button (${"%.3f".format(nx)}, ${"%.3f".format(ny)}) $state")
        send(JSONObject().put("type", "move").put("x", nx).put("y", ny))
        for (down in listOf(true, false)) {
            send(
                JSONObject()
                    .put("type", "button")
                    .put("button", button)
                    .put("down", down)
                    .put("x", nx)
                    .put("y", ny)
            )
        }
    }

    // --- näppäimistö ---

    /** Painaa ja vapauttaa näppäimen (Windowsin virtuaalinäppäinkoodi). */
    fun pressKey(vk: Int) {
        sendKey(vk, true)
        sendKey(vk, false)
    }

    /** Näppäinyhdistelmä: painetaan järjestyksessä ja vapautetaan käänteisessä järjestyksessä. */
    fun pressCombo(vararg vks: Int) {
        vks.forEach { sendKey(it, true) }
        vks.reversed().forEach { sendKey(it, false) }
    }

    /** Ctrl+Alt+Del: kohdekone avaa kirjautumisruudun tai suojausvalikon, kun se ajaa FarLink-palvelua. */
    fun ctrlAltDel() = pressCombo(VK_CONTROL, VK_MENU, VK_DELETE)

    fun backspace(count: Int) = repeat(count) { pressKey(VK_BACK) }

    /**
     * Kirjoittaa tekstin etäkoneelle. Uudempi palvelin ottaa tekstin sellaisenaan (myös ä, ö ja erikoismerkit);
     * vanhemmalle lähetetään kirjaimet, numerot ja välilyönti näppäiminä.
     */
    fun typeText(text: String) {
        if (text.isEmpty()) return
        if (connection?.textInput == true) {
            send(JSONObject().put("type", "text").put("text", text))
            return
        }
        for (c in text) {
            when (c) {
                '\n' -> pressKey(VK_RETURN)
                '\t' -> pressKey(VK_TAB)
                ' ' -> pressKey(VK_SPACE)
                in 'a'..'z' -> pressKey(c.uppercaseChar().code)
                in 'A'..'Z' -> pressCombo(VK_SHIFT, c.code)
                in '0'..'9' -> pressKey(c.code)
                // suomalainen/ruotsalainen näppäimistö: Ä = OEM_7, Ö = OEM_3, Å = OEM_6
                'ä' -> pressKey(VK_OEM_7)
                'Ä' -> pressCombo(VK_SHIFT, VK_OEM_7)
                'ö' -> pressKey(VK_OEM_3)
                'Ö' -> pressCombo(VK_SHIFT, VK_OEM_3)
                'å' -> pressKey(VK_OEM_6)
                'Å' -> pressCombo(VK_SHIFT, VK_OEM_6)
                else -> {
                    AppLog.d("merkkiä '$c' ei voi lähettää vanhemmalle palvelimelle")
                    if (!oldServerNoted) {
                        oldServerNoted = true
                        say("Kohdekoneen FarLink on vanhempi kuin 2.17.2: kaikki merkit eivät mene perille. Päivitä kohdekone.")
                    }
                }
            }
        }
    }

    private var oldServerNoted = false

    private fun sendKey(vk: Int, down: Boolean) {
        send(JSONObject().put("type", "key").put("vk", vk).put("down", down))
    }

    private fun send(obj: JSONObject) {
        val conn = connection ?: return
        sender.execute {
            try {
                conn.sendJson(obj)
            } catch (e: Exception) {
                AppLog.d("viestin ${obj.optString("type")} lähetys epäonnistui: ${e.message}")
                main.post { connectionLost(conn, e.message ?: "tuntematon virhe") }
            }
        }
    }

    // --- IP-säännöt ---

    fun addRule() {
        val src = newFrom.trim()
        val dst = newTo.trim()
        try {
            parseSpec(src)
            parseSpec(dst)
        } catch (e: IllegalArgumentException) {
            status = e.message ?: "Virheellinen sääntö"
            return
        }
        rules = rules + (src to dst)
        newFrom = ""
        newTo = ""
        saveRules()
    }

    fun removeRule(index: Int) {
        rules = rules.filterIndexed { i, _ -> i != index }
        saveRules()
    }

    // --- tallennus ---

    private fun saveSettings() {
        prefs.edit()
            .putString("host", host.trim())
            .putString("port", port.trim())
            .putString("user", user.trim())
            .putString("width", width.trim())
            .putString("height", height.trim())
            .putBoolean("physical", physical)
            .putBoolean("audio", audioEnabled)
            .putBoolean("clip", clipEnabled)
            .putString("hz", hz.trim())
            .putInt("fps2", fps)
            .putInt("quality", quality)
            .apply()
    }

    private fun loadRules(): List<Pair<String, String>> = try {
        val arr = JSONArray(prefs.getString("rules", "[]") ?: "[]")
        List(arr.length()) { i ->
            val o = arr.getJSONObject(i)
            o.getString("from") to o.getString("to")
        }
    } catch (e: Exception) {
        emptyList()
    }

    private fun saveRules() {
        val arr = JSONArray()
        for ((src, dst) in rules) {
            arr.put(JSONObject().put("from", src).put("to", dst))
        }
        prefs.edit().putString("rules", arr.toString()).apply()
    }

    private fun knownFingerprint(hostKey: String): String? {
        val o = JSONObject(prefs.getString("known", "{}") ?: "{}")
        return if (o.has(hostKey)) o.getString(hostKey) else null
    }

    private fun saveKnownFingerprint(hostKey: String, fingerprint: String) {
        val o = JSONObject(prefs.getString("known", "{}") ?: "{}")
        o.put(hostKey, fingerprint)
        prefs.edit().putString("known", o.toString()).apply()
    }

    override fun onCleared() {
        clipManager?.removePrimaryClipChangedListener(clipListener)
        endSession()
        sender.shutdown()
    }
}

// Windowsin virtuaalinäppäinkoodit
const val VK_BACK = 0x08
const val VK_TAB = 0x09
const val VK_RETURN = 0x0D
const val VK_SHIFT = 0x10
const val VK_CONTROL = 0x11
const val VK_MENU = 0x12
const val VK_ESCAPE = 0x1B
const val VK_SPACE = 0x20
const val VK_LEFT = 0x25
const val VK_UP = 0x26
const val VK_RIGHT = 0x27
const val VK_DOWN = 0x28
const val VK_DELETE = 0x2E
const val VK_LWIN = 0x5B
const val VK_OEM_3 = 0xC0
const val VK_OEM_6 = 0xDD
const val VK_OEM_7 = 0xDE
