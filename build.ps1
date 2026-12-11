<#
.SYNOPSIS
    Builds L-Tech, optionally deploys it to KSP and/or makes the release zip.

.EXAMPLE
    ./build.ps1 -KSPDIR "D:\KSP\KSP Dev"            # Debug build, copies the DLL to GameData/LTech/Plugins
    ./build.ps1 -Deploy                              # ...and copies GameData/LTech to $KSPDIR/GameData/LTech
    ./build.ps1 -Configuration Release -Package      # Release build + Releases/LTech-<ksp>-<version>.zip

.NOTES
    KSPDIR can also come from the KSPDIR environment variable. It must point to a KSP 1.12.x install;
    no other mods are needed to build.
    The version is read from LTech.version (the only place to change it).
#>
[CmdletBinding()]
param(
    [string]$KSPDIR = $env:KSPDIR,
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [switch]$Deploy,
    [switch]$Package
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

# A KSPDIR set with SetEnvironmentVariable(..., "User") only reaches new shells; read it directly as well.
if (-not $KSPDIR) { $KSPDIR = [Environment]::GetEnvironmentVariable('KSPDIR', 'User') }
if (-not $KSPDIR) { throw 'KSPDIR is not set. Pass -KSPDIR "path to KSP 1.12" or set the KSPDIR environment variable.' }

$version = Get-Content (Join-Path $root 'LTech.version') -Raw | ConvertFrom-Json
$v = $version.VERSION
$modVersion = "$($v.MAJOR).$($v.MINOR).$($v.PATCH)" + $(if ($null -ne $v.BUILD -and $v.BUILD -ne 0) { ".$($v.BUILD)" } else { '' })
$k = $version.KSP_VERSION
$kspVersion = "$($k.MAJOR).$($k.MINOR).$($k.PATCH)"

Write-Host "Building L-Tech $modVersion ($Configuration) against $KSPDIR" -ForegroundColor Cyan
dotnet build (Join-Path $root 'LtScience\LtScience.csproj') -c $Configuration -nologo `
    "-p:KSPDIR=$KSPDIR" "-p:DeployToKSP=$($Deploy.IsPresent.ToString().ToLower())"
if ($LASTEXITCODE -ne 0) { throw "Build failed (exit code $LASTEXITCODE)." }

if ($Package) {
    if ($Configuration -ne 'Release') { Write-Warning 'Packaging a Debug build.' }
    $out = Join-Path $root 'Releases'
    New-Item -ItemType Directory -Force $out | Out-Null
    $zip = Join-Path $out "LTech-$kspVersion-$modVersion.zip"

    $stage = Join-Path ([IO.Path]::GetTempPath()) "LTech-release-$([guid]::NewGuid())"
    try {
        $dest = Join-Path $stage 'GameData\LTech'
        New-Item -ItemType Directory -Force $dest | Out-Null
        Copy-Item (Join-Path $root 'GameData\LTech\*') $dest -Recurse
        # Not shipped: PluginData holds the player's settings (an update must not overwrite them)
        # and the .zip files are old model archives
        Remove-Item (Join-Path $dest 'PluginData') -Recurse -Force -ErrorAction SilentlyContinue
        Get-ChildItem $dest -Recurse -Include '*.zip' | Remove-Item -Force
        Copy-Item (Join-Path $root 'LICENSE.txt'), (Join-Path $root 'README.md'), (Join-Path $root 'ChangeLog.txt') $stage
        if (Test-Path $zip) { Remove-Item $zip }
        Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
    }
    finally {
        Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
    }
    Write-Host "Release zip: $zip" -ForegroundColor Green
}
