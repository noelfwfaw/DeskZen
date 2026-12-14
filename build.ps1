# DeskZen build script (ASCII only to avoid PowerShell 5 encoding issues)
# Compiles with the .NET Framework 4.8 compiler bundled with Windows (no SDK required).
param(
    [switch]$Run
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "C# compiler not found: $csc" }

$bin = Join-Path $root 'bin'
if (-not (Test-Path $bin)) { New-Item -ItemType Directory -Path $bin | Out-Null }

$sources = @(Get-ChildItem (Join-Path $root 'src') -Recurse -Filter *.cs | ForEach-Object { $_.FullName })
if ($sources.Count -eq 0) { throw 'No source files found' }

$cscArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/codepage:65001',
    '/warn:4',
    ('/out:' + (Join-Path $bin 'DeskZen.exe')),
    ('/win32manifest:' + (Join-Path $root 'app.manifest')),
    '/r:System.dll',
    '/r:System.Core.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    '/r:System.Runtime.Serialization.dll'
)
$icon = Join-Path $root 'assets\app.ico'
if (Test-Path $icon) { $cscArgs += ('/win32icon:' + $icon) }
$cscArgs += $sources

$sw = [System.Diagnostics.Stopwatch]::StartNew()
& $csc $cscArgs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$sw.Stop()

$exe = Get-Item (Join-Path $bin 'DeskZen.exe')
Write-Host ("Build OK: {0} ({1:N0} bytes, {2:N0} ms)" -f $exe.FullName, $exe.Length, $sw.ElapsedMilliseconds) -ForegroundColor Green

if ($Run) { Start-Process $exe.FullName }
