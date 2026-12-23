@echo off
rem Ouvre le menu du jeu, au choix : casque VR ou clavier-souris. Les options ajoutees sont passees au jeu.
set "JEU=%~dp0..\Builds\Clavier\VRFPS.exe"
if not exist "%JEU%" (
  echo Pas encore construit : dans Unity, menu VRFPS puis Construire le jeu.
  pause
  exit /b 1
)
echo.
echo   1  Casque VR
echo   2  Clavier-souris
echo.
choice /c 12 /n /m "Ton choix : "
set "MODE=%errorlevel%"
set "FENETRE=-screen-fullscreen 0 -screen-width 1280 -screen-height 720"
rem Clavier : sans le pilote du casque. S'il ne repond plus, le jeu resterait bloque au demarrage.
if "%MODE%"=="2" set "XR_RUNTIME_JSON=%~dp0sans-casque.json"
if "%MODE%"=="1" start "" "%JEU%" %FENETRE% %*
if "%MODE%"=="2" start "" "%JEU%" -clavier -menu %FENETRE% %*
