@echo off
rem Ouvre le jeu ; casque ou clavier se choisit dedans. Les options ajoutees sont passees au jeu.
set "JEU=%~dp0..\Builds\Clavier\VRFPS.exe"
if not exist "%JEU%" (
  echo Pas encore construit : dans Unity, menu VRFPS puis Construire le jeu.
  pause
  exit /b 1
)
start "" "%JEU%" -menu %*
