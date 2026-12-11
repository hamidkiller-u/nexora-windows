param([Parameter(Mandatory=$true)][string]$Plan)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$p = Get-Content -LiteralPath $Plan -Raw -Encoding UTF8 | ConvertFrom-Json
$started = $false
$success = $false
$restored = $true
$backups = @()
$failure = ''
function Safe-Path([string]$Root, [string]$Relative) {
    $parts = $Relative.Replace('\','/').Split('/')
    foreach ($part in $parts) {
        if (!$part -or $part -eq '.' -or $part -eq '..' -or $part.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0) { throw 'Unsafe update path.' }
    }
    $prefix = [IO.Path]::GetFullPath($Root).TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
    $path = [IO.Path]::GetFullPath((Join-Path $prefix ($parts -join '\')))
    if (!$path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'Update path escaped the application.' }
    for ($q = $path; $q; $q = [IO.Path]::GetDirectoryName($q)) {
        if ((Test-Path -LiteralPath $q) -and ((Get-Item -LiteralPath $q -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Linked update path.' }
        if ($q -eq $prefix.TrimEnd('\')) { break }
    }
    return $path
}
function Hash([string]$Path) {
    $sha = [Security.Cryptography.SHA256]::Create()
    $stream = [IO.File]::OpenRead($Path)
    try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
    finally { $stream.Dispose(); $sha.Dispose() }
}
try {
    if ($p.processId -gt 0 -and (Get-Process -Id $p.processId -ErrorAction SilentlyContinue)) {
        Wait-Process -Id $p.processId -Timeout 120
    }
    if ($p.processId -gt 0 -and (Get-Process -Id $p.processId -ErrorAction SilentlyContinue)) { throw 'The application did not exit.' }
    foreach ($f in $p.files) {
        $target = Safe-Path $p.installedFolder $f.path
        $existed = Test-Path -LiteralPath $target
        if ($existed) {
            if (@($f.previousHashes) -notcontains (Hash $target)) { throw 'The installed file changed before applying the update.' }
        } elseif (@($f.previousHashes).Count -ne 0) { throw 'Missing base file.' }
        if (!$f.delete) {
            $payload = Safe-Path (Join-Path $p.stage 'payload') $f.path
            if ((Get-Item -LiteralPath $payload).Length -ne $f.size -or (Hash $payload) -ne $f.sha256) { throw 'Staged update checksum failed.' }
        }
        $backup = Safe-Path (Join-Path $p.stage 'backup') $f.path
        if ($existed) {
            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($backup)) | Out-Null
            [IO.File]::Copy($target, $backup, $true)
        }
        $backups += [pscustomobject]@{ target=$target; backup=$backup; existed=$existed; oldHash= $(if($existed){Hash $backup}else{''}) }
    }
    $started = $true
    foreach ($f in $p.files) {
        $target = Safe-Path $p.installedFolder $f.path
        if ($f.delete) { [IO.File]::Delete($target) } else {
            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
            [IO.File]::Copy((Safe-Path (Join-Path $p.stage 'payload') $f.path), $target, $true)
            if ((Hash $target) -ne $f.sha256) { throw 'Installed file checksum failed.' }
        }
    }
    $success = $true
} catch {
    $failure = $_.Exception.Message
    if ($started) {
        foreach ($b in $backups) {
            try {
                if ($b.existed) {
                    if (!(Test-Path -LiteralPath $b.target) -or (Hash $b.target) -ne $b.oldHash) { [IO.File]::Copy($b.backup, $b.target, $true) }
                    if ((Hash $b.target) -ne $b.oldHash) { throw 'Rollback checksum failed.' }
                } elseif (Test-Path -LiteralPath $b.target) { [IO.File]::Delete($b.target) }
            } catch { $restored = $false; $failure += '; rollback: ' + $_.Exception.Message }
        }
    }
}
$status = if($success){'success'}elseif($started -and $restored){'rolled-back'}else{'failed'}
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($p.log)) | Out-Null
@{status=$status; version=$p.version; error=$failure; time=[DateTime]::UtcNow.ToString('o')} | ConvertTo-Json | Set-Content -LiteralPath $p.log -Encoding UTF8
if (($success -or $restored) -and $p.relaunch) {
    $exe = Safe-Path $p.installedFolder 'nexora.exe'
    if ([IO.Path]::GetFullPath($p.relaunch) -ne $exe) { throw 'Unexpected relaunch path.' }
    Start-Process -FilePath $exe -WorkingDirectory $p.installedFolder -WindowStyle Normal
}
if ($success) {
    Remove-Item -LiteralPath $p.archive -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $p.stage -Recurse -Force -ErrorAction SilentlyContinue
    exit 0
}
exit 1
