@echo off
rem Lance le jeu au choix : casque VR ou clavier-souris. Les options ajoutees sont passees au jeu.
set "JEU=%~dp0..\Builds\Clavier\VRFPS.exe"
if not exist "%JEU%" (
  echo Pas encore construit : dans Unity, menu VRFPS puis Construire le jeu.
  pause
  exit /b 1
)
echo.
echo   1  Casque VR
echo   2  Clavier-souris, nouvelle partie
echo   3  Clavier-souris, rejoindre la partie deja lancee sur ce PC
echo.
choice /c 123 /n /m "Ton choix : "
set "MODE=%errorlevel%"
set "FENETRE=-screen-fullscreen 0 -screen-width 1280 -screen-height 720"
if "%MODE%"=="3" (
  start "" "%JEU%" -clavier %FENETRE% %*
  exit /b
)
choice /c 01234 /n /m "Nombre de bots (0 a 4) : "
set /a BOTS=%errorlevel%-1
if "%MODE%"=="1" start "" "%JEU%" -heberger -bots %BOTS% %FENETRE% %*
if "%MODE%"=="2" start "" "%JEU%" -clavier -heberger -bots %BOTS% %FENETRE% %*
