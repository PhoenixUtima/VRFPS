@echo off
rem Essai au casque qui note chaque appui de la gachette laterale, pour trouver pourquoi une arme ne se prend pas.
rem Le journal va dans Builds\Diagnostic\prises.log (celui de l'essai d'avant : prises-avant.log).
set "DOSSIER=%~dp0..\Builds\Diagnostic"
if not exist "%DOSSIER%\VRFPS.exe" (
  echo Version de diagnostic absente : Builds\Diagnostic
  pause
  exit /b 1
)
if exist "%DOSSIER%\prises.log" move /y "%DOSSIER%\prises.log" "%DOSSIER%\prises-avant.log" >nul
start "" "%DOSSIER%\VRFPS.exe" -heberger -journal-prises -logFile "%DOSSIER%\prises.log" -screen-fullscreen 0 -screen-width 1280 -screen-height 720
