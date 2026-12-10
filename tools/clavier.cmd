@echo off
rem Joueur clavier-souris, dans une fenetre. Rejoint la partie VR de ce PC ; autres choix :
rem   clavier.cmd -rejoindre 192.168.1.20     partie d un autre PC
rem   clavier.cmd -heberger                   partie sans casque (une 2e fenetre peut la rejoindre)
rem   clavier.cmd -heberger -bots 3           pareil, avec 3 bots
set "JEU=%~dp0..\Builds\Clavier\VRFPS.exe"
if not exist "%JEU%" (
  echo Pas encore construit : dans Unity, menu VRFPS puis Construire la version clavier-souris.
  pause
  exit /b 1
)
start "" "%JEU%" -clavier -screen-fullscreen 0 -screen-width 1280 -screen-height 720 %*
