[CmdletBinding()]
param(
    [ValidateSet("Release", "Debug")]
    [string]$Configuration = "Release",

    [switch]$FrameworkDependent,

    [switch]$SkipClean
)

$ErrorActionPreference = "Stop"

$desktopProjectPath = Join-Path $PSScriptRoot "src\GitHubSwitcher.Desktop\GitHubSwitcher.Desktop.csproj"
$cliProjectPath = Join-Path $PSScriptRoot "src\GitHubSwitcher.Cli\GitHubSwitcher.Cli.csproj"
$outputDir = Join-Path $PSScriptRoot "dist\x64"

foreach ($projectPath in @($desktopProjectPath, $cliProjectPath)) {
    if (-not (Test-Path $projectPath)) {
        throw "Projektdatei nicht gefunden: $projectPath"
    }
}

if (-not $SkipClean -and (Test-Path $outputDir)) {
    Write-Host "Bereinige Zielverzeichnis: $outputDir" -ForegroundColor Cyan
    Remove-Item -Path $outputDir -Recurse -Force
}

$selfContained = if ($FrameworkDependent) { "false" } else { "true" }

function Publish-App {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ProjectPath,

        [Parameter(Mandatory = $true)]
        [string]$Label
    )

    $publishArgs = @(
        "publish",
        $ProjectPath,
        "-c", $Configuration,
        "-r", "win-x64",
        "--self-contained", $selfContained,
        "-p:PublishSingleFile=true",
        "-p:IncludeNativeLibrariesForSelfExtract=true",
        "-p:DebugType=None",
        "-p:DebugSymbols=false",
        "-o", $outputDir
    )

    Write-Host "Erstelle $Label ($Configuration, SelfContained=$selfContained)..." -ForegroundColor Cyan
    & dotnet @publishArgs

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish für $Label fehlgeschlagen (Exit-Code: $LASTEXITCODE)."
    }
}

Publish-App -ProjectPath $desktopProjectPath -Label "Windows x64 Single-File Desktop-App"
Publish-App -ProjectPath $cliProjectPath -Label "Windows x64 Single-File CLI (gitswitch)"

$artifacts = @(
    [pscustomobject]@{ Name = "Desktop-App"; FileName = "GitHubSwitcher.Desktop.exe" },
    [pscustomobject]@{ Name = "CLI"; FileName = "gitswitch.exe" }
)

$rows = foreach ($artifact in $artifacts) {
    $exePath = Join-Path $outputDir $artifact.FileName
    if (Test-Path $exePath) {
        $fileInfo = Get-Item $exePath
        [pscustomobject]@{
            Name   = $artifact.Name
            Datei  = $fileInfo.FullName
            Groesse = "{0:N2} MB" -f ([Math]::Round($fileInfo.Length / 1MB, 2))
            Status = "OK"
        }
    }
    else {
        [pscustomobject]@{
            Name   = $artifact.Name
            Datei  = $exePath
            Groesse = "-"
            Status = "FEHLT"
        }
    }
}

Write-Host ""

if ($rows.Status -contains "FEHLT") {
    Write-Warning "Nicht alle Artefakte wurden erzeugt. Ausgabe unter: $outputDir"
    $rows | Format-Table -AutoSize
}
else {
    Write-Host "Single-File Builds erfolgreich erstellt:" -ForegroundColor Green
    $rows | Format-Table -AutoSize
}