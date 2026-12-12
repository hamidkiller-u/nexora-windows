param([Parameter(Mandatory=$true)][string]$OutputPath)
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$temporary = Join-Path ([IO.Path]::GetTempPath()) ('nexora-source-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temporary | Out-Null
try {
    $prefix = $repoRoot.TrimEnd('\') + '\'
    $allowed = @('.cs','.csproj','.xaml','.manifest','.gz','.rules','.ps1','.json','.md','.targets','.props','.yml','.yaml','.ico','.png','.txt','.kt','.py')
    foreach ($file in Get-ChildItem -LiteralPath $repoRoot -Recurse -File -Force) {
        $relative = $file.FullName.Substring($prefix.Length).Replace('\','/')
        if ($relative -match '^docs/assets/|(^|/)(bin|obj|dist|lib|\.git|\.vs|work|outputs|build|_verify)(/|$)|^Tests/_[^/]*(/|$)') { continue }
        if ($relative -match '(^|/)(settings\.json|servers\.cache\.json|credentials\.dat|[^/]*-backup\.json|[^/]*\.generated\.json|buildlog\.txt|restlog\.txt)$') { continue }
        if ($allowed -notcontains $file.Extension.ToLowerInvariant() -and $file.Name -notin @('.gitignore','.gitattributes','LICENSE')) { continue }
        $destination = Join-Path $temporary $relative
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $destination
    }
    $violations = @(Get-ChildItem -LiteralPath $temporary -Recurse -File | Where-Object { $_.Extension -in @('.cs','.json','.md','.txt') } | Select-String -Pattern 'sub\.speedest\.org|zo\.xorfuno\.ir|7ReysGX7|e7b5f627-2c4a' -List)
    if ($violations.Count -gt 0) { throw 'Personal fixture detected in source package. No archive created.' }
    if (Test-Path -LiteralPath $OutputPath) { throw 'Choose a new output filename.' }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($temporary, [IO.Path]::GetFullPath($OutputPath), [IO.Compression.CompressionLevel]::Optimal, $false)
    Write-Output "Created source archive: $OutputPath"
}
finally {
    $resolvedTemporary = [IO.Path]::GetFullPath($temporary)
    $temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\') + '\'
    if ($resolvedTemporary.StartsWith($temporaryRoot,[StringComparison]::OrdinalIgnoreCase) -and (Split-Path -Leaf $resolvedTemporary).StartsWith('nexora-source-')) {
        Remove-Item -LiteralPath $resolvedTemporary -Recurse -Force
    }
}
