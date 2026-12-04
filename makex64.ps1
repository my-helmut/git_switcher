[CmdletBinding()]
param(
    [ValidateSet("Release", "Debug")]
    [string]$Configuration = "Release",

    [switch]$FrameworkDependent,

    [switch]$SkipClean
)

$ErrorActionPreference = "Stop"

$projectPath = Join-Path $PSScriptRoot "src\GitHubSwitcher.Desktop\GitHubSwitcher.Desktop.csproj"
$outputDir = Join-Path $PSScriptRoot "dist\x64"

if (-not (Test-Path $projectPath)) {
    throw "Projektdatei nicht gefunden: $projectPath"
}

if (-not $SkipClean -and (Test-Path $outputDir)) {
    Write-Host "Bereinige Zielverzeichnis: $outputDir" -ForegroundColor Cyan
    Remove-Item -Path $outputDir -Recurse -Force
}

$selfContained = if ($FrameworkDependent) { "false" } else { "true" }

$publishArgs = @(
    "publish",
    $projectPath,
    "-c", $Configuration,
    "-r", "win-x64",
    "--self-contained", $selfContained,
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-p:DebugType=None",
    "-p:DebugSymbols=false",
    "-o", $outputDir
)

Write-Host "Erstelle Windows x64 Single-File App ($Configuration, SelfContained=$selfContained)..." -ForegroundColor Cyan
& dotnet @publishArgs

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish fehlgeschlagen (Exit-Code: $LASTEXITCODE)."
}

$exePath = Join-Path $outputDir "GitHubSwitcher.Desktop.exe"
if (Test-Path $exePath) {
    $fileInfo = Get-Item $exePath
    $sizeMb = [Math]::Round($fileInfo.Length / 1MB, 2)
    Write-Host ""
    Write-Host "Single-File Build erfolgreich erstellt:" -ForegroundColor Green
    Write-Host "  Datei : $($fileInfo.FullName)"
    Write-Host "  Größe : $sizeMb MB"
}
else {
    Write-Host "Build abgeschlossen. Ausgabe unter: $outputDir" -ForegroundColor Green
}
