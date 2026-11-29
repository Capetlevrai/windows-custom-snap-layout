; Installeur de CustomFancyZone (Inno Setup 6). Construit par release.ps1, qui passe /DAppVersion et /DSourceExe.
; Installation par utilisateur, sans droits administrateur, dans %LOCALAPPDATA%\Programs\CustomFancyZone.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceExe
  #define SourceExe "..\dist\portable\CustomFancyZone.exe"
#endif

[Setup]
AppId={{6C1E2B57-3F0A-4C55-9E2D-CF7A1B0D9A41}
AppName=CustomFancyZone
AppVersion={#AppVersion}
AppVerName=CustomFancyZone {#AppVersion}
AppPublisher=Capetlevrai
AppPublisherURL=https://github.com/Capetlevrai/windows-custom-snap-layout
AppSupportURL=https://github.com/Capetlevrai/windows-custom-snap-layout/issues
DefaultDirName={localappdata}\Programs\CustomFancyZone
DefaultGroupName=CustomFancyZone
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\dist
OutputBaseFilename=CustomFancyZone-Setup-{#AppVersion}
SetupIconFile=..\src\app.ico
UninstallDisplayIcon={app}\CustomFancyZone.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
CloseApplications=no
; La langue est choisie d'après celle de Windows ; la boîte de choix n'apparaît que si aucune ne correspond.
ShowLanguageDialog=auto

[Languages]
; L'anglais en premier : c'est la langue proposée par défaut si Windows n'est ni en anglais ni en français.
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[CustomMessages]
en.OptionsGroup=Options:
fr.OptionsGroup=Options :
en.TaskNativeFlyout=Disable the Windows snap menu shown when hovering the Maximize button (otherwise both menus overlap). Windows Explorer restarts for a second; the menu is restored on uninstall.
fr.TaskNativeFlyout=Désactiver le menu d'ancrage de Windows au survol du bouton Agrandir (sinon les deux menus se superposent). L'Explorateur Windows redémarre une seconde ; il est rétabli à la désinstallation.
en.TaskAutostart=Start CustomFancyZone when Windows starts
fr.TaskAutostart=Lancer CustomFancyZone au démarrage de Windows
en.TaskDesktopIcon=Create a desktop icon
fr.TaskDesktopIcon=Créer une icône sur le Bureau
en.EditLayoutsShortcut=CustomFancyZone - Edit layouts
fr.EditLayoutsShortcut=CustomFancyZone - Modifier les dispositions
en.SettingsShortcut=CustomFancyZone - Settings
fr.SettingsShortcut=CustomFancyZone - Paramètres
en.DisablingNativeFlyout=Disabling the Windows snap menu…
fr.DisablingNativeFlyout=Désactivation du menu d'ancrage de Windows…
en.LaunchNow=Launch CustomFancyZone now
fr.LaunchNow=Lancer CustomFancyZone maintenant

[Tasks]
Name: "nativeflyout"; Description: "{cm:TaskNativeFlyout}"; GroupDescription: "{cm:OptionsGroup}"
Name: "autostart"; Description: "{cm:TaskAutostart}"; GroupDescription: "{cm:OptionsGroup}"
Name: "desktopicon"; Description: "{cm:TaskDesktopIcon}"; GroupDescription: "{cm:OptionsGroup}"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion

[InstallDelete]
; Le nom du raccourci dépend de la langue : on retire celui d'une installation précédente dans l'autre langue
; (la section [Icons] recrée ensuite celui de la langue en cours).
Type: files; Name: "{userprograms}\CustomFancyZone - Modifier les dispositions.lnk"
Type: files; Name: "{userprograms}\CustomFancyZone - Edit layouts.lnk"
Type: files; Name: "{userprograms}\CustomFancyZone - Paramètres.lnk"
Type: files; Name: "{userprograms}\CustomFancyZone - Settings.lnk"

[Icons]
Name: "{userprograms}\CustomFancyZone"; Filename: "{app}\CustomFancyZone.exe"
Name: "{userprograms}\{cm:EditLayoutsShortcut}"; Filename: "{app}\layouts.json"
Name: "{userprograms}\{cm:SettingsShortcut}"; Filename: "{app}\CustomFancyZone.exe"; Parameters: "--settings"
Name: "{userdesktop}\CustomFancyZone"; Filename: "{app}\CustomFancyZone.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "CustomFancyZone"; \
    ValueData: """{app}\CustomFancyZone.exe"""; Tasks: autostart

[Run]
Filename: "{app}\CustomFancyZone.exe"; Parameters: "--native off"; StatusMsg: "{cm:DisablingNativeFlyout}"; Flags: runhidden waituntilterminated; Tasks: nativeflyout
Filename: "{app}\CustomFancyZone.exe"; Description: "{cm:LaunchNow}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\CustomFancyZone.exe"; Parameters: "--quit"; Flags: runhidden waituntilterminated; RunOnceId: "QuitApp"
Filename: "{app}\CustomFancyZone.exe"; Parameters: "--native restore"; Flags: runhidden waituntilterminated; RunOnceId: "RestoreNativeFlyout"

[UninstallDelete]
Type: files; Name: "{app}\layouts.json"
Type: files; Name: "{app}\CustomFancyZone.log"
Type: dirifempty; Name: "{app}"

[Code]
// Ferme proprement une version déjà lancée avant de remplacer l'exe (layouts.json est conservé).
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
  Exe: String;
begin
  Result := '';
  Exe := ExpandConstant('{app}\CustomFancyZone.exe');
  if FileExists(Exe) then
  begin
    Exec(Exe, '--quit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Sleep(1500);
  end;
end;

// À la désinstallation, retire aussi le lancement automatique s'il a été activé depuis le menu de l'icône,
// mais seulement s'il pointe vers cette installation (pas vers une autre copie de l'outil).
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value: String;
begin
  if (CurUninstallStep = usUninstall) and
     RegQueryStringValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'CustomFancyZone', Value) and
     (Pos(Lowercase(ExpandConstant('{app}')), Lowercase(Value)) > 0) then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'CustomFancyZone');
end;
