; Kingdom Hearts Union χ Dark Road - PC launcher
; Inno Setup 6 script. Build: ..\make-release.ps1 (publishes the launcher, then runs ISCC with /DSrcExe=...)
; The installer contains only our own work. The player supplies APK + OBB files; win.apk is downloaded from GitHub.

#define AppName      "KH Union χ Dark Road"
#define AppVersion   "1.0"
#define AppPublisher "BidiZar"
#define AppURL       "https://github.com/BidiZar/kh-darkroad-pc"
#define ExeName      "KH DarkRoad.exe"
#ifndef SrcExe
  #define SrcExe     "bin\KH DarkRoad.exe"
#endif
#define WinApkUrl    "https://github.com/israel2176/win.apk/releases/download/v1.1.0/Win.apk-windows-x64.zip"
#define WinApkSha    "1ee6d70e05128d6c20ba201f49b50faaf0322a23045db098c80504050989698b"
#define WinApkZip    "Win.apk-windows-x64.zip"
#define Pkg          "com.square_enix.android_googleplay.khuxww"
#define PkgJp        "com.square_enix.android_googleplay.khuxjp"

[Setup]
AppId={{5C1E7A2B-8D44-4F1B-9A63-2E7B0D4C91F7}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} Launcher {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}/issues
AppUpdatesURL={#AppURL}/releases
VersionInfoVersion={#AppVersion}.0.0
VersionInfoDescription={#AppName} Launcher Setup
; retro look: classic wizard at original size
WizardStyle=classic
WizardSizePercent=100
WizardImageFile=assets\wizard-side-100.bmp,assets\wizard-side-200.bmp
WizardSmallImageFile=assets\wizard-small-100.bmp,assets\wizard-small-200.bmp
WizardImageStretch=no
SetupIconFile=assets\launcher.ico
DisableWelcomePage=no
DisableReadyPage=no
DisableProgramGroupPage=yes
DefaultDirName={autopf}\KH DarkRoad
UsePreviousAppDir=yes
DirExistsWarning=no
UninstallDisplayName={#AppName} Launcher
UninstallDisplayIcon={app}\{#ExeName}
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
; language versions, win.apk and (on another drive) copies of the game files
ExtraDiskSpaceRequired=4500000000
OutputDir=..\..\dist
OutputBaseFilename=KH-DarkRoad-Setup-v{#AppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
ShowLanguageDialog=yes
LanguageDetectionMethod=uilanguage
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "german";  MessagesFile: "compiler:Languages\German.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
german.WelcomeLabel2=Dieser Assistent installiert den PC-Launcher für Kingdom Hearts Union χ Dark Road (Version 5.0.1).%n%nDu brauchst nur deine eigenen Spieldateien: die APK und die beiden OBB-Dateien. Deutsche Übersetzung, japanische Sprachausgabe (optional), Mods und win.apk richtet der Installer ein.%n%nDeine Spieldateien werden nur gelesen, nie verändert.
english.WelcomeLabel2=This wizard installs the PC launcher for Kingdom Hearts Union χ Dark Road (version 5.0.1).%n%nAll you need are your own game files: the APK and the two OBB files. German translation, Japanese voice-over (optional), mods and win.apk are set up by the installer.%n%nYour game files are only read, never changed.
german.FinishedLabel=Der Launcher ist installiert und das Spiel eingerichtet.%n%nSprache, Grafik, Spielstände und Mods stellst du im Launcher ein.
english.FinishedLabel=The launcher is installed and the game is set up.%n%nLanguage, graphics, saves and mods are set in the launcher.

[CustomMessages]
german.DataTitle=Spieldaten
english.DataTitle=Game files
german.DataDesc=Wo liegen deine Spieldateien?
english.DataDesc=Where are your game files?
german.DataSub=Wähle den Ordner mit der APK von KHUX 5.0.1 (WW) und den Dateien main.76.{#Pkg}.obb und patch.87.{#Pkg}.obb.
english.DataSub=Choose the folder with the APK of KHUX 5.0.1 (WW) and the files main.76.{#Pkg}.obb and patch.87.{#Pkg}.obb.
german.DataWW=Spieldaten 5.0.1 (WW):
english.DataWW=Game files 5.0.1 (WW):
german.DataJP=Ordner der japanischen Version:
english.DataJP=Folder of the Japanese version:
german.HaveJP=Ich habe auch die japanische Version (JP-Stimmen und -Text)
english.HaveJP=I also have the Japanese version (JP voices and text)
german.JpDesc=Wo liegt die japanische Version?
english.JpDesc=Where is the Japanese version?
german.JpSub=Wähle den Ordner mit APK und OBB-Dateien von {#PkgJp}. Daraus kommen die japanische Sprachausgabe und der japanische Text.
english.JpSub=Choose the folder with the APK and OBB files of {#PkgJp}. The Japanese voice-over and text come from it.
german.MissingWW=In diesem Ordner fehlt etwas:%n%n%1%n%nBenötigt werden die APK sowie main.*.{#Pkg}.obb und patch.*.{#Pkg}.obb im selben Ordner.
english.MissingWW=Something is missing in this folder:%n%n%1%n%nThe APK as well as main.*.{#Pkg}.obb and patch.*.{#Pkg}.obb are needed in the same folder.
german.MissingJP=Im Ordner der japanischen Version fehlt etwas:%n%n%1%n%nGeh zurück und entferne den Haken, wenn du keine japanische Version hast.
english.MissingJP=Something is missing in the Japanese version's folder:%n%n%1%n%nGo back and untick the box if you do not have the Japanese version.
german.ReadyData=Spieldaten:
english.ReadyData=Game files:
german.ReadyJP=Japanische Version:
english.ReadyJP=Japanese version:
german.ReadyNone=(keine – Original-Tonspur)
english.ReadyNone=(none – original audio)
german.ReadyWinApk=win.apk 1.1.0 (Open Source, AGPL) wird von GitHub geladen (ca. 215 MB).
english.ReadyWinApk=win.apk 1.1.0 (open source, AGPL) will be downloaded from GitHub (about 215 MB).
german.Building=Spiel wird eingerichtet (Übersetzung, Sprachversionen) – das dauert einige Minuten …
english.Building=Setting up the game (translation, language versions) – this takes a few minutes …
german.BuildFailed=Die Einrichtung des Spiels ist fehlgeschlagen (Code %1).%n%nDer Launcher ist installiert. Beim nächsten Start kannst du die Einrichtung mit deinen Spieldaten wiederholen. Details: %2
english.BuildFailed=Setting up the game failed (code %1).%n%nThe launcher is installed. On its next start you can repeat the setup with your game files. Details: %2
german.GameRunning=Das Spiel oder der Launcher läuft noch. Bitte beenden und erneut versuchen.
english.GameRunning=The game or the launcher is still running. Please close it and try again.
german.KeepSaves=Spielstände und Einstellungen behalten?%n%nJa = der Ordner „saves“ bleibt erhalten (für eine spätere Neuinstallation).%nNein = alles wird entfernt.%n%nDeine eigenen Spieldateien werden in keinem Fall angerührt.
english.KeepSaves=Keep save games and settings?%n%nYes = the "saves" folder stays (for a later reinstall).%nNo = everything is removed.%n%nYour own game files are never touched.
german.StartGame=Launcher starten
english.StartGame=Start the launcher
german.ShowReadme=LIES-MICH anzeigen
english.ShowReadme=Show README

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#SrcExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "LIES-MICH.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#ExeName}"; WorkingDir: "{app}"; Check: WantShortcuts
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#ExeName}"; WorkingDir: "{app}"; Tasks: desktopicon; Check: WantShortcuts

[Run]
Filename: "{app}\LIES-MICH.txt"; Description: "{cm:ShowReadme}"; Flags: postinstall shellexec skipifsilent unchecked; Languages: german
Filename: "{app}\README.txt"; Description: "{cm:ShowReadme}"; Flags: postinstall shellexec skipifsilent unchecked; Languages: english
Filename: "{app}\{#ExeName}"; Description: "{cm:StartGame}"; WorkingDir: "{app}"; Flags: postinstall nowait skipifsilent

[UninstallDelete]
Type: dirifempty; Name: "{app}"

[Code]
var
  DataPage: TInputDirWizardPage;
  JpPage: TInputDirWizardPage;
  JpCheck: TNewCheckBox;
  DownloadPage: TDownloadWizardPage;
  LocalZip: String;

function IsRunning: Boolean;
var
  Locator, Service, Procs: Variant;
begin
  Result := False;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Procs := Service.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name = ''{#ExeName}'' OR Name = ''winapk-runtime.exe''');
    Result := Procs.Count > 0;
  except
    Result := False;
  end;
end;

function InitializeSetup: Boolean;
begin
  Result := True;
  if IsRunning then
  begin
    SuppressibleMsgBox(CustomMessage('GameRunning'), mbError, MB_OK, IDOK);
    Result := False;
  end;
end;

function InitializeUninstall: Boolean;
begin
  Result := True;
  if IsRunning then
  begin
    SuppressibleMsgBox(CustomMessage('GameRunning'), mbError, MB_OK, IDOK);
    Result := False;
  end;
end;

{ /NOSHORTCUTS: no start menu / desktop entries (test installs) }
function WantShortcuts: Boolean;
begin
  Result := ExpandConstant('{param:NOSHORTCUTS|0}') = '0';
end;

function HasFile(const Dir, Pattern: String): Boolean;
var
  F: TFindRec;
begin
  Result := FindFirst(AddBackslash(Dir) + Pattern, F);
  if Result then FindClose(F);
end;

{ empty result = everything there }
function MissingIn(const Dir, Pkg: String): String;
begin
  Result := '';
  if not HasFile(Dir, '*.apk') then Result := Result + 'APK (*.apk)' + #13#10;
  if not HasFile(Dir, 'main.*.' + Pkg + '.obb') then Result := Result + 'main.*.' + Pkg + '.obb' + #13#10;
  if not HasFile(Dir, 'patch.*.' + Pkg + '.obb') then Result := Result + 'patch.*.' + Pkg + '.obb' + #13#10;
end;

function JpDir: String;
begin
  Result := '';
  if JpCheck.Checked then Result := Trim(JpPage.Values[0]);
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = JpPage.ID) and not JpCheck.Checked;
end;

function RuntimeInstalled: Boolean;
begin
  Result := FileExists(ExpandConstant('{app}\winapk\Win.apk\bin\winapk-runtime.exe'));
end;

function NeedDownload: Boolean;
begin
  Result := (not RuntimeInstalled) and (LocalZip = '');
end;

function OnDownloadProgress(const Url, FileName: String; const Progress, ProgressMax: Int64): Boolean;
begin
  Result := True;
end;

procedure InitializeWizard;
begin
  DataPage := CreateInputDirPage(wpSelectDir, CustomMessage('DataTitle'), CustomMessage('DataDesc'), CustomMessage('DataSub'), False, '');
  DataPage.Add(CustomMessage('DataWW'));
  { command line (silent installs): /GAMEDIR="..." [/JPDIR="..."] }
  DataPage.Values[0] := ExpandConstant('{param:GAMEDIR|' + GetPreviousData('GameDir', '') + '}');
  JpCheck := TNewCheckBox.Create(DataPage);
  JpCheck.Parent := DataPage.Surface;
  JpCheck.Top := DataPage.Edits[0].Top + DataPage.Edits[0].Height + ScaleY(20);
  JpCheck.Width := DataPage.SurfaceWidth;
  JpCheck.Height := ScaleY(17);
  JpCheck.Caption := CustomMessage('HaveJP');
  JpPage := CreateInputDirPage(DataPage.ID, CustomMessage('DataTitle'), CustomMessage('JpDesc'), CustomMessage('JpSub'), False, '');
  JpPage.Add(CustomMessage('DataJP'));
  JpPage.Values[0] := ExpandConstant('{param:JPDIR|' + GetPreviousData('JpDir', '') + '}');
  JpCheck.Checked := JpPage.Values[0] <> '';
  DownloadPage := CreateDownloadPage(SetupMessage(msgWizardPreparing), SetupMessage(msgPreparingDesc), @OnDownloadProgress);
end;

procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  SetPreviousData(PreviousDataKey, 'GameDir', DataPage.Values[0]);
  SetPreviousData(PreviousDataKey, 'JpDir', JpDir);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Miss: String;
begin
  Result := True;
  if CurPageID = DataPage.ID then
  begin
    Miss := MissingIn(DataPage.Values[0], '{#Pkg}');
    if (Trim(DataPage.Values[0]) = '') or (Miss <> '') then
    begin
      MsgBox(FmtMessage(CustomMessage('MissingWW'), [Miss]), mbError, MB_OK);
      Result := False;
      Exit;
    end;
    { a win.apk zip next to the setup or the game files saves the download }
    LocalZip := '';
    if FileExists(ExpandConstant('{src}\{#WinApkZip}')) then LocalZip := ExpandConstant('{src}\{#WinApkZip}')
    else if FileExists(AddBackslash(DataPage.Values[0]) + '{#WinApkZip}') then LocalZip := AddBackslash(DataPage.Values[0]) + '{#WinApkZip}';
  end
  else if CurPageID = JpPage.ID then
  begin
    Miss := MissingIn(JpPage.Values[0], '{#PkgJp}');
    if Miss <> '' then
    begin
      MsgBox(FmtMessage(CustomMessage('MissingJP'), [Miss]), mbError, MB_OK);
      Result := False;
    end;
  end
  else if (CurPageID = wpReady) and NeedDownload then
  begin
    DownloadPage.Clear;
    DownloadPage.Add('{#WinApkUrl}', '{#WinApkZip}', '{#WinApkSha}');
    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
      except
        if not DownloadPage.AbortedByUser then
          SuppressibleMsgBox(AddPeriod(GetExceptionMessage), mbCriticalError, MB_OK, IDOK);
        Result := False;
      end;
    finally
      DownloadPage.Hide;
    end;
  end;
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
var
  Jp: String;
begin
  Jp := JpDir;
  if Trim(Jp) = '' then Jp := CustomMessage('ReadyNone');
  Result := MemoDirInfo + NewLine + NewLine +
            CustomMessage('ReadyData') + NewLine + Space + DataPage.Values[0] + NewLine + NewLine +
            CustomMessage('ReadyJP') + NewLine + Space + Jp;
  if NeedDownload then Result := Result + NewLine + NewLine + CustomMessage('ReadyWinApk');
  if MemoTasksInfo <> '' then Result := Result + NewLine + NewLine + MemoTasksInfo;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
  Params: String;
begin
  if CurStep <> ssPostInstall then Exit;
  if not RuntimeInstalled then
  begin
    if LocalZip <> '' then CopyFile(LocalZip, ExpandConstant('{app}\{#WinApkZip}'), False)
    else CopyFile(ExpandConstant('{tmp}\{#WinApkZip}'), ExpandConstant('{app}\{#WinApkZip}'), False);
  end;
  WizardForm.StatusLabel.Caption := CustomMessage('Building');
  WizardForm.ProgressGauge.Style := npbstMarquee;
  Params := '--build "' + RemoveBackslashUnlessRoot(DataPage.Values[0]) + '"';
  if JpDir <> '' then Params := Params + ' "' + RemoveBackslashUnlessRoot(JpDir) + '"';
  if not Exec(ExpandConstant('{app}\{#ExeName}'), Params, ExpandConstant('{app}'), SW_SHOW, ewWaitUntilTerminated, Code) or (Code <> 0) then
    SuppressibleMsgBox(FmtMessage(CustomMessage('BuildFailed'), [IntToStr(Code), ExpandConstant('{app}\logs\setup.log')]), mbError, MB_OK, IDOK);
  WizardForm.ProgressGauge.Style := npbstNormal;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Code: Integer;
  Params: String;
begin
  if CurUninstallStep <> usUninstall then Exit;
  Params := '--remove-data';
  if UninstallSilent or (MsgBox(CustomMessage('KeepSaves'), mbConfirmation, MB_YESNO) = IDYES) then
    Params := Params + ' --keep-saves';
  Exec(ExpandConstant('{app}\{#ExeName}'), Params, ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, Code);
end;
