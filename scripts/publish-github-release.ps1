# Creates a GitHub release with the portable ZIP (version must match csproj).
param(
    [string]$Version,
    [switch]$SkipBuild,
    [switch]$SkipPack,
    [string]$NotesFile
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\ReleaseCommon.ps1"

$root = Get-ProjectRoot
if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = Get-ProjectVersion -Root $root
} else {
    Assert-VersionMatchesProject -Version $Version -Root $root
}

if (-not $NotesFile) {
    $NotesFile = Get-ReleaseNotesPath -Version $Version -Root $root
} elseif (-not (Test-Path $NotesFile)) {
    throw "Notes file not found: $NotesFile"
}

if (-not $SkipBuild) {
    Write-Host "Building portable for v$Version..."
    & (Join-Path $root 'scripts\build-release.ps1') -Target portable
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

Assert-PortableExeVersion -ExpectedVersion $Version -Root $root

$archive = Join-Path $root "release\DebraMidiPlayer-$Version-portable.zip"
if (-not $SkipPack) {
    Write-Host 'Packing portable ZIP...'
    $archive = Pack-PortableArchive -Version $Version -Root $root -Format zip
    $mb = [math]::Round((Get-Item $archive).Length / 1MB, 1)
    Write-Host "  Archive: $archive ($mb MB)"
}

if (-not (Test-Path $archive)) {
    throw "Archive not found: $archive"
}

$tag = "v$Version"

# The app reads this manifest from releases/latest/download/ to detect and install updates,
# so it must be attached to every release, next to the ZIP it describes.
$repo = gh repo view --json nameWithOwner -q .nameWithOwner
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($repo)) { throw 'Could not resolve the GitHub repository (gh repo view).' }
$archiveName = Split-Path $archive -Leaf
$sha256 = (Get-FileHash $archive -Algorithm SHA256).Hash
$manifest = [ordered]@{
    version      = $Version
    fileName     = $archiveName
    downloadUrl  = "https://github.com/$repo/releases/download/$tag/$archiveName"
    publishedAt  = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    sha256       = $sha256
    releaseNotes = [System.IO.File]::ReadAllText((Resolve-Path $NotesFile), [System.Text.Encoding]::UTF8)
}
$manifestPath = Join-Path $root 'release\debra-update-manifest.json'
[System.IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json), (New-Object System.Text.UTF8Encoding $false))
Write-Host "  Manifest: $manifestPath (SHA-256 $sha256)"

Write-Host "Creating GitHub release $tag..."
gh release create $tag $archive $manifestPath --title "Debra Midi Player $Version" --notes-file $NotesFile
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host ''
Write-Host "GitHub release $tag published."
Write-Host "Installed players (2.0 and later) pick it up on their next start."
