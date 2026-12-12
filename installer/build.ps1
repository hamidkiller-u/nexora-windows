param([ValidateSet('x64','x86')][string]$Architecture = 'x64')
# Builds Nexora-Setup.exe (single-file installer, .NET Framework 4.x, no SDK required).
# Usage:  powershell -NoProfile -ExecutionPolicy Bypass -File installer\build.ps1
$ErrorActionPreference = 'Stop'

$root      = Split-Path -Parent $PSScriptRoot          # ...\Nexora
$installer = $PSScriptRoot                              # ...\Nexora\installer
$payload   = Join-Path $installer ('payload-' + $Architecture + '.zip')
$outDir    = Join-Path $installer 'build'
$target    = Join-Path $root ('Nexora-Setup-' + $Architecture + '.exe')
$icon      = Join-Path $root 'nexora\app.ico'

function Find-Csc {
    $candidates = @(
        (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
        (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
    )
    foreach ($c in $candidates) { if (Test-Path $c) { return $c } }
    throw 'csc.exe (the .NET Framework 4 C# compiler) was not found on this machine.'
}

$csc = Find-Csc
Write-Output "compiler: $csc"

& (Join-Path $installer '_zip.ps1') -Architecture $Architecture
if (-not (Test-Path $payload)) { throw 'The application payload was not created.' }
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir -Force | Out-Null }

$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$sources = @(
    (Join-Path $installer 'src\Setup.cs'),
    (Join-Path $installer 'src\Uninstall.cs'),
    (Join-Path $root 'shared\OpenVpnPrerequisite.cs')
)
foreach ($s in $sources) { if (-not (Test-Path $s)) { throw "missing source: $s" } }

$resourceArg = '/resource:"' + $payload + '",payload.zip'
$outArg      = '/out:"' + (Join-Path $outDir ('Nexora-Setup-' + $Architecture + '.exe')) + '"'
$compilerArgs = New-Object System.Collections.ArrayList
[void]$compilerArgs.Add('/nologo')
[void]$compilerArgs.Add('/target:winexe')
[void]$compilerArgs.Add('/platform:anycpu')
[void]$compilerArgs.Add('/optimize+')
if ($Architecture -eq 'x86') { [void]$compilerArgs.Add('/define:BUILD_X86') }
[void]$compilerArgs.Add($outArg)
[void]$compilerArgs.Add($resourceArg)
if (Test-Path $icon) { [void]$compilerArgs.Add('/win32icon:"' + $icon + '"') }

# Framework reference assemblies for the desktop CLR (no SDK / NuGet needed).
foreach ($asm in @(
    'System.dll',
    'System.Core.dll',
    'System.Drawing.dll',
    'System.Windows.Forms.dll',
    'System.IO.Compression.dll',
    'System.IO.Compression.FileSystem.dll'
)) {
    $candidate = Join-Path $fx $asm
    if (Test-Path $candidate) { $compilerArgs += '/r:' + $candidate }
}

$compilerArgs += ($sources | ForEach-Object { '"' + $_ + '"' })

$sw = [Diagnostics.Stopwatch]::StartNew()
$responseFile = Join-Path $outDir 'setup-compiler.rsp'
[IO.File]::WriteAllLines($responseFile, [string[]]$compilerArgs, [Text.UTF8Encoding]::new($true))
& $csc ('@' + $responseFile)
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
$sw.Stop()

$built = Join-Path $outDir ('Nexora-Setup-' + $Architecture + '.exe')
if (-not (Test-Path $built)) { throw 'csc reported success but Nexora-Setup.exe is missing.' }

Copy-Item -Path $built -Destination $target -Force
$size = [math]::Round((Get-Item $target).Length / 1MB, 1)
Write-Output ("built: " + $target)
Write-Output ("size : " + $size + " MB")
Write-Output ("time : " + [math]::Round($sw.Elapsed.TotalSeconds, 1) + " s")
