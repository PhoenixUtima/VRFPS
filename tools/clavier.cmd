@echo off
rem Joueur clavier-souris, dans une fenetre. Rejoint la partie VR de ce PC. Autre PC ou Internet : jouer.cmd, puis Rejoindre.
rem Autres choix :
rem   clavier.cmd -heberger                   partie sans casque (une 2e fenetre peut la rejoindre)
rem   clavier.cmd -heberger -bots 3           pareil, avec 3 bots
set "JEU=%~dp0..\Builds\Clavier\VRFPS.exe"
if not exist "%JEU%" (
  echo Pas encore construit : dans Unity, menu VRFPS puis Construire le jeu.
  pause
  exit /b 1
)
rem Sans le pilote du casque : s'il ne repond plus, le jeu resterait bloque au demarrage.
set "XR_RUNTIME_JSON=%~dp0sans-casque.json"
start "" "%JEU%" -clavier -screen-fullscreen 0 -screen-width 1280 -screen-height 720 %*
