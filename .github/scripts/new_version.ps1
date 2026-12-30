# Prepares a new testing version: raises the version, sets the changelog and builds.
# It doesn't commit anything. In VS Code: Terminal > Run Task > New testing version.
# Your uncommitted code changes stay as they are and belong to the new version.

$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '../..')

$project = Join-Path $PWD 'BagCheckmarks/BagCheckmarks.csproj'
$manifest = Join-Path $PWD 'BagCheckmarks/BagCheckmarks.json'

function Invoke-Git {
    # Without warnings about line endings, which Git converts by itself.
    & git -c core.safecrlf=false $args
    if ($LASTEXITCODE -ne 0) { throw "'git $args' failed, see above." }
}

# Windows PowerShell's own commands would change the encoding of the files.
function Read-Text($path) { [IO.File]::ReadAllText($path) }
function Write-Text($path, $text) { [IO.File]::WriteAllText($path, $text, (New-Object Text.UTF8Encoding $false)) }

# Replaces the part of a text that is between two others.
function Set-Between($text, $pattern, $value) {
    $match = [regex]::Match($text, $pattern)
    if (-not $match.Success) { throw "Could not find $pattern." }
    $part = $match.Groups[1]
    $text.Substring(0, $part.Index) + $value + $text.Substring($part.Index + $part.Length)
}

try {
    $branch = Invoke-Git branch --show-current
    if ($branch -ne 'testing') { throw "You are on the branch '$branch'. Switch to 'testing' first (bottom left in VS Code)." }

    Invoke-Git fetch --quiet --tags origin
    Invoke-Git merge --quiet --ff-only origin/testing

    # A version that has no tag yet was never published, so its number can still be used.
    $text = Read-Text $project
    $versionPattern = '<Version>(.*)</Version>'
    $current = [regex]::Match($text, $versionPattern).Groups[1].Value
    $version = $current

    if (Invoke-Git tag --list "v$current") {
        $n = [version]$current
        # The fourth number is for small changes, the usual case. Type a version for a bigger one.
        $suggestion = "$($n.Major).$($n.Minor).$($n.Build).$($n.Revision + 1)"
        $answer = (Read-Host "Current version: $current. New version (Enter for $suggestion)").Trim()
        $version = if ($answer) { $answer } else { $suggestion }

        if ($version -notmatch '^\d+\.\d+\.\d+\.\d+$') { throw "'$version' is not a version such as $suggestion." }
        if ([version]$version -le $n) { throw "$version is not higher than $current." }
        if (Invoke-Git tag --list "v$version") { throw "$version was published already." }
    }
    else {
        Write-Host "$current is not published yet, so the version stays."
    }

    $json = Read-Text $manifest
    Write-Host "`nChangelog now: $((ConvertFrom-Json $json).Changelog)"
    Write-Host 'Players read it when the plugin updates. Mention everything since the last release.'
    $changelog = (Read-Host 'New changelog in one line (Enter to keep it)').Trim()

    if ($changelog) {
        $escaped = $changelog.Replace('\', '\\').Replace('"', '\"')
        $json = Set-Between $json '"Changelog": "((?:[^"\\]|\\.)*)"' $escaped
        ConvertFrom-Json $json | Out-Null # stops here if the file would be broken
        Write-Text $manifest $json
    }

    if ($version -ne $current) { Write-Text $project (Set-Between $text $versionPattern $version) }

    Write-Host "`nBuilding $version ..."
    & dotnet build BagCheckmarks -c Release --nologo
    if ($LASTEXITCODE -ne 0) { throw 'The build failed, see above. Fix the code and run this task again. The version number stays.' }

    Write-Host "`n$version is ready. Nothing is committed yet. Next:" -ForegroundColor Green
    Write-Host '  1. Source Control (Ctrl+Shift+G): look at the changes, write a message and press Commit.'
    Write-Host '  2. Press Sync Changes. GitHub then builds the testing version, which takes about a minute.'
    Write-Host '  3. Update the plugin in the game.'
    Write-Host '  4. To release it to everyone: Terminal > Run Task > Release.'
}
catch {
    Write-Host "`nStopped: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
