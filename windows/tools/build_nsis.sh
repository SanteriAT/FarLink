#!/usr/bin/env bash
# Rakentaa NSIS-asennusohjelman ja kannettavan exen Linuxilla (tai missä tahansa, jossa on dotnet ja makensis).
# Windowsilla käytä build.ps1:tä (Inno Setup). Tulokset: windows/dist/<versio>-nsis/
#   TFM=net10.0-windows tools/build_nsis.sh   # kohdekehys, jos .NET 11 SDK:ta ei ole
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Etayhteys.csproj | head -1)
out="dist/$version-nsis"
work="obj/nsis/$version"
rm -rf "$work"; mkdir -p "$out" "$work"
# käännös erillisessä kopiossa: kohdekehyksen voi vaihtaa (komentorivin TargetFramework ei riitä WPF-käännökselle)
src="$work/lahde"
mkdir -p "$src"
tar --exclude=./bin --exclude=./obj --exclude=./dist -cf - . | tar -xf - -C "$src"
[ -n "${TFM:-}" ] && sed -i "s#<TargetFramework>.*</TargetFramework>#<TargetFramework>$TFM</TargetFramework>#" "$src/Etayhteys.csproj"
props=(-c Release -r win-x64 --self-contained true -p:DebugType=none -p:EnableWindowsTargeting=true)
dotnet publish "$src/Etayhteys.csproj" "${props[@]}" -o "$work/kansio"
dotnet publish "$src/Etayhteys.csproj" "${props[@]}" -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true \
    -p:EnableCompressionInSingleFile=true -o "$work/kannettava"
cp "$work/kannettava/FarLink.exe" "$out/FarLink-$version.exe"
makensis -V2 -DAppVersion="$version" -DPublishDir="$PWD/$work/kansio" -DAssetsDir="$PWD/Assets" \
    -DInfoFile="$PWD/installer/huomio.txt" -DLicenseFile="$(cd .. && pwd)/LICENSE" -DOutFile="$PWD/$out/FarLink-$version-asennus.exe" installer/nsis/FarLink.nsi
(cd "$out" && sha256sum "FarLink-$version.exe" "FarLink-$version-asennus.exe" > SHA256SUMS.txt)
echo "== Valmis: $out"; ls -la "$out"
