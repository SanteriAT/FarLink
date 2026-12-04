; FarLink – Inno Setup -asennusohjelma
; Käännä build.ps1:llä, joka välittää version (/DAppVersion=x.y.z) ja julkaisukansion (/DPublishDir=...).
; Jokainen versio asentuu omaan kansioonsa omalla AppId:llä, joten eri versiot voivat olla
; asennettuina rinnakkain ja niitä voi verrata keskenään.

#define AppName "FarLink"
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\publish"
#endif
#ifndef OutDir
  #define OutDir "..\dist\" + AppVersion
#endif
#define AppExe "FarLink.exe"
#define FirewallRule "FarLink " + AppVersion + " (palvelin)"

[Setup]
AppId=FarLink-{#AppVersion}
AppName={#AppName} {#AppVersion}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppName}
AppCopyright=© 2026 Santeri Ala-Turkia. MIT-lisenssi.
DefaultDirName={autopf}\FarLink\{#AppVersion}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableDirPage=no
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19044
OutputDir={#OutDir}
OutputBaseFilename=FarLink-{#AppVersion}-asennus
SetupIconFile=..\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName} {#AppVersion}
VersionInfoVersion={#AppVersion}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
UsedUserAreasWarning=no
; Näytetään ennen asennusta: lähiverkkorajaus, virtuaalinäyttöajuri ja Parsec-huomio (UTF-8 BOM)
; MIT-lisenssi (repon juuren LICENSE) näytetään ennen huomiotekstiä
LicenseFile=..\..\LICENSE
InfoBeforeFile=huomio.txt

[Languages]
Name: "fi"; MessagesFile: "compiler:Languages\Finnish.isl"

[Tasks]
Name: "desktopicon"; Description: "Luo pikakuvake työpöydälle"; GroupDescription: "Pikakuvakkeet:"; Flags: unchecked
Name: "autostart"; Description: "Käynnistä palvelin automaattisesti, kun kirjaudut Windowsiin"; GroupDescription: "Palvelin:"
Name: "service"; Description: "Asenna FarLink-palvelu: etäyhteys toimii myös ennen kirjautumista, lukitusnäytössä ja UAC-kehotteissa (kuten Parsec)"; GroupDescription: "Palvelin:"; Check: IsAdminInstallMode

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon
Name: "{userstartup}\{#AppName} (palvelin)"; Filename: "{app}\{#AppExe}"; Parameters: "--palvelin --pienennetty"; Tasks: autostart

[Run]
; Palvelu käyttää asentajan asetuksia (salasana, säännöt, varmenne) ja vastaanotettujen tiedostojen kansiota
Filename: "{app}\{#AppExe}"; Parameters: "--asenna-palvelu --data ""{userappdata}\FarLink"" --saapuneet ""{userdocs}\FarLink Transfer"""; StatusMsg: "Asennetaan FarLink-palvelu..."; Flags: runhidden waituntilterminated; Tasks: service
Filename: "{app}\{#AppExe}"; Description: "Käynnistä {#AppName} {#AppVersion}"; Flags: nowait postinstall skipifsilent
Filename: "https://github.com/nomi-san/parsec-vdd#-picking-a-driver"; Description: "Avaa virtuaalinäyttöajurin (Parsec VDD) lataussivu"; Flags: shellexec postinstall skipifsilent unchecked; Check: not DriverInstalled
Filename: "https://parsec.app"; Description: "Avaa Parsecin etusivu (lataa Parsec, jos tarvitset yhteyden lähiverkon ulkopuolelta)"; Flags: shellexec postinstall skipifsilent unchecked

[UninstallRun]
; poistaa palvelun vain, jos se kuuluu tähän versioon
Filename: "{app}\{#AppExe}"; Parameters: "--poista-palvelu"; Flags: runhidden waituntilterminated; RunOnceId: "DelService"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""{#FirewallRule}"""; Flags: runhidden; RunOnceId: "DelFirewallRule"

[Code]
{ Parsec VDD on asennettu, jos sen laiteluokka löytyy rekisteristä. }
function DriverInstalled: Boolean;
var
  Names: TArrayOfString;
  I: Integer;
  Desc: String;
begin
  Result := False;
  if RegGetSubkeyNames(HKLM, 'SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}', Names) then
    for I := 0 to GetArrayLength(Names) - 1 do
      if RegQueryStringValue(HKLM, 'SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\' + Names[I], 'DriverDesc', Desc) then
        if Pos('Parsec Virtual Display', Desc) > 0 then
        begin
          Result := True;
          Exit;
        end;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpFinished) and not DriverInstalled then
    WizardForm.FinishedLabel.Caption := WizardForm.FinishedLabel.Caption + #13#10#13#10 +
      'Huom: kohdekoneella tarvitaan Parsec Virtual Display Driver, jotta virtuaalinäyttö voidaan luoda. ' +
      'Asiakaskäyttöön ajuria ei tarvita.';
end;

{ ------------------------------------------------------------------ käynnissä olevat ohjelmat
  Vanha palvelin tai asiakas voi jäädä taustalle, myös aiemmasta versiosta eri kansiosta. Asennusohjelman
  oma CloseApplications ei sulje niitä. Jos ne jäävät käyntiin, uusi palvelin ei käynnisty (portti on varattu)
  ja yhteydet menevät vanhalle koodille. Siksi ne suljetaan ennen asennusta. Asennusohjelma itse ei kuulu joukkoon. }
function PsPath: String;
begin
  Result := ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe');
end;

function AppsRunning: Boolean;
var
  ResultCode: Integer;
begin
  Result := Exec(PsPath,
    '-NoProfile -Command "if (@(Get-Process | Where-Object { ($_.ProcessName -like ''FarLink*'' -or $_.ProcessName -like ''Etayhteys*'') -and $_.ProcessName -notlike ''*asennus*'' }).Count -gt 0) { exit 1 } else { exit 0 }"',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 1);
end;

{ FarLink-palvelu (SYSTEM) pysäytetään ensin, muuten se käynnistäisi palvelinprosessin uudelleen. }
var
  ServiceStopped: Boolean;

function ServiceInstalled: Boolean;
begin
  Result := RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\FarLink');
end;

procedure StopService;
var
  ResultCode: Integer;
begin
  if not ServiceInstalled then Exit;
  if Exec(ExpandConstant('{sys}\net.exe'), 'stop FarLink', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0) then
    ServiceStopped := True;
end;

procedure StopApps;
var
  ResultCode: Integer;
begin
  StopService;
  Exec(PsPath,
    '-NoProfile -Command "Get-Process | Where-Object { ($_.ProcessName -like ''FarLink*'' -or $_.ProcessName -like ''Etayhteys*'') -and $_.ProcessName -notlike ''*asennus*'' } | Stop-Process -Force"',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
  if AppsRunning then
  begin
    if MsgBox('FarLink on käynnissä (myös aiemmasta versiosta). Se pitää sulkea ennen asennusta, ' +
              'muuten uusi palvelin ei käynnisty ja yhteydet voivat mennä vanhalle versiolle.' + #13#10#13#10 +
              'Suljetaanko ohjelmat nyt? Mahdolliset käynnissä olevat etäyhteydet katkeavat.',
              mbConfirmation, MB_YESNO) = IDYES then
    begin
      StopApps;
      Sleep(1000);
      if AppsRunning then
      begin
        MsgBox('Ohjelmaa ei saatu suljettua. Sulje se itse ja aloita asennus uudelleen.', mbError, MB_OK);
        Result := False;
      end;
    end
    else
    begin
      MsgBox('Asennus peruttiin. Sulje ohjelma ja aloita asennus uudelleen.', mbError, MB_OK);
      Result := False;
    end;
  end;
end;

{ ------------------------------------------------------------------ aiemmat versiot
  Etsii muut asennetut versiot (FarLink-<versio> sekä 1.1.0:aa edeltänyt versioton asennus)
  ja tarjoaa niiden poistamista asennuksen jälkeen. Oletuksena mitään ei poisteta, koska
  versiot voivat olla rinnakkain vertailua varten. Hiljaisessa asennuksessa kaikki muut
  versiot poistetaan parametrilla /POISTAVANHAT=1. }
const
  UninstKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall';
  LegacyAppId = '{6E3B1C52-8F44-4B7A-9D1E-2A7C5F0E9B31}_is1';

var
  OldPage: TInputOptionWizardPage;
  OldNames, OldUninst, OldKeys: TArrayOfString;

procedure FindVersions(RootKey: Integer; Scope: String);
var
  Keys: TArrayOfString;
  I, N: Integer;
  K, Name, Ver, Un: String;
begin
  if not RegGetSubkeyNames(RootKey, UninstKey, Keys) then Exit;
  for I := 0 to GetArrayLength(Keys) - 1 do
  begin
    K := Keys[I];
    if (((Pos('FarLink-', K) = 1) or (Pos('Etayhteys-', K) = 1)) and (CompareText(K, 'FarLink-{#AppVersion}_is1') <> 0) and (CompareText(K, 'Etayhteys-{#AppVersion}_is1') <> 0)) or (CompareText(K, LegacyAppId) = 0) then
      if RegQueryStringValue(RootKey, UninstKey + '\' + K, 'UninstallString', Un) then
      begin
        { nimi muodostetaan versionumerosta: Windows voi lisätä näyttönimeen omia tarkenteitaan }
        if not RegQueryStringValue(RootKey, UninstKey + '\' + K, 'DisplayVersion', Ver) then Ver := '?';
        Name := '{#AppName} ' + Ver;
        if CompareText(K, LegacyAppId) = 0 then Name := Name + ', vanha asennustapa';
        N := GetArrayLength(OldNames);
        SetArrayLength(OldNames, N + 1);
        SetArrayLength(OldUninst, N + 1);
        SetArrayLength(OldKeys, N + 1);
        OldKeys[N] := K;
        OldNames[N] := Name + ' (' + Scope + ')';
        OldUninst[N] := RemoveQuotes(Un);
      end;
  end;
end;

procedure InitializeWizard;
var
  I: Integer;
  RemoveAll: Boolean;
begin
  FindVersions(HKCU, 'vain tämä käyttäjä');
  FindVersions(HKLM32, 'kaikki käyttäjät');
  if IsWin64 then FindVersions(HKLM64, 'kaikki käyttäjät');
  OldPage := CreateInputOptionPage(wpSelectTasks,
    'Aiemmat versiot',
    'Poistetaanko muut asennetut versiot?',
    'Tälle koneelle on asennettu myös alla luetellut versiot. Valitut versiot poistetaan ennen uuden version asennusta. ' +
    'Poista rasti, jos haluat pitää version rinnakkain uuden kanssa.' + #13#10#13#10 +
    'Asetukset (säännöt, salasana, tunnetut palvelimet ja teema) säilyvät.',
    False, False);
  RemoveAll := ExpandConstant('{param:POISTAVANHAT|1}') <> '0'; { oletus: aiemmat versiot poistetaan }
  for I := 0 to GetArrayLength(OldNames) - 1 do
  begin
    OldPage.Add(OldNames[I]);
    OldPage.Values[I] := RemoveAll;
  end;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = OldPage.ID) and (GetArrayLength(OldNames) = 0);
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
var
  I: Integer;
  Removed: String;
begin
  Result := MemoDirInfo;
  if MemoTasksInfo <> '' then Result := Result + NewLine + NewLine + MemoTasksInfo;
  Removed := '';
  for I := 0 to GetArrayLength(OldNames) - 1 do
    if OldPage.Values[I] then Removed := Removed + NewLine + Space + OldNames[I];
  if Removed <> '' then Result := Result + NewLine + NewLine + 'Poistetaan ennen asennusta:' + Removed;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  I, Code: Integer;
  Params: String;
begin
  if CurStep = ssPostInstall then
  begin
    { palvelu pysäytettiin asennuksen ajaksi, eikä sitä asennettu uudelleen tähän versioon: käynnistetään se taas }
    if ServiceStopped and not WizardIsTaskSelected('service') and ServiceInstalled then
      Exec(ExpandConstant('{sys}\net.exe'), 'start FarLink', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Exit;
  end;
  { aiemmat versiot poistetaan ennen tiedostojen kopiointia: niiden poisto ei voi viedä uuden version
    pikakuvakkeita (sama nimi) tai palvelua }
  if CurStep <> ssInstall then Exit;
  for I := 0 to GetArrayLength(OldNames) - 1 do
    if OldPage.Values[I] then
    begin
      WizardForm.StatusLabel.Caption := 'Poistetaan ' + OldNames[I] + '...';
      Log('Poistetaan: ' + OldNames[I] + ' (' + OldUninst[I] + ')');
      { NSIS-poisto odottaa vain, jos se ajetaan paikallaan (_?=) }
      if Copy(OldKeys[I], Length(OldKeys[I]) - 4, 5) = '-nsis' then
        Params := '/S _?=' + RemoveBackslash(ExtractFileDir(OldUninst[I]))
      else
        Params := '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART';
      { ShellExec: kaikille käyttäjille asennetun version poisto voi vaatia järjestelmänvalvojan hyväksynnän }
      if not ShellExec('', OldUninst[I], Params, '', SW_HIDE, ewWaitUntilTerminated, Code) then
        MsgBox('Version "' + OldNames[I] + '" poisto ei onnistunut: ' + SysErrorMessage(Code) + #13#10 +
               'Voit poistaa sen myöhemmin kohdasta Asetukset > Sovellukset.', mbError, MB_OK)
      else if Code <> 0 then
        Log('Poisto palautti koodin ' + IntToStr(Code))
      else if Copy(OldKeys[I], Length(OldKeys[I]) - 4, 5) = '-nsis' then
        { paikallaan ajettu NSIS-poisto ei voi poistaa itseään: kansio poistetaan tässä }
        DelTree(RemoveBackslash(ExtractFileDir(OldUninst[I])), True, True, True);
    end;
end;
