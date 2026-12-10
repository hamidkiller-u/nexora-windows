param([ValidateSet('x64','x86')][string]$Architecture = 'x64', [Parameter(Mandatory=$true)][string]$TestDirectory)
# Isolated file extraction and folder-swap tests. Never runs Install, changes registry,
# creates shortcuts, closes clients, or touches the existing installed application.
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath($TestDirectory)
if (Test-Path -LiteralPath $taskRoot) { throw 'Use a fresh test directory.' }
New-Item -ItemType Directory -Path $taskRoot | Out-Null
$taskRepo = Split-Path -Parent $PSScriptRoot
$taskAssembly = [Reflection.Assembly]::LoadFile((Join-Path $taskRepo "Nexora-Setup-$Architecture.exe"))
$taskInstaller = $taskAssembly.GetType('NexoraSetup.Installer')
[string]$taskStaged = Join-Path $taskRoot 'prepared'
[string]$taskCurrent = Join-Path $taskRoot 'app'
[string]$taskBackup = Join-Path $taskRoot 'previous'
New-Item -ItemType Directory -Path $taskStaged,$taskCurrent | Out-Null
[IO.File]::WriteAllText((Join-Path $taskCurrent 'old-version.txt'),'synthetic previous installation')
$taskCount = $taskInstaller.GetMethod('ExtractInto').Invoke($null,@($taskStaged,$null))
$taskInstaller.GetMethod('ValidatePayload').Invoke($null,@($taskStaged)) | Out-Null
if (-not (Test-Path -LiteralPath (Join-Path $taskCurrent 'old-version.txt'))) { throw 'Preparing payload touched previous app.' }
Write-Output "PASS $Architecture extracted and validated $taskCount files while preserving the synthetic previous app"

$taskCore = Join-Path $taskStaged 'Nexora.Core.dll'
Move-Item -LiteralPath $taskCore -Destination ($taskCore+'.held')
$taskRejected = $false
try { $taskInstaller.GetMethod('ValidatePayload').Invoke($null,@($taskStaged)) | Out-Null } catch { $taskRejected = $true }
if (-not $taskRejected -or -not (Test-Path -LiteralPath (Join-Path $taskCurrent 'old-version.txt'))) { throw 'Incomplete payload was accepted or old app lost.' }
Move-Item -LiteralPath ($taskCore+'.held') -Destination $taskCore
Write-Output "PASS $Architecture incomplete payload is rejected while the previous app remains intact"

$taskRejected = $false
try { $taskInstaller.GetMethod('ReplaceApp').Invoke($null,@($taskCurrent,[string](Join-Path $taskRoot 'missing-staging'),$taskBackup)) | Out-Null } catch { $taskRejected = $true }
if (-not $taskRejected -or -not (Test-Path -LiteralPath (Join-Path $taskCurrent 'old-version.txt')) -or (Test-Path -LiteralPath $taskBackup)) { throw 'Activation failure did not restore the previous app.' }
Write-Output "PASS $Architecture simulated activation failure rolls back the previous app"

$taskInstaller.GetMethod('ReplaceApp').Invoke($null,@($taskCurrent,$taskStaged,$taskBackup)) | Out-Null
$taskInstaller.GetMethod('ValidatePayload').Invoke($null,@($taskCurrent)) | Out-Null
if (-not (Test-Path -LiteralPath (Join-Path $taskBackup 'old-version.txt')) -or (Test-Path -LiteralPath (Join-Path $taskCurrent 'old-version.txt'))) { throw 'Prepared update did not replace app as a complete folder.' }
Write-Output "PASS $Architecture valid prepared payload activates as a complete folder and retains the previous app backup"
Write-Output 'PASS only the explicitly supplied fresh test directory was used; no real installation was performed'
