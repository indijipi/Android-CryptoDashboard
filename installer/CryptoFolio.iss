; Programme d'installation de CryptoDashboard (anciennement CryptoFolio) (Inno Setup 6)
; Compilé par tools\build-installer.ps1, qui fournit AppVersion et SourceDir.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\app"
#endif

#define AppName "CryptoDashboard"
#define AppExe "CryptoFolio.exe"

[Setup]
; Identifiant fixe : permet aux nouvelles versions de remplacer l'ancienne.
AppId={{6F1B7C2E-4A8D-4C59-9E3B-2D7A5F0C8B41}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=CryptoDashboard
VersionInfoVersion={#AppVersion}
VersionInfoDescription=Installation de {#AppName}
; Installation par utilisateur, sans droits administrateur (choix possible au lancement).
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\dist
OutputBaseFilename=CryptoDashboard-Setup-{#AppVersion}
SetupIconFile=..\src\CryptoFolio.App\Assets\CryptoFolio.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
; Ferme l'application si elle est ouverte pendant une mise à jour.
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[Code]
// À la désinstallation, les données personnelles sont conservées par défaut
// (une réinstallation les retrouve). L'utilisateur peut choisir de les effacer.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    DataDir := ExpandConstant('{localappdata}\CryptoFolio');
    if DirExists(DataDir) then
      if SuppressibleMsgBox('Voulez-vous aussi supprimer vos données CryptoDashboard (opérations, paramètres et clé API) ?' + #13#10#13#10 +
                            'Choisissez Non pour les retrouver si vous réinstallez l''application.' + #13#10 +
                            'Pensez à exporter une sauvegarde avant de répondre Oui.',
                            mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
        DelTree(DataDir, True, True, True);
  end;
end;
