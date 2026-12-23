@echo off
rem Version a essayer, casque ou clavier-souris. Au casque, note chaque appui de la gachette laterale, pour trouver pourquoi une arme ne se prend pas.
rem Un journal par lancement : Builds\Diagnostic\journaux\AAAA-MM-JJ_HH-MM-SS.log
set "DOSSIER=%~dp0..\Builds\Diagnostic"
if not exist "%DOSSIER%\VRFPS.exe" (
  echo Version de diagnostic absente : Builds\Diagnostic
  pause
  exit /b 1
)
if not exist "%DOSSIER%\journaux" mkdir "%DOSSIER%\journaux"
for /f %%d in ('powershell -NoProfile -Command "Get-Date -Format yyyy-MM-dd_HH-mm-ss"') do set "QUAND=%%d"
echo.
echo   1  Casque VR : menu, puis stand ou ville
echo   2  Clavier-souris : menu, puis stand ou ville
echo   3  Casque VR : directement au stand
echo.
choice /c 123 /n /m "Ton choix : "
set "MODE=%errorlevel%"
set "FIN=-logFile "%DOSSIER%\journaux\%QUAND%.log" -screen-fullscreen 0 -screen-width 1280 -screen-height 720"
if "%MODE%"=="1" start "" "%DOSSIER%\VRFPS.exe" -menu -journal-prises %FIN%
if "%MODE%"=="3" start "" "%DOSSIER%\VRFPS.exe" -heberger -journal-prises %FIN%
if "%MODE%"=="2" start "" "%DOSSIER%\VRFPS.exe" -clavier -menu %FIN%
