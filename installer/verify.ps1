param([ValidateSet('x64','x86')][string]$Architecture = 'x64')
# Read-only archive inspection. Never runs setup, installs, changes registry, or starts the client.
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$setup = Join-Path $repoRoot ('Nexora-Setup-' + $Architecture + '.exe')
if (-not (Test-Path -LiteralPath $setup)) { throw 'Build the setup first.' }
$versionSource = Get-Content -LiteralPath (Join-Path $repoRoot 'nexora/Properties/AssemblyInfo.cs') -Raw
$versionMatch = [regex]::Match($versionSource, 'AssemblyInformationalVersion\("([^"]+)"\)')
if (-not $versionMatch.Success) { throw 'Application version was not found.' }
$expectedVersion = $versionMatch.Groups[1].Value
if ([Diagnostics.FileVersionInfo]::GetVersionInfo($setup).ProductVersion -ne $expectedVersion) { throw 'Setup metadata version differs from the application version.' }
Write-Output "PASS setup metadata version: $expectedVersion"
Add-Type -AssemblyName System.IO.Compression
$assembly = [Reflection.Assembly]::LoadFile($setup)
$stream = $assembly.GetManifestResourceStream('payload.zip')
if ($null -eq $stream) { throw 'Embedded payload.zip is missing.' }
$zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Read)
try {
    $names = @($zip.Entries | ForEach-Object { $_.FullName.Replace('\','/') })
    foreach ($required in @('nexora.exe','nexora.dll','Nexora.Core.dll','Nexora.Infrastructure.dll','hostfxr.dll','coreclr.dll','config/branding.json','singbox/sing-box.exe','xray/xray.exe','dnstt/dnstt-client.exe','licenses/dnstt-COPYING.txt','licenses/go-LICENSE.txt','THIRD_PARTY_NOTICES.md','prerequisites/OpenVPN-2.7.10-I001-amd64.msi','prerequisites/OpenVPN-2.7.10-I001-x86.msi')) {
        if ($names -notcontains $required) { throw "Missing payload entry: $required" }
    }
    foreach ($entry in $zip.Entries) {
        if ($entry.FullName -match '(^|[/\\])\.\.([/\\]|$)|^[A-Za-z]:|^[/\\]') { throw 'Unsafe payload path.' }
        if ($entry.FullName -match '(^|[/\\])(settings\.json|servers\.cache\.json|credentials\.dat|[^/\\]*-backup\.json)$') { throw 'Personal state must not be shipped.' }
    }
    Write-Output "PASS embedded payload: $($zip.Entries.Count) entries, required cores/runtime present, no personal state."
    Write-Output "SHA256 $((Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash)"
}
finally { $zip.Dispose(); $stream.Dispose() }
