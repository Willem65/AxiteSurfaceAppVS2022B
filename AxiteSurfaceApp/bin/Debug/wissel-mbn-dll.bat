@echo off
rem Zet mbn-nieuw.dll in gebruik. De huidige mbn.dll blijft bewaard als mbn-oud.dll.
rem Sluit AxiteSurfaceApp.exe eerst af.
cd /d "%~dp0"
if not exist mbn-nieuw.dll (
  echo mbn-nieuw.dll niet gevonden.
  pause
  exit /b
)
if not exist mbn-oud.dll copy /y mbn.dll mbn-oud.dll >nul
copy /y mbn-nieuw.dll mbn.dll
if errorlevel 1 (
  echo Kopieren mislukt - draait AxiteSurfaceApp.exe nog?
) else (
  echo Klaar: nieuwe mbn.dll staat erin. Terug naar oud: kopieer mbn-oud.dll over mbn.dll.
)
pause
