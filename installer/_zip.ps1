param([ValidateSet('x64','x86')][string]$Architecture = 'x64')
# Publishes the application and packs it into installer\payload.zip (the embedded setup payload).
# Usage:  powershell -NoProfile -ExecutionPolicy Bypass -File installer\_zip.ps1
$ErrorActionPreference = 'Stop'
$root    = Split-Path -Parent $PSScriptRoot          # ...\Nexora
$proj    = Join-Path $root 'nexora\nexora.csproj'
$dist    = Join-Path $root ('dist\app-' + $Architecture)
$payload = Join-Path $PSScriptRoot ('payload-' + $Architecture + '.zip')

& (Join-Path $root 'eng\fetch-openvpn.ps1')

$expectedDist = [IO.Path]::GetFullPath((Join-Path $root ('dist\app-' + $Architecture)))
if ([IO.Path]::GetFullPath($dist) -ne $expectedDist -or -not $expectedDist.StartsWith([IO.Path]::GetFullPath($root).TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid publish directory.' }
if (Test-Path -LiteralPath $dist) { Remove-Item -LiteralPath $dist -Recurse -Force }
New-Item -ItemType Directory -Path $dist -Force | Out-Null

# RuntimeIdentifier/win-x64 + SelfContained live in nexora.csproj, so a plain publish
# bundles coreclr/hostfxr and the WPF runtime next to nexora.exe.
& dotnet publish $proj -c Release -r ('win-' + $Architecture) '-p:PlatformTarget=AnyCPU' -o $dist --nologo -p:NuGetAudit=false -m:1 -nodeReuse:false
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

foreach ($need in @('nexora.exe', 'config\branding.json', 'singbox\sing-box.exe', 'xray\xray.exe', 'dnstt\dnstt-client.exe', 'licenses\dnstt-COPYING.txt')) {
    $path = Join-Path $dist $need
    if (-not (Test-Path $path)) { throw "publish output is missing $need ($path)" }
}

$files = (Get-ChildItem -Recurse -File $dist).Count
if ($files -lt 300) {
    throw "publish output has only $files files; the self-contained .NET runtime was not copied."
}

if (Test-Path $payload) { Remove-Item -Force $payload }
# No top-level folder inside the zip: setup extracts the entries straight into <dir>\app.
Compress-Archive -Path (Join-Path $dist '*') -DestinationPath $payload -CompressionLevel Optimal
if (-not (Test-Path $payload)) { throw 'payload.zip was not created.' }

Write-Output ("payload: " + $payload)
Write-Output ("files  : " + $files)
Write-Output ("size   : " + [math]::Round((Get-Item $payload).Length / 1MB, 1) + " MB")
