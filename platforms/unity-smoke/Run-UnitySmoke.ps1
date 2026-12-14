<#
.SYNOPSIS
    Builds the Fortuitous smoke test as an IL2CPP player with High stripping, and on Windows runs it.

.DESCRIPTION
    1. Publishes platforms/shared (the smoke check, which brings Fortuitous and Fortuitous.Json and
       their dependency closure) into Assets/Plugins/Fortuitous: the DLLs of this commit.
    2. Runs Unity in batch mode to build the player (BuildSmoke.Windows or BuildSmoke.Android).
    3. Windows only: runs the player headless and exits with its result. 0 = every check passed.

    Works under Windows PowerShell 5.1 and PowerShell 7.

.PARAMETER Unity
    Path to Unity.exe. Defaults to the newest editor under the Hub's default install folder.

.PARAMETER Target
    Windows (default) or Android. An Android build produces an APK to install on a phone yourself.

.EXAMPLE
    ./platforms/unity-smoke/Run-UnitySmoke.ps1
#>
[CmdletBinding()]
param(
    [string] $Unity,
    [ValidateSet('Windows', 'Android')] [string] $Target = 'Windows'
)

$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$shared = Join-Path (Split-Path $project -Parent) 'shared'
$plugins = Join-Path $project 'Assets/Plugins/Fortuitous'
$logs = Join-Path $project 'Build/Logs'

if (-not $Unity) {
    $hub = Join-Path $env:ProgramFiles 'Unity/Hub/Editor'
    $found = Get-ChildItem $hub -Directory -ErrorAction SilentlyContinue |
        Sort-Object Name -Descending |
        ForEach-Object { Join-Path $_.FullName 'Editor/Unity.exe' } |
        Where-Object { Test-Path $_ } |
        Select-Object -First 1
    if (-not $found) { throw "No Unity editor under $hub. Pass -Unity <path to Unity.exe>." }
    $Unity = $found
}
Write-Host "Unity: $Unity"

# 1. The DLLs of this commit, with their dependency closure.
Write-Host "Publishing the smoke check and its dependencies to Assets/Plugins/Fortuitous ..."
if (Test-Path $plugins) { Remove-Item $plugins -Recurse -Force }
dotnet publish (Join-Path $shared 'Fortuitous.SmokeCheck.csproj') -c Release -o $plugins -nologo -v q
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)." }
Get-ChildItem $plugins -Include '*.deps.json', '*.xml' -Recurse | Remove-Item -Force
Get-ChildItem $plugins -Filter '*.dll' | ForEach-Object { Write-Host "  $($_.Name)" }

# 2. The IL2CPP player.
New-Item -ItemType Directory -Force $logs | Out-Null
$buildLog = Join-Path $logs "build-$Target.log"
Write-Host "Building the $Target player with IL2CPP (several minutes the first time) ..."
$buildTarget = if ($Target -eq 'Windows') { 'Win64' } else { 'Android' }
$build = Start-Process -FilePath $Unity -Wait -PassThru -NoNewWindow -ArgumentList @(
    '-batchmode', '-quit', '-nographics',
    '-projectPath', "`"$project`"",
    '-buildTarget', $buildTarget,
    '-executeMethod', "BuildSmoke.$Target",
    '-logFile', "`"$buildLog`"")
Select-String -Path $buildLog -Pattern '\[smoke-build\]' | ForEach-Object { Write-Host $_.Line }
if ($build.ExitCode -ne 0) {
    Write-Host "Unity build failed (exit $($build.ExitCode)). Last errors from $buildLog :"
    Select-String -Path $buildLog -Pattern 'error' | Select-Object -Last 15 | ForEach-Object { Write-Host "  $($_.Line)" }
    exit $build.ExitCode
}

if ($Target -eq 'Android') {
    Write-Host "APK: $(Join-Path $project 'Build/Android/FortuitousSmoke.apk')"
    Write-Host "Install it with 'adb install -r <apk>', open it, and read the screen."
    exit 0
}

# 3. Run it.
$exe = Join-Path $project 'Build/Windows/FortuitousSmoke.exe'
$runLog = Join-Path $logs 'player-Windows.log'
Write-Host "Running $exe ..."
$run = Start-Process -FilePath $exe -Wait -PassThru -NoNewWindow -ArgumentList @(
    '-batchmode', '-nographics', '-quit-when-done', '-logFile', "`"$runLog`"")

# The report is one Debug.Log call: print it from the verdict line through the checks.
$lines = Get-Content $runLog
$start = [Array]::FindIndex($lines, [Predicate[string]] { param($l) $l -like 'Unity *, *' })
if ($start -ge 0) {
    $lines[$start..([Math]::Min($start + 7, $lines.Length - 1))] | ForEach-Object { Write-Host $_ }
} else {
    Write-Host "No report in $runLog. The player may have failed before the check ran:"
    $lines | Select-Object -Last 30 | ForEach-Object { Write-Host "  $_" }
}

Write-Host "Player exit code: $($run.ExitCode) (0 = every check passed)"
exit $run.ExitCode
