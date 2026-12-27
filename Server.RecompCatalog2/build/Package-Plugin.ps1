#Requires -Version 5.1
<#
.SYNOPSIS
    Builds the Recomp Catalog 2 server plugin and packages it as a NuGet package (.nupkg).

.DESCRIPTION
    Standalone replacement for the LANCommander.Community monorepo packaging script. It restores,
    optionally runs the unit tests, packs the plugin project, and refuses the package if it carries
    a host-provided assembly: duplicate copies break contract and Razor type identity inside the
    plugin's isolated load context. The .nupkg can then be uploaded on LANCommander's Plugins page.

.PARAMETER OutputDirectory
    Where the .nupkg and its .sha256 file are written. Defaults to ./artifacts.

.PARAMETER SkipTests
    Packs without running the unit tests.

.PARAMETER Configuration
    Build configuration. Defaults to Release.
#>
[CmdletBinding()]
param(
    [string] $OutputDirectory,
    [switch] $SkipTests,
    [string] $Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'

$pluginRoot = Split-Path -Parent $PSScriptRoot
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $pluginRoot 'artifacts' }
$version = (Get-Content (Join-Path $pluginRoot 'version.txt') -Raw).Trim()
$project = Join-Path $pluginRoot 'LANCommander.Community.Server.RecompCatalog2/LANCommander.Community.Server.RecompCatalog2.csproj'
$solution = Join-Path $pluginRoot 'LANCommander.Community.Server.RecompCatalog2.slnx'
$packageId = 'LANCommander.Community.Server.RecompCatalog2'

Push-Location $pluginRoot
try {
    if (-not $SkipTests) {
        dotnet test $solution --configuration $Configuration
        if ($LASTEXITCODE -ne 0) { throw "Unit tests failed (exit code $LASTEXITCODE)." }
    }

    New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
    dotnet pack $project --configuration $Configuration --output $OutputDirectory
    if ($LASTEXITCODE -ne 0) { throw "dotnet pack failed (exit code $LASTEXITCODE)." }

    $package = Join-Path $OutputDirectory "$packageId.$version.nupkg"
    if (-not (Test-Path $package)) { throw "Expected package '$package' was not produced." }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [System.IO.Compression.ZipFile]::OpenRead($package)
    try {
        $entries = @($zip.Entries | ForEach-Object { $_.FullName })
    }
    finally {
        $zip.Dispose()
    }

    $forbidden = @($entries | Where-Object {
        $_ -match '(^|/)(LANCommander\.SDK|LANCommander\.Server\.Plugins|LANCommander\.Server\.UI)\.dll$'
    })
    if ($forbidden.Count -gt 0) {
        throw "The package ships host-provided assemblies: $($forbidden -join ', ')"
    }

    $expected = @(
        "lib/net10.0/$packageId.dll",
        "lib/net10.0/$packageId.Core.dll",
        "lib/net10.0/$packageId.Infrastructure.dll",
        "lib/net10.0/$packageId.Providers.dll"
    )
    foreach ($item in $expected) {
        if ($entries -notcontains $item) { throw "The package is missing '$item'." }
    }

    $hash = (Get-FileHash -Algorithm SHA256 $package).Hash.ToLowerInvariant()
    Set-Content -Path "$package.sha256" -Value "$hash  $(Split-Path -Leaf $package)" -Encoding ascii
    Write-Host "Packaged $package"
    Write-Host "SHA-256  $hash"
}
finally {
    Pop-Location
}
