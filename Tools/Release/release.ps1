<#
.SYNOPSIS
  Makes a release of the game for testers (docs/updates-design.md, section 2): both builds, their signed manifests, a zip of each
  for a first install, and the files the game downloads to update. Publishes it only with -Publish.

.DESCRIPTION
  1. Writes -Version into godot/project.godot (application/config/version). It must be newer than every earlier release.
  2. Exports the Linux build for the Deck and the Windows build, with Tools/Deck/export-linux.ps1.
  3. For each, writes manifest-<platform>.json: every file with its size and SHA-256, and the release that holds it. A file
     with the same bytes as in the last release keeps that release, so this one uploads only what's new.
  4. Signs each manifest with the key at -Key, which must be the one the game holds (godot/Core/Updates/ReleaseKey.cs).
     The first time, make one with: dotnet run --project Tools/Release/ReleaseTool -- keygen --key <path>
  5. Zips each build, GolemFactory-<version>-<platform>.zip, keeping the Linux binary executable.
  6. Puts everything a release uploads in build/release/<version>/upload/ and prints the command that publishes it.
     -Publish publishes it on the repo's GitHub Releases: a draft, the files a hundred at a time, then public. Public is the user's word.

  The last release's manifests are read from build/release/<older version>/, or, if that's gone, from the repo's latest
  release with gh. With neither, every file is uploaded, as for a first release.

.EXAMPLE
  ./Tools/Release/release.ps1 -Version 0.1.0
  ./Tools/Release/release.ps1 -Version 0.1.1 -Publish
#>
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$Key = (Join-Path $HOME '.golem-factory\release-key.pem'),
    [string]$PublicFile = '',
    [string]$Repo = 'mirkwoodrunner/golem-factory',
    [string]$Notes = '',
    [switch]$Publish,
    [switch]$SkipExport
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
# Here, not in param(): Windows PowerShell 5.1 has no $PSScriptRoot while it binds parameters.
if (-not $PublicFile) { $PublicFile = Join-Path $root 'godot\Core\Updates\ReleaseKey.cs' }
$project = Join-Path $root 'godot\project.godot'
$tool = Join-Path $PSScriptRoot 'ReleaseTool\ReleaseTool.csproj'
$releases = Join-Path $root 'build\release'
$out = Join-Path $releases $Version
$upload = Join-Path $out 'upload'
$platforms = [ordered]@{ linux = 'Linux Deck'; windows = 'Windows Smoke' }

function Parse-Version([string]$text) {
    if ($text -notmatch '^v?(\d+)\.(\d+)\.(\d+)$') { return $null }
    return [version]::new([int]$Matches[1], [int]$Matches[2], [int]$Matches[3])
}

function Invoke-Tool {
    & dotnet run --project $tool --no-build -- @args
    if ($LASTEXITCODE -ne 0) { throw "release tool $($args[0]) failed" }
}

$new = Parse-Version $Version
if (-not $new) { throw "'$Version' isn't a version such as 0.4.1" }
if (-not (Test-Path $Key)) {
    throw "No signing key at $Key. Make one once with: dotnet run --project Tools/Release/ReleaseTool -- keygen --key `"$Key`""
}

# Newer than every earlier release made here.
$earlier = @()
if (Test-Path $releases) {
    $earlier = Get-ChildItem $releases -Directory | ForEach-Object { [pscustomobject]@{ Name = $_.Name; Version = (Parse-Version $_.Name) } } |
        Where-Object { $_.Version -and $_.Version -ne $new } | Sort-Object Version
}
$last = $earlier | Select-Object -Last 1
if ($last -and $last.Version -ge $new) { throw "$Version isn't newer than the release $($last.Name) made here" }

# 1. The version, in the project.
# The project's lines end in CRLF: match the line without its ending, and add a line with the file's own.
$text = [IO.File]::ReadAllText($project)
$newline = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }
$line = '(?m)^config/version="[^"\r\n]*"'
$found = [regex]::Matches($text, $line).Count
if ($found -gt 1) { throw "project.godot has $found version lines: keep one" }
if ($found -eq 1) {
    $text = [regex]::Replace($text, $line, "config/version=`"$Version`"")
} else {
    $name = 'config/name="Golem Factory"'
    if (-not $text.Contains($name + $newline)) { throw "no $name line in project.godot to put the version after" }
    $text = $text.Replace($name + $newline, $name + $newline + "config/version=`"$Version`"" + $newline)
}
[IO.File]::WriteAllText($project, $text, (New-Object Text.UTF8Encoding $false))
Write-Host "Version $Version written into project.godot."

& dotnet build $tool -nodeReuse:false -v q -nologo
if ($LASTEXITCODE -ne 0) { throw 'the release tool did not build' }

if (Test-Path $upload) { Remove-Item -Recurse -Force $upload -Confirm:$false }
New-Item -ItemType Directory -Force $upload | Out-Null

foreach ($platform in $platforms.Keys) {
    $build = Join-Path $out $platform
    # 2. The build.
    if (-not $SkipExport) {
        & (Join-Path $root 'Tools\Deck\export-linux.ps1') -Preset $platforms[$platform] -Out $build
    }
    if (-not (Test-Path $build)) { throw "no $platform build at $build" }

    # 3. Its manifest, sharing what hasn't changed with the last release.
    $manifest = Join-Path $out "manifest-$platform.json"
    $previous = $null
    if ($last -and (Test-Path (Join-Path $releases "$($last.Name)\manifest-$platform.json"))) {
        $previous = Join-Path $releases "$($last.Name)\manifest-$platform.json"
    } elseif (Get-Command gh -ErrorAction SilentlyContinue) {
        $fetched = Join-Path $out 'previous'
        New-Item -ItemType Directory -Force $fetched | Out-Null
        # No release yet is no error: gh says so on stderr, which Windows PowerShell would stop on.
        $ErrorActionPreference = 'Continue'
        & gh release download --repo $Repo --pattern "manifest-$platform.json" --dir $fetched --clobber 2>&1 | Out-Null
        $ErrorActionPreference = 'Stop'
        if ($LASTEXITCODE -eq 0 -and (Test-Path (Join-Path $fetched "manifest-$platform.json"))) { $previous = Join-Path $fetched "manifest-$platform.json" }
    }
    if ($previous) {
        $before = Parse-Version ((Get-Content $previous -Raw | ConvertFrom-Json).version)
        if ($before -and $before -ge $new) { throw "$Version isn't newer than the last release, $before" }
    }
    $describe = @('describe', '--build', $build, '--platform', $platform, '--version', $Version, '--out', $manifest)
    if ($previous) { $describe += @('--previous', $previous) }
    Invoke-Tool @describe

    # 4. Signed with the game's key.
    Invoke-Tool sign --key $Key --file $manifest --public-file $PublicFile

    # 5. and 6. The zip and the new files.
    Invoke-Tool zip --build $build --manifest $manifest --out (Join-Path $upload "GolemFactory-$Version-$platform.zip")
    Invoke-Tool assets --build $build --manifest $manifest --out $upload
    Copy-Item $manifest, "$manifest.sig" $upload
}

$files = Get-ChildItem $upload -File
$size = [math]::Round(($files | Measure-Object Length -Sum).Sum / 1MB)
$notesText = if ($Notes) { $Notes } else { "Golem Factory $Version for testers. First install: docs/testers.md. After that, the title screen updates the game." }
Write-Host "Release $Version is ready in $upload : $($files.Count) files, $size MB."
Write-Host "godot/project.godot now says ${Version}: commit it with the release, so the repo says which version it is."
if (-not $Publish) {
    Write-Host "Nothing is published. To publish it on the repo's Releases page, run this again with -Publish."
    exit 0
}
# A draft first, then the files a hundred at a time: every name on one command line is longer than Windows allows.
# Testers don't see a draft, so they never meet a release with half its files. Tagged at the commit that was built.
$commit = (& git -C $root rev-parse HEAD).Trim()
& gh release create "v$Version" --repo $Repo --draft --target $commit --title "Golem Factory $Version" --notes $notesText
if ($LASTEXITCODE -ne 0) { throw 'gh release create failed' }
for ($i = 0; $i -lt $files.Count; $i += 100) {
    $batch = @($files | Select-Object -Skip $i -First 100 | ForEach-Object FullName)
    & gh release upload "v$Version" --repo $Repo --clobber @batch
    if ($LASTEXITCODE -ne 0) { throw "uploading files $i to $($i + $batch.Count) failed: the draft stays. Upload the rest from $upload with gh release upload v$Version --clobber, then gh release edit v$Version --draft=false" }
}
$listed = (& gh release view "v$Version" --repo $Repo --json assets -q '.assets | length')
if ([int]$listed -ne $files.Count) { throw "the draft has $listed files of $($files.Count): it stays a draft" }
& gh release edit "v$Version" --repo $Repo --draft=false
if ($LASTEXITCODE -ne 0) { throw 'making the draft public failed' }
Write-Host "Published v$Version."
