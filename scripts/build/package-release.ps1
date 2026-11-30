# Builds the customer package of the current commit: a zip with the app, its licenses, the end-user terms and
# nothing else, and a SHA-256 file next to it. It creates no tag and no GitHub Release.
param(
    # Folder that receives the zip and the checksum file. Its package-work subfolder is recreated on each run.
    [string]$OutputRoot = "build/release",
    # Structure check only: package an existing folder. A real package is always published from this commit.
    [string]$PublishDir = "",
    # Publish although the worktree has uncommitted changes (rehearsal only).
    [switch]$AllowDirty
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
$version = [System.IO.File]::ReadAllText((Join-Path $repoRoot "VERSION")).Trim()
$name = "FreeformHelper-$version-win-x64"
$output = [System.IO.Path]::GetFullPath($OutputRoot, $repoRoot)
$zip = Join-Path $output "$name.zip"
$work = Join-Path $output "package-work"

# A run that stops must not leave an earlier package of this version behind.
foreach ($old in @($zip, "$zip.sha256")) {
    if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Force }
}

# Debug files and XML documentation from the build are not shipped.
$leftOut = @(".pdb", ".xml")

# Checked before the publish, which takes much longer than this.
$repoTexts = @("LICENSE", "END-USER-TERMS.txt")
foreach ($file in $repoTexts) {
    $path = Join-Path $repoRoot $file
    if (-not (Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Item -LiteralPath $path -Force).Length -eq 0) {
        throw "$file is missing or empty."
    }
}

if (-not $PublishDir) {
    if (-not $AllowDirty) {
        $changes = @(& git -C $repoRoot status --porcelain --untracked-files=normal --ignore-submodules)
        if ($LASTEXITCODE -ne 0) { throw "git status failed with exit code $LASTEXITCODE." }
        if ($changes.Count -ne 0) { throw "The worktree has uncommitted changes. Commit them or pass -AllowDirty." }
    }

    $publishRoot = Join-Path $work "publish"
    if (Test-Path -LiteralPath $publishRoot) { Remove-Item -LiteralPath $publishRoot -Recurse -Force }
    Push-Location $repoRoot
    try { & (Join-Path $PSScriptRoot "publish-exe-single-file.ps1") -OutputRoot $publishRoot }
    finally { Pop-Location }
    $PublishDir = Join-Path $publishRoot "win-x64/single-file"
}

$source = (Resolve-Path -LiteralPath $PublishDir).Path
$requiredFiles = @(
    "FreeformHelper.UI.exe", "NLog.config", "licenses/THIRD-PARTY-NOTICES.md", "licenses/Nvt.Core/LICENSE",
    "licenses/Inter/LICENSE", "licenses/CascadiaMono/LICENSE", "licenses/NotoSansTC/LICENSE",
    "licenses/MaterialSymbolsOutlined/LICENSE")
foreach ($required in $requiredFiles) {
    if (-not (Test-Path -LiteralPath (Join-Path $source $required) -PathType Leaf)) {
        throw "The publish folder has no $required."
    }
}

# Every text that the notices index lists must be there. The index names them in its last column.
$licenseRoot = Join-Path $source "licenses"
$listed = @(Get-Content -LiteralPath (Join-Path $licenseRoot "THIRD-PARTY-NOTICES.md") |
        Where-Object { $_.StartsWith("|") } |
        ForEach-Object { [regex]::Matches($_.TrimEnd('|', ' ').Split('|')[-1], '`([^`]+)`') } |
        ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
if ($listed.Count -eq 0) { throw "licenses/THIRD-PARTY-NOTICES.md lists no files." }
$absent = @($listed | Where-Object {
        $path = Join-Path $licenseRoot $_
        -not (Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Item -LiteralPath $path -Force).Length -eq 0
    })
if ($absent.Count -ne 0) {
    throw "licenses/THIRD-PARTY-NOTICES.md lists files that are missing or empty: $($absent -join ', ')."
}

# A new kind of file must be decided here: shipped or left out.
$unknown = @(Get-ChildItem -LiteralPath $source -Force | Where-Object {
        $expected = if ($_.PSIsContainer) { $_.Name -eq "licenses" }
        else { $_.Name -in @("FreeformHelper.UI.exe", "NLog.config") -or $_.Extension -in $leftOut }
        -not $expected
    })
if ($unknown.Count -ne 0) {
    throw "The publish folder has unexpected entries: $(($unknown.Name | Sort-Object) -join ', ')."
}

# The licenses folder is copied whole, so only license texts may be in it.
$strays = @(Get-ChildItem -LiteralPath (Join-Path $source "licenses") -Recurse -Force -File |
        Where-Object { $_.Name -notmatch '^(LICENSE|NOTICE|THIRD-PARTY-NOTICES)(\.(txt|md))?$' })
if ($strays.Count -ne 0) {
    $paths = $strays | ForEach-Object { [System.IO.Path]::GetRelativePath($source, $_.FullName).Replace('\', '/') }
    throw "The licenses folder has unexpected files: $(($paths | Sort-Object) -join ', ')."
}

$stagingRoot = Join-Path $work "staging"
if (Test-Path -LiteralPath $stagingRoot) { Remove-Item -LiteralPath $stagingRoot -Recurse -Force }
$staging = Join-Path $stagingRoot $name
$null = New-Item -ItemType Directory -Path $staging -Force
foreach ($file in @("FreeformHelper.UI.exe", "NLog.config")) {
    Copy-Item -LiteralPath (Join-Path $source $file) -Destination $staging
}
Copy-Item -LiteralPath (Join-Path $source "licenses") -Destination $staging -Recurse
foreach ($file in $repoTexts) {
    Copy-Item -LiteralPath (Join-Path $repoRoot $file) -Destination $staging
}

try {
    # Not Compress-Archive: it leaves hidden files out without saying so.
    [System.IO.Compression.ZipFile]::CreateFromDirectory($stagingRoot, $zip)
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    [System.IO.File]::WriteAllText("$zip.sha256", "$hash  $name.zip`r`n")
}
catch {
    foreach ($partial in @($zip, "$zip.sha256")) {
        if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Force }
    }
    throw
}

Write-Host "[package-release] $zip"
Write-Host "[package-release] sha256 $hash"
