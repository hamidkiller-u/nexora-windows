param(
    [Parameter(Mandatory=$true)][string]$CurrentPath,
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [ValidateSet('x64','x86')][string]$Architecture = 'x64',
    [string]$BaselineManifest,
    [string[]]$CompatibleManifests = @(),
    [switch]$ManagedOnly
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
$current = [IO.Path]::GetFullPath($CurrentPath).TrimEnd('\')
$output = [IO.Path]::GetFullPath($OutputDirectory).TrimEnd('\')
if ($output.StartsWith($current + '\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Output must be outside the application files.' }
[IO.Directory]::CreateDirectory($output) | Out-Null
$version = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $current 'nexora.dll')).Version.ToString(3)
$files = @()
foreach ($file in Get-ChildItem -LiteralPath $current -Recurse -File | Sort-Object FullName) {
    if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked publish file.' }
    $relative = $file.FullName.Substring($current.Length+1).Replace('\','/')
    if ($relative -match '(^|/)(settings\.json|servers\.cache\.json|credentials\.dat|[^/]*-backup\.json)$') { throw 'Personal state in publish output.' }
    if ($file.Extension -eq '.pdb' -or $relative -eq '_nexora-patch.json') { continue }
    $files += [ordered]@{path=$relative;size=$file.Length;sha256=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()}
}
$snapshot = [ordered]@{format=1;version=$version;architecture=$Architecture;files=$files}
$utf8 = [Text.UTF8Encoding]::new($false)
$snapshotPath = Join-Path $output ('Nexora-Windows-Files-' + $Architecture + '.json')
[IO.File]::WriteAllText($snapshotPath,($snapshot | ConvertTo-Json -Depth 10),$utf8)
Write-Output ('File inventory: ' + $snapshotPath)
if (!$BaselineManifest) { return }
$baseline = Get-Content -LiteralPath $BaselineManifest -Raw -Encoding UTF8 | ConvertFrom-Json
if ($baseline.format -ne 1 -or $baseline.architecture -ne $Architecture) { throw 'Wrong baseline format or architecture.' }
if ([version]$baseline.version -ge [version]$version) { Write-Output 'No newer version to package.'; return }
$before = @{}
foreach ($f in $baseline.files) {
    if ($before.ContainsKey($f.path)) { throw 'Duplicate baseline path.' }
    $before[$f.path] = $f
}
# Accept only hashes from published inventories, including known mixed managed-only installations.
$known = @{}
# Managed-only upgrades retain the published 0.9.18 app host and dependency manifest.
# Include their exact published hashes even if the local inventory archive is incomplete.
$recovery = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'recovery-inventories') -Filter "*-$Architecture.json" -File | Where-Object {
    [version](Get-Content -LiteralPath $_.FullName -Raw | ConvertFrom-Json).version -le [version]$baseline.version
} | Select-Object -ExpandProperty FullName)
foreach ($manifestPath in @($BaselineManifest) + $CompatibleManifests + $recovery) {
    $inventory = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $legacy = $inventory.version -eq '0.9.3' -and !$inventory.format
    if ((!$legacy -and ($inventory.format -ne 1 -or $inventory.architecture -ne $Architecture)) -or [version]$inventory.version -gt [version]$baseline.version) { throw 'Incompatible recovery inventory.' }
    foreach ($f in $inventory.files) { $known[$f.path] = @(@($known[$f.path]) + @($f.sha256) | Where-Object { $_ } | Select-Object -Unique) }
}
$after = @{}
$changed = @()
foreach ($f in $files) {
    $after[$f.path] = $f
    if ($ManagedOnly -and $f.path -notin @('nexora.dll','Nexora.Core.dll','Nexora.Infrastructure.dll','THIRD_PARTY_NOTICES.md') -and !$f.path.StartsWith('prerequisites/') -and !$f.path.StartsWith('licenses/openvpn/')) { continue }
    $old = $before[$f.path]
    if (!$old -or $old.sha256 -ne $f.sha256 -or @($known[$f.path] | Where-Object { $_ -ne $f.sha256 }).Count -gt 0) {
        $hashes = @(); if($old){$hashes=@(@($known[$f.path]) + @($f.sha256) | Select-Object -Unique)}
        $changed += [ordered]@{path=$f.path;sha256=$f.sha256;size=$f.size;previousHashes=$hashes;delete=$false}
    }
}
foreach ($f in $baseline.files) {
    if ($ManagedOnly -and $f.path -notin @('nexora.dll','Nexora.Core.dll','Nexora.Infrastructure.dll','THIRD_PARTY_NOTICES.md') -and !$f.path.StartsWith('prerequisites/') -and !$f.path.StartsWith('licenses/openvpn/')) { continue }
    if (!$after.ContainsKey($f.path)) { $changed += [ordered]@{path=$f.path;sha256='';size=0;previousHashes=@($known[$f.path]);delete=$true} }
}
if ($changed.Count -eq 0) { Write-Output 'No changed application files.'; return }
$metadata = [ordered]@{format=1;fromVersion=$baseline.version;version=$version;architecture=$Architecture;files=$changed}
$zipPath = Join-Path $output ('Nexora-Windows-Update-' + $baseline.version + '-to-' + $version + '-' + $Architecture + '.zip')
if (Test-Path -LiteralPath $zipPath) { throw 'Inspect the existing package before recreating it.' }
$zip = [IO.Compression.ZipFile]::Open($zipPath,[IO.Compression.ZipArchiveMode]::Create)
try {
    $entry = $zip.CreateEntry('_nexora-patch.json')
    $writer = [IO.StreamWriter]::new($entry.Open(),$utf8)
    try {$writer.Write(($metadata | ConvertTo-Json -Depth 10))} finally {$writer.Dispose()}
    foreach ($f in $changed) {
        if ($f.delete) { continue }
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $current $f.path),$f.path,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally { $zip.Dispose() }
Write-Output ('Changed files: ' + $changed.Count + '; package: ' + $zipPath)
