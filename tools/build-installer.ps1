# Construit l'installateur de CryptoFolio : dist\CryptoDashboard-Setup-<version>.exe
# Usage : pwsh tools/build-installer.ps1
# Prérequis : SDK .NET 10 et Inno Setup 6 (winget install JRSoftware.InnoSetup).
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$proj = Join-Path $root 'src\CryptoFolio.App\CryptoFolio.App.csproj'
$out = Join-Path $root 'artifacts\app'

[xml]$csproj = Get-Content $proj
$version = ($csproj.Project.PropertyGroup.Version | Where-Object { $_ }) | Select-Object -First 1
if (-not $version) { throw "Version introuvable dans $proj" }

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 introuvable : winget install JRSoftware.InnoSetup" }

Write-Host "1/3 Tests…"
dotnet test (Join-Path $root 'tests\CryptoFolio.Tests') -c Release --nologo -v q
if ($LASTEXITCODE) { throw "Des tests échouent : installateur non construit." }

Write-Host "2/3 Publication autonome (runtime .NET inclus) de la version $version…"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish $proj -c Release -r win-x64 --self-contained true -o $out --nologo -v q
if ($LASTEXITCODE) { throw "La publication a échoué." }

Write-Host "3/3 Compilation de l'installateur…"
& $iscc /Q "/DAppVersion=$version" "/DSourceDir=$out" (Join-Path $root 'installer\CryptoFolio.iss')
if ($LASTEXITCODE) { throw "Inno Setup a échoué." }

$setup = Join-Path $root "dist\CryptoDashboard-Setup-$version.exe"
$size = [Math]::Round((Get-Item $setup).Length / 1MB, 1)
Write-Host "Installateur prêt : $setup ($size Mo)"
