#define MyAppName "Doorstep"
#define MyAppExeName "Doorstep.exe"
#define MyAppId "8F3C1D6A-2E47-4B90-A5C8-1D7E9B04F6A2"
#define WebView2Setup "MicrosoftEdgeWebview2Setup.exe"
; The identity that Doorstep gives itself in AppIdentity.cs.
#define MyAppUserModelId "Local.Doorstep"
#define UninstallRoot "Software\Microsoft\Windows\CurrentVersion\Uninstall"
; Build.ps1 passes both of these in. The version comes from Doorstep.csproj.
#ifndef MyAppVersion
#define MyAppVersion "0.0.0"
#endif
#ifndef PayloadBytes
#define PayloadBytes "200000000"
#endif

[Setup]
; The ID ends in two closing braces, because Setup only doubles the opening one. Version 1.0.0
; was published that way, so it has to stay: with another ID, an update would install a second copy.
; InstalledCopy.cs looks for the same ID.
AppId={{{#MyAppId}}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName}
AppPublisher=Doorstep
ArchiveExtraction=full
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
DisableDirPage=no
AllowNoIcons=no
InfoBeforeFile=Disclaimer.txt
OutputDir=..\artifacts
OutputBaseFilename=DoorstepSetup
SetupIconFile=..\src\Doorstep\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; Administrative mode is the default, so {autopf} is Program Files.
; The dialog still offers a per-user install under {localappdata}\Programs.
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
UsedUserAreasWarning=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
CloseApplicationsFilter={#MyAppExeName}
; Windows 10 version 1809.
MinVersion=10.0.17763

[Files]
; The app is not compiled into this installer. Setup downloads the latest public release.
Source: "https://github.com/SequaciousGAMES/Doorstep/releases/latest/download/Doorstep-win-x64.zip"; DestDir: "{app}"; DestName: "Doorstep-win-x64.zip"; ExternalSize: {#PayloadBytes}; Flags: external download extractarchive recursesubdirs createallsubdirs ignoreversion
; Unpacked by PrepareToInstall, which runs before Setup installs any files.
Source: "redist\{#WebView2Setup}"; Flags: dontcopy

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "Doorstep (unofficial)"; AppUserModelID: "{#MyAppUserModelId}"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent
; Silent updates pass /launch=1. Interactive setup keeps the finish-page checkbox.
; Without runasoriginaluser, an all-users update would open Doorstep as administrator.
Filename: "{app}\{#MyAppExeName}"; Flags: nowait runasoriginaluser skipifnotsilent; Check: LaunchAfterUpdate

; Doorstep's private leftovers only. The shared WebView2 Runtime is not removed.
[UninstallDelete]
Type: files; Name: "{userprograms}\{#MyAppName}.lnk"
Type: filesandordirs; Name: "{localappdata}\Doorstep"
Type: filesandordirs; Name: "{localappdata}\ToastNotificationManagerCompat\Apps\{#MyAppUserModelId}"

[Code]
const
  WebView2Client = 'Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';

function HasWebView2(const RootKey: Integer; const SubKeyName: String): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(RootKey, SubKeyName, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0');
end;

function IsWebView2Installed: Boolean;
begin
  Result := HasWebView2(HKLM, 'SOFTWARE\WOW6432Node\' + WebView2Client)
    or HasWebView2(HKLM, 'SOFTWARE\' + WebView2Client)
    or HasWebView2(HKCU, 'Software\' + WebView2Client);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  Result := '';
  if IsWebView2Installed then
    exit;

  ExtractTemporaryFile('{#WebView2Setup}');
  if not Exec(ExpandConstant('{tmp}\{#WebView2Setup}'), '/silent /install', '', SW_SHOW, ewWaitUntilTerminated, ResultCode) then
  begin
    Result := 'Doorstep needs the Microsoft Edge WebView2 Runtime, and it could not be installed.';
    exit;
  end;

  if (ResultCode <> 0) and (ResultCode <> 3010) then
    Result := 'Doorstep needs the Microsoft Edge WebView2 Runtime. The runtime installer returned ' + IntToStr(ResultCode) + '.';
  if ResultCode = 3010 then
    NeedsRestart := True;
end;

function ShortcutTarget(const ShortcutPath: String): String;
var
  Shell: Variant;
begin
  Result := '';
  try
    Shell := CreateOleObject('WScript.Shell');
    Result := Shell.CreateShortcut(ShortcutPath).TargetPath;
  except
  end;
end;

procedure RemoveShortcutsTo(const Dir, ExePath: String);
var
  FindRec: TFindRec;
  ShortcutPath, Target: String;
begin
  if not DirExists(Dir) then
    exit;
  if not FindFirst(AddBackslash(Dir) + '*.lnk', FindRec) then
    exit;
  try
    repeat
      ShortcutPath := AddBackslash(Dir) + FindRec.Name;
      Target := ShortcutTarget(ShortcutPath);
      if (Target <> '') and (CompareText(Target, ExePath) = 0) then
        DeleteFile(ShortcutPath);
    until not FindNext(FindRec);
  finally
    FindClose(FindRec);
  end;
end;

// Doorstep stays open in the notification area, where it holds on to its program files and its
// private data. The uninstaller doesn't close running programs by itself.
procedure CloseDoorstep;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /T /IM {#MyAppExeName}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  if ResultCode = 0 then
    Sleep(1000);
end;

function InstallRoot: Integer;
begin
  if IsAdminInstallMode then
    Result := HKLM
  else
    Result := HKCU;
end;

// Version 1.0.0 wrote its version number to a key with one closing brace, which nothing uses.
procedure RemoveStrayUninstallKey;
begin
  RegDeleteKeyIncludingSubkeys(InstallRoot, '{#UninstallRoot}\{{#MyAppId}}_is1');
end;

procedure RemovePrivateRegistration;
var
  Activator, Command: String;
  ExePath: String;
begin
  ExePath := ExpandConstant('{app}\{#MyAppExeName}');
  RemoveShortcutsTo(ExpandConstant('{userprograms}'), ExePath);
  RemoveShortcutsTo(ExpandConstant('{commonprograms}'), ExePath);
  RemoveShortcutsTo(ExpandConstant('{userdesktop}'), ExePath);
  RemoveShortcutsTo(ExpandConstant('{commondesktop}'), ExePath);
  RemoveShortcutsTo(ExpandConstant('{userappdata}\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar'), ExePath);

  if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Doorstep', Command) then
    if Pos('Doorstep.exe', Command) > 0 then
      RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Doorstep');
  RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run', 'Doorstep');

  if RegQueryStringValue(HKCU, 'Software\Classes\AppUserModelId\{#MyAppUserModelId}', 'CustomActivator', Activator) then
    if RegQueryStringValue(HKCU, 'Software\Classes\CLSID\' + Activator + '\LocalServer32', '', Command) then
      if Pos('Doorstep.exe', Command) > 0 then
        RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\CLSID\' + Activator);
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\AppUserModelId\{#MyAppUserModelId}');
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\{#MyAppUserModelId}');
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Microsoft\Windows\CurrentVersion\PushNotifications\Backup\{#MyAppUserModelId}');
end;

procedure RemovePrivateFiles;
begin
  DelTree(ExpandConstant('{localappdata}\Doorstep'), True, True, True);
  DelTree(ExpandConstant('{localappdata}\ToastNotificationManagerCompat\Apps\{#MyAppUserModelId}'), True, True, True);
end;

function LaunchAfterUpdate: Boolean;
begin
  Result := ExpandConstant('{param:launch|0}') = '1';
end;

// Setup downloads the latest release, which can be newer than this installer. Windows should
// list the version that was installed.
procedure CurStepChanged(CurStep: TSetupStep);
var
  Version: String;
begin
  if CurStep <> ssPostInstall then
    exit;

  RemoveStrayUninstallKey;
  if GetVersionNumbersString(ExpandConstant('{app}\{#MyAppExeName}'), Version) then
    RegWriteStringValue(InstallRoot, '{#UninstallRoot}\{{#MyAppId}}}_is1', 'DisplayVersion', Version);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    CloseDoorstep;
    RemovePrivateRegistration;
    RemoveStrayUninstallKey;
  end;
  if CurUninstallStep = usPostUninstall then
    RemovePrivateFiles;
end;
