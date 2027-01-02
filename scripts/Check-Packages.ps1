<#
.SYNOPSIS
    Checks the release packages before they can be pushed: what is in them, and that a
    project can install and use them.

.DESCRIPTION
    A pushed version can never be replaced, so everything that can be wrong with a package has to
    be found while it is still a file. Run by .github/workflows/publish.yml; see docs/RELEASING.md.

    The second half builds and runs a small program from the packages alone. That catches
    an analyzer in the wrong folder: the package installs without an error, and generates nothing.

.PARAMETER Directory
    The folder holding the .nupkg and .snupkg files, and nothing older.

.PARAMETER Version
    The version every package must carry.

.PARAMETER Commit
    The commit every package must say it was built from.

.EXAMPLE
    ./scripts/Check-Packages.ps1 -Directory artifacts/release -Version 1.0.1 -Commit (git rev-parse HEAD)
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Directory,
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $Commit
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$frameworks = [ordered]@{
    'Fortuitous'           = 'netstandard2.1'
    'Fortuitous.Economy'   = 'netstandard2.1'
    'Fortuitous.Json'      = 'netstandard2.1'
    'Fortuitous.Minting'   = 'netstandard2.1'
    'Fortuitous.Scenarios' = 'netstandard2.1'
    'Fortuitous.Storage'   = 'net10.0'
    'Fortuitous.Trading'   = 'netstandard2.1'
}
$runtime = @($frameworks.Keys)
$generator = 'Fortuitous.Generators'
$folder = (Resolve-Path $Directory).Path
$problems = New-Object System.Collections.Generic.List[string]

function Read-Package([string] $name) {
    $path = Join-Path $folder $name
    if (-not (Test-Path $path)) { return $null }

    $zip = [IO.Compression.ZipFile]::OpenRead($path)
    try {
        $nuspec = ''
        foreach ($entry in $zip.Entries) {
            if ($entry.FullName -like '*.nuspec') {
                $reader = New-Object IO.StreamReader($entry.Open())
                $nuspec = $reader.ReadToEnd()
                $reader.Dispose()
            }
        }
        return @{ Files = @($zip.Entries | ForEach-Object { $_.FullName }); Nuspec = $nuspec }
    }
    finally { $zip.Dispose() }
}

$expected = @($runtime | ForEach-Object { "$_.$Version.nupkg"; "$_.$Version.snupkg" }) + "$generator.$Version.nupkg"
$actual = @(Get-ChildItem $folder -File | ForEach-Object { $_.Name })
foreach ($name in $expected) { if ($actual -notcontains $name) { $problems.Add("$name is missing.") } }
foreach ($name in $actual) { if ($expected -notcontains $name) { $problems.Add("$name should not be here.") } }

foreach ($id in $runtime + $generator) {
    $package = Read-Package "$id.$Version.nupkg"
    if ($null -eq $package) { continue }

    if ($id -eq $generator) {
        $required = @('README.md', 'icon.png', 'analyzers/dotnet/cs/FortuitousGenerators.dll')

        # lib/ would deploy the generator with every game that uses it.
        if ($package.Files -like 'lib/*') { $problems.Add("$id has a lib/ folder.") }
        if ($package.Nuspec -match '<dependency ') { $problems.Add("$id declares a dependency.") }
    }
    else {
        $lib = "lib/$($frameworks[$id])/$id"
        $required = @('README.md', 'icon.png', "$lib.dll", "$lib.xml")

        $symbols = Read-Package "$id.$Version.snupkg"
        if ($null -ne $symbols -and $symbols.Files -notcontains "$lib.pdb") {
            $problems.Add("$id has no pdb in its symbol package.")
        }
    }

    foreach ($file in $required) {
        if ($package.Files -notcontains $file) { $problems.Add("$id does not contain $file.") }
    }
    if ($package.Nuspec -notmatch "<version>$([regex]::Escape($Version))</version>") {
        $problems.Add("$id does not declare version $Version.")
    }
    if ($package.Nuspec -notmatch '<icon>icon\.png</icon>') { $problems.Add("$id does not name its icon.") }
    if ($package.Nuspec -notmatch "commit=`"$Commit`"") {
        $problems.Add("$id does not say it was built from $Commit.")
    }
}

if ($problems.Count -gt 0) {
    $problems | ForEach-Object { Write-Host "  $_" }
    throw "Package check failed: $($problems.Count) problem(s)."
}

Write-Host 'Contents are as expected. Installing them into a new project.'

# Outside the repository, so its Directory.Build.props does not apply, and with a package cache of
# its own, so a package cached earlier under this version cannot stand in for the one being checked.
$probe = Join-Path ([IO.Path]::GetTempPath()) "fortuitous-probe-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory $probe | Out-Null

@"
<configuration>
  <config><add key="globalPackagesFolder" value="packages" /></config>
  <packageSources>
    <clear />
    <add key="local" value="$([Security.SecurityElement]::Escape($folder))" />
    <add key="nuget" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="Fortuitous*" /></packageSource>
    <packageSource key="nuget"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
"@ | Set-Content (Join-Path $probe 'nuget.config') -Encoding UTF8

@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Fortuitous" Version="[$Version]" />
    <PackageReference Include="Fortuitous.Economy" Version="[$Version]" />
    <PackageReference Include="Fortuitous.Json" Version="[$Version]" />
    <PackageReference Include="Fortuitous.Minting" Version="[$Version]" />
    <PackageReference Include="Fortuitous.Scenarios" Version="[$Version]" />
    <PackageReference Include="Fortuitous.Storage" Version="[$Version]" />
    <PackageReference Include="Fortuitous.Trading" Version="[$Version]" />
    <PackageReference Include="Fortuitous.Generators" Version="[$Version]" PrivateAssets="all" />
    <AdditionalFiles Include="content.json" />
  </ItemGroup>
</Project>
"@ | Set-Content (Join-Path $probe 'Probe.csproj') -Encoding UTF8

@'
{
  "schemaVersion": 2,
  "rarityLadder": ["common"],
  "sets": [{ "id": "base", "name": "Base", "cards": [{ "id": "moth", "name": "Moth", "rarity": "common" }] }],
  "packs": [{
    "name": "Booster",
    "pools": [{ "name": "all", "entries": [{ "card": "moth" }] }],
    "slots": [{ "name": "only", "pool": "all" }]
  }]
}
'@ | Set-Content (Join-Path $probe 'content.json') -Encoding UTF8

@'
using System;
using System.IO;
using Fortuitous.Economy;
using Fortuitous.Generators;
using Fortuitous.Json;
using Fortuitous.Minting;
using Fortuitous.Opening;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;
using Fortuitous.Storage;
using Fortuitous.Trading;
using Microsoft.EntityFrameworkCore;

var loaded = JsonContent.Read(File.ReadAllText(args[0]));
if (!loaded.TryGetPack(Content.Packs.Booster, out var pack)) throw new Exception("The pack did not load.");
var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(1));
OpeningResultAssert.CardIdsInSlotOrder(result, Content.Cards.Moth);
Console.WriteLine($"Opened {result.Cards[0].Card.Name} from the packages.");
Console.WriteLine($"Economy: {typeof(Purse).Assembly.GetName().Name}");
Console.WriteLine($"Minting: {typeof(CopyLedger).Assembly.GetName().Name}");
Console.WriteLine($"Storage: {typeof(PlayerStore).Assembly.GetName().Name}, {typeof(GameDb).BaseType}");
Console.WriteLine($"Trading: {typeof(Trade).Assembly.GetName().Name}");

[FortuitousContent("content.json")]
internal static partial class Content { }

internal sealed class GameDb : DbContext
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.AddFortuitousStorage().AddFortuitousMinting().AddFortuitousEconomy().AddFortuitousTrading();
}
'@ | Set-Content (Join-Path $probe 'Program.cs') -Encoding UTF8

try {
    $project = Join-Path $probe 'Probe.csproj'
    $output = Join-Path $probe 'out'

    dotnet build $project --output $output --nologo --verbosity quiet
    if ($LASTEXITCODE -ne 0) { throw 'A project using the packages does not build.' }

    dotnet (Join-Path $output 'Probe.dll') (Join-Path $probe 'content.json')
    if ($LASTEXITCODE -ne 0) { throw 'A project using the packages does not run.' }

    if (Test-Path (Join-Path $output 'FortuitousGenerators.dll')) {
        throw 'The generator was deployed with the project that uses it.'
    }
}
finally {
    Remove-Item $probe -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host 'Package check passed.'
