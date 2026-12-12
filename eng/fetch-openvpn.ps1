param()
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'openvpn.json') -Raw | ConvertFrom-Json
$destination = Join-Path $repoRoot 'assets\openvpn'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
foreach ($package in $manifest.packages) {
    $path = Join-Path $destination $package.file
    if (!(Test-Path -LiteralPath $path) -or (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $package.sha256) {
        $temporary = $path + '.download'
        try {
            Invoke-WebRequest -Uri $package.url -OutFile $temporary
            if ((Get-FileHash -LiteralPath $temporary -Algorithm SHA256).Hash -ne $package.sha256) { throw 'OpenVPN package checksum mismatch.' }
            Move-Item -LiteralPath $temporary -Destination $path -Force
        } finally { if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary -Force } }
    }
    $signature = Get-AuthenticodeSignature -LiteralPath $path
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=OpenVPN Inc\.') { throw 'OpenVPN package signature is not valid.' }
    Write-Output ('Verified official OpenVPN package: ' + $package.file)
}
