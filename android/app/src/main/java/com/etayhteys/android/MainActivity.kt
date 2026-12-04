package com.etayhteys.android

import android.graphics.Bitmap
import android.os.Bundle
import android.app.Activity
import androidx.activity.ComponentActivity
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.activity.enableEdgeToEdge
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectDragGestures
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalSoftwareKeyboardController
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.text.input.TextFieldValue
import androidx.compose.ui.unit.IntOffset
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.systemBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
import androidx.compose.material3.Slider
import androidx.compose.material3.SliderDefaults
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.layout.onSizeChanged
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.unit.IntSize
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.viewmodel.compose.viewModel
import kotlin.math.PI
import kotlin.math.min
import kotlin.math.roundToInt
import kotlin.math.sin

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent { AppRoot() }
    }
}

@Composable
private fun AppRoot(vm: RemoteViewModel = viewModel()) {
    val theme = themeById(vm.themeId)
    MaterialTheme(
        colorScheme = darkColorScheme(
            primary = theme.accent,
            secondary = theme.accent2,
            background = theme.bgTop,
            surface = theme.bgTop,
        ),
    ) {
        Box(Modifier.fillMaxSize()) {
            if (vm.connection == null && !vm.reconnecting) {
                AnimatedBackground(theme)
                MainScreen(vm, theme)
            } else {
                ViewerScreen(vm)
            }
        }
    }
    vm.trustRequest?.let { TrustDialog(vm, it) }
}

/** Taustagradientti ja hitaasti liikkuvat väripallot, kuten Windows-version GlassBackground. */
@Composable
private fun AnimatedBackground(theme: ColorTheme) {
    // Staattinen tausta: liikkuva animaatio ei ollut toivottu eikä se hyppinyt tasaisesti.
    val phase = 0f
    Canvas(Modifier.fillMaxSize()) {
        drawRect(Brush.verticalGradient(listOf(theme.bgTop, theme.bgBottom)))
        val radius = size.minDimension * 0.55f
        theme.blobs.forEachIndexed { i, color ->
            val angle = (phase * 2 * PI + i * PI / 2).toFloat()
            val cx = size.width * (0.5f + 0.35f * sin(angle))
            val cy = size.height * (0.5f + 0.3f * sin(angle * 0.7f + i))
            val center = Offset(cx, cy)
            drawCircle(
                brush = Brush.radialGradient(
                    colors = listOf(color.copy(alpha = 0.4f), Color.Transparent),
                    center = center,
                    radius = radius,
                ),
                radius = radius,
                center = center,
            )
        }
    }
}

private val CardShape = RoundedCornerShape(26.dp)

/** Lasikortti: säde 26, sisennys 20x18, väli 12, kuten Windows-versiossa. */
@Composable
private fun GlassCard(title: String? = null, content: @Composable ColumnScope.() -> Unit) {
    Column(
        modifier = Modifier
            .fillMaxWidth()
            .padding(bottom = 12.dp)
            .clip(CardShape)
            .background(Brush.linearGradient(listOf(Color.White.copy(alpha = 0.18f), Color.White.copy(alpha = 0.05f))))
            .border(1.dp, Color.White.copy(alpha = 0.2f), CardShape)
            .padding(horizontal = 20.dp, vertical = 18.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp),
    ) {
        if (title != null) {
            Text(title, color = Color.White, fontSize = 17.sp, fontWeight = FontWeight.SemiBold)
        }
        content()
    }
}

@Composable
private fun AccentButton(text: String, theme: ColorTheme, enabled: Boolean = true, onClick: () -> Unit) {
    Box(
        modifier = Modifier
            .fillMaxWidth()
            .alpha(if (enabled) 1f else 0.5f)
            .clip(CardShape)
            .background(Brush.horizontalGradient(listOf(theme.accent.copy(alpha = 0.85f), theme.accent2.copy(alpha = 0.85f))))
            .clickable(enabled = enabled, onClick = onClick)
            .padding(vertical = 14.dp),
        contentAlignment = Alignment.Center,
    ) {
        Text(text, color = Color(0xFF0A0E1F), fontWeight = FontWeight.SemiBold, fontSize = 15.sp)
    }
}

@Composable
private fun fieldColors(theme: ColorTheme) = OutlinedTextFieldDefaults.colors(
    focusedBorderColor = theme.accent,
    focusedLabelColor = theme.accent,
    cursorColor = theme.accent,
    unfocusedBorderColor = Color.White.copy(alpha = 0.3f),
    unfocusedLabelColor = Color.White.copy(alpha = 0.7f),
    focusedTextColor = Color.White,
    unfocusedTextColor = Color.White,
)

@Composable
private fun GlassField(
    value: String,
    onValueChange: (String) -> Unit,
    label: String,
    theme: ColorTheme,
    modifier: Modifier = Modifier.fillMaxWidth(),
    keyboardType: KeyboardType = KeyboardType.Text,
    password: Boolean = false,
) {
    OutlinedTextField(
        value = value,
        onValueChange = onValueChange,
        label = { Text(label) },
        singleLine = true,
        modifier = modifier,
        colors = fieldColors(theme),
        keyboardOptions = KeyboardOptions(keyboardType = keyboardType),
        visualTransformation = if (password) PasswordVisualTransformation() else VisualTransformation.None,
    )
}

@Composable
private fun MainScreen(vm: RemoteViewModel, theme: ColorTheme) {
    var tab by remember { mutableIntStateOf(0) }
    Box(Modifier.fillMaxSize()) {
        Column(
            modifier = Modifier
                .fillMaxSize()
                .systemBarsPadding()
                .verticalScroll(rememberScrollState())
                .padding(start = 16.dp, end = 16.dp, top = 16.dp, bottom = 110.dp),
        ) {
            Text(
                "FarLink",
                style = TextStyle(
                    brush = Brush.horizontalGradient(listOf(theme.accent, theme.accent2, theme.accent3)),
                    fontSize = 30.sp,
                    fontWeight = FontWeight.SemiBold,
                ),
            )
            Spacer(Modifier.height(16.dp))
            when (tab) {
                0 -> ConnectTab(vm, theme)
                1 -> RulesTab(vm, theme)
                else -> SettingsTab(vm, theme)
            }
        }
        TabBar(
            selected = tab,
            theme = theme,
            onSelect = { tab = it },
            modifier = Modifier
                .align(Alignment.BottomCenter)
                .navigationBarsPadding()
                .padding(16.dp),
        )
    }
}

@Composable
private fun TabBar(selected: Int, theme: ColorTheme, onSelect: (Int) -> Unit, modifier: Modifier) {
    val labels = listOf("Yhdistä", "Säännöt", "Asetukset")
    val pill = RoundedCornerShape(50)
    Row(
        modifier = modifier
            .fillMaxWidth()
            .clip(pill)
            .background(Brush.linearGradient(listOf(theme.bgTop.copy(alpha = 0.95f), theme.bgBottom.copy(alpha = 0.95f))))
            .border(1.dp, Color.White.copy(alpha = 0.2f), pill)
            .padding(6.dp),
        horizontalArrangement = Arrangement.spacedBy(6.dp),
    ) {
        labels.forEachIndexed { i, label ->
            val isSelected = i == selected
            Box(
                modifier = Modifier
                    .weight(1f)
                    .clip(pill)
                    .then(
                        if (isSelected) {
                            Modifier.background(
                                Brush.horizontalGradient(listOf(theme.accent.copy(alpha = 0.85f), theme.accent2.copy(alpha = 0.85f))),
                            )
                        } else {
                            Modifier
                        },
                    )
                    .clickable { onSelect(i) }
                    .padding(vertical = 12.dp),
                contentAlignment = Alignment.Center,
            ) {
                Text(
                    label,
                    color = if (isSelected) Color(0xFF0A0E1F) else Color.White,
                    fontWeight = FontWeight.SemiBold,
                    fontSize = 14.sp,
                )
            }
        }
    }
}

/** Valintapainike kuten Windows-version Chip: korostettu väri, kun valittu. */
@Composable
private fun GlassChip(
    text: String,
    selected: Boolean,
    theme: ColorTheme,
    modifier: Modifier = Modifier,
    onClick: () -> Unit,
) {
    val shape = RoundedCornerShape(14.dp)
    Box(
        modifier = modifier
            .clip(shape)
            .background(if (selected) theme.accent else Color.White.copy(alpha = 0.08f))
            .border(1.dp, if (selected) Color.Transparent else Color.White.copy(alpha = 0.2f), shape)
            .clickable(onClick = onClick)
            .padding(horizontal = 10.dp, vertical = 10.dp),
        contentAlignment = Alignment.Center,
    ) {
        Text(
            text,
            color = if (selected) Color(0xFF070B1C) else Color.White,
            fontSize = 13.sp,
            fontWeight = FontWeight.SemiBold,
            maxLines = 1,
        )
    }
}

@Composable
private fun ConnectTab(vm: RemoteViewModel, theme: ColorTheme) {
    val dim = Color.White.copy(alpha = 0.7f)
    // Yhdistä-painike ylimpänä, jotta se ei jää näppäimistön alle
    GlassCard {
        Text(vm.status, color = dim)
        AccentButton(
            text = if (vm.connecting) "Yhdistetään…" else "Yhdistä",
            theme = theme,
            enabled = !vm.connecting,
            onClick = { vm.connect() },
        )
    }
    GlassCard(title = "Yhteys") {
        GlassField(
            value = vm.host,
            onValueChange = { vm.host = it; vm.wakeMac = vm.macFor(it.trim()) },
            label = "Kohdekone (IP)",
            theme = theme,
        )
        GlassField(
            value = vm.port,
            onValueChange = { vm.port = it },
            label = "Portti",
            theme = theme,
            keyboardType = KeyboardType.Number,
        )
        GlassField(
            value = vm.password,
            onValueChange = { vm.password = it },
            label = "Salasana",
            theme = theme,
            keyboardType = KeyboardType.Password,
            password = true,
        )
        GlassField(
            value = vm.user,
            onValueChange = { vm.user = it },
            label = "Käyttäjätunnus (valinnainen)",
            theme = theme,
        )
    }
    GlassCard(title = "Profiilit") {
        if (vm.profiles.isEmpty()) {
            Text("Ei tallennettuja profiileja.", color = dim, fontSize = 12.5.sp)
        }
        vm.profiles.forEach { p ->
            Row(verticalAlignment = Alignment.CenterVertically) {
                Text(
                    "${p.name} (${p.host})",
                    color = Color.White,
                    maxLines = 1,
                    modifier = Modifier.weight(1f),
                )
                TextButton(onClick = { vm.loadProfile(p) }) {
                    Text("Lataa", color = theme.accent)
                }
                TextButton(onClick = { vm.deleteProfile(p.name) }) {
                    Text("Poista", color = theme.accent)
                }
            }
        }
        GlassField(
            value = vm.profileName,
            onValueChange = { vm.profileName = it },
            label = "Profiilin nimi",
            theme = theme,
        )
        Text("Salasanaa ei tallenneta profiiliin.", color = dim, fontSize = 12.5.sp)
        AccentButton(text = "Tallenna profiili", theme = theme) { vm.saveProfile() }
    }
    GlassCard(title = "Wake-on-LAN") {
        Text(
            "Herättää kohdekoneen verkkokortin MAC-osoitteen perusteella. Kohdekoneen BIOS/UEFI ja verkkokortin " +
                "pitää sallia herätys. Herätys toimii vain samassa lähiverkossa.",
            color = dim,
            fontSize = 12.5.sp,
        )
        GlassField(
            value = vm.wakeMac,
            onValueChange = { vm.wakeMac = it },
            label = "MAC-osoite (esim. AA:BB:CC:DD:EE:FF)",
            theme = theme,
        )
        AccentButton(text = "Herätä kone", theme = theme) { vm.wake() }
    }
    GlassCard(title = "Näyttö") {
        Text("Luo kohdekoneelle virtuaalinäyttö tai jaa kohdekoneen oma näyttö", color = dim, fontSize = 12.5.sp)
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            GlassChip("Virtuaalinäyttö", !vm.physical, theme, Modifier.weight(1f)) { vm.physical = false }
            GlassChip("Kohdekoneen näyttö", vm.physical, theme, Modifier.weight(1f)) { vm.physical = true }
        }
        if (vm.physical) {
            Text(
                "Kohdekoneen oma näyttö välitetään sellaisenaan. Resoluution ja taajuuden määrää kohdekoneen näyttö, " +
                    "eikä virtuaalinäyttöä luoda. Kohdekoneen palvelimen pitää sallia tämä (Palvelin-välilehti).",
                color = dim,
                fontSize = 12.5.sp,
            )
        }
    }
    if (!vm.physical) {
    GlassCard(title = "Virtuaalinäyttö") {
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            GlassField(
                value = vm.width,
                onValueChange = { vm.width = it },
                label = "Leveys",
                theme = theme,
                modifier = Modifier.weight(1f),
                keyboardType = KeyboardType.Number,
            )
            GlassField(
                value = vm.height,
                onValueChange = { vm.height = it },
                label = "Korkeus",
                theme = theme,
                modifier = Modifier.weight(1f),
                keyboardType = KeyboardType.Number,
            )
        }
        Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
            for ((w, h) in listOf("1280" to "720", "1920" to "1080", "2560" to "1440")) {
                GlassChip(
                    text = "$w × $h",
                    selected = vm.width == w && vm.height == h,
                    theme = theme,
                    modifier = Modifier.weight(1f),
                ) { vm.width = w; vm.height = h }
            }
        }
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            GlassField(
                value = vm.hz,
                onValueChange = { vm.hz = it },
                label = "Virkistys (Hz)",
                theme = theme,
                modifier = Modifier.weight(1f),
                keyboardType = KeyboardType.Number,
            )
        }
    }
    }
    GlassCard(title = "Kuva") {
        Text("Kuvanopeus: ${vm.fps} fps (enintään tämän laitteen näytön ${vm.clientHz} Hz)", color = dim)
        Slider(
            value = vm.fps.toFloat(),
            onValueChange = { vm.fps = it.roundToInt() },
            valueRange = FPS_MIN.toFloat()..vm.clientHz.toFloat(),
            colors = SliderDefaults.colors(
                thumbColor = theme.accent,
                activeTrackColor = theme.accent,
                inactiveTrackColor = Color.White.copy(alpha = 0.2f),
            ),
        )
        Text("JPEG-laatu: ${vm.quality}", color = dim)
        Slider(
            value = vm.quality.toFloat(),
            onValueChange = { vm.quality = it.roundToInt() },
            valueRange = QUALITY_MIN.toFloat()..QUALITY_MAX.toFloat(),
            colors = SliderDefaults.colors(
                thumbColor = theme.accent,
                activeTrackColor = theme.accent,
                inactiveTrackColor = Color.White.copy(alpha = 0.2f),
            ),
        )
    }
    GlassCard(title = "Ääni ja leikepöytä") {
        Text(
            "Kohdekoneen ääni toistetaan tällä laitteella ja leikepöydät synkronoidaan. " +
                "Kohdekoneen palvelimen pitää sallia ne (käyttäjän oikeudet).",
            color = dim,
            fontSize = 12.5.sp,
        )
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            GlassChip("Ääni", vm.audioEnabled, theme, Modifier.weight(1f)) { vm.audioEnabled = !vm.audioEnabled }
            GlassChip("Leikepöytä", vm.clipEnabled, theme, Modifier.weight(1f)) { vm.clipEnabled = !vm.clipEnabled }
        }
    }
}

@Composable
private fun RulesTab(vm: RemoteViewModel, theme: ColorTheme) {
    val dim = Color.White.copy(alpha = 0.7f)
    GlassCard(title = "IP-säännöt (lähde → kohde)") {
        Text(
            "Ilman sääntöjä kaikki yhteydet estetään. Osoite, verkko tai väli, esim. 192.168.1.0/24 tai 10.0.0.0-10.0.0.128.",
            color = dim,
            fontSize = 12.5.sp,
        )
        if (vm.rules.isEmpty()) {
            Text("Ei sääntöjä.", color = dim)
        }
        vm.rules.forEachIndexed { index, (src, dst) ->
            Row(verticalAlignment = Alignment.CenterVertically) {
                Text("$src → $dst", color = Color.White, modifier = Modifier.weight(1f))
                TextButton(onClick = { vm.removeRule(index) }) {
                    Text("Poista", color = theme.accent)
                }
            }
        }
    }
    GlassCard(title = "Lisää sääntö") {
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            GlassField(
                value = vm.newFrom,
                onValueChange = { vm.newFrom = it },
                label = "Lähde",
                theme = theme,
                modifier = Modifier.weight(1f),
            )
            GlassField(
                value = vm.newTo,
                onValueChange = { vm.newTo = it },
                label = "Kohde",
                theme = theme,
                modifier = Modifier.weight(1f),
            )
        }
        Text(vm.status, color = dim)
        AccentButton(text = "Lisää sääntö", theme = theme, onClick = { vm.addRule() })
    }
}

@Composable
private fun SettingsTab(vm: RemoteViewModel, theme: ColorTheme) {
    val dim = Color.White.copy(alpha = 0.7f)
    GlassCard(title = "Väriteema") {
        colorThemes.forEach { t ->
            val selected = t.id == theme.id
            val rowShape = RoundedCornerShape(18.dp)
            Row(
                modifier = Modifier
                    .fillMaxWidth()
                    .clip(rowShape)
                    .border(
                        width = if (selected) 2.dp else 1.dp,
                        color = if (selected) t.accent else Color.White.copy(alpha = 0.2f),
                        shape = rowShape,
                    )
                    .clickable { vm.setTheme(t.id) }
                    .padding(12.dp),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(12.dp),
            ) {
                Box(
                    Modifier
                        .size(28.dp)
                        .clip(CircleShape)
                        .background(Brush.linearGradient(listOf(t.accent, t.accent2, t.accent3))),
                ) {}
                Text(t.name, color = Color.White, modifier = Modifier.weight(1f))
                if (selected) {
                    Text("Valittu", color = t.accent)
                }
            }
        }
    }
    GlassCard(title = "Diagnostiikka") {
        val exportLog = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("text/plain")) { uri ->
            if (uri != null) vm.exportLog(uri)
        }
        Text(
            "Lokiin kirjautuvat yhteydet, kosketukset, uudelleenyhteydet sekä leikepöydän ja tiedostojen tapahtumat. " +
                "Salasanoja ei kirjata. Jos kosketus ei toimi, vie loki ja lähetä se kehittäjälle.",
            color = dim,
            fontSize = 12.5.sp,
        )
        AccentButton(text = "Vie loki tiedostoon", theme = theme) { exportLog.launch("farlink-loki.txt") }
        OutlinedButton(onClick = { vm.clearLog() }, modifier = Modifier.fillMaxWidth()) {
            Text("Tyhjennä loki", color = Color.White)
        }
    }
    GlassCard(title = "Tietoja") {
        Text("FarLink Android ${BuildConfig.VERSION_NAME}", color = dim)
        Text(
            "Asiakas katselee etänäyttöä ja ohjaa sitä kosketuksilla. Palvelin toimii vain Windowsissa.",
            color = dim,
            fontSize = 12.5.sp,
        )
    }
}

/** Kuinka monta pikseliä sormen vetoa vastaa yhtä rullausaskelta. */
private const val SCROLL_STEP_PX = 40f

@Composable
private fun ViewerScreen(vm: RemoteViewModel) {
    val view = LocalView.current
    DisposableEffect(Unit) {
        view.keepScreenOn = true
        // Etänäkymässä järjestelmäpalkit piiloon; ne tulevat näkyviin pyyhkäisystä tai sulkemisesta.
        val window = (view.context as? Activity)?.window
        val controller = window?.let { WindowCompat.getInsetsController(it, view) }
        controller?.systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        controller?.hide(WindowInsetsCompat.Type.systemBars())
        onDispose {
            view.keepScreenOn = false
            controller?.show(WindowInsetsCompat.Type.systemBars())
        }
    }
    var menuOpen by remember { mutableStateOf(false) }
    var keyboardOpen by remember { mutableStateOf(false) }
    // Takaisin-painike sulkee ensin näppäimistön ja vasta sitten yhteyden
    BackHandler { if (keyboardOpen) keyboardOpen = false else vm.endSession() }
    val filePicker = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri ->
        if (uri != null) vm.sendFile(uri)
    }

    var boxSize by remember { mutableStateOf(IntSize.Zero) }
    val bitmap: Bitmap? = vm.frame
    val remoteW = vm.remoteWidth.coerceAtLeast(1).toFloat()
    val remoteH = vm.remoteHeight.coerceAtLeast(1).toFloat()

    // Muuntaa näyttöpisteen virtuaalinäytön normalisoituihin koordinaatteihin (0..1).
    fun toRemote(p: Offset): Pair<Double, Double>? {
        val bw = boxSize.width.toFloat()
        val bh = boxSize.height.toFloat()
        if (bw <= 0f || bh <= 0f) return null
        val scale = min(bw / remoteW, bh / remoteH)
        val dw = remoteW * scale
        val dh = remoteH * scale
        val ox = (bw - dw) / 2f
        val oy = (bh - dh) / 2f
        val nx = ((p.x - ox) / dw).coerceIn(0f, 1f)
        val ny = ((p.y - oy) / dh).coerceIn(0f, 1f)
        return nx.toDouble() to ny.toDouble()
    }

    // Näppäimistön ollessa auki etänäkymä pienenee näppäimistön yläpuolelle (koko kuva näkyy edelleen).
    Column(
        modifier = Modifier
            .fillMaxSize()
            .background(Color.Black)
            .then(if (keyboardOpen) Modifier.imePadding() else Modifier),
    ) {
    Box(
        modifier = Modifier
            .fillMaxWidth()
            .weight(1f)
            .onSizeChanged { boxSize = it }
            .pointerInput(remoteW, remoteH) {
                detectTapGestures(
                    onTap = { p -> menuOpen = false; toRemote(p)?.let { (x, y) -> vm.click(x, y, "left") } },
                    onLongPress = { p -> toRemote(p)?.let { (x, y) -> vm.click(x, y, "right") } },
                )
            }
            .pointerInput(Unit) {
                // Sormen vetäminen = rullaus: pystysuunta pyörä, vaakasuunta vaakarulla.
                var accX = 0f
                var accY = 0f
                detectDragGestures(
                    onDragStart = { _ -> accX = 0f; accY = 0f },
                    onDrag = { change, drag ->
                        change.consume()
                        accX += drag.x
                        accY += drag.y
                        val ticksY = (accY / SCROLL_STEP_PX).toInt()
                        if (ticksY != 0) {
                            vm.scroll(-ticksY * 120, horizontal = false)
                            accY -= ticksY * SCROLL_STEP_PX
                        }
                        val ticksX = (accX / SCROLL_STEP_PX).toInt()
                        if (ticksX != 0) {
                            vm.scroll(-ticksX * 120, horizontal = true)
                            accX -= ticksX * SCROLL_STEP_PX
                        }
                    },
                )
            },
    ) {
        if (bitmap != null) {
            Image(
                bitmap = bitmap.asImageBitmap(),
                contentDescription = null,
                modifier = Modifier.fillMaxSize(),
                contentScale = ContentScale.Fit,
            )
        } else {
            Text(
                if (vm.reconnecting) vm.status else "Odotetaan kuvaa…",
                color = Color.White,
                modifier = Modifier.align(Alignment.Center),
            )
        }

        // Valikkopainike: pieni ja läpikuultava, ja sen voi vetää mihin kohtaan tahansa, jotta se ei peitä
        // etäkoneen painikkeita (esim. ikkunan sulkemispainiketta). Paikka muistetaan.
        val density = LocalDensity.current
        val buttonPx = with(density) { MENU_BUTTON.toPx() }
        val gapPx = with(density) { 8.dp.toPx() }
        val freeW = (boxSize.width - buttonPx).coerceAtLeast(0f)
        val freeH = (boxSize.height - buttonPx).coerceAtLeast(0f)
        val buttonX = vm.menuX * freeW
        val buttonY = vm.menuY * freeH
        Box(
            modifier = Modifier
                .offset { IntOffset(buttonX.roundToInt(), buttonY.roundToInt()) }
                .size(MENU_BUTTON)
                .clip(CircleShape)
                .background(Color.White.copy(alpha = if (menuOpen) 0.3f else 0.1f))
                .border(1.dp, Color.White.copy(alpha = 0.25f), CircleShape)
                .pointerInput(boxSize) {
                    detectDragGestures(onDragEnd = { vm.saveMenuPosition() }) { change, drag ->
                        change.consume()
                        if (freeW > 0f) vm.menuX = (vm.menuX + drag.x / freeW).coerceIn(0f, 1f)
                        if (freeH > 0f) vm.menuY = (vm.menuY + drag.y / freeH).coerceIn(0f, 1f)
                    }
                }
                .clickable { menuOpen = !menuOpen },
            contentAlignment = Alignment.Center,
        ) {
            Text(if (menuOpen) "×" else "⋯", color = Color.White.copy(alpha = 0.85f), fontSize = 16.sp)
        }
        if (menuOpen) {
            // Valikko painikkeen viereen näkymän sisälle: alle, jos painike on yläpuoliskolla, muuten yläpuolelle.
            var menuSize by remember { mutableStateOf(IntSize.Zero) }
            val menuX = (buttonX + buttonPx - menuSize.width).coerceIn(0f, (boxSize.width - menuSize.width).coerceAtLeast(0f))
            val menuY = if (vm.menuY < 0.5f) buttonY + buttonPx + gapPx else buttonY - menuSize.height - gapPx
            Column(
                modifier = Modifier
                    .offset { IntOffset(menuX.roundToInt(), menuY.coerceAtLeast(0f).roundToInt()) }
                    .onSizeChanged { menuSize = it }
                    .clip(RoundedCornerShape(16.dp))
                    .background(Color(0xCC0B0F24))
                    .border(1.dp, Color.White.copy(alpha = 0.2f), RoundedCornerShape(16.dp))
                    .padding(8.dp),
                horizontalAlignment = Alignment.End,
            ) {
                TextButton(onClick = { menuOpen = false; keyboardOpen = !keyboardOpen }) {
                    Text(if (keyboardOpen) "Piilota näppäimistö" else "Näppäimistö", color = Color.White)
                }
                TextButton(onClick = { menuOpen = false; vm.ctrlAltDel() }) {
                    Text("Ctrl+Alt+Del", color = Color.White)
                }
                TextButton(onClick = { menuOpen = false; filePicker.launch(arrayOf("*/*")) }) {
                    Text("Lähetä tiedosto", color = Color.White)
                }
                TextButton(onClick = { menuOpen = false; vm.endSession() }) {
                    Text("Katkaise", color = Color.White)
                }
                Text(
                    vm.status,
                    color = Color.White.copy(alpha = 0.7f),
                    fontSize = 12.sp,
                    modifier = Modifier.padding(horizontal = 12.dp, vertical = 4.dp),
                )
            }
        }
    }
    if (keyboardOpen) RemoteKeyboard(vm, onClose = { keyboardOpen = false })
    }
}

private val MENU_BUTTON = 34.dp

/** Tyhjä kenttä pitää aina nämä merkit: poistot ja kirjoitukset tunnistetaan niihin verraten. */
private const val KEY_SENTINEL = "    "

/**
 * Näppäimistö etäkoneelle: piilotettu tekstikenttä vastaanottaa Androidin näppäimistön syötteen, ja jokainen
 * muutos lähetetään etäkoneelle (kirjoitettu teksti ja askelpalautukset). Rivinvaihto on Enter. Alla on rivi
 * näppäimiä, joita puhelimen näppäimistössä ei ole (Esc, Tab, Win, nuolet, Del, Ctrl+Alt+Del).
 * Salasanatyyppinen kenttä: näppäimistö ei ehdota sanoja eikä tallenna kirjoitettua.
 */
@Composable
private fun RemoteKeyboard(vm: RemoteViewModel, onClose: () -> Unit) {
    val focus = remember { FocusRequester() }
    val keyboard = LocalSoftwareKeyboardController.current
    var field by remember { mutableStateOf(TextFieldValue(KEY_SENTINEL, TextRange(KEY_SENTINEL.length))) }
    LaunchedEffect(Unit) {
        focus.requestFocus()
        keyboard?.show()
    }
    DisposableEffect(Unit) { onDispose { keyboard?.hide() } }

    BasicTextField(
        value = field,
        onValueChange = { v ->
            val new = v.text
            var p = 0
            while (p < KEY_SENTINEL.length && p < new.length && KEY_SENTINEL[p] == new[p]) p++
            val deleted = KEY_SENTINEL.length - p
            if (deleted > 0) vm.backspace(deleted)
            val inserted = new.substring(p)
            if (inserted.isNotEmpty()) vm.typeText(inserted)
            field = TextFieldValue(KEY_SENTINEL, TextRange(KEY_SENTINEL.length))
        },
        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password),
        modifier = Modifier
            .size(1.dp)
            .alpha(0f)
            .focusRequester(focus),
    )
    Row(
        modifier = Modifier
            .fillMaxWidth()
            .background(Color(0xE60B0F24))
            .horizontalScroll(rememberScrollState())
            .padding(horizontal = 6.dp, vertical = 4.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        @Composable
        fun KeyButton(label: String, onClick: () -> Unit) {
            TextButton(onClick = onClick, contentPadding = PaddingValues(horizontal = 10.dp, vertical = 4.dp)) {
                Text(label, color = Color.White, fontSize = 14.sp)
            }
        }
        KeyButton("Esc") { vm.pressKey(VK_ESCAPE) }
        KeyButton("Tab") { vm.pressKey(VK_TAB) }
        KeyButton("Win") { vm.pressKey(VK_LWIN) }
        KeyButton("←") { vm.pressKey(VK_LEFT) }
        KeyButton("↑") { vm.pressKey(VK_UP) }
        KeyButton("↓") { vm.pressKey(VK_DOWN) }
        KeyButton("→") { vm.pressKey(VK_RIGHT) }
        KeyButton("Del") { vm.pressKey(VK_DELETE) }
        KeyButton("Ctrl+Alt+Del") { vm.ctrlAltDel() }
        KeyButton("⌨") { focus.requestFocus(); keyboard?.show() }
        KeyButton("✕") { onClose() }
    }
}

@Composable
private fun TrustDialog(vm: RemoteViewModel, request: TrustRequest) {
    AlertDialog(
        onDismissRequest = { vm.answerTrust(false) },
        title = { Text("Uusi palvelin") },
        text = {
            Text(
                "Palvelimen ${request.hostKey} varmenteen sormenjälki:\n\n" +
                    "${prettyFingerprint(request.fingerprint)}\n\n" +
                    "Vertaa sitä palvelimen konsolissa näkyvään sormenjälkeen.\n" +
                    "Luotetaanko palvelimeen?"
            )
        },
        confirmButton = { TextButton(onClick = { vm.answerTrust(true) }) { Text("Luota") } },
        dismissButton = { TextButton(onClick = { vm.answerTrust(false) }) { Text("Peru") } },
    )
}
