[CmdletBinding()]
param(
    [string]$OutDir = '',
    [switch]$DebugBuild
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $PSScriptRoot 'dist'
}

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "C# 5.0 compiler not found at: $csc"
}

$srcRoot = Join-Path $PSScriptRoot 'src'
if (-not (Test-Path $srcRoot)) {
    throw "Source directory not found: $srcRoot"
}

$sources = @(
    Get-ChildItem -Path $srcRoot -Filter '*.cs' -Recurse -File |
        Sort-Object FullName |
        ForEach-Object { $_.FullName }
)

if ($sources.Count -eq 0) {
    throw "No C# source files found under: $srcRoot"
}

if (-not (Test-Path $OutDir)) {
    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
}

$exePath = Join-Path $OutDir 'DropFetch.exe'

$cscArgs = @(
    '/nologo',
    '/target:winexe',
    '/warn:4',
    '/utf8output',
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll',
    '/reference:System.IO.Compression.dll',
    '/reference:System.IO.Compression.FileSystem.dll',
    "/out:$exePath"
)

if ($DebugBuild) {
    $cscArgs += '/debug+'
    $cscArgs += '/define:DEBUG'
}
else {
    $cscArgs += '/optimize+'
}

$cscArgs += $sources

Write-Host "Building DropFetch ($($sources.Count) source files)..." -ForegroundColor Cyan
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    Write-Error "Compilation failed with exit code $LASTEXITCODE."
    exit $LASTEXITCODE
}

$fileInfo = Get-Item $exePath
$sizeKb = [Math]::Round($fileInfo.Length / 1024.0, 1)
Write-Host "Build succeeded: $exePath ($sizeKb KB)" -ForegroundColor Green
exit 0
