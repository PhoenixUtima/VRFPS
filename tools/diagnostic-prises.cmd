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
echo   2  Clavier-souris, plein ecran : menu, puis stand ou ville
echo   3  Casque VR : directement au stand
echo   4  Clavier-souris, petite fenetre (pour ouvrir deux jeux cote a cote)
echo.
choice /c 1234 /n /m "Ton choix : "
set "MODE=%errorlevel%"
set "JOURNAL=-logFile "%DOSSIER%\journaux\%QUAND%.log""
set "PETIT=-screen-fullscreen 0 -screen-width 1280 -screen-height 720"
rem Clavier : sans le pilote du casque. S'il ne repond plus, le jeu resterait bloque au demarrage.
if "%MODE%"=="2" set "XR_RUNTIME_JSON=%DOSSIER%\sans-casque.json"
if "%MODE%"=="4" set "XR_RUNTIME_JSON=%DOSSIER%\sans-casque.json"
set "L=1920"
set "H=1080"
for /f %%a in ('powershell -NoProfile -Command "(Get-CimInstance Win32_VideoController).CurrentHorizontalResolution"') do set "L=%%a"
for /f %%a in ('powershell -NoProfile -Command "(Get-CimInstance Win32_VideoController).CurrentVerticalResolution"') do set "H=%%a"
if "%MODE%"=="1" start "" "%DOSSIER%\VRFPS.exe" -menu -journal-prises %JOURNAL% %PETIT%
if "%MODE%"=="2" start "" "%DOSSIER%\VRFPS.exe" -clavier -menu %JOURNAL% -screen-fullscreen 1 -window-mode borderless -screen-width %L% -screen-height %H%
if "%MODE%"=="3" start "" "%DOSSIER%\VRFPS.exe" -heberger -journal-prises %JOURNAL% %PETIT%
if "%MODE%"=="4" start "" "%DOSSIER%\VRFPS.exe" -clavier -menu %JOURNAL% %PETIT%
