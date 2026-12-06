param([switch]$VerifyOnly, [ValidateSet('x64','x86')][string]$Architecture = 'x64')
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$version = '20260501'
$sourceUrl = "https://www.bamsoftware.com/software/dnstt/dnstt-$version.zip"
$sourceSha256 = 'A7B21D3D787570D9127643E360E150D2DA7B33AA8039D0546A04DCFE8EE1864F'
$goVersion = '1.27.4'
$goArchiveUrl = "https://go.dev/dl/go$goVersion.windows-amd64.zip"
$goArchiveSha256 = '178AB98950AC69AB25069307DC6ADE79F3816E414CCE95B4DA166A115CDE1E7E'
$binarySha256 = 'ADDDBE72CDB338CA1748757F617038E87FEB5DBE032C0BFF6805915C3FD1FBFE'
$binary = Join-Path $repoRoot 'assets\dnstt\dnstt-client.exe'
if ($Architecture -eq 'x86') { $binary = Join-Path $repoRoot 'assets\x86\dnstt\dnstt-client.exe'; $binarySha256 = '0612952DE18707FC28F0D853514160BF1256445A76955CA3836194298CDB8A86' }
New-Item -ItemType Directory -Path (Split-Path -Parent $binary) -Force | Out-Null
$licenses = Join-Path $repoRoot 'licenses\dnstt'
$requiredLicenses = @(
    @{ Module='github.com/flynn/noise'; Version='v1.0.0' },
    @{ Module='github.com/refraction-networking/utls'; Version='v1.6.6' },
    @{ Module='github.com/xtaci/kcp-go/v5'; Version='v5.6.8' },
    @{ Module='github.com/xtaci/smux'; Version='v1.5.24' },
    @{ Module='golang.org/x/crypto'; Version='v0.21.0' },
    @{ Module='golang.org/x/net'; Version='v0.23.0' },
    @{ Module='github.com/andybalholm/brotli'; Version='v1.0.6' },
    @{ Module='github.com/cloudflare/circl'; Version='v1.3.7' },
    @{ Module='github.com/klauspost/compress'; Version='v1.17.4' },
    @{ Module='github.com/klauspost/cpuid/v2'; Version='v2.2.6' },
    @{ Module='github.com/klauspost/reedsolomon'; Version='v1.12.0' },
    @{ Module='github.com/pkg/errors'; Version='v0.9.1' },
    @{ Module='github.com/templexxx/cpu'; Version='v0.1.0' },
    @{ Module='github.com/templexxx/xorsimd'; Version='v0.4.2' },
    @{ Module='github.com/tjfoc/gmsm'; Version='v1.4.1' },
    @{ Module='golang.org/x/sys'; Version='v0.18.0' },
    @{ Module='golang.org/x/text'; Version='v0.14.0' }
)

if ($VerifyOnly) {
    if (-not (Test-Path -LiteralPath $binary)) { throw 'Missing pinned DNSTT client; run eng/fetch-dnstt.ps1.' }
    & $binary -h *> $null
    if ($LASTEXITCODE -ne 0) { throw 'DNSTT client does not execute on this machine.' }
    if (-not (Test-Path (Join-Path $repoRoot 'licenses\dnstt-COPYING.txt'))) { throw 'Missing DNSTT upstream copyright notice.' }
    if (-not (Test-Path (Join-Path $repoRoot 'licenses\go-LICENSE.txt'))) { throw 'Missing Go toolchain copyright notice.' }
    if (-not (Test-Path -LiteralPath $licenses)) { throw 'Missing bundled DNSTT dependency licences.' }
    foreach ($module in $requiredLicenses) {
        $slug = ($module.Module + '-' + $module.Version) -replace '[^A-Za-z0-9.-]', '_'
        if (-not (Test-Path (Join-Path $licenses ($slug + '-LICENSE.txt')))) { throw "Missing licence for $($module.Module) $($module.Version)." }
    }
    $actualBinarySha256 = (Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash
    if ($actualBinarySha256 -ne $binarySha256) { throw 'DNSTT executable SHA-256 does not match the source-built pinned release.' }
    Write-Output ('Verified DNSTT ' + $version + ' / Go ' + $goVersion + ' / SHA256 ' + $actualBinarySha256)
    exit 0
}

$scratch = Join-Path ([IO.Path]::GetTempPath()) ('nexora-dnstt-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $scratch | Out-Null
try {
    $sourceZip = Join-Path $scratch 'dnstt.zip'
    Invoke-WebRequest -Uri $sourceUrl -OutFile $sourceZip
    if ((Get-FileHash -LiteralPath $sourceZip -Algorithm SHA256).Hash -ne $sourceSha256) { throw 'DNSTT source archive SHA-256 does not match the pinned release.' }
    $sourceRoot = Join-Path $scratch 'source'
    Expand-Archive -LiteralPath $sourceZip -DestinationPath $sourceRoot
    $moduleRoot = Join-Path $sourceRoot "dnstt-$version"

    $goRoot = Join-Path $scratch 'go'
    $goArchive = Join-Path $scratch 'go.zip'
    Invoke-WebRequest -Uri $goArchiveUrl -OutFile $goArchive
    if ((Get-FileHash -LiteralPath $goArchive -Algorithm SHA256).Hash -ne $goArchiveSha256) { throw 'Go compiler archive SHA-256 does not match the pinned version.' }
    Expand-Archive -LiteralPath $goArchive -DestinationPath $goRoot
    $goExe = Join-Path $goRoot 'go\bin\go.exe'
    if (-not (Test-Path -LiteralPath $goExe)) { throw 'Pinned Go compiler is missing from the downloaded archive.' }

    $oldGo = $env:GOROOT
    $oldPath = $env:PATH
    $oldGoos = $env:GOOS
    $oldGoarch = $env:GOARCH
    $oldCgo = $env:CGO_ENABLED
    $oldProxy = $env:GOPROXY
    $oldToolchain = $env:GOTOOLCHAIN
    try {
        $env:GOROOT = Join-Path $goRoot 'go'
        $env:PATH = (Join-Path $env:GOROOT 'bin') + ';' + $oldPath
        $env:GOOS = 'windows'
        $env:GOARCH = if ($Architecture -eq 'x86') { '386' } else { 'amd64' }
        $env:CGO_ENABLED = '0'
        $env:GOPROXY = 'direct'
        $env:GOTOOLCHAIN = 'local'
        Push-Location (Join-Path $moduleRoot 'dnstt-client')
        try {
            & $goExe build -trimpath -buildvcs=false -mod=readonly -ldflags='-s -w' -o $binary .
            if ($LASTEXITCODE -ne 0) { throw "DNSTT build failed with exit code $LASTEXITCODE." }
        }
        finally { Pop-Location }

        $moduleCache = (& $goExe env GOMODCACHE).Trim()
        New-Item -ItemType Directory -Force -Path $licenses | Out-Null
        foreach ($module in $requiredLicenses) {
            $escapedPath = [regex]::Replace($module.Module, '[A-Z]', { param($match) '!' + $match.Value.ToLowerInvariant() })
            $moduleDirectory = Join-Path $moduleCache ($escapedPath + '@' + $module.Version)
            $licenseFile = Get-ChildItem -LiteralPath $moduleDirectory -File -ErrorAction Stop | Where-Object { $_.Name -match '^(LICENSE|COPYING|NOTICE|LICENCE)(\..*)?$' } | Select-Object -First 1
            if (-not $licenseFile) { throw "No licence file found for $($module.Module) $($module.Version)." }
            $slug = ($module.Module + '-' + $module.Version) -replace '[^A-Za-z0-9.-]', '_'
            Copy-Item -LiteralPath $licenseFile.FullName -Destination (Join-Path $licenses ($slug + '-' + $licenseFile.Name + '.txt')) -Force
        }
    }
    finally {
        $env:GOROOT = $oldGo
        $env:PATH = $oldPath
        $env:GOOS = $oldGoos
        $env:GOARCH = $oldGoarch
        $env:CGO_ENABLED = $oldCgo
        $env:GOPROXY = $oldProxy
        $env:GOTOOLCHAIN = $oldToolchain
    }

    $copying = Join-Path $moduleRoot 'COPYING'
    if (-not (Test-Path -LiteralPath $copying)) { throw 'DNSTT upstream copyright notice is missing.' }
    Copy-Item -LiteralPath $copying -Destination (Join-Path $repoRoot 'licenses\dnstt-COPYING.txt') -Force
    # GOROOT was restored above and can be unset on clean CI runners.
    # Copy the licence from the pinned toolchain actually used for this build.
    $goLicense = Join-Path $goRoot 'go\LICENSE'
    if (-not (Test-Path -LiteralPath $goLicense)) { throw 'Go toolchain licence is missing from the compiler archive.' }
    Copy-Item -LiteralPath $goLicense -Destination (Join-Path $repoRoot 'licenses\go-LICENSE.txt') -Force
    $actualBinarySha256 = (Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash
    if ($actualBinarySha256 -ne $binarySha256) { throw 'Built DNSTT executable SHA-256 differs from the expected pinned build.' }
    Write-Output ('Built DNSTT ' + $version + ' / Go ' + $goVersion + ' / SHA256 ' + $actualBinarySha256)
}
finally {
    $resolvedScratch = [IO.Path]::GetFullPath($scratch)
    $temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\') + '\'
    if ($resolvedScratch.StartsWith($temporaryRoot, [StringComparison]::OrdinalIgnoreCase) -and (Split-Path -Leaf $resolvedScratch).StartsWith('nexora-dnstt-')) {
        Remove-Item -LiteralPath $resolvedScratch -Recurse -Force
    }
}
