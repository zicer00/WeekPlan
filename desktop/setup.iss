#define Flavor "Clean"
#define Identifier "WeekPlan.Clean.Desktop"
#define Product "WeekPlan（空白版）"
#define Folder "WeekPlanClean"
#define OutputName "WeekPlan-Clean"


[Setup]
AppId={#Identifier}
AppName={#Product}
AppVersion={#AppVersion}
AppVerName={#Product} {#AppVersion}
VersionInfoVersion={#AppVersion}.0
VersionInfoProductName={#Product}
VersionInfoDescription={#Product} 安装程序
DefaultDirName={localappdata}\Programs\{#Folder}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
DisableDirPage=yes
DisableProgramGroupPage=yes
UsePreviousAppDir=yes
SetupIconFile=..\assets\weekplan.ico
UninstallDisplayIcon={app}\WeekPlan.exe
UninstallDisplayName={#Product}
WizardStyle=modern
OutputDir=..\dist
OutputBaseFilename={#OutputName}-Setup-{#AppVersion}-x64
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
AppMutex=Local\{#Identifier}

[Languages]
Name: "zh"; MessagesFile: "..\.build\packages\ChineseSimplified.isl"

[Files]
#define Payload "..\.build\" + Flavor + "\"
Source: "{#Payload}WeekPlan.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}Microsoft.Web.WebView2.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}Microsoft.Web.WebView2.WinForms.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}WebView2Loader.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}WebView2-LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}WebView2-NOTICE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}web\index.html"; DestDir: "{app}\web"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\{#Product}"; Filename: "{app}\WeekPlan.exe"; WorkingDir: "{app}"; AppUserModelID: "{#Identifier}"
Name: "{userdesktop}\{#Product}"; Filename: "{app}\WeekPlan.exe"; WorkingDir: "{app}"; AppUserModelID: "{#Identifier}"

[Run]
Filename: "{app}\WeekPlan.exe"; Description: "打开 {#Product}"; Flags: nowait postinstall skipifsilent

[Code]
procedure MigrateLink(Dir, OldName: String);
var
  OldLink, NewLink: String;
  Shell, Shortcut: Variant;
begin
  OldLink := Dir + '\' + OldName + '.lnk';
  NewLink := Dir + '\{#Product}.lnk';
  if not FileExists(OldLink) or FileExists(NewLink) then Exit;
  try
    Shell := CreateOleObject('WScript.Shell');
    Shortcut := Shell.CreateShortcut(OldLink);
    if CompareText(Shortcut.TargetPath, ExpandConstant('{app}\WeekPlan.exe')) = 0 then
      RenameFile(OldLink, NewLink);
  except
    Log('Shortcut migration skipped: ' + GetExceptionMessage);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssInstall then Exit;
  MigrateLink(ExpandConstant('{userdesktop}'), '周计划（空白版）');
  MigrateLink(ExpandConstant('{userprograms}'), '周计划（空白版）');
end;
