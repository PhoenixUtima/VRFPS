; Installateur du jeu, par joueur (sans droits d'administrateur). Compile par tools/installateur.sh.
; Textes sans accents hors de la langue : ISCC lit ce fichier sans BOM.
[Setup]
AppId=VRFPS-PhoenixUtima
AppName=VRFPS
AppVersion={#Version}
AppPublisher=PhoenixUtima
AppPublisherURL=https://github.com/PhoenixUtima/VRFPS
DefaultDirName={localappdata}\Programs\VRFPS
DefaultGroupName=VRFPS
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\VRFPS.exe
OutputDir={#Sortie}
OutputBaseFilename=VRFPS-Installateur-{#Version}

[Languages]
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "bureau"; Description: "{cm:CreateDesktopIcon}"

[InstallDelete]
; Une mise a jour repart de zero : pas de fichier d'une ancienne version.
Type: filesandordirs; Name: "{app}\VRFPS_Data"

[Files]
Source: "{#Jeu}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\VRFPS (casque VR)"; Filename: "{app}\VRFPS.exe"
Name: "{group}\VRFPS (clavier-souris)"; Filename: "{app}\VRFPS.exe"; Parameters: "-clavier -menu"
Name: "{userdesktop}\VRFPS (casque VR)"; Filename: "{app}\VRFPS.exe"; Tasks: bureau
Name: "{userdesktop}\VRFPS (clavier-souris)"; Filename: "{app}\VRFPS.exe"; Parameters: "-clavier -menu"; Tasks: bureau
