# Publishes the Discord song catalogue to the public GitHub repository read by the player.
# Run it after adding or removing songs on Discord. Only new songs are downloaded.
#
# One-time setup: clone the catalogue repository into .\catalogue-export
#   git clone https://github.com/delkimo-svg/Debra-Midi-Catalogue.git catalogue-export
param(
    [switch]$NoPush
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'catalogue-export'
$config = Join-Path $root 'discord-catalogue.json'

if (-not (Test-Path $config)) {
    throw "Not found: $config (the maintainer's Discord config; it is never shipped with the player)."
}
if (-not (Test-Path (Join-Path $out '.git'))) {
    throw "Not a git clone: $out - clone the catalogue repository there first (see the top of this script)."
}

dotnet run --project (Join-Path $root 'tools\ExportSharedCatalogue') -c Release -- $out --config $config
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

git -C $out add -A
git -C $out diff --cached --quiet
if ($LASTEXITCODE -eq 0) {
    Write-Host 'Catalogue already up to date - nothing to publish.'
    exit 0
}

$summary = git -C $out diff --cached --shortstat
git -C $out commit -q -m "Catalogue sync $(Get-Date -Format 'yyyy-MM-dd')"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Committed: $summary"

if ($NoPush) {
    Write-Host 'Not pushed (-NoPush). Publish with: git -C catalogue-export push'
    exit 0
}

git -C $out push
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host 'Catalogue published. Players see it at their next start or Refresh.'
