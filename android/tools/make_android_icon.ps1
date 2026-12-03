# Luo Etäyhteys-sovelluskuvakkeen EQ16-tyyliin: sinipunainen liukuväritausta, lasinen tiili
# ja neonviivoitettu monitori (kuten EQ16:n aaltoviiva). Käyttö:
#   powershell -ExecutionPolicy Bypass -File android\tools\make_android_icon.ps1
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$res  = Join-Path $root "app\src\main\res"
$Smooth = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$Bicubic = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic

function New-Canvas([int]$px) {
    New-Object System.Drawing.Bitmap $px, $px, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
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

function Get-Color([int]$a, [int]$r, [int]$g, [int]$b) {
    [System.Drawing.Color]::FromArgb($a, $r, $g, $b)
}

# Tausta: tumma liukuväri + kaksi värivaloa (sinen ja violetti), kuten EQ16:ssa
function Draw-Background([int]$px) {
    $bmp = New-Canvas $px
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = $Smooth
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF 0, 0), (New-Object System.Drawing.PointF $px, $px),
        (Get-Color 255 0x0B 0x12 0x2E), (Get-Color 255 0x1A 0x0B 0x38))
    $g.FillRectangle($bg, 0, 0, $px, $px)

    $glows = @(
        @{ cx = 0.22; cy = 0.20; r = 0.62; col = (Get-Color 190 0x22 0xC3 0xFF) },
        @{ cx = 0.82; cy = 0.82; r = 0.58; col = (Get-Color 170 0x8A 0x4D 0xFF) },
        @{ cx = 0.84; cy = 0.18; r = 0.36; col = (Get-Color 110 0xFF 0x4F 0xA0) }
    )
    foreach ($gl in $glows) {
        $R = $gl.r * $px
        $path = New-Object System.Drawing.Drawing2D.GraphicsPath
        $path.AddEllipse([float]($gl.cx * $px - $R), [float]($gl.cy * $px - $R), [float](2 * $R), [float](2 * $R))
        $pgb = New-Object System.Drawing.Drawing2D.PathGradientBrush $path
        $pgb.CenterColor = $gl.col
        $pgb.SurroundColors = [System.Drawing.Color[]]@((Get-Color 0 0 0 0))
        $g.FillPath($pgb, $path)
    }
    $g.Dispose()
    return $bmp
}

# Etualan lasitiili + neonmonitori. $mono = true: vain valkoinen viivapiirros (teemakuvake).
function Draw-Foreground([int]$px, [bool]$mono) {
    $bmp = New-Canvas $px
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = $Smooth
    $g.Clear((Get-Color 0 0 0 0))
    # pienennä koko kuvio keskelle, jotta tumma tausta näkyy pyöreän maskin reunoilla
    $s = 0.80; $c = $px / 2.0
    $g.TranslateTransform([float]$c, [float]$c)
    $g.ScaleTransform([float]$s, [float]$s)
    $g.TranslateTransform([float](-$c), [float](-$c))

    if (-not $mono) {
        # lasitiili: läpikuultava gradientti ja hieno reunus
        $tile = Get-RoundRect (0.22 * $px) (0.22 * $px) (0.56 * $px) (0.56 * $px) (0.13 * $px)
        $tb = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            (New-Object System.Drawing.PointF ([float](0.22 * $px)), ([float](0.22 * $px))),
            (New-Object System.Drawing.PointF ([float](0.78 * $px)), ([float](0.78 * $px))),
            (Get-Color 40 255 255 255), (Get-Color 12 255 255 255))
        $g.FillPath($tb, $tile)
        $edge = New-Object System.Drawing.Pen (Get-Color 70 255 255 255), ([float](0.008 * $px))
        $g.DrawPath($edge, $tile)
    }

    # monitorin piirto: näyttö, varsi ja jalka
    $screen = Get-RoundRect (0.32 * $px) (0.35 * $px) (0.36 * $px) (0.24 * $px) (0.035 * $px)
    $neck = New-Object System.Drawing.Drawing2D.GraphicsPath
    $neck.AddLine([float](0.5 * $px), [float](0.59 * $px), [float](0.5 * $px), [float](0.66 * $px))
    $base = New-Object System.Drawing.Drawing2D.GraphicsPath
    $base.AddLine([float](0.40 * $px), [float](0.665 * $px), [float](0.60 * $px), [float](0.665 * $px))

    $paths = @($screen, $neck, $base)
    $w = 0.016 * $px

    if ($mono) {
        $pen = New-Object System.Drawing.Pen (Get-Color 255 255 255 255), ([float]$w)
        foreach ($p in $paths) { $g.DrawPath($pen, $p) }
    } else {
        # neonhehku: leveämmät, himmeämmät viivat alla, terävä viiva päällä
        $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            (New-Object System.Drawing.PointF ([float](0.32 * $px)), ([float](0.35 * $px))),
            (New-Object System.Drawing.PointF ([float](0.68 * $px)), ([float](0.59 * $px))),
            (Get-Color 255 0x5E 0xE7 0xFF), (Get-Color 255 0xFF 0x4F 0xA0))
        foreach ($mul in @(@{ k = 3.0; a = 35 }, @{ k = 1.9; a = 100 }, @{ k = 1.0; a = 255 })) {
            $gb = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
                (New-Object System.Drawing.PointF ([float](0.32 * $px)), ([float](0.35 * $px))),
                (New-Object System.Drawing.PointF ([float](0.68 * $px)), ([float](0.59 * $px))),
                (Get-Color $mul.a 0x5E 0xE7 0xFF), (Get-Color $mul.a 0xFF 0x4F 0xA0))
            $pen = New-Object System.Drawing.Pen $gb, ([float]($w * $mul.k))
            $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
            foreach ($p in $paths) { $g.DrawPath($pen, $p) }
        }
        # pieni "ikkuna" näytön sisällä, kuten Windows-kuvakkeessa
        $win = Get-RoundRect (0.40 * $px) (0.40 * $px) (0.20 * $px) (0.12 * $px) (0.02 * $px)
        $wb = New-Object System.Drawing.SolidBrush (Get-Color 150 0x0A 0x0E 0x1F)
        $g.FillPath($wb, $win)
    }
    $g.Dispose()
    return $bmp
}

function Compose([int]$px) {
    $out = New-Canvas $px
    $g = [System.Drawing.Graphics]::FromImage($out)
    $g.InterpolationMode = $Bicubic
    $bg = Draw-Background $px
    $g.DrawImage($bg, 0, 0, $px, $px)
    $fg = Draw-Foreground $px $false
    $g.DrawImage($fg, 0, 0, $px, $px)
    $g.Dispose(); $bg.Dispose(); $fg.Dispose()
    return $out
}

$png = [System.Drawing.Imaging.ImageFormat]::Png
$densities = @{ "mdpi" = 108; "hdpi" = 162; "xhdpi" = 216; "xxhdpi" = 324; "xxxhdpi" = 432 }

# Taustakuva (nodpi, skaalautuu adaptiivisessa kuvakkeessa)
$bgBmp = Draw-Background 432
New-Item -ItemType Directory -Force (Join-Path $res "drawable-nodpi") | Out-Null
$bgBmp.Save((Join-Path $res "drawable-nodpi\ic_launcher_background.png"), $png)
$bgBmp.Dispose()

foreach ($d in $densities.Keys) {
    $px = $densities[$d]
    $dir = Join-Path $res "drawable-$d"
    New-Item -ItemType Directory -Force $dir | Out-Null
    $fg = Draw-Foreground $px $false
    $fg.Save((Join-Path $dir "ic_launcher_foreground.png"), $png)
    $fg.Dispose()
    $mono = Draw-Foreground $px $true
    $mono.Save((Join-Path $dir "ic_launcher_monochrome.png"), $png)
    $mono.Dispose()
    Write-Output "OK $d ($px px)"
}

# Vanhat ikonit (mipmap): koko kuva yhdessä
$legacy = @{ "mdpi" = 48; "hdpi" = 72; "xhdpi" = 96; "xxhdpi" = 144; "xxxhdpi" = 192 }
foreach ($d in $legacy.Keys) {
    $c = Compose $legacy[$d]
    $dir = Join-Path $res "mipmap-$d"
    $c.Save((Join-Path $dir "ic_launcher.png"), $png)
    $c.Save((Join-Path $dir "ic_launcher_round.png"), $png)
    $c.Dispose()
}

# Esikatselu projektin ulkopuolelle (tarkistukseen)
$preview = Compose 512
$preview.Save((Join-Path $root "tools\icon_preview.png"), $png)
$preview.Dispose()
Write-Output "Valmis"
