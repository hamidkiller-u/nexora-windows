param([switch]$VerifyOnly, [ValidateSet('x64','x86')][string]$Architecture = 'x64')
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$manifestName = if ($Architecture -eq 'x86') { 'cores.x86.json' } else { 'cores.json' }
$assetRoot = if ($Architecture -eq 'x86') { Join-Path $repoRoot 'assets\x86' } else { Join-Path $repoRoot 'assets' }
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot $manifestName) -Raw | ConvertFrom-Json
foreach ($core in $manifest) {
    $targetDirectory = Join-Path $assetRoot $core.folder
    $targetFile = Join-Path $targetDirectory $core.file
    if (-not (Test-Path -LiteralPath $targetFile)) {
        if ($VerifyOnly) { throw "Missing core: $($core.folder)" }
        $scratchDirectory = Join-Path ([IO.Path]::GetTempPath()) ('nexora-core-' + [Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $scratchDirectory | Out-Null
        try {
            $download = Join-Path $scratchDirectory 'core.zip'
            Invoke-WebRequest -Uri $core.url -OutFile $download
            $unpacked = Join-Path $scratchDirectory 'unpacked'
            Expand-Archive -LiteralPath $download -DestinationPath $unpacked
            $candidate = Join-Path $unpacked $core.entry
            if (-not (Test-Path -LiteralPath $candidate)) { throw "Missing archive entry for $($core.folder)." }
            if ((Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash -ne $core.sha256) { throw "Core checksum mismatch: $($core.folder). Verify the upstream release and update eng/cores.json explicitly." }
            New-Item -ItemType Directory -Force -Path $targetDirectory | Out-Null
            Copy-Item -LiteralPath $candidate -Destination $targetFile
        }
        finally {
            $resolvedScratch = [IO.Path]::GetFullPath($scratchDirectory)
            $temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\') + '\'
            if ($resolvedScratch.StartsWith($temporaryRoot, [StringComparison]::OrdinalIgnoreCase) -and (Split-Path -Leaf $resolvedScratch).StartsWith('nexora-core-')) {
                Remove-Item -LiteralPath $resolvedScratch -Recurse -Force
            }
        }
    }
    if ((Get-FileHash -LiteralPath $targetFile -Algorithm SHA256).Hash -ne $core.sha256) { throw "Core checksum mismatch: $($core.folder)." }
    Write-Output "Verified $($core.folder) $($core.version)"
}

