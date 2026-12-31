<#
.SYNOPSIS
    Builds example 12 as a Windows player without opening the editor, and optionally runs it.

.DESCRIPTION
    Not needed to play the example in the editor: open the folder in Unity Hub and press Play. The
    editor fetches the library DLLs itself (Assets/Example/Editor/PluginSync).

    This builds the library DLLs, then makes two batch passes. The first defines
    FORTUITOUS_PLUGINS, which switches the game scripts on; a define only takes effect in the
    next pass. The second builds the player into Build/Windows-IL2CPP, or Build/Windows-Mono with -Mono.

    Works under Windows PowerShell 5.1 and PowerShell 7.

.EXAMPLE
    ./examples/12-unity-pack-opening/Build.ps1 -Run
    ./examples/12-unity-pack-opening/Build.ps1 -Run -Mono -Demo
#>
[CmdletBinding()]
param(
    [switch] $Run,
    [switch] $Mono,
    # Plays two openings unattended and saves a screenshot of each stage, then quits. Implies -Run.
    [switch] $Demo,
    # Where -Demo saves screenshots. Default: Build/Screens.
    [string] $Screens,
    [string] $Unity
)

$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$logs = Join-Path $project 'Build/Logs'
New-Item -ItemType Directory -Force $logs | Out-Null

function Invoke-AndWait([string] $file, [string[]] $arguments) {
    # Holding .Handle keeps the exit code readable; Start-Process -Wait -NoNewWindow can lose it.
    $process = Start-Process -FilePath $file -ArgumentList $arguments -PassThru -NoNewWindow
    $null = $process.Handle
    $process.WaitForExit()
    return $process
}

function Invoke-Editor([string] $method, [string] $log, [string[]] $extra = @()) {
    $arguments = @('-batchmode', '-quit', '-nographics', '-projectPath', "`"$project`"",
        '-buildTarget', 'Win64', '-executeMethod', $method, '-logFile', "`"$log`"") + $extra
    $editorRun = Invoke-AndWait $Unity $arguments
    Select-String -Path $log -Pattern '\[(plugin-sync|example-setup|example-build)\]' |
        Where-Object { $_.Line -notmatch 'UnityEngine\.' } | ForEach-Object { Write-Host "  $($_.Line)" }
    if ($editorRun.ExitCode -ne 0) {
        Select-String -Path $log -Pattern 'error|exception' |
            Where-Object { $_.Line -notmatch 'Licensing|\[example-build\]|StackTraceUtility' } |
            Select-Object -Last 20 | ForEach-Object { Write-Host "  $($_.Line)" }
        throw "Unity failed in $method (exit $($editorRun.ExitCode)). Full log: $log"
    }
}

if (-not $Unity) {
    $hub = Join-Path $env:ProgramFiles 'Unity/Hub/Editor'
    $Unity = Get-ChildItem $hub -Directory -ErrorAction SilentlyContinue |
        Sort-Object Name -Descending |
        ForEach-Object { Join-Path $_.FullName 'Editor/Unity.exe' } |
        Where-Object { Test-Path $_ } |
        Select-Object -First 1
    if (-not $Unity) { throw "No Unity editor under $hub. Pass -Unity <path to Unity.exe>." }
}

$backendFolder = if ($Mono) { 'Windows-Mono' } else { 'Windows-IL2CPP' }
# Before Unity starts, because it cannot update DLLs that are too old for the game scripts to compile.
Write-Host '1/3 Building the library DLLs ...'
$library = Join-Path $project '../../src/Fortuitous.Json'
dotnet publish $library -c Release -o (Join-Path $project 'Assets/Plugins/Fortuitous') -nologo -v q
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed (exit $LASTEXITCODE)." }

Write-Host "2/3 Preparing the project with $Unity ..."
Invoke-Editor 'PluginSync.Prepare' (Join-Path $logs 'prepare.log')
Write-Host "3/3 Building $backendFolder (several minutes the first time) ..."
$backendArgs = @('-exampleBackend', $(if ($Mono) { 'mono' } else { 'il2cpp' }))
Invoke-Editor 'Example12Build.Windows' (Join-Path $logs 'build.log') $backendArgs

if ($Run -or $Demo) {
    $exe = Join-Path $project "Build/$backendFolder/Fortuitous.exe"
    $playerArgs = @('-logFile', "`"$(Join-Path $logs 'player.log')`"")
    if ($Demo) {
        if (-not $Screens) { $Screens = Join-Path $project 'Build/Screens' }
        $playerArgs += @('-demo', '-shots', "`"$Screens`"")
        Write-Host "Demo: screenshots go to $Screens"
    }

    Write-Host "Starting $exe"
    $player = Invoke-AndWait $exe $playerArgs
    Write-Host "Player exited with $($player.ExitCode)."
    exit $player.ExitCode
}
