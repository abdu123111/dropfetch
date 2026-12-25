[CmdletBinding()]
param(
    [string]$OutDir = ''
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path (Join-Path $PSScriptRoot 'dist') 'test'
}

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "C# 5.0 compiler not found at: $csc"
}

$srcRoot = Join-Path $PSScriptRoot 'src'
$testsRoot = Join-Path $PSScriptRoot 'tests'

if (-not (Test-Path $srcRoot)) {
    throw "Source directory not found: $srcRoot"
}
if (-not (Test-Path $testsRoot)) {
    throw "Tests directory not found: $testsRoot"
}

$appSources = @(
    Get-ChildItem -Path $srcRoot -Filter '*.cs' -Recurse -File |
        Where-Object { $_.Name -ne 'Program.cs' } |
        Sort-Object FullName |
        ForEach-Object { $_.FullName }
)

$testSources = @(
    Get-ChildItem -Path $testsRoot -Filter '*.cs' -Recurse -File |
        Sort-Object FullName |
        ForEach-Object { $_.FullName }
)

$allSources = @($appSources + $testSources)
if ($allSources.Count -eq 0) {
    throw 'No source or test files found.'
}

if (-not (Test-Path $OutDir)) {
    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
}

$testExe = Join-Path $OutDir 'DropFetchTests.exe'

$cscArgs = @(
    '/nologo',
    '/target:exe',
    '/warn:4',
    '/debug+',
    '/utf8output',
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll',
    '/reference:System.IO.Compression.dll',
    '/reference:System.IO.Compression.FileSystem.dll',
    "/out:$testExe"
)
$cscArgs += $allSources

Write-Host "Compiling DropFetch test suite ($($allSources.Count) files)..." -ForegroundColor Cyan
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    Write-Error "Test compilation failed with exit code $LASTEXITCODE."
    exit $LASTEXITCODE
}

Write-Host "Running DropFetchTests.exe..." -ForegroundColor Cyan
& $testExe
$testExitCode = $LASTEXITCODE

if ($testExitCode -ne 0) {
    Write-Error "Test suite failed with exit code $testExitCode."
    exit $testExitCode
}

Write-Host 'All tests passed.' -ForegroundColor Green
exit 0
