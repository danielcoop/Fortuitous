<#
.SYNOPSIS
    Writes one version's changelog entry to a file, as the text of its GitHub release.

.DESCRIPTION
    Links that are relative to the repository would be broken on a release page, so they are
    pointed at the files as they were at that version's tag. Run by
    .github/workflows/publish.yml; see docs/RELEASING.md.

.PARAMETER Version
    The version whose entry to write.

.PARAMETER Path
    The file to write.

.EXAMPLE
    ./scripts/Write-ReleaseNotes.ps1 -Version 1.0.1 -Path release-notes.md
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $Path
)

$ErrorActionPreference = 'Stop'

$changelog = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../CHANGELOG.md')) -replace "`r`n", "`n"

# From this version's heading to the rule or the heading that ends it.
$pattern = '(?ms)^## \[' + [regex]::Escape($Version) + '\][^\n]*\n(.*?)(?=^---$|^## \[|\z)'
$entry = [regex]::Match($changelog, $pattern)

if (-not $entry.Success -or -not $entry.Groups[1].Value.Trim()) {
    throw "CHANGELOG.md has no entry for $Version, or it is empty."
}

$files = "https://github.com/danielcoop/Fortuitous/blob/v$Version/"
$notes = [regex]::Replace($entry.Groups[1].Value.Trim(), '\]\((?!https?:|mailto:|#)', "]($files")

# Resolved by PowerShell, because .NET has a current folder of its own.
$target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)
[IO.File]::WriteAllText($target, $notes + "`n")
Write-Host "Wrote the notes for $Version to $target."
