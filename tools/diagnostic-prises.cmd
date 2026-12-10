@echo off
rem Essai au casque qui note chaque appui de la gachette laterale, pour trouver pourquoi une arme ne se prend pas.
rem Un journal par lancement : Builds\Diagnostic\journaux\AAAA-MM-JJ_HH-MM-SS.log
set "DOSSIER=%~dp0..\Builds\Diagnostic"
if not exist "%DOSSIER%\VRFPS.exe" (
  echo Version de diagnostic absente : Builds\Diagnostic
  pause
  exit /b 1
)
if not exist "%DOSSIER%\journaux" mkdir "%DOSSIER%\journaux"
for /f %%d in ('powershell -NoProfile -Command "Get-Date -Format yyyy-MM-dd_HH-mm-ss"') do set "QUAND=%%d"
start "" "%DOSSIER%\VRFPS.exe" -heberger -journal-prises -logFile "%DOSSIER%\journaux\%QUAND%.log" -screen-fullscreen 0 -screen-width 1280 -screen-height 720
