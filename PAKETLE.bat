@echo off
chcp 1254 >nul
setlocal enableextensions
title Acme Finans Takip - Paketleme
cd /d "%~dp0"

set "KOK=%~dp0"
if "%KOK:~-1%"=="\" set "KOK=%KOK:~0,-1%"
set "SETUPADI=FinansTakip-Setup.exe"

echo.
echo  ============================================================
echo    ACME FINANS TAKIP - TEK DOSYA KURULUM PAKETI URETIMI
echo  ============================================================
echo.

echo  [0/6] dotnet SDK araniyor...
where dotnet >nul 2>&1
if errorlevel 1 goto hata_sdk

echo  [1/6] Calisan kopyalar kapatiliyor...
taskkill /IM FinansTakip.exe /F >nul 2>&1
taskkill /IM Setup.exe /F >nul 2>&1
ping -n 2 127.0.0.1 >nul

echo  [2/6] Ana uygulama yayinlaniyor (birkac dakika surebilir)...
dotnet publish "FinansTakip.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o "Yayin"
if errorlevel 1 goto hata_uygulama
if not exist "Yayin\FinansTakip.exe" goto hata_uygulama

echo  [3/6] Kurulum kaynak klasoru hazirlaniyor...
if not exist "Kurulum\Assets" mkdir "Kurulum\Assets"
if exist "Kurulum\Assets\uygulama.zip" del /Q "Kurulum\Assets\uygulama.zip"

echo  [4/6] Uygulama paketleniyor (uygulama.zip)...
powershell -NoProfile -ExecutionPolicy Bypass -Command "Compress-Archive -Path 'Yayin\FinansTakip.exe' -DestinationPath 'Kurulum\Assets\uygulama.zip' -Force"
if errorlevel 1 goto hata_zip
if not exist "Kurulum\Assets\uygulama.zip" goto hata_zip

echo  [5/6] Kurulum sihirbazi yayinlaniyor...
if exist "KurulumCikti" rd /S /Q "KurulumCikti"
dotnet publish "Kurulum\AcmeKurulum.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o "KurulumCikti"
if errorlevel 1 goto hata_kurulum
if not exist "KurulumCikti\Setup.exe" goto hata_kurulum

echo  [6/6] Setup dosyasi dagitiliyor...
copy /Y "KurulumCikti\Setup.exe" "%KOK%\%SETUPADI%" >nul
if errorlevel 1 goto hata_kopya

set "MASA1=%USERPROFILE%\Desktop"
set "MASA2=%USERPROFILE%\OneDrive\Desktop"
set "KOPYALANDI=0"
if exist "%MASA1%" (
  copy /Y "KurulumCikti\Setup.exe" "%MASA1%\%SETUPADI%" >nul
  if not errorlevel 1 set "KOPYALANDI=1"
)
if exist "%MASA2%" (
  copy /Y "KurulumCikti\Setup.exe" "%MASA2%\%SETUPADI%" >nul
  if not errorlevel 1 set "KOPYALANDI=1"
)

set "BOYUT=0"
for %%A in ("%KOK%\%SETUPADI%") do set "BOYUT=%%~zA"
set /a MB=%BOYUT%/1048576

echo.
echo  ============================================================
echo    PAKET HAZIR
echo  ============================================================
echo    Dosya : %SETUPADI%   (yaklasik %MB% MB)
echo    Klasor: %KOK%
if "%KOPYALANDI%"=="1" echo    Ayrica masaustune de kopyalandi.
if "%KOPYALANDI%"=="0" echo    UYARI: Masaustune kopyalanamadi.
echo.
echo    Kullanim: Setup dosyasina cift tiklamak yeterli.
echo    Kurulum yeri: %%LOCALAPPDATA%%\FinansTakip
echo  ============================================================
echo.

explorer "%KOK%"
pause
exit /b 0

:hata_sdk
echo.
echo  HATA: dotnet SDK bulunamadi.
echo  https://dotnet.microsoft.com/download adresinden .NET 8 SDK kurun.
echo.
pause
exit /b 1

:hata_uygulama
echo.
echo  HATA: Ana uygulama yayinlanamadi.
echo  Yukaridaki derleme mesajlarini kontrol edin.
echo.
pause
exit /b 1

:hata_zip
echo.
echo  HATA: uygulama.zip olusturulamadi.
echo  PowerShell Compress-Archive komutu calismadi.
echo.
pause
exit /b 1

:hata_kurulum
echo.
echo  HATA: Kurulum sihirbazi yayinlanamadi.
echo  Yukaridaki derleme mesajlarini kontrol edin.
echo.
pause
exit /b 1

:hata_kopya
echo.
echo  HATA: Setup dosyasi klasor kokune kopyalanamadi.
echo  Eski Setup dosyasi calisiyor olabilir.
echo.
pause
exit /b 1
