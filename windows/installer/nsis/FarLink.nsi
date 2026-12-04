; FarLink – NSIS-asennusohjelma. Vastaa installer\Etayhteys.iss:n toimintoja, mutta sen voi kääntää myös
; Linuxilla (makensis), jossa Inno Setup ei toimi. Rakennus: windows/tools/build_nsis.sh tai
; makensis -DAppVersion=x.y.z -DPublishDir=<dotnet publish -kansio> -DAssetsDir=..\..\Assets
;          -DInfoFile=..\huomio.txt -DOutFile=FarLink-x.y.z-asennus.exe FarLink.nsi
;          (-DLicenseFile=<LICENSE>, oletus: repon juuren LICENSE)
; Aiemmat versiot poistetaan ennen asennusta (oletuksena kaikki; sivulla voi jättää versioita rinnakkain).
; Hiljainen asennus: /S (poistaa aiemmat versiot), ja ilman poistoa: /S /POISTAVANHAT=0
Unicode true
ManifestDPIAware true
SetCompressor /SOLID lzma
RequestExecutionLevel admin

!define AppName "FarLink"
!ifndef LicenseFile
  !define LicenseFile "${__FILEDIR__}\..\..\..\LICENSE"
!endif
!define AppExe "FarLink.exe"
!define UninstKey "Software\Microsoft\Windows\CurrentVersion\Uninstall\FarLink-${AppVersion}-nsis"
!define FirewallRule "FarLink ${AppVersion} (palvelin)"

!include "MUI2.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!include "FileFunc.nsh"
!include "LogicLib.nsh"
!include "nsDialogs.nsh"
!include "WordFunc.nsh"

Name "${AppName} ${AppVersion}"
OutFile "${OutFile}"
InstallDir "$PROGRAMFILES64\FarLink\${AppVersion}"
BrandingText "${AppName} ${AppVersion}"
VIProductVersion "${AppVersion}.0"
VIAddVersionKey "ProductName" "${AppName}"
VIAddVersionKey "ProductVersion" "${AppVersion}"
VIAddVersionKey "FileVersion" "${AppVersion}"
VIAddVersionKey "FileDescription" "${AppName} ${AppVersion} – asennus"
VIAddVersionKey "LegalCopyright" "© 2026 Santeri Ala-Turkia. MIT-lisenssi."

!define MUI_ICON "${AssetsDir}\app.ico"
!define MUI_UNICON "${AssetsDir}\app.ico"
!define MUI_ABORTWARNING
!define MUI_COMPONENTSPAGE_NODESC

!insertmacro MUI_PAGE_WELCOME
!define MUI_PAGE_HEADER_TEXT "Lisenssi"
!define MUI_PAGE_HEADER_SUBTEXT "${AppName} on julkaistu MIT-lisenssillä."
!define MUI_LICENSEPAGE_TEXT_TOP "MIT-lisenssi (alkuperäinen englanninkielinen teksti)"
!define MUI_LICENSEPAGE_TEXT_BOTTOM "${AppName}ia saa käyttää, muokata ja jakaa vapaasti, kunhan tekijänoikeus- ja lisenssiteksti säilyvät mukana. Ohjelma toimitetaan sellaisenaan ilman takuuta. Jatka painamalla Hyväksyn."
!insertmacro MUI_PAGE_LICENSE "${LicenseFile}"
!define MUI_PAGE_HEADER_TEXT "Ennen asennusta"
!define MUI_PAGE_HEADER_SUBTEXT "Lue nämä tiedot ennen kuin jatkat."
!define MUI_LICENSEPAGE_TEXT_TOP "Lähiverkkokäyttö, virtuaalinäyttöajuri ja Parsec"
!define MUI_LICENSEPAGE_BUTTON "Seuraava >"
!define MUI_LICENSEPAGE_TEXT_BOTTOM "Jatka painamalla Seuraava."
!insertmacro MUI_PAGE_LICENSE "${InfoFile}"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
Page custom OldPageCreate OldPageLeave
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\${AppExe}"
!define MUI_FINISHPAGE_RUN_TEXT "Käynnistä ${AppName}"
!define MUI_FINISHPAGE_TEXT "${AppName} ${AppVersion} on asennettu.$\r$\n$\r$\nHuom: kohdekoneella tarvitaan Parsec Virtual Display Driver, jotta virtuaalinäyttö voidaan luoda. Asiakaskäyttöön ajuria ei tarvita."
!define MUI_FINISHPAGE_LINK "Virtuaalinäyttöajurin (Parsec VDD) lataussivu"
!define MUI_FINISHPAGE_LINK_LOCATION "https://github.com/nomi-san/parsec-vdd#-picking-a-driver"
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "Finnish"

Var ServiceStopped
Var OldCount      ; muiden asennettujen versioiden määrä (tiedot: $PLUGINSDIR\vanhat.ini)
Var Log           ; asennusloki (asennusloki.txt asennuskansiossa): aiempien versioiden poiston vaiheet

!define LegacyAppId "{6E3B1C52-8F44-4B7A-9D1E-2A7C5F0E9B31}_is1"
!define UninstRoot "Software\Microsoft\Windows\CurrentVersion\Uninstall"
; versioton Käynnistä-valikon kuvake on sen version, joka loi sen viimeksi (poisto ei vie toisen version kuvaketta)
!define OwnerKey "Software\FarLink"

; ------------------------------------------------------------------ käynnissä olevat ohjelmat
; Vanha palvelin tai asiakas (myös toisesta versiosta) varaisi portin, joten ne suljetaan ennen asennusta.
!define PsFilter "($$_.ProcessName -like 'FarLink*' -or $$_.ProcessName -like 'Etayhteys*') -and $$_.ProcessName -notlike '*asennus*' -and $$_.ProcessName -notlike 'poista-asennus*'"

Function AppsRunning
  nsExec::Exec `"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -Command "if (@(Get-Process | Where-Object { ${PsFilter} }).Count -gt 0) { exit 1 } else { exit 0 }"`
  Pop $0
FunctionEnd

Function StopService
  ; FarLink-palvelu (SYSTEM) pysäytetään ensin, muuten se käynnistäisi palvelinprosessin uudelleen
  SetRegView 64
  ClearErrors
  ReadRegStr $1 HKLM "SYSTEM\CurrentControlSet\Services\FarLink" "ImagePath"
  ${IfNot} ${Errors}
    nsExec::Exec `"$SYSDIR\net.exe" stop FarLink`
    Pop $1
    ${If} $1 == 0
      StrCpy $ServiceStopped 1
    ${EndIf}
  ${EndIf}
FunctionEnd

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "${AppName} vaatii 64-bittisen Windowsin."
    Abort
  ${EndIf}
  ${IfNot} ${AtLeastWin10}
  ${OrIfNot} ${AtLeastBuild} 19044
    MessageBox MB_ICONSTOP "${AppName} vaatii Windows 10 21H2:n tai uudemman."
    Abort
  ${EndIf}
  StrCpy $ServiceStopped 0
  InitPluginsDir
  StrCpy $OldCount 0
  SetRegView 64
  SetShellVarContext current
  StrCpy $R8 "vain tämä käyttäjä"
  StrCpy $R9 "current"
  StrCpy $R6 "64"
  Call FindVersions
  SetShellVarContext all
  StrCpy $R8 "kaikki käyttäjät"
  StrCpy $R9 "all"
  Call FindVersions
  SetRegView 32
  StrCpy $R6 "32"
  Call FindVersions
  SetRegView 64
  ; /POISTAVANHAT=0: aiempia versioita ei poisteta (oletus: kaikki poistetaan)
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/POISTAVANHAT=" $1
  ${IfNot} ${Errors}
  ${AndIf} $1 == "0"
    StrCpy $2 1
    ${DoWhile} $2 <= $OldCount
      WriteINIStr "$PLUGINSDIR\vanhat.ini" "$2" "Sel" "0"
      IntOp $2 $2 + 1
    ${Loop}
  ${EndIf}
  Call AppsRunning
  ${If} $0 == 1
    MessageBox MB_YESNO|MB_ICONQUESTION "FarLink on käynnissä (myös aiemmasta versiosta). Se pitää sulkea ennen asennusta, muuten uusi palvelin ei käynnisty ja yhteydet voivat mennä vanhalle versiolle.$\r$\n$\r$\nSuljetaanko ohjelmat nyt? Mahdolliset käynnissä olevat etäyhteydet katkeavat." /SD IDYES IDYES close
    MessageBox MB_ICONSTOP "Asennus peruttiin. Sulje ohjelma ja aloita asennus uudelleen."
    Abort
  close:
    Call StopService
    nsExec::Exec `"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -Command "Get-Process | Where-Object { ${PsFilter} } | Stop-Process -Force"`
    Pop $0
    Sleep 1000
    Call AppsRunning
    ${If} $0 == 1
      MessageBox MB_ICONSTOP "Ohjelmaa ei saatu suljettua. Sulje se itse ja aloita asennus uudelleen."
      Abort
    ${EndIf}
  ${EndIf}
FunctionEnd

; ------------------------------------------------------------------ aiemmat versiot
; Etsii muut asennetut versiot (Inno Setup: FarLink-<versio>_is1, NSIS: FarLink-<versio>-nsis, vanhat Etayhteys-
; ja versioton asennus). Oletuksena ne kaikki poistetaan ennen asennusta; sivulla voi jättää versioita rinnakkain.
; Lukee SHCTX:n (HKCU tai HKLM) nykyisen rekisterinäkymän. $R8 = laajuuden teksti, $R9 = current/all, $R6 = 32/64.
Function FindVersions
  StrCpy $0 0
  ${Do}
    EnumRegKey $1 SHCTX "${UninstRoot}" $0
    ${If} $1 == ""
      ${Break}
    ${EndIf}
    IntOp $0 $0 + 1
    StrCpy $2 $1 8
    StrCpy $3 $1 10
    ${If} $2 == "FarLink-"
    ${OrIf} $3 == "Etayhteys-"
    ${OrIf} $1 == "${LegacyAppId}"
      ${If} $1 != "FarLink-${AppVersion}-nsis"
      ${AndIf} $1 != "FarLink-${AppVersion}_is1"
        ClearErrors
        ReadRegStr $4 SHCTX "${UninstRoot}\$1" "UninstallString"
        ${IfNot} ${Errors}
        ${AndIf} $4 != ""
          ReadRegStr $5 SHCTX "${UninstRoot}\$1" "DisplayVersion"
          ${If} $5 == ""
            StrCpy $5 "?"
          ${EndIf}
          ReadRegStr $6 SHCTX "${UninstRoot}\$1" "InstallLocation"
          StrCpy $7 "${AppName} $5"
          ${If} $1 == "${LegacyAppId}"
            StrCpy $7 "$7, vanha asennustapa"
          ${EndIf}
          ; sama asennus voi näkyä useammassa näkymässä: ei lisätä kahdesti
          StrCpy $8 1
          StrCpy $9 0
          ${DoWhile} $8 <= $OldCount
            ReadINIStr $R7 "$PLUGINSDIR\vanhat.ini" "$8" "Cmd"
            ${If} $R7 == $4
              StrCpy $9 1
            ${EndIf}
            IntOp $8 $8 + 1
          ${Loop}
          ${If} $9 == 0
            IntOp $OldCount $OldCount + 1
            WriteINIStr "$PLUGINSDIR\vanhat.ini" "$OldCount" "Name" "$7 ($R8)"
            WriteINIStr "$PLUGINSDIR\vanhat.ini" "$OldCount" "Ver" "$5"
            WriteINIStr "$PLUGINSDIR\vanhat.ini" "$OldCount" "Cmd" "$4"
            WriteINIStr "$PLUGINSDIR\vanhat.ini" "$OldCount" "Key" "$1"
            WriteINIStr "$PLUGINSDIR\vanhat.ini" "$OldCount" "Loc" "$6"
            WriteINIStr "$PLUGINSDIR\vanhat.ini" "$OldCount" "Ctx" "$R9"
            WriteINIStr "$PLUGINSDIR\vanhat.ini" "$OldCount" "View" "$R6"
            WriteINIStr "$PLUGINSDIR\vanhat.ini" "$OldCount" "Sel" "1"
          ${EndIf}
        ${EndIf}
      ${EndIf}
    ${EndIf}
  ${Loop}
FunctionEnd

Function OldPageCreate
  ${If} $OldCount == 0
    Abort ; ei muita versioita: sivu ohitetaan
  ${EndIf}
  !insertmacro MUI_HEADER_TEXT "Aiemmat versiot" "Nämä versiot poistetaan ennen asennusta"
  nsDialogs::Create 1018
  Pop $0
  ${NSD_CreateLabel} 0 0 100% 44u "Tälle koneelle on asennettu myös alla luetellut versiot. Valitut versiot poistetaan ennen uuden version asennusta. Poista rasti, jos haluat pitää version rinnakkain uuden kanssa.$\r$\n$\r$\nAsetukset (säännöt, salasana, tunnetut palvelimet ja teema) säilyvät."
  Pop $0
  StrCpy $1 1
  StrCpy $2 50
  ${DoWhile} $1 <= $OldCount
    ReadINIStr $3 "$PLUGINSDIR\vanhat.ini" "$1" "Name"
    ${NSD_CreateCheckbox} 0 $2u 100% 12u "$3"
    Pop $4
    ReadINIStr $5 "$PLUGINSDIR\vanhat.ini" "$1" "Sel"
    ${If} $5 == "1"
      ${NSD_Check} $4
    ${EndIf}
    WriteINIStr "$PLUGINSDIR\vanhat.ini" "$1" "Hwnd" "$4"
    IntOp $1 $1 + 1
    IntOp $2 $2 + 14
  ${Loop}
  nsDialogs::Show
FunctionEnd

Function OldPageLeave
  StrCpy $1 1
  ${DoWhile} $1 <= $OldCount
    ReadINIStr $4 "$PLUGINSDIR\vanhat.ini" "$1" "Hwnd"
    ${NSD_GetState} $4 $5
    ${If} $5 == ${BST_CHECKED}
      WriteINIStr "$PLUGINSDIR\vanhat.ini" "$1" "Sel" "1"
    ${Else}
      WriteINIStr "$PLUGINSDIR\vanhat.ini" "$1" "Sel" "0"
    ${EndIf}
    IntOp $1 $1 + 1
  ${Loop}
FunctionEnd

; Poistaa lainausmerkit polun ympäriltä: $0 sisään ja ulos.
Function StripQuotes
  StrCpy $1 $0 1
  ${If} $1 == '"'
    StrCpy $0 $0 "" 1
    StrCpy $1 $0 1 -1
    ${If} $1 == '"'
      StrCpy $0 $0 -1
    ${EndIf}
  ${EndIf}
FunctionEnd

; Kirjoittaa rivin asennuslokiin ja asennusikkunaan: Push "teksti"
Function WriteLog
  Exch $0
  DetailPrint "$0"
  ${If} $Log != ""
    FileWrite $Log "$0$\r$\n"
  ${EndIf}
  Pop $0
FunctionEnd
!macro Log text
  Push "${text}"
  Call WriteLog
!macroend

; Poistaa yhden aiemman version: ensin sen oma poisto-ohjelma, ja jos asennus jäi silti rekisteriin
; (poisto-ohjelma puuttui tai epäonnistui), sen kansio, pikakuvakkeet ja rekisteritieto poistetaan suoraan.
; $R1 = rivin numero tiedostossa vanhat.ini
Function RemoveOld
  ReadINIStr $R3 "$PLUGINSDIR\vanhat.ini" "$R1" "Name"
  ReadINIStr $0  "$PLUGINSDIR\vanhat.ini" "$R1" "Cmd"
  ReadINIStr $R4 "$PLUGINSDIR\vanhat.ini" "$R1" "Key"
  ReadINIStr $R5 "$PLUGINSDIR\vanhat.ini" "$R1" "Loc"
  ReadINIStr $R6 "$PLUGINSDIR\vanhat.ini" "$R1" "Ctx"
  ReadINIStr $R7 "$PLUGINSDIR\vanhat.ini" "$R1" "View"
  ReadINIStr $R8 "$PLUGINSDIR\vanhat.ini" "$R1" "Ver"
  Call StripQuotes
  !insertmacro Log "Poistetaan $R3: $0"
  ${GetParent} $0 $R9 ; poisto-ohjelman kansio = asennuskansio
  ${If} $R5 == ""
    StrCpy $R5 $R9
  ${EndIf}
  StrCpy $R2 $R5 1 -1 ; Inno Setup tallentaa kansion kenoviivan kanssa
  ${If} $R2 == "\"
    StrCpy $R5 $R5 -1
  ${EndIf}

  ${If} ${FileExists} "$0"
    StrCpy $R2 $R4 5 -5
    ClearErrors
    ${If} $R2 == "-nsis"
      ; NSIS-poisto odottaa vain, jos se ajetaan paikallaan (_?=)
      ExecWait '"$0" /S _?=$R9' $R2
    ${Else}
      ExecWait '"$0" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART' $R2
    ${EndIf}
    ${If} ${Errors}
      !insertmacro Log "  poisto-ohjelmaa ei voitu käynnistää"
    ${Else}
      !insertmacro Log "  poisto-ohjelma palautti koodin $R2"
    ${EndIf}
    Sleep 500
  ${Else}
    !insertmacro Log "  poisto-ohjelmaa ei löydy"
  ${EndIf}

  ; jäikö asennus rekisteriin?
  ${If} $R7 == "32"
    SetRegView 32
  ${Else}
    SetRegView 64
  ${EndIf}
  ${If} $R6 == "current"
    SetShellVarContext current
  ${Else}
    SetShellVarContext all
  ${EndIf}
  ClearErrors
  ReadRegStr $R2 SHCTX "${UninstRoot}\$R4" "UninstallString"
  ${IfNot} ${Errors}
    !insertmacro Log "  asennus jäi rekisteriin: poistetaan suoraan"
    ; palvelu poistetaan vain, jos se kuuluu tähän vanhaan versioon (ohjelma tarkistaa sen itse)
    ${If} ${FileExists} "$R5\${AppExe}"
      nsExec::Exec `"$R5\${AppExe}" --poista-palvelu`
      Pop $R2
    ${EndIf}
    nsExec::Exec `"$SYSDIR\netsh.exe" advfirewall firewall delete rule name="FarLink $R8 (palvelin)"`
    Pop $R2
    DeleteRegKey SHCTX "${UninstRoot}\$R4"
  ${EndIf}
  ; kansio (vain FarLink- tai Etayhteys-kansio, ei koskaan tämän version kansio)
  ${If} $R5 != ""
  ${AndIf} $R5 != $INSTDIR
  ${AndIf} ${FileExists} "$R5\*.*"
    ClearErrors
    ${WordFind} "$R5" "FarLink" "E+1{" $R2
    ${If} ${Errors}
      ClearErrors
      ${WordFind} "$R5" "Etayhteys" "E+1{" $R2
    ${EndIf}
    ${IfNot} ${Errors}
      RMDir /r "$R5"
      ${GetParent} $R5 $R2
      RMDir "$R2" ; yläkansio, jos se jäi tyhjäksi
      ${If} ${FileExists} "$R5\*.*"
        !insertmacro Log "  kansiota $R5 ei saatu kokonaan poistettua"
      ${Else}
        !insertmacro Log "  kansio $R5 poistettu"
      ${EndIf}
    ${EndIf}
  ${EndIf}
  ; vanhojen versioiden versionumerolliset pikakuvakkeet
  SetShellVarContext all
  Delete "$SMPROGRAMS\${AppName} $R8.lnk"
  Delete "$DESKTOP\${AppName} $R8.lnk"
  SetShellVarContext current
  Delete "$SMPROGRAMS\${AppName} $R8.lnk"
  Delete "$DESKTOP\${AppName} $R8.lnk"
  Delete "$SMSTARTUP\${AppName} $R8 (palvelin).lnk"
  SetRegView 64
FunctionEnd

; ------------------------------------------------------------------ osat
Section "-aiemmat versiot"
  ; ennen tiedostojen kopiointia: vanhat versiot eivät voi poistaa uuden version pikakuvakkeita tai palvelua
  CreateDirectory "$INSTDIR"
  FileOpen $Log "$INSTDIR\asennusloki.txt" w
  !insertmacro Log "${AppName} ${AppVersion}: aiempia versioita löytyi $OldCount"
  StrCpy $R1 1
  ${DoWhile} $R1 <= $OldCount
    ReadINIStr $R2 "$PLUGINSDIR\vanhat.ini" "$R1" "Sel"
    ${If} $R2 == "1"
      Call RemoveOld
    ${Else}
      ReadINIStr $R3 "$PLUGINSDIR\vanhat.ini" "$R1" "Name"
      !insertmacro Log "Jätetään rinnakkain: $R3"
    ${EndIf}
    IntOp $R1 $R1 + 1
  ${Loop}
  SetShellVarContext all
  SetRegView 64
SectionEnd

Section "${AppName} ${AppVersion}" SecMain
  SectionIn RO
  SetShellVarContext all
  SetRegView 64
  SetOutPath "$INSTDIR"
  File /r "${PublishDir}\*"
  File "/oname=LICENSE.txt" "${LicenseFile}"
  WriteUninstaller "$INSTDIR\poista-asennus.exe"
  CreateShortCut "$SMPROGRAMS\${AppName}.lnk" "$INSTDIR\${AppExe}"
  WriteRegStr HKLM "${OwnerKey}" "Pikakuvakkeet" "$INSTDIR"

  WriteRegStr HKLM "${UninstKey}" "DisplayName" "${AppName} ${AppVersion}"
  WriteRegStr HKLM "${UninstKey}" "DisplayVersion" "${AppVersion}"
  WriteRegStr HKLM "${UninstKey}" "Publisher" "${AppName}"
  WriteRegStr HKLM "${UninstKey}" "DisplayIcon" "$INSTDIR\${AppExe}"
  WriteRegStr HKLM "${UninstKey}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UninstKey}" "UninstallString" '"$INSTDIR\poista-asennus.exe"'
  WriteRegStr HKLM "${UninstKey}" "QuietUninstallString" '"$INSTDIR\poista-asennus.exe" /S'
  WriteRegDWORD HKLM "${UninstKey}" "NoModify" 1
  WriteRegDWORD HKLM "${UninstKey}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  IntFmt $0 "0x%08X" $0
  WriteRegDWORD HKLM "${UninstKey}" "EstimatedSize" "$0"
SectionEnd

Section /o "Luo pikakuvake työpöydälle" SecDesktop
  SetShellVarContext current
  CreateShortCut "$DESKTOP\${AppName}.lnk" "$INSTDIR\${AppExe}"
SectionEnd

Section "Käynnistä palvelin automaattisesti, kun kirjaudut Windowsiin" SecAutostart
  SetShellVarContext current
  CreateShortCut "$SMSTARTUP\${AppName} (palvelin).lnk" "$INSTDIR\${AppExe}" "--palvelin --pienennetty"
SectionEnd

Section "Asenna FarLink-palvelu: etäyhteys toimii myös ennen kirjautumista, lukitusnäytössä ja UAC-kehotteissa (kuten Parsec)" SecService
  ; palvelu käyttää asentajan asetuksia (salasana, säännöt, varmenne) ja vastaanotettujen tiedostojen kansiota
  SetShellVarContext current
  !insertmacro Log "Asennetaan FarLink-palvelu..."
  nsExec::ExecToLog `"$INSTDIR\${AppExe}" --asenna-palvelu --data "$APPDATA\FarLink" --saapuneet "$DOCUMENTS\FarLink Transfer"`
  Pop $0
  ${If} $0 != 0
    !insertmacro Log "  palvelun asennus palautti koodin $0"
    MessageBox MB_ICONEXCLAMATION "FarLink-palvelun asennus ei onnistunut (koodi $0). Voit ottaa palvelun käyttöön myöhemmin ohjelman Palvelin-välilehdeltä." /SD IDOK
  ${EndIf}
SectionEnd

Section "-palvelu takaisin"
  ; palvelu pysäytettiin asennuksen ajaksi, eikä sitä asennettu uudelleen: käynnistetään se taas (jos se on yhä olemassa)
  ${If} $ServiceStopped == 1
  ${AndIfNot} ${SectionIsSelected} ${SecService}
    nsExec::Exec `"$SYSDIR\net.exe" start FarLink`
    Pop $0
  ${EndIf}
  ${If} $Log != ""
    FileClose $Log
    StrCpy $Log ""
  ${EndIf}
SectionEnd

; ------------------------------------------------------------------ asennuksen poisto
Function un.onInit
  ; Inno Setup -versiot poistavat muut versiot parametrilla /VERYSILENT
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/VERYSILENT" $1
  ${IfNot} ${Errors}
    SetSilent silent
  ${EndIf}
  SetRegView 64
FunctionEnd

Section "Uninstall"
  SetRegView 64
  ; poistaa palvelun vain, jos se kuuluu tähän versioon
  nsExec::Exec `"$INSTDIR\${AppExe}" --poista-palvelu`
  Pop $0
  nsExec::Exec `"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -Command "Get-Process | Where-Object { $$_.Path -like '$INSTDIR\*' } | Stop-Process -Force"`
  Pop $0
  Sleep 500
  nsExec::Exec `"$SYSDIR\netsh.exe" advfirewall firewall delete rule name="${FirewallRule}"`
  Pop $0

  ; versiottomat pikakuvakkeet vain, jos tämä versio loi ne viimeksi
  ReadRegStr $0 HKLM "${OwnerKey}" "Pikakuvakkeet"
  ${If} $0 == $INSTDIR
    SetShellVarContext all
    Delete "$SMPROGRAMS\${AppName}.lnk"
    SetShellVarContext current
    Delete "$DESKTOP\${AppName}.lnk"
    Delete "$SMSTARTUP\${AppName} (palvelin).lnk"
    DeleteRegValue HKLM "${OwnerKey}" "Pikakuvakkeet"
    DeleteRegKey /ifempty HKLM "${OwnerKey}"
  ${EndIf}
  ; aiempien versioiden tapa: versionumerollinen pikakuvake
  SetShellVarContext all
  Delete "$SMPROGRAMS\${AppName} ${AppVersion}.lnk"
  SetShellVarContext current
  Delete "$DESKTOP\${AppName} ${AppVersion}.lnk"
  Delete "$SMSTARTUP\${AppName} ${AppVersion} (palvelin).lnk"

  RMDir /r "$INSTDIR"
  RMDir "$PROGRAMFILES64\FarLink"
  DeleteRegKey HKLM "${UninstKey}"
SectionEnd
