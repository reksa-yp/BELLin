@echo off
REM ===========================================================================
REM  Build BELLin: publish (self-contained), versi portable (ZIP), dan installer .exe
REM  Syarat : .NET 8 SDK  (https://dotnet.microsoft.com/download/dotnet/8.0)
REM           Inno Setup 6 (https://jrsoftware.org/isdl.php) untuk membuat installer
REM  Hasil  : dist\BELLin-Setup-<versi>.exe  dan  dist\BELLin-Portable.zip
REM ===========================================================================
setlocal
cd /d "%~dp0"

REM Versi: build.bat [versi]  (contoh: build.bat 1.2.0). Default 1.0.0
set "VER=%~1"
if "%VER%"=="" set "VER=1.0.0"

where dotnet >nul 2>nul
if errorlevel 1 (
  echo [ERROR] .NET SDK tidak ditemukan. Pasang .NET 8 SDK lalu jalankan lagi.
  exit /b 1
)

if exist publish rmdir /s /q publish
if exist dist rmdir /s /q dist
mkdir dist

echo.
echo === [1/4] Publish aplikasi (win-x64, self-contained) ===
dotnet publish src\OfficeBellSystem\OfficeBellSystem.csproj -c Release -r win-x64 --self-contained true ^
  -p:Version=%VER% -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o publish\installed
if errorlevel 1 goto :fail

echo.
echo === [2/4] Menyusun versi portable ===
xcopy /e /i /y publish\installed publish\BELLin-Portable >nul
echo portable > publish\BELLin-Portable\portable.flag
copy /y docs\PANDUAN.md publish\BELLin-Portable\PANDUAN.md >nul
powershell -NoProfile -Command "Compress-Archive -Path 'publish\BELLin-Portable\*' -DestinationPath 'dist\BELLin-Portable.zip' -Force"
if errorlevel 1 goto :fail

echo.
echo === [3/4] Membuat installer (Inno Setup) ===
set "ISCC="
where iscc >nul 2>nul && set "ISCC=iscc"
if not defined ISCC if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if not defined ISCC if exist "%LocalAppData%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LocalAppData%\Programs\Inno Setup 6\ISCC.exe"
if not defined ISCC (
  echo [PERINGATAN] Inno Setup 6 tidak ditemukan. Installer dilewati.
  echo              Pasang dari https://jrsoftware.org/isdl.php lalu jalankan build.bat lagi.
  goto :done
)
"%ISCC%" /DAppVersion=%VER% installer\BELLin.iss
if errorlevel 1 goto :fail

:done
echo.
echo === [4/4] Selesai. Hasil ada di folder dist\ ===
dir /b dist
exit /b 0

:fail
echo.
echo [GAGAL] Build berhenti karena ada kesalahan di atas.
exit /b 1
