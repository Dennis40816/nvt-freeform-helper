$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$packageScript = Join-Path $PSScriptRoot "../build/package-release.ps1"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
$testRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("freeformhelper-package-{0}" -f [guid]::NewGuid().ToString("N"))

function Add-SampleFile([string]$Path) {
    $null = New-Item -ItemType Directory -Path (Split-Path -Parent $Path) -Force
    [System.IO.File]::WriteAllText($Path, "sample")
}

$licenseFiles = @(
    "licenses/THIRD-PARTY-NOTICES.md", "licenses/Nvt.Core/LICENSE", "licenses/Inter/LICENSE",
    "licenses/CascadiaMono/LICENSE", "licenses/NotoSansTC/LICENSE", "licenses/MaterialSymbolsOutlined/LICENSE",
    "licenses/MaterialSymbolsOutlined/NOTICE", "licenses/SkiaSharp/LICENSE.txt")

function Add-NoticesIndex([string]$Folder) {
    $files = $licenseFiles | Where-Object { $_ -ne "licenses/THIRD-PARTY-NOTICES.md" } |
        ForEach-Object { '`' + $_.Substring("licenses/".Length) + '`' }
    $rows = @("| Component | Packages | License | Files |", "|---|---|---|---|", "| Sample | - | MIT | $($files -join ', ') |")
    [System.IO.File]::WriteAllLines((Join-Path $Folder "licenses/THIRD-PARTY-NOTICES.md"), [string[]]$rows)
}

function New-PublishFolder([string]$Name) {
    $folder = Join-Path $testRoot $Name
    foreach ($file in $licenseFiles + @(
            "FreeformHelper.UI.exe", "NLog.config",
            "FreeformHelper.UI.pdb", "FreeformHelper.UI.xml", "libSkiaSharp.pdb")) {
        Add-SampleFile (Join-Path $folder $file)
    }
    Add-NoticesIndex $folder
    return $folder
}

function Assert-Rejected([string]$PublishDir, [string]$Message) {
    try {
        & $packageScript -PublishDir $PublishDir -OutputRoot (Join-Path $testRoot "rejected")
    }
    catch {
        if ($_.Exception.Message -notlike "*$Message*") { throw "Expected '$Message', got '$($_.Exception.Message)'." }
        return
    }
    throw "The package was built although '$Message' was expected."
}

try {
    $out = Join-Path $testRoot "out"
    $good = New-PublishFolder "good"
    # A hidden file must still be shipped.
    (Get-Item -LiteralPath (Join-Path $good "licenses/NotoSansTC/LICENSE")).Attributes = "Hidden"
    & $packageScript -PublishDir $good -OutputRoot $out

    $version = [System.IO.File]::ReadAllText((Join-Path $repoRoot "VERSION")).Trim()
    $name = "FreeformHelper-$version-win-x64"
    $zip = Join-Path $out "$name.zip"
    $archive = [System.IO.Compression.ZipFile]::OpenRead($zip)
    try {
        $entries = @($archive.Entries | Where-Object { $_.Name } | ForEach-Object { $_.FullName.Replace('\', '/') } | Sort-Object)
    }
    finally { $archive.Dispose() }
    $expected = @("END-USER-TERMS.txt", "FreeformHelper.UI.exe", "LICENSE", "NLog.config") + $licenseFiles |
        ForEach-Object { "$name/$_" } | Sort-Object
    if (($entries -join "|") -cne ($expected -join "|")) { throw "Unexpected zip entries: $($entries -join ', ')" }

    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    $recorded = [System.IO.File]::ReadAllText("$zip.sha256")
    if ($recorded -cne "$hash  $name.zip`r`n") { throw "The checksum file does not match the zip." }
    Write-Host "[check-package-release] PASS ships the app, licenses and terms only, with a matching checksum"

    # The repo texts are checked in a copy of the script, so the real files are not touched.
    $fake = Join-Path $testRoot "fake-repo"
    $fakeScript = Join-Path $fake "scripts/build/package-release.ps1"
    $null = New-Item -ItemType Directory -Path (Split-Path -Parent $fakeScript) -Force
    Copy-Item -LiteralPath $packageScript -Destination $fakeScript
    Copy-Item -LiteralPath (Join-Path $repoRoot "VERSION") -Destination $fake
    $fakeOut = Join-Path $testRoot "fake-out"
    foreach ($text in @("LICENSE", "END-USER-TERMS.txt")) {
        foreach ($state in @("missing", "empty")) {
            Add-SampleFile (Join-Path $fake "LICENSE")
            Add-SampleFile (Join-Path $fake "END-USER-TERMS.txt")
            & $fakeScript -PublishDir $good -OutputRoot $fakeOut
            if ($state -eq "missing") { Remove-Item -LiteralPath (Join-Path $fake $text) }
            else { [System.IO.File]::WriteAllText((Join-Path $fake $text), "") }
            try {
                & $fakeScript -PublishDir $good -OutputRoot $fakeOut
                throw "The package was built although $text was $state."
            }
            catch {
                if ($_.Exception.Message -notlike "*$text is missing or empty*") { throw }
            }
            if (Test-Path -LiteralPath (Join-Path $fakeOut "$name.zip")) { throw "A $state $text left a zip behind." }
        }
    }
    Write-Host "[check-package-release] PASS a missing or empty license or terms file stops the package"

    $unknown = New-PublishFolder "unknown"
    Add-SampleFile (Join-Path $unknown "extra.dll")
    Assert-Rejected $unknown "unexpected entries: extra.dll"
    Write-Host "[check-package-release] PASS an unknown file stops the package"

    $stray = New-PublishFolder "stray"
    Add-SampleFile (Join-Path $stray "licenses/Inter/notes.pdb")
    Assert-Rejected $stray "unexpected files: licenses/Inter/notes.pdb"
    Write-Host "[check-package-release] PASS a stray file under licenses stops the package"

    foreach ($license in @("licenses/Nvt.Core/LICENSE", "licenses/THIRD-PARTY-NOTICES.md", "licenses/NotoSansTC/LICENSE")) {
        $missing = New-PublishFolder ("missing-" + ($license -replace '[/.]', '-'))
        Remove-Item -LiteralPath (Join-Path $missing $license)
        Assert-Rejected $missing "has no $license"
    }
    Write-Host "[check-package-release] PASS a missing license stops the package"

    $deleted = New-PublishFolder "listed-deleted"
    Remove-Item -LiteralPath (Join-Path $deleted "licenses/SkiaSharp/LICENSE.txt")
    Assert-Rejected $deleted "missing or empty: SkiaSharp/LICENSE.txt"
    $emptied = New-PublishFolder "listed-empty"
    [System.IO.File]::WriteAllText((Join-Path $emptied "licenses/Inter/LICENSE"), "")
    Assert-Rejected $emptied "missing or empty: Inter/LICENSE"
    $unlisted = New-PublishFolder "no-rows"
    Add-SampleFile (Join-Path $unlisted "licenses/THIRD-PARTY-NOTICES.md")
    Assert-Rejected $unlisted "lists no files"
    Write-Host "[check-package-release] PASS a listed license that is missing or empty stops the package"

    $again = Join-Path $testRoot "rejected"
    & $packageScript -PublishDir (New-PublishFolder "again") -OutputRoot $again
    Assert-Rejected $stray "unexpected files"
    foreach ($old in @("$name.zip", "$name.zip.sha256")) {
        if (Test-Path -LiteralPath (Join-Path $again $old)) { throw "A stopped run left the earlier $old behind." }
    }
    Write-Host "[check-package-release] PASS a stopped run leaves no earlier package"
}
finally {
    if (Test-Path -LiteralPath $testRoot) { Remove-Item -LiteralPath $testRoot -Recurse -Force }
}
