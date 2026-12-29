# Releases the tested version to everyone: merges testing into main, updates repo.json and pushes.
# GitHub then turns the tested build into the release (see .github/workflows/release.yml).
# In VS Code: Terminal > Run Task > Release.

$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$repo = 'FrUct1s/BagCheckmarks'
$list = 'https://github.com/FrUct1s/Plugins/actions/workflows/update.yml'

function Invoke-Git {
    # Without warnings about line endings, which Git converts by itself.
    & git -c core.safecrlf=false $args
    if ($LASTEXITCODE -ne 0) { throw "'git $args' failed, see above." }
}

function Get-Releases {
    # Windows PowerShell passes a list on as one piece, so take it apart.
    Invoke-RestMethod "https://api.github.com/repos/$repo/releases?per_page=100" | ForEach-Object { $_ }
}

# Windows PowerShell's own commands would change the encoding of the files.
function Read-Text($path) { [IO.File]::ReadAllText((Join-Path $PWD $path)) }
function Write-Text($path, $text) { [IO.File]::WriteAllText((Join-Path $PWD $path), $text, (New-Object Text.UTF8Encoding $false)) }

# repo.json is BagCheckmarks.json in a list, plus what Dalamud needs to download the plugin.
function Update-RepoJson($version, $downloads) {
    $project = Read-Text 'BagCheckmarks/BagCheckmarks.csproj'
    $api = [regex]::Match($project, 'Dalamud\.NET\.Sdk/(\d+)').Groups[1].Value
    $link = "https://github.com/$repo/releases/download/v$version/latest.zip"

    $manifest = (Read-Text 'BagCheckmarks/BagCheckmarks.json').Replace("`r", '').Trim()
    $lines = $manifest.Substring(0, $manifest.Length - 1).TrimEnd() + @"
,
  "AssemblyVersion": "$version",
  "DalamudApiLevel": $api,
  "DownloadCount": $downloads,
  "LastUpdate": $([DateTimeOffset]::UtcNow.ToUnixTimeSeconds()),
  "DownloadLinkInstall": "$link",
  "DownloadLinkUpdate": "$link",
  "DownloadLinkTesting": "$link",
  "IsHide": false,
  "IsTestingExclusive": false
}
"@
    $indented = ($lines.Replace("`r", '') -split "`n" | ForEach-Object { "  $_" }) -join "`n"
    $json = "[`n$indented`n]`n"
    ConvertFrom-Json $json | Out-Null # stops here if the file would be broken
    Write-Text 'repo.json' $json
}

$mainBefore = $null
$pushed = $false

try {
    # ---- Check everything before anything changes ----
    if (Invoke-Git status --porcelain) {
        throw "There are uncommitted changes. Commit them, or set them aside with 'git stash -u' and get them back afterwards with 'git stash pop'."
    }

    Invoke-Git fetch --quiet --tags origin
    Invoke-Git switch --quiet testing
    Invoke-Git merge --quiet --ff-only origin/testing
    if (Invoke-Git log --oneline origin/testing..testing) {
        throw 'The testing branch has commits that are not on GitHub yet. Press Sync Changes, wait for the testing version and test it first.'
    }
    if (Invoke-Git log --oneline origin/main..main) {
        throw 'The main branch has commits that are not on GitHub yet. Push them first.'
    }

    $version = [regex]::Match((Read-Text 'BagCheckmarks/BagCheckmarks.csproj'), '<Version>(.*)</Version>').Groups[1].Value
    $releases = @(Get-Releases)
    $release = $releases | Where-Object { $_.tag_name -eq "v$version" }
    if (-not $release) { throw "There is no testing version $version on GitHub. Look at https://github.com/$repo/actions" }
    if (-not $release.prerelease) { throw "$version is released already. Run the task 'New testing version' first." }

    # The workflow refuses the release in this case, so find out now.
    if (Invoke-Git diff --name-only "v$version" testing '--' 'BagCheckmarks/*.cs' 'BagCheckmarks/*.csproj') {
        throw "The code changed after testing version $version was built. Run the task 'New testing version' and test that one."
    }

    # ---- Ask once ----
    Write-Host "`nVersion:   $version"
    Write-Host "Changelog: $((ConvertFrom-Json (Read-Text 'BagCheckmarks/BagCheckmarks.json')).Changelog)`n"
    if ((Read-Host "Have you tested $version in the game? Type yes to release it to everyone").Trim() -ne 'yes') {
        Write-Host 'Nothing was released.'
        exit 0
    }

    # ---- Release ----
    Invoke-Git switch --quiet main
    $mainBefore = Invoke-Git rev-parse HEAD
    Invoke-Git merge --quiet --ff-only origin/main
    Invoke-Git merge --quiet --no-edit testing

    $downloads = ($releases | ForEach-Object { $_.assets } | Where-Object { $_.name -eq 'latest.zip' } |
        Measure-Object download_count -Sum).Sum
    Update-RepoJson $version $downloads
    Invoke-Git commit --quiet -m "Point repo.json to $version" '--' repo.json
    Invoke-Git push --quiet origin main
    $pushed = $true

    # So that testing has everything that main has.
    Invoke-Git switch --quiet testing
    Invoke-Git merge --quiet --ff-only main
    Invoke-Git push --quiet origin testing

    # ---- Wait for GitHub ----
    Write-Host "`nPushed. Waiting for GitHub to publish $version ..."
    $done = $false
    for ($i = 0; $i -lt 18 -and -not $done; $i++) {
        Start-Sleep -Seconds 10
        try { $done = [bool](Get-Releases | Where-Object { $_.tag_name -eq "v$version" -and -not $_.prerelease }) } catch { }
    }

    if ($done) { Write-Host "$version is released to everyone." -ForegroundColor Green }
    else { Write-Host "GitHub is not done yet. Look at https://github.com/$repo/actions" -ForegroundColor Yellow }

    Write-Host "You are on the testing branch again and can go on working. Next:"
    Write-Host "  - The plugin list shows the release in a minute or two. If it doesn't: $list > Run workflow"
    Write-Host "  - If you set changes aside before: git stash pop"
}
catch {
    Write-Host "`nStopped: $($_.Exception.Message)" -ForegroundColor Red

    if ($pushed) {
        Write-Host "The release was pushed already, only a later step failed. Look at https://github.com/$repo/actions"
    }
    elseif ($mainBefore) {
        # Nothing reached GitHub, and there were no uncommitted changes, so undo it all.
        & git reset --quiet --hard $mainBefore
        & git switch --quiet testing
        Write-Host 'Nothing was released. Everything is as it was before.'
    }

    exit 1
}
