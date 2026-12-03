# Luo jokaiselle teemalle oman sovelluskuvakkeen (ic_launcher_<teema>): sama EQ16-tyylinen
# lasitiili ja neonmonitori kuin oletuskuvakkeessa, mutta värit teemasta.
# Värit ovat samat kuin app\src\main\java\com\etayhteys\android\Theme.kt:ssä.
# Käyttö: powershell -ExecutionPolicy Bypass -File android\tools\make_theme_icons.ps1
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$res  = Join-Path $root "app\src\main\res"
$Smooth = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$Bicubic = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$png = [System.Drawing.Imaging.ImageFormat]::Png

function New-Canvas([int]$px) {
    New-Object System.Drawing.Bitmap $px, $px, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
}

function Get-Color([int]$a, [string]$hex) {
    $v = [Convert]::ToInt32($hex, 16)
    [System.Drawing.Color]::FromArgb($a, ($v -shr 16) -band 0xFF, ($v -shr 8) -band 0xFF, $v -band 0xFF)
}

function Get-RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

# Tausta: teeman liukuväri + kolme värivaloa
function Draw-Background([int]$px, $t) {
    $bmp = New-Canvas $px
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = $Smooth
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF 0, 0), (New-Object System.Drawing.PointF $px, $px),
        (Get-Color 255 $t.bgTop), (Get-Color 255 $t.bgBottom))
    $g.FillRectangle($bg, 0, 0, $px, $px)

    $glows = @(
        @{ cx = 0.22; cy = 0.20; r = 0.62; col = $t.glowA },
        @{ cx = 0.82; cy = 0.82; r = 0.58; col = $t.glowB },
        @{ cx = 0.84; cy = 0.18; r = 0.36; col = $t.glowC }
    )
    foreach ($gl in $glows) {
        $R = $gl.r * $px
        $path = New-Object System.Drawing.Drawing2D.GraphicsPath
        $path.AddEllipse([float]($gl.cx * $px - $R), [float]($gl.cy * $px - $R), [float](2 * $R), [float](2 * $R))
        $pgb = New-Object System.Drawing.Drawing2D.PathGradientBrush $path
        $pgb.CenterColor = Get-Color 190 $gl.col
        $pgb.SurroundColors = [System.Drawing.Color[]]@((Get-Color 0 "000000"))
        $g.FillPath($pgb, $path)
    }
    $g.Dispose()
    return $bmp
}

# Etualan lasitiili + neonmonitori. $mono = true: vain valkoinen viivapiirros (teemakuvake).
function Draw-Foreground([int]$px, [bool]$mono, $t) {
    $bmp = New-Canvas $px
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = $Smooth
    $g.Clear((Get-Color 0 "000000"))
    # pienennä kuvio keskelle, jotta tumma tausta näkyy pyöreän maskin reunoilla
    $s = 0.80; $c = $px / 2.0
    $g.TranslateTransform([float]$c, [float]$c)
    $g.ScaleTransform([float]$s, [float]$s)
    $g.TranslateTransform([float](-$c), [float](-$c))

    if (-not $mono) {
        $tile = Get-RoundRect (0.22 * $px) (0.22 * $px) (0.56 * $px) (0.56 * $px) (0.13 * $px)
        $tb = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            (New-Object System.Drawing.PointF ([float](0.22 * $px)), ([float](0.22 * $px))),
            (New-Object System.Drawing.PointF ([float](0.78 * $px)), ([float](0.78 * $px))),
            (Get-Color 40 "FFFFFF"), (Get-Color 12 "FFFFFF"))
        $g.FillPath($tb, $tile)
        $edge = New-Object System.Drawing.Pen (Get-Color 70 "FFFFFF"), ([float](0.008 * $px))
        $g.DrawPath($edge, $tile)
    }

    $screen = Get-RoundRect (0.32 * $px) (0.35 * $px) (0.36 * $px) (0.24 * $px) (0.035 * $px)
    $neck = New-Object System.Drawing.Drawing2D.GraphicsPath
    $neck.AddLine([float](0.5 * $px), [float](0.59 * $px), [float](0.5 * $px), [float](0.66 * $px))
    $base = New-Object System.Drawing.Drawing2D.GraphicsPath
    $base.AddLine([float](0.40 * $px), [float](0.665 * $px), [float](0.60 * $px), [float](0.665 * $px))
    $paths = @($screen, $neck, $base)
    $w = 0.016 * $px

    if ($mono) {
        $pen = New-Object System.Drawing.Pen (Get-Color 255 "FFFFFF"), ([float]$w)
        foreach ($p in $paths) { $g.DrawPath($pen, $p) }
    } else {
        foreach ($mul in @(@{ k = 3.0; a = 35 }, @{ k = 1.9; a = 100 }, @{ k = 1.0; a = 255 })) {
            $gb = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
                (New-Object System.Drawing.PointF ([float](0.32 * $px)), ([float](0.35 * $px))),
                (New-Object System.Drawing.PointF ([float](0.68 * $px)), ([float](0.59 * $px))),
                (Get-Color $mul.a $t.neon1), (Get-Color $mul.a $t.neon2))
            $pen = New-Object System.Drawing.Pen $gb, ([float]($w * $mul.k))
            $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
            foreach ($p in $paths) { $g.DrawPath($pen, $p) }
        }
        $win = Get-RoundRect (0.40 * $px) (0.40 * $px) (0.20 * $px) (0.12 * $px) (0.02 * $px)
        $wb = New-Object System.Drawing.SolidBrush (Get-Color 150 "0A0E1F")
        $g.FillPath($wb, $win)
    }
    $g.Dispose()
    return $bmp
}

function Compose([int]$px, $t) {
    $out = New-Canvas $px
    $g = [System.Drawing.Graphics]::FromImage($out)
    $g.InterpolationMode = $Bicubic
    $bg = Draw-Background $px $t
    $g.DrawImage($bg, 0, 0, $px, $px)
    $fg = Draw-Foreground $px $false $t
    $g.DrawImage($fg, 0, 0, $px, $px)
    $g.Dispose(); $bg.Dispose(); $fg.Dispose()
    return $out
}

# Teemat (sama arvot kuin Theme.kt)
$themes = @(
    @{ id = "aurora";   bgTop = "070B1C"; bgBottom = "160A2E"; glowA = "22C3FF"; glowB = "8A4DFF"; glowC = "FF4FA0"; neon1 = "5EE7FF"; neon2 = "FF6FB1" },
    @{ id = "sunset";   bgTop = "170809"; bgBottom = "2A0E1E"; glowA = "FF8A3D"; glowB = "FF3D6E"; glowC = "B13DFF"; neon1 = "FFB45E"; neon2 = "FF5E8A" },
    @{ id = "ocean";    bgTop = "03121A"; bgBottom = "061D33"; glowA = "1FD1C1"; glowB = "2A6BFF"; glowC = "00A3FF"; neon1 = "4DF0D0"; neon2 = "4D8BFF" },
    @{ id = "forest";   bgTop = "05130C"; bgBottom = "0E2016"; glowA = "2EE68A"; glowB = "1F9F7A"; glowC = "B8E62E"; neon1 = "7CF29C"; neon2 = "3DD6C8" },
    @{ id = "amethyst"; bgTop = "10061C"; bgBottom = "22082C"; glowA = "A04DFF"; glowB = "FF4DC4"; glowC = "6A4DFF"; neon1 = "D08CFF"; neon2 = "FF7AD9" },
    @{ id = "gold";     bgTop = "110C04"; bgBottom = "1F1408"; glowA = "FFB800"; glowB = "FF7A00"; glowC = "FFD84D"; neon1 = "FFD36E"; neon2 = "FF9E4D" },
    @{ id = "graphite"; bgTop = "0A0B0F"; bgBottom = "17191F"; glowA = "6B7488"; glowB = "3A4255"; glowC = "8A93A6"; neon1 = "E4E8F0"; neon2 = "98A3B8" }
)

$densities = @{ "mdpi" = 108; "hdpi" = 162; "xhdpi" = 216; "xxhdpi" = 324; "xxxhdpi" = 432 }
$legacy = @{ "mdpi" = 48; "hdpi" = 72; "xhdpi" = 96; "xxhdpi" = 144; "xxxhdpi" = 192 }
$adaptiveXml = @'
<?xml version="1.0" encoding="utf-8"?>
<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">
    <background android:drawable="@drawable/ic_launcher_THEME_background" />
    <foreground android:drawable="@drawable/ic_launcher_THEME_foreground" />
    <monochrome android:drawable="@drawable/ic_launcher_THEME_monochrome" />
</adaptive-icon>
'@

foreach ($t in $themes) {
    $id = $t.id
    # taustakuva (nodpi, skaalautuu adaptiivisessa kuvakkeessa)
    $bgBmp = Draw-Background 432 $t
    New-Item -ItemType Directory -Force (Join-Path $res "drawable-nodpi") | Out-Null
    $bgBmp.Save((Join-Path $res "drawable-nodpi\ic_launcher_${id}_background.png"), $png)
    $bgBmp.Dispose()

    foreach ($d in $densities.Keys) {
        $px = $densities[$d]
        $dir = Join-Path $res "drawable-$d"
        New-Item -ItemType Directory -Force $dir | Out-Null
        $fg = Draw-Foreground $px $false $t
        $fg.Save((Join-Path $dir "ic_launcher_${id}_foreground.png"), $png)
        $fg.Dispose()
        $mono = Draw-Foreground $px $true $t
        $mono.Save((Join-Path $dir "ic_launcher_${id}_monochrome.png"), $png)
        $mono.Dispose()
    }

    foreach ($d in $legacy.Keys) {
        $c = Compose $legacy[$d] $t
        $dir = Join-Path $res "mipmap-$d"
        $c.Save((Join-Path $dir "ic_launcher_${id}.png"), $png)
        $c.Dispose()
    }

    $xml = $adaptiveXml.Replace("THEME", $id)
    $xmlDir = Join-Path $res "mipmap-anydpi-v26"
    New-Item -ItemType Directory -Force $xmlDir | Out-Null
    [IO.File]::WriteAllText((Join-Path $xmlDir "ic_launcher_${id}.xml"), $xml, (New-Object Text.UTF8Encoding $false))
    Write-Output "OK $id"
}
Write-Output "Valmis"
