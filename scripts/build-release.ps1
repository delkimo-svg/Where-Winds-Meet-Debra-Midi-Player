# Builds portable + framework releases, prunes unused art, copies launcher to project root.
param(
    [ValidateSet('portable', 'framework', 'single-file', 'both', 'all')]
    [string]$Target = 'both'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$proj = Join-Path $root 'src\WhereWindsMeetMidiPlayer\WhereWindsMeetMidiPlayer.csproj'
. "$PSScriptRoot\ReleaseCommon.ps1"

$essentialAssets = @(
    'debra-36-keys.json',
    'default-keymap.json',
    'debra-bg-landscape.png',
    'debra-bg-wuxia.png',
    'debra-sidebar-menu-bg-wuxia.png',
    'debra-cherry-corner.png',
    'debra-player-sakura-corner-br.png',
    'debra-player-wuxia-corner-br.png',
    'debra-player-wuxia-corner-bl.png',
    'debra-header-wuxia-mist.png',
    'debra-sakura-branch-left.png',
    'debra-sakura-branch-right-tag.png',
    'debra-thumb-art.png',
    'debra-thumb-wuxia.png',
    'debra-character-hero.png',
    'debra-wuxia-hero.png',
    'debra-wuxia-branch-left.png',
    'debra-wuxia-branch-right.png',
    'debra-sidebar-menu-bg.png',
    'debra-nav-item-highlight.png',
    'debra-sidebar-scroll.png',
    'debra-sidebar-footer.png',
    'debra-sidebar-castle-bg.png',
    'debra-sidebar-bottom-banner.png',
    'debra-sidebar-castle-scene.png',
    'debra-wwm-header-logo.png',
    'debra-bg-ffxiv.png',
    'debra-sidebar-menu-bg-ffxiv.png',
    'debra-header-ffxiv-mist.png',
    'debra-ffxiv-header-logo.png',
    'debra-ffxiv-hero.png',
    'debra-ffxiv-branch-left.png',
    'debra-ffxiv-branch-right.png',
    'debra-player-ffxiv-corner-bl.png',
    'debra-player-ffxiv-corner-br.png',
    'debra-thumb-ffxiv.png',
    'academy-manifest.json',
    'community-genres.json'
)

function Ensure-GeneralUserSoundFont([string]$projDir) {
    $soundsDir = Join-Path $projDir 'Assets\Sounds'
    $sf2 = Join-Path $soundsDir 'GeneralUser-GS.sf2'
    if (Test-Path $sf2) { return }
    $script = Join-Path $root 'scripts\download-generaluser-sf2.ps1'
    if (-not (Test-Path $script)) {
        Write-Host '  WARNING: GeneralUser-GS.sf2 missing and download script not found.' -ForegroundColor Yellow
        return
    }
    Write-Host '  Fetching GeneralUser GS SoundFont for piano playback...'
    & powershell -NoProfile -ExecutionPolicy Bypass -File $script -DestDir $soundsDir
}

function Prune-Assets([string]$publishDir) {
    $assetsDir = Join-Path $publishDir 'Assets'
    if (-not (Test-Path $assetsDir)) { return }
    Get-ChildItem $assetsDir -File | Where-Object { $essentialAssets -notcontains $_.Name } | Remove-Item -Force
}

function Show-Size([string]$dir) {
    if (-not (Test-Path $dir)) { return }
    $mb = [math]::Round((Get-ChildItem $dir -Recurse -File | Measure-Object Length -Sum).Sum / 1MB, 1)
    Write-Host "  Size: $mb MB -> $dir"
}

# After single-file publish, remove leftover multi-file artifacts (DLLs, locale folders, etc.).
function Clean-PublishRoot([string]$publishDir) {
    # Since 2.0 no Discord config is shipped: the build must not carry any bot token.
    $keepNames = @('DebraMidiPlayer.exe', 'debra-update-manifest.json', 'debra-update-manifest.url')
    Get-ChildItem $publishDir -File -ErrorAction SilentlyContinue |
        Where-Object { $keepNames -notcontains $_.Name } |
        Remove-Item -Force
    Get-ChildItem $publishDir -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -ne 'Assets' } |
        Remove-Item -Recurse -Force
}

# Fails the build if a Discord config (bot token) is about to be shipped.
function Assert-NoDiscordConfig([string]$publishDir) {
    $found = Get-ChildItem $publishDir -Recurse -File -Filter 'discord-*.json' -ErrorAction SilentlyContinue
    if ($found) {
        throw "Refusing to ship a Discord config: $(($found | ForEach-Object FullName) -join ', ')"
    }
}

# Since 2.0 the portable build is a plain folder: exe, runtime DLLs and Assets side by side.
function Sync-PortableFromStaging([string]$stagingDir, [string]$portableDir) {
    New-Item -ItemType Directory -Force -Path $portableDir | Out-Null
    Prune-Assets $stagingDir
    Get-ChildItem $stagingDir -Recurse -File -Include '*.pdb', 'discord-*.json' -ErrorAction SilentlyContinue |
        Remove-Item -Force
    # Leftovers from pre-2.0 builds of this folder.
    foreach ($name in @('discord-catalogue.json', 'debra-update-manifest.example.json', 'portable.rar')) {
        $stale = Join-Path $portableDir $name
        if (Test-Path $stale) { Remove-Item $stale -Force }
    }

    # Mirror: files dropped from the build disappear from the folder too. The local update
    # manifest overrides used for testing are left alone.
    & robocopy $stagingDir $portableDir /MIR /XF debra-update-manifest.json debra-update-manifest.url /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy to the portable folder failed with exit code $LASTEXITCODE (is DebraMidiPlayer.exe running?)" }
    # robocopy reports success as 1-7; do not let that look like a failed build to callers.
    $global:LASTEXITCODE = 0

    Assert-NoDiscordConfig $portableDir
}

Get-Process -Name 'DebraMidiPlayer','WhereWindsMeetMidiPlayer' -ErrorAction SilentlyContinue |
    ForEach-Object { Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue }

if ($Target -in 'portable', 'both', 'all') {
    Write-Host 'Publishing portable (self-contained folder: exe + DLLs + Assets)...'
    Ensure-GeneralUserSoundFont (Join-Path $root 'src\WhereWindsMeetMidiPlayer')
    $staging = Join-Path $root 'release\portable-staging'
    $portable = Join-Path $root 'release\portable'
    dotnet publish $proj -c Release /p:PublishProfile=Win64-Portable.pubxml "/p:PublishDir=..\..\release\portable-staging\"
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Sync-PortableFromStaging $staging $portable
    Assert-PortableExeVersion -ExpectedVersion (Get-ProjectVersion -Root $root) -Root $root
    Show-Size $portable
}

if ($Target -in 'framework', 'both', 'all') {
    Write-Host 'Publishing framework-dependent (requires .NET 8 Desktop Runtime)...'
    dotnet publish $proj -c Release /p:PublishProfile=Win64-Framework.pubxml
    $fw = Join-Path $root 'release\framework'
    Prune-Assets $fw
    Show-Size $fw
}

if ($Target -in 'single-file', 'all') {
    Write-Host 'Publishing single-file (alias of portable layout)...'
    dotnet publish $proj -c Release /p:PublishProfile=Win64-SingleFile.pubxml
    $single = Join-Path $root 'release\single-file'
    Clean-PublishRoot $single
    Prune-Assets $single
    Assert-NoDiscordConfig $single
    Show-Size $single
}

Write-Host ''
Write-Host 'Share release\portable\ (RAR or zip):'
Write-Host '  DebraMidiPlayer.exe'
Write-Host '  Assets\'
Write-Host 'No Discord config and no token: updates and catalogue are read from GitHub.'
Write-Host 'Zip the whole folder: the exe needs the DLLs and Assets next to it.'
