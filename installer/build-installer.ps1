# Gera o instalador do Livre Print Agent (Windows).
# Requisitos: SDK do .NET 8 e Inno Setup 6 (https://jrsoftware.org/isinfo.php).
# Uso (PowerShell, na pasta do projeto):  .\installer\build-installer.ps1
param(
    [string]$Version = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if (-not $Version) {
    $Version = ([xml](Get-Content "$root\LivrePrintAgent.csproj")).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
}
Write-Host "Versão: $Version"

Write-Host "Publicando o agente..."
dotnet publish -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:Version=$Version -o publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou" }

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $iscc) { throw "Inno Setup 6 não encontrado. Instale em https://jrsoftware.org/isdl.php" }

Write-Host "Gerando o instalador..."
& $iscc "/DAppVersion=$Version" "$root\installer\LivrePrintAgent.iss"
if ($LASTEXITCODE -ne 0) { throw "ISCC falhou" }

Write-Host "Pronto: $root\installer\Output\LivrePrintAgent-Setup-$Version.exe"
