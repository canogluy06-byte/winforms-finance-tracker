@echo off
chcp 1254 >nul
title ACME FINANS TAKIP
cd /d "%~dp0"

rem Yayinlanmis surum varsa dogrudan onu ac (hizli yol).
if exist "Yayin\FinansTakip.exe" (
  start "" "Yayin\FinansTakip.exe"
  exit /b 0
)

rem Derlenmis surum varsa onu ac.
if exist "bin\Debug\net8.0-windows\FinansTakip.exe" (
  start "" "bin\Debug\net8.0-windows\FinansTakip.exe"
  exit /b 0
)

echo.
echo   Uygulama ilk kez derleniyor, lutfen bekleyin...
echo.
dotnet run -c Debug
if errorlevel 1 (
  echo.
  echo   [HATA] Uygulama baslatilamadi.
  echo   .NET 8 SDK kurulu olmayabilir: https://dotnet.microsoft.com/download
  echo.
  pause
)
