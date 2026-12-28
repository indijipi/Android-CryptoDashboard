# Construit l'APK Android signé de CryptoFolio : dist\CryptoDashboard-<version>.apk (+ .aab pour le Play Store)
# Usage : pwsh tools/build-apk.ps1
# Prérequis (installés une fois) : SDK .NET dans %LOCALAPPDATA%\Microsoft\dotnet-android avec la charge
# de travail maui-android, JDK 17 Microsoft, SDK Android dans %LOCALAPPDATA%\Android\Sdk.
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$dn = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet-android'
$sdk = Join-Path $env:LOCALAPPDATA 'Android\Sdk'
$jdk = Get-ChildItem "$env:ProgramFiles\Microsoft" -Directory -Filter 'jdk-17*' | Select-Object -Last 1 -ExpandProperty FullName
if (-not (Test-Path "$dn\dotnet.exe")) { throw "SDK .NET Android introuvable ($dn)." }
if (-not $jdk) { throw "JDK 17 introuvable : winget install Microsoft.OpenJDK.17" }

# Clé de signature : créée au premier lancement, à CONSERVER (sans elle, impossible de mettre à jour l'app installée).
$signDir = Join-Path $root 'android-signing'
$keystore = Join-Path $signDir 'cryptofolio.keystore'
$passFile = Join-Path $signDir 'keystore-password.txt'
New-Item -ItemType Directory -Force $signDir | Out-Null
if (-not (Test-Path $keystore)) {
    $bytes = [byte[]]::new(24); [Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
    $pass = [Convert]::ToBase64String($bytes) -replace '[+/=]', 'x'
    Set-Content $passFile $pass -NoNewline
    & "$jdk\bin\keytool.exe" -genkeypair -v -keystore $keystore -alias cryptofolio -keyalg RSA -keysize 3072 -validity 10000 `
        -storepass $pass -keypass $pass -dname "CN=CryptoFolio, O=CryptoFolio, C=FR" | Out-Null
    Write-Host "Clé de signature créée : $keystore (sauvegardez ce dossier !)"
}
$env:CF_KEYSTORE = $keystore
$env:CF_KEYSTORE_PASS = (Get-Content $passFile -Raw).Trim()

$env:DOTNET_ROOT = $dn; $env:DOTNET_MULTILEVEL_LOOKUP = '0'; $env:DOTNET_NOLOGO = '1'
$proj = Join-Path $root 'src\CryptoFolio.Mobile\CryptoFolio.Mobile.csproj'
[xml]$x = Get-Content $proj
$version = ($x.Project.PropertyGroup.ApplicationDisplayVersion | Where-Object { $_ }) | Select-Object -First 1

Write-Host "Compilation Release de CryptoFolio Android $version…"
$out = Join-Path $root 'artifacts\android'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
# Toujours repartir de zéro : des fichiers intermédiaires laissés par une compilation précédente
# (notamment la cible Windows de test, -p:CfWindows=true) ont produit en 1.2.x / 1.3.0 un APK dont la
# bibliothèque native libxamarin-app.so était incomplète : l'application se fermait dès son lancement.
foreach ($d in 'src\CryptoFolio.Mobile\obj', 'src\CryptoFolio.Mobile\bin') {
    $p = Join-Path $root $d
    if (Test-Path $p) { Remove-Item $p -Recurse -Force }
}
& "$dn\dotnet.exe" publish $proj -c Release -f net10.0-android -o $out "-p:AndroidSdkDirectory=$sdk" "-p:JavaSdkDirectory=$jdk" --nologo -v q
if ($LASTEXITCODE) { throw "La compilation a échoué." }

$apk = Get-ChildItem $out -Filter '*-Signed.apk' | Select-Object -First 1
if (-not $apk) { throw "APK signé introuvable dans $out" }
New-Item -ItemType Directory -Force (Join-Path $root 'dist') | Out-Null
$dest = Join-Path $root "dist\CryptoDashboard-$version.apk"
Copy-Item $apk.FullName $dest -Force
# Android App Bundle signé avec la clé d'envoi : c'est ce fichier qu'on dépose sur le Google Play Store.
$aab = Get-ChildItem $out -Filter '*-Signed.aab' | Select-Object -First 1
if ($aab) {
    $aabDest = Join-Path $root "dist\CryptoDashboard-$version.aab"
    Copy-Item $aab.FullName $aabDest -Force
    Write-Host ("AAB (Play Store) prêt : {0} ({1:N1} Mo)" -f $aabDest, ((Get-Item $aabDest).Length / 1MB))
}
Write-Host ("APK prêt : {0} ({1:N1} Mo)" -f $dest, ((Get-Item $dest).Length / 1MB))
