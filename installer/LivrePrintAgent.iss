; Instalador do Livre Print Agent (Inno Setup 6.3 ou mais novo).
; Gera: installer\Output\LivrePrintAgent-Setup-<versão>.exe
; Compile com build-installer.ps1 (publica o agente e chama o ISCC) ou abra este arquivo no Inno Setup Compiler
; depois de rodar o "dotnet publish" (veja o README).

#ifndef AppVersion
  #define AppVersion "1.1.0"
#endif
#define AppName "Livre Print Agent"
#define AppExe "LivrePrintAgent.exe"
; Pasta com o executável publicado (self-contained, arquivo único).
#ifndef PublishDir
  #define PublishDir "..\publish"
#endif

[Setup]
; Não troque este GUID: é ele que faz uma nova versão atualizar a instalada, em vez de duplicar.
AppId={{8F3C1B6E-5A24-4D7B-9C61-2E0A7D4F9B13}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Livre e Leve
VersionInfoVersion={#AppVersion}
; Instalação por usuário (sem pedir administrador): o agente inicia com o Windows na conta de quem instala,
; e o agent.config.json e os logs ficam acessíveis a essa pessoa.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\LivrePrintAgent
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
OutputDir=Output
OutputBaseFilename=LivrePrintAgent-Setup-{#AppVersion}
SetupIconFile=..\app.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Se o agente estiver rodando (mutex do Program.cs), o instalador avisa e fecha antes de atualizar.
AppMutex=LivrePrintAgent.SingleInstance
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "startup"; Description: "Iniciar o agente com o Windows (recomendado)"; GroupDescription: "Opções:"
Name: "desktopicon"; Description: "Criar um atalho na área de trabalho"; GroupDescription: "Opções:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
; A configuração só é gravada se ainda não existir: atualizar o programa não apaga o que a pessoa editou.
Source: "agent.config.json"; DestDir: "{app}"; Flags: onlyifdoesntexist

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\Configuração do agente (agent.config.json)"; Filename: "notepad.exe"; Parameters: """{app}\agent.config.json"""
Name: "{group}\Desinstalar {#AppName}"; Filename: "{uninstallexe}"
Name: "{userdesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; Mesma chave e valor que o próprio agente grava no menu "Iniciar com o Windows" (TrayApp.cs).
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "LivrePrintAgent"; ValueData: """{app}\{#AppExe}"""; Flags: uninsdeletevalue; Tasks: startup

[Run]
Filename: "{app}\{#AppExe}"; Description: "Abrir o {#AppName} agora"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Fecha o agente antes de remover os arquivos.
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM {#AppExe}"; Flags: runhidden; RunOnceId: "StopLivrePrintAgent"

[UninstallDelete]
Type: filesandordirs; Name: "{app}"
