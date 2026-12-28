; Kinetik Notes - community Simplified Chinese edition installer (Inno Setup 6.3+).
; The application itself is published by build-release.ps1 into the repository root before this script runs.

#ifndef AppVersion
  #define AppVersion "3.2.0-zhcn.1"
#endif
#ifndef AppFileVersion
  #define AppFileVersion "3.2.0.0"
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif
#ifndef OutputBaseFilename
  #define OutputBaseFilename "KinetikNotes-3.2.0-zhcn.1-win-x64-setup"
#endif

[Setup]
AppId={{4D5BE5CC-1A2A-47D7-810E-C5AA680F6003}
AppName=Kinetik Notes (简体中文版)
AppVersion={#AppVersion}
AppVerName=Kinetik Notes {#AppVersion}
AppPublisher=WastedDesigner (original); community Simplified Chinese localization
AppPublisherURL=https://github.com/WastedDesigner/KinetikNotes
AppSupportURL=https://github.com/Sn1derhere/KinetikNotes/issues
AppUpdatesURL=https://github.com/Sn1derhere/KinetikNotes/releases
VersionInfoVersion={#AppFileVersion}
VersionInfoProductVersion={#AppFileVersion}
VersionInfoProductName=Kinetik Notes
VersionInfoDescription=Kinetik Notes {#AppVersion} Setup
VersionInfoCompany=WastedDesigner; community localization contributors
VersionInfoCopyright=Copyright (C) 2026 Akila Sella Hennedige; localization modifications by community contributors
DefaultDirName={autopf}\Kinetik Notes
DefaultGroupName=Kinetik Notes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename={#OutputBaseFilename}
SetupIconFile=..\icon.ico
UninstallDisplayIcon={app}\KinetikNotes.exe
UninstallDisplayName=Kinetik Notes (简体中文版) {#AppVersion}
LicenseFile=..\LICENSE
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupLogging=yes
UsePreviousAppDir=yes
CloseApplications=no
DisableWelcomePage=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinesesimplified"; MessagesFile: "ChineseSimplified.isl"

[CustomMessages]
english.DotNetMissingTitle=.NET 10 Desktop Runtime required
english.DotNetMissing=Kinetik Notes needs the .NET 10 Desktop Runtime (x64) to run.%n%nOpen the official Microsoft download page? Install the runtime, then run this setup again.
chinesesimplified.DotNetMissingTitle=需要 .NET 10 桌面运行时
chinesesimplified.DotNetMissing=Kinetik Notes 需要 .NET 10 桌面运行时（Desktop Runtime，x64）才能运行。%n%n是否打开微软官方下载页面？安装完成后请重新运行本安装程序。

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\KinetikNotes.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.zh-CN.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\RELEASE_NOTES_3.2.0-zhcn.1.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Kinetik Notes"; Filename: "{app}\KinetikNotes.exe"; WorkingDir: "{app}"; IconFilename: "{app}\KinetikNotes.exe"
Name: "{group}\{cm:UninstallProgram,Kinetik Notes}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Kinetik Notes"; Filename: "{app}\KinetikNotes.exe"; WorkingDir: "{app}"; IconFilename: "{app}\KinetikNotes.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\KinetikNotes.exe"; Description: "{cm:LaunchProgram,Kinetik Notes}"; Flags: nowait postinstall skipifsilent

[Code]
function FolderHasDotNet10(const Folder: String): Boolean;
var
  FindRec: TFindRec;
begin
  Result := FindFirst(Folder + '\10.*', FindRec);
  if Result then
    FindClose(FindRec);
end;

function HasDotNet10Desktop(): Boolean;
var
  DotNetRoot: String;
begin
  Result :=
    FolderHasDotNet10(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App')) or
    FolderHasDotNet10(ExpandConstant('{commonpf}\dotnet\shared\Microsoft.WindowsDesktop.App')) or
    FolderHasDotNet10(ExpandConstant('{localappdata}\Programs\dotnet\shared\Microsoft.WindowsDesktop.App')) or
    FolderHasDotNet10(ExpandConstant('{localappdata}\Microsoft\dotnet\shared\Microsoft.WindowsDesktop.App'));
  if not Result then
  begin
    DotNetRoot := GetEnv('DOTNET_ROOT');
    if DotNetRoot <> '' then
      Result := FolderHasDotNet10(DotNetRoot + '\shared\Microsoft.WindowsDesktop.App');
  end;
end;

function InitializeSetup(): Boolean;
var
  ErrorCode: Integer;
begin
  Result := HasDotNet10Desktop();
  if not Result then
  begin
    if MsgBox(ExpandConstant('{cm:DotNetMissing}'), mbError, MB_YESNO) = IDYES then
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet/10.0', '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
  end;
end;
