# Luo EQ16:n sovelluskuvakkeet jokaiselle väriteemalle (adaptive icon, Android 8+).
# Värit vastaavat tiedostoa app/src/main/java/fi/eq16/ui/Glass.kt (Themes.ALL) – pidä samassa järjestyksessä.
# Aja projektin juuresta:  powershell -File tools\gen_icons.ps1

$res = Join-Path $PSScriptRoot "..\app\src\main\res\drawable"

# nimi, bgTop, bgBottom, accent, accent2, blob0, blob1, blob2 (= käyrän loppu)
$themes = @(
    @("Revontuli",     "070B1C", "160A2E", "5EE7FF", "A77BFF", "22C3FF", "8A4DFF", "FF4FA0"),
    @("Auringonlasku", "170809", "2A0E1E", "FFB45E", "FF5E8A", "FF8A3D", "FF3D6E", "B13DFF"),
    @("Meri",          "03121A", "061D33", "4DF0D0", "4D8BFF", "1FD1C1", "2A6BFF", "00A3FF"),
    @("Metsa",         "05130C", "0E2016", "7CF29C", "3DD6C8", "2EE68A", "1F9F7A", "B8E62E"),
    @("Ametisti",      "10061C", "22082C", "D08CFF", "FF7AD9", "A04DFF", "FF4DC4", "6A4DFF"),
    @("Kulta",         "110C04", "1F1408", "FFD36E", "FF9E4D", "FFB800", "FF7A00", "FFD84D"),
    @("Grafiitti",     "0A0B0F", "17191F", "E4E8F0", "98A3B8", "6B7488", "3A4255", "8A93A6")
)

# Taajuuskäyrä (108 x 108 -ruudukko, turva-alue = ympyrä r 33 keskellä; kortti 28–80 mahtuu sen sisään)
$curve = "M34,62 C39,62 40,48 45.5,48 C50,48 51,57 55,57 C59.5,57 61,42 66.5,42 C70.5,42 71.5,51 74,51"
$dots = @(@(45.5, 48), @(55, 57), @(66.5, 42))

function Write-Utf8($path, $text) {
    [IO.File]::WriteAllText($path, $text, (New-Object Text.UTF8Encoding $false))
}

for ($i = 0; $i -lt $themes.Count; $i++) {
    $t = $themes[$i]
    $bgTop = $t[1]; $bgBot = $t[2]; $acc = $t[3]; $acc2 = $t[4]; $b0 = $t[5]; $b1 = $t[6]; $b2 = $t[7]

    # --- tausta: tumma liukuväri + kaksi pehmeää värivaloa (kuten sovelluksen tausta)
    $bg = @"
<?xml version="1.0" encoding="utf-8"?>
<!-- Luotu: tools/gen_icons.ps1 ($($t[0])) -->
<vector xmlns:android="http://schemas.android.com/apk/res/android"
    xmlns:aapt="http://schemas.android.com/aapt"
    android:width="108dp" android:height="108dp"
    android:viewportWidth="108" android:viewportHeight="108">
    <path android:pathData="M0,0h108v108h-108z">
        <aapt:attr name="android:fillColor">
            <gradient android:type="linear" android:startX="0" android:startY="0" android:endX="108" android:endY="108"
                android:startColor="#FF$bgTop" android:endColor="#FF$bgBot" />
        </aapt:attr>
    </path>
    <path android:pathData="M0,0h108v108h-108z">
        <aapt:attr name="android:fillColor">
            <gradient android:type="radial" android:centerX="26" android:centerY="24" android:gradientRadius="58">
                <item android:offset="0" android:color="#B3$b0" />
                <item android:offset="0.5" android:color="#38$b0" />
                <item android:offset="1" android:color="#00$b0" />
            </gradient>
        </aapt:attr>
    </path>
    <path android:pathData="M0,0h108v108h-108z">
        <aapt:attr name="android:fillColor">
            <gradient android:type="radial" android:centerX="88" android:centerY="86" android:gradientRadius="62">
                <item android:offset="0" android:color="#A6$b1" />
                <item android:offset="0.5" android:color="#30$b1" />
                <item android:offset="1" android:color="#00$b1" />
            </gradient>
        </aapt:attr>
    </path>
    <path android:pathData="M0,0h108v108h-108z">
        <aapt:attr name="android:fillColor">
            <gradient android:type="radial" android:centerX="84" android:centerY="20" android:gradientRadius="40">
                <item android:offset="0" android:color="#59$b2" />
                <item android:offset="1" android:color="#00$b2" />
            </gradient>
        </aapt:attr>
    </path>
</vector>
"@
    Write-Utf8 (Join-Path $res "ic_launcher_bg_$i.xml") $bg

    # --- etuala: lasikortti, hehkuva taajuuskäyrä ja pisteet
    $dotXml = ($dots | ForEach-Object {
        $x = $_[0]; $y = $_[1]
        "    <path android:fillColor=""#FFFFFFFF"" android:pathData=""M$($x - 2.8),$y a2.8,2.8 0 1,0 5.6,0 a2.8,2.8 0 1,0 -5.6,0"" />"
    }) -join "`n"
    $fg = @"
<?xml version="1.0" encoding="utf-8"?>
<!-- Luotu: tools/gen_icons.ps1 ($($t[0])) -->
<vector xmlns:android="http://schemas.android.com/apk/res/android"
    xmlns:aapt="http://schemas.android.com/aapt"
    android:width="108dp" android:height="108dp"
    android:viewportWidth="108" android:viewportHeight="108">
    <!-- lasikortti -->
    <path android:pathData="M43,28h22a15,15 0 0,1 15,15v22a15,15 0 0,1 -15,15h-22a15,15 0 0,1 -15,-15v-22a15,15 0 0,1 15,-15z"
        android:strokeWidth="1.2" android:strokeColor="#59FFFFFF">
        <aapt:attr name="android:fillColor">
            <gradient android:type="linear" android:startX="28" android:startY="28" android:endX="80" android:endY="80"
                android:startColor="#38FFFFFF" android:endColor="#0DFFFFFF" />
        </aapt:attr>
    </path>
    <!-- nollaviiva -->
    <path android:pathData="M34,54h40" android:strokeWidth="0.8" android:strokeColor="#40FFFFFF" />
    <!-- hehku -->
    <path android:pathData="$curve" android:strokeWidth="9" android:strokeLineCap="round"
        android:strokeLineJoin="round" android:strokeColor="#40$acc" />
    <!-- käyrä -->
    <path android:pathData="$curve" android:strokeWidth="3.6" android:strokeLineCap="round" android:strokeLineJoin="round">
        <aapt:attr name="android:strokeColor">
            <gradient android:type="linear" android:startX="34" android:startY="0" android:endX="74" android:endY="0">
                <item android:offset="0" android:color="#FF$acc" />
                <item android:offset="0.55" android:color="#FF$acc2" />
                <item android:offset="1" android:color="#FF$b2" />
            </gradient>
        </aapt:attr>
    </path>
$dotXml
</vector>
"@
    Write-Utf8 (Join-Path $res "ic_launcher_fg_$i.xml") $fg

    $adaptive = @"
<?xml version="1.0" encoding="utf-8"?>
<!-- Luotu: tools/gen_icons.ps1 ($($t[0])) -->
<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">
    <background android:drawable="@drawable/ic_launcher_bg_$i" />
    <foreground android:drawable="@drawable/ic_launcher_fg_$i" />
    <monochrome android:drawable="@drawable/ic_launcher_mono" />
</adaptive-icon>
"@
    Write-Utf8 (Join-Path $res "ic_launcher_$i.xml") $adaptive
}

# --- yksivärinen versio Androidin "teemoitetuille kuvakkeille" (Material You)
$monoDots = ($dots | ForEach-Object {
    $x = $_[0]; $y = $_[1]
    "    <path android:fillColor=""#FF000000"" android:pathData=""M$($x - 3.2),$y a3.2,3.2 0 1,0 6.4,0 a3.2,3.2 0 1,0 -6.4,0"" />"
}) -join "`n"
$mono = @"
<?xml version="1.0" encoding="utf-8"?>
<!-- Luotu: tools/gen_icons.ps1 -->
<vector xmlns:android="http://schemas.android.com/apk/res/android"
    android:width="108dp" android:height="108dp"
    android:viewportWidth="108" android:viewportHeight="108">
    <path android:pathData="$curve" android:strokeWidth="4.6" android:strokeLineCap="round"
        android:strokeLineJoin="round" android:strokeColor="#FF000000" />
$monoDots
</vector>
"@
Write-Utf8 (Join-Path $res "ic_launcher_mono.xml") $mono
"Luotu $($themes.Count) kuvaketta"
