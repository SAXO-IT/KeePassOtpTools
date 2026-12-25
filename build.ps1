# Baut KeePassOtpTools fuer Windows.
#   .\build.ps1 [-KeePassDir <Pfad>] [-Configuration Release|Debug] [-Test]
param(
    [string]$KeePassDir = "C:\Program Files\KeePass Password Safe 2",
    [ValidateSet("Release", "Debug")]
    [string]$Configuration = "Release",
    [switch]$Test
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version 2.0

if (-not (Test-Path -LiteralPath (Join-Path $KeePassDir "KeePass.exe"))) {
    throw "KeePass.exe nicht gefunden in: $KeePassDir"
}
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "dotnet wurde nicht gefunden. Bitte das .NET SDK installieren: https://dotnet.microsoft.com/download"
}
$KeePassDir = (Resolve-Path -LiteralPath $KeePassDir).Path

$out = Join-Path $PSScriptRoot "artifacts/$Configuration"
$dist = Join-Path $PSScriptRoot "dist/windows/KeePassOtpTools"
foreach ($dir in @($out, $dist)) {
    if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }
    New-Item -Path $dir -ItemType Directory -Force | Out-Null
}

function Invoke-Build([string]$Project, [string]$Output) {
    & dotnet build (Join-Path $PSScriptRoot $Project) -c $Configuration "-p:KeePassDir=$KeePassDir" -o $Output
    if ($LASTEXITCODE -ne 0) { throw "Der Build von $Project ist fehlgeschlagen (Exit-Code $LASTEXITCODE)." }
}

Invoke-Build "src/KeePassOtpTools/KeePassOtpTools.csproj" (Join-Path $out "plugin")

if ($Test) {
    $testOut = Join-Path $out "tests"
    Invoke-Build "tests/KeePassOtpTools.Tests/KeePassOtpTools.Tests.csproj" $testOut
    & (Join-Path $testOut "KeePassOtpTools.Tests.exe")
    if ($LASTEXITCODE -ne 0) { throw "Die Tests sind fehlgeschlagen." }
}

foreach ($name in @("KeePassOtpTools.dll", "QRCoder.dll")) {
    Copy-Item -LiteralPath (Join-Path $out "plugin/$name") -Destination $dist
}
foreach ($name in @("LICENSE.txt", "NOTICE.txt", "README.md")) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $dist
}

Write-Host ""
Write-Host "Fertig: $dist" -ForegroundColor Green
Write-Host "Diesen Ordner in den Plugins-Ordner von KeePass kopieren und KeePass neu starten."
