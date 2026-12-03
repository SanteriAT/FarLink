# Rakentaa version kansioon dist\<versio>\:
#   FarLink-<versio>.exe          kannettava ohjelma (yksi tiedosto, ei asennusta)
#   FarLink-<versio>-asennus.exe  asennusohjelma (asentuu rinnakkain muiden versioiden kanssa)
#   FarLink-<versio>-lahdekoodi.zip  lähdekoodi, josta version voi rakentaa uudelleen
# Versio luetaan Etayhteys.csproj-tiedoston <Version>-kentästä. Olemassa olevaa versiota ei koskaan
# korvata: nosta versionumeroa ennen uutta käännöstä.
param([switch]$SallitaanKorvaus)
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

$version = ([xml](Get-Content Etayhteys.csproj -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw "Versionumeroa ei löytynyt Etayhteys.csproj-tiedostosta" }
$out = Join-Path $PSScriptRoot "dist\$version"
if ((Test-Path $out) -and -not $SallitaanKorvaus) {
    throw "Versio $version on jo rakennettu ($out). Nosta <Version>-numeroa Etayhteys.csproj-tiedostossa, jotta vanha versio säilyy vertailua varten."
}
New-Item -ItemType Directory -Force $out | Out-Null
$work = Join-Path $PSScriptRoot "obj\julkaisu\$version"
if (Test-Path $work) { Remove-Item $work -Recurse -Force }

Write-Host "== Rakennetaan versio $version"

# 1) asennettava versio: kansio, jossa .NET on mukana
dotnet publish -c Release -r win-x64 --self-contained true -p:DebugType=none -o "$work\kansio"
if ($LASTEXITCODE -ne 0) { throw "dotnet publish (kansio) epäonnistui" }

# 2) kannettava versio: yksi tiedosto, joka purkaa itsensä ensimmäisellä käynnistyskerralla
dotnet publish -c Release -r win-x64 --self-contained true -p:DebugType=none `
    -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -o "$work\kannettava"
if ($LASTEXITCODE -ne 0) { throw "dotnet publish (kannettava) epäonnistui" }
Copy-Item "$work\kannettava\FarLink.exe" "$out\FarLink-$version.exe" -Force

# 3) asennusohjelma
$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 ei ole asennettu (winget install JRSoftware.InnoSetup)" }
& $iscc /Q "/DAppVersion=$version" "/DPublishDir=$work\kansio" "/DOutDir=$out" "installer\Etayhteys.iss"
if ($LASTEXITCODE -ne 0) { throw "ISCC epäonnistui" }

# 4) lähdekoodi talteen
$src = Join-Path $work "lahdekoodi"
$root = Split-Path $PSScriptRoot -Parent
robocopy $root $src /E /XD bin obj publish dist __pycache__ data .git .vs /XF *.user /NFL /NDL /NJH /NJS /NP | Out-Null
# robocopy: 0–7 onnistui (1 = tiedostoja kopioitu), 8 tai enemmän = virhe
if ($LASTEXITCODE -ge 8) { throw "robocopy epäonnistui (koodi $LASTEXITCODE)" }
Compress-Archive -Path "$src\*" -DestinationPath "$out\FarLink-$version-lahdekoodi.zip" -Force

Remove-Item $work -Recurse -Force
Write-Host "== Valmis: $out"
Get-ChildItem $out | Select-Object Name, @{n = 'Mt'; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize
# Skriptin onnistumisen koodi ei saa jäädä edellisen ulkoisen komennon (robocopy) koodiksi
exit 0
