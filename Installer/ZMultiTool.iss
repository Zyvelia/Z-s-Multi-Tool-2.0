#define AppVersion "6.1.64"
[Setup]
AppId=ZsMultiTool.CSharp
AppName=Z's Multi Tool
AppVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\ZMultiTool
DefaultGroupName=Z's Multi Tool
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\Dist
OutputBaseFilename=ZMultiTool-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\ZMultiTool\Assets\ZMultiTool.ico
WizardImageFile=wizard-brand.bmp
WizardSmallImageFile=wizard-small.bmp
UninstallDisplayIcon={app}\ZMultiTool.exe
CloseApplications=yes
[Files]
Source: "..\Publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
[Icons]
Name: "{group}\Z's Multi Tool"; Filename: "{app}\ZMultiTool.exe"
Name: "{group}\Z's Multi Tool (Safe Mode)"; Filename: "{app}\ZMultiTool.exe"; Parameters: "--safe-mode"
Name: "{autodesktop}\Z's Multi Tool"; Filename: "{app}\ZMultiTool.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\ZMultiTool.exe"; Description: "Launch Z's Multi Tool"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'ZsMultiTool.CSharp');
end;
