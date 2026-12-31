; Inno Setup script untuk installer BELLin.
; Dibangun oleh build.bat (atau workflow GitHub Actions) setelah "dotnet publish" ke publish\installed.

#define AppName "BELLin"
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#define AppExe "BELLin.exe"

[Setup]
AppId={{B3E1A6D2-7C41-4F8B-9A0E-5D2C8F31A7E4}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppName}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=BELLin-Setup-{#AppVersion}
SetupIconFile=..\src\OfficeBellSystem\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Pasang untuk pengguna saat ini (tanpa Administrator). Pengguna dapat memilih "semua pengguna" lewat dialog.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
; Tutup BELLin yang sedang berjalan saat update/uninstall.
AppMutex=OfficeBellSystem_SingleInstance_Mutex_v1
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "autostart"; Description: "Jalankan BELLin otomatis setelah login Windows (disarankan)"; GroupDescription: "Opsi tambahan:"
Name: "desktopicon"; Description: "Buat ikon di Desktop"; GroupDescription: "Opsi tambahan:"; Flags: unchecked

[Files]
Source: "..\publish\installed\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\Hapus {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; Auto-start lewat Registry Run milik pengguna. Tanpa Windows Task Scheduler.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "BELLin"; \
  ValueData: """{app}\{#AppExe}"" --minimized"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#AppExe}"; Description: "Jalankan BELLin sekarang"; Flags: nowait postinstall skipifsilent
; Update dari dalam aplikasi (/SILENT /UPDATE=1): BELLin dibuka lagi supaya bel tetap berjalan.
Filename: "{app}\{#AppExe}"; Parameters: "--setelah-update"; Flags: nowait runasoriginaluser; Check: IsAppUpdate

[Code]
function IsAppUpdate: Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
end;

[UninstallDelete]
; Data pengguna (jadwal, log, audio kustom) di %LocalAppData%\BELLin sengaja TIDAK dihapus.
Type: filesandordirs; Name: "{app}"
