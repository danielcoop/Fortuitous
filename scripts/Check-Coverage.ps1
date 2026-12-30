<#
.SYNOPSIS
    Reads a Cobertura report and fails if Fortuitous, Fortuitous.Economy, Fortuitous.Json, Fortuitous.Minting or Fortuitous.Storage has slipped below its
    coverage floor.

.DESCRIPTION
    A ratchet against regression, not an aspiration. See docs/COVERAGE.md for why the floors sit
    where they do and for what these numbers cannot tell you.

    It also fails when an expected assembly is *absent* from the report. That is the failure this
    check most needs to catch: a filter typo in coverage.runsettings, a renamed assembly, or a
    collector that silently produced nothing would otherwise leave a report containing no rows to
    fall below any threshold — and a green tick meaning "we measured nothing". The same argument
    SelectionPathAuditTests makes with The_audit_actually_reads_something.

.PARAMETER ResultsDirectory
    Directory searched recursively for coverage.cobertura.xml. Defaults to TestResults.

.PARAMETER LineThreshold
    Minimum line coverage percentage, per assembly.

.PARAMETER BranchThreshold
    Minimum branch coverage percentage, per assembly.

.EXAMPLE
    ./scripts/Check-Coverage.ps1
#>
[CmdletBinding()]
param(
    [string] $ResultsDirectory = 'TestResults',
    [double] $LineThreshold = 84,
    [double] $BranchThreshold = 73
)

$ErrorActionPreference = 'Stop'

# The assemblies coverage is required to cover. Adding one here without adding it to
# coverage.runsettings' Include filter makes this script fail, which is the intended direction:
# the list of things we promise to measure should be hard to shrink by accident.
$required = @('Fortuitous', 'Fortuitous.Economy', 'Fortuitous.Json', 'Fortuitous.Minting', 'Fortuitous.Storage')

if (-not (Test-Path $ResultsDirectory)) {
    Write-Host "No coverage results at '$ResultsDirectory'." -ForegroundColor Red
    Write-Host "Run the collector first - see docs/COVERAGE.md."
    exit 1
}

$reports = @(Get-ChildItem -Path $ResultsDirectory -Filter 'coverage.cobertura.xml' -Recurse -File)

if ($reports.Count -eq 0) {
    Write-Host "No coverage.cobertura.xml under '$ResultsDirectory'." -ForegroundColor Red
    Write-Host "The collector produced no report, so nothing was measured."
    exit 1
}

# Newest wins: a stale report from an earlier run must never be what the gate reads.
$report = $reports | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
Write-Host "Reading $($report.FullName)"
Write-Host ""

[xml] $xml = Get-Content -LiteralPath $report.FullName -Raw

$measured = @{}
foreach ($package in $xml.coverage.packages.package) {
    $measured[$package.name] = [pscustomobject]@{
        Line   = [double] $package.'line-rate' * 100
        Branch = [double] $package.'branch-rate' * 100
    }
}

$failures = New-Object System.Collections.Generic.List[string]

'{0,-20} {1,10} {2,10}   {3}' -f 'Assembly', 'Line', 'Branch', 'Result' | Write-Host
'-' * 60 | Write-Host

foreach ($name in $required) {
    if (-not $measured.ContainsKey($name)) {
        '{0,-20} {1,10} {2,10}   {3}' -f $name, '-', '-', 'NOT MEASURED' | Write-Host -ForegroundColor Red
        $failures.Add("'$name' is absent from the coverage report. Check the Include filter in coverage.runsettings.")
        continue
    }

    $line = $measured[$name].Line
    $branch = $measured[$name].Branch
    $ok = ($line -ge $LineThreshold) -and ($branch -ge $BranchThreshold)

    $colour = if ($ok) { 'Green' } else { 'Red' }
    '{0,-20} {1,9:N2}% {2,9:N2}%   {3}' -f $name, $line, $branch, $(if ($ok) { 'pass' } else { 'BELOW FLOOR' }) |
        Write-Host -ForegroundColor $colour

    if ($line -lt $LineThreshold) {
        $failures.Add(("'{0}' line coverage {1:N2}% is below the {2:N2}% floor." -f $name, $line, $LineThreshold))
    }
    if ($branch -lt $BranchThreshold) {
        $failures.Add(("'{0}' branch coverage {1:N2}% is below the {2:N2}% floor." -f $name, $branch, $BranchThreshold))
    }
}

# Anything measured that nobody asked for means the Include filter has widened silently - worth
# saying out loud, but not worth failing over.
foreach ($name in $measured.Keys) {
    if ($required -notcontains $name) {
        Write-Host ("note: '{0}' was measured but is not on the required list." -f $name) -ForegroundColor Yellow
    }
}

Write-Host ""
Write-Host ("Floors: line {0:N2}%, branch {1:N2}%, per assembly." -f $LineThreshold, $BranchThreshold)

if ($failures.Count -gt 0) {
    Write-Host ""
    Write-Host "Coverage check failed:" -ForegroundColor Red
    foreach ($failure in $failures) { Write-Host "  - $failure" -ForegroundColor Red }
    Write-Host ""
    Write-Host "These floors are a ratchet, not a target. If the drop is deliberate - code deleted,"
    Write-Host "a branch that can no longer be reached - lower them in the same commit and say why."
    exit 1
}

Write-Host "Coverage check passed." -ForegroundColor Green
exit 0
