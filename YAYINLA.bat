@echo off
chcp 1254 >nul
title ACME FINANS TAKIP - Yayinlama
cls
echo.
echo   ============================================================
echo     ACME FINANS TAKIP  -  Tasinabilir surum olusturuluyor
echo   ============================================================
echo.
echo   Bu islem tek bir EXE dosyasi uretir.
echo   Uretilen dosya .NET kurulumu OLMADAN her Windows 10/11 x64
echo   bilgisayarda calisir.
echo.
echo   Ilk calistirmada internetten calisma zamani indirilebilir,
echo   birkac dakika surebilir. Lutfen bekleyin...
echo.

cd /d "%~dp0"

dotnet publish -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true ^
  -p:DebugType=none ^
  -o "Yayin"

if errorlevel 1 (
  echo.
  echo   [HATA] Yayinlama tamamlanamadi. Yukaridaki mesaji kontrol edin.
  echo.
  pause
  exit /b 1
)

echo.
echo   ------------------------------------------------------------
echo   TAMAMLANDI.
echo.
echo   Klasor : %~dp0Yayin
echo   Dosya  : FinansTakip.exe
echo.
echo   NASIL TASINIR:
echo     1) Yayin klasorunu acin.
echo     2) FinansTakip.exe dosyasini istediginiz yere kopyalayin
echo        (Masaustu, USB bellek, ag surucusu...).
echo     3) Cift tiklayin. Yanina FinansTakip.db dosyasi olusur.
echo     4) Baska bilgisayara gecerken EXE + DB dosyasini birlikte tasiyin.
echo   ------------------------------------------------------------
echo.
start "" "%~dp0Yayin"
pause
