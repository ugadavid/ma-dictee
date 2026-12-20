#ifndef Version
  #error Version requise
#endif
[Setup]
AppId=MaDictee-ZI
AppName=Ma Dictée
AppVersion={#Version}
AppVerName=Ma Dictée {#Version}
VersionInfoVersion={#Version}.0
DefaultDirName={localappdata}\Programs\MaDictee-ZI
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes
DisableDirPage=yes
UninstallDisplayIcon={app}\MaDictee.exe
OutputDir={#Build}
OutputBaseFilename=MaDictee-{#Version}-ZI-Setup
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
RestartApplications=no
SetupLogging=no
[Languages]
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
[Files]
Source: "{#Build}\vc_redist.x64.exe"; Flags: dontcopy
Source: "{#Build}\MicrosoftEdgeWebview2Setup.exe"; Flags: dontcopy
Source: "{#Build}\publish\*"; DestDir: "{app}"; Excludes: "*.pdb,*.xml,\runtimes\win-arm64\*,\runtimes\win-x86\*"; Flags: recursesubdirs ignoreversion
Source: "{#Build}\models\ggml-base.bin"; DestDir: "{app}\models"; Flags: ignoreversion
Source: "{#Build}\models\ggml-silero-v5.1.2.bin"; DestDir: "{app}\models"; Flags: ignoreversion
[Icons]
Name: "{userdesktop}\Ma Dictée · ZI"; Filename: "{app}\MaDictee.exe"; WorkingDir: "{app}"
Name: "{userprograms}\Ma Dictée · ZI"; Filename: "{app}\MaDictee.exe"; WorkingDir: "{app}"
[Code]
function HasWebView: Boolean;
var
  PV: String;
  Key: String;
begin
  Key := 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  Result := (RegQueryStringValue(HKLM32, Key, 'pv', PV) and (PV <> '') and (PV <> '0.0.0.0'))
         or (RegQueryStringValue(HKCU, Key, 'pv', PV) and (PV <> '') and (PV <> '0.0.0.0'));
end;

function HasVC: Boolean;
var
  Key: String;
  Installed, Major, Minor: Cardinal;
begin
  Key := 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64';
  Result := RegQueryDWordValue(HKLM64, Key, 'Installed', Installed) and (Installed = 1) and
            RegQueryDWordValue(HKLM64, Key, 'Major', Major) and
            RegQueryDWordValue(HKLM64, Key, 'Minor', Minor) and
            ((Major > 14) or ((Major = 14) and (Minor >= 44)));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Result := '';
  if not HasVC then begin
    ExtractTemporaryFile('vc_redist.x64.exe');
    if not Exec(ExpandConstant('{tmp}\vc_redist.x64.exe'), '/install /passive /norestart', '',
                SW_SHOW, ewWaitUntilTerminated, Code) then begin
      Result := 'Impossible de lancer Visual C++ x64.';
      exit;
    end;
    if Code = 3010 then NeedsRestart := True;
    if not HasVC then begin
      Result := 'Visual C++ x64 est requis pour Whisper. Vérifie les droits ou redémarre le PC.';
      exit;
    end;
  end;
  if not HasWebView then begin
    ExtractTemporaryFile('MicrosoftEdgeWebview2Setup.exe');
    if not Exec(ExpandConstant('{tmp}\MicrosoftEdgeWebview2Setup.exe'), '/silent /install', '',
                SW_SHOW, ewWaitUntilTerminated, Code) or not HasWebView then
      Result := 'WebView2 est requis. Vérifie la connexion Internet puis relance le Setup.';
  end;
end;
