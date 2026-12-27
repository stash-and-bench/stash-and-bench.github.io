# Offline rehearsal. Run with PowerShell 7 on Windows and a previously reviewed ZIP.
param(
    [Parameter(Mandatory)][string]$Desktop,
    [Parameter(Mandatory)][string]$Zip,
    [Parameter(Mandatory)][string]$Destination,
    [Parameter(Mandatory)][string]$Commit
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../tools/Release.ps1"
if (Test-Path -LiteralPath $Destination) { throw 'Choose a new private rehearsal directory.' }
$null = New-Item -ItemType Directory -Path $Destination
$tagUnderTest = 'v1.0.0'
$assetName = 'StashAndBench-1.0.0-win-x64.zip'
$checksum = ([IO.File]::ReadAllText("$Zip.sha256").Trim() -split '\s+')[0].ToLowerInvariant()
if ((Get-FileHash -LiteralPath $Zip).Hash -ne $checksum) { throw 'Candidate checksum does not match.' }
$notes = [IO.File]::ReadAllText("$PSScriptRoot/../releases/v1.0.0.md")
$script:results = [Collections.Generic.List[string]]::new()
$script:active = Join-Path $Destination 'baseline'
$null = New-Item -ItemType Directory -Path $active
[IO.File]::WriteAllText("$active/index.html", 'Last known good site')
$script:deployments = 0
$script:receipt = $null
$script:siteCommit = 'b' * 40
$script:mainCommit = $script:siteCommit

function Assert-True($Condition, [string]$Message) { if (!$Condition) { throw $Message } }
function Get-TreeHash([string]$Path) {
    $lines = Get-ChildItem -LiteralPath $Path -Recurse -File -Force | Sort-Object FullName | ForEach-Object {
        [IO.Path]::GetRelativePath($Path, $_.FullName) + ' ' + (Get-FileHash -LiteralPath $_.FullName).Hash
    }
    return $lines -join '|'
}
function New-FixtureRelease([string]$Tag) {
    return [ordered]@{
        tag_name=$Tag; id=127; published_at='2026-01-01T00:00:00Z'
        draft=$false; prerelease=$false; html_url="$DesktopUrl/releases/tag/$Tag"; body=$notes
        assets=@(@{id=91; name=$assetName; size=(Get-Item -LiteralPath $Zip).Length; state='uploaded'
            browser_download_url="$DesktopUrl/releases/download/$Tag/$assetName"; digest="sha256:$checksum"})
    }
}

# Replace only remote I/O. Use the real selection, archive checks, renderer and final gate.
function Get-PublicJson([string]$Url, [switch]$AllowMissing) {
    if ($Url -eq $WebsiteMain) {
        return @{ ref='refs/heads/main'; object=@{type='commit';sha=$script:mainCommit} }
    }
    if ($Url -eq $DesktopApi) { return @{ full_name='stash-and-bench/desktop'; visibility='public'; private=$false } }
    if ($Url -eq "$DesktopApi/releases?per_page=100&page=1") { return $script:history }
    if ($Url -eq "$DesktopApi/releases/tags/$tagUnderTest") { return $script:release }
    if ($Url -eq "$DesktopApi/git/ref/tags/$tagUnderTest") {
        return @{ ref="refs/tags/$tagUnderTest"; object=@{type='tag';sha=('a' * 40)} }
    }
    if ($Url -eq "$DesktopApi/git/tags/$('a' * 40)") { return @{type='tag';object=@{type='commit';sha=$Commit}} }
    if ($Url.StartsWith('https://stash-and-bench.github.io/release.json?check=') -and $AllowMissing) { return $script:receipt }
    throw 'Unexpected API operation during an offline test.'
}
function Get-TaggedDesktop($Plan, [string]$Destination) {
    Assert-True ($Plan.tag -ceq $tagUnderTest -and $Plan.commit -ceq $Commit) 'Wrong selection.'
    foreach ($path in 'docs/UserManual','LICENSE','src/StashAndBench.Desktop/Assets/app-icon.ico','src/StashAndBench.Desktop/appsettings.json') {
        $out = Join-Path $Destination $path
        $null = [IO.Directory]::CreateDirectory((Split-Path $out))
        Copy-Item -LiteralPath (Join-Path $script:Desktop $path) -Destination $out -Recurse
    }
    if ($script:scenario -eq 'broken-manual') {
        [IO.File]::AppendAllText("$Destination/docs/UserManual/GettingStarted.md", [Environment]::NewLine + '[Broken](BackupAndRestore.md#not-a-real-section)')
    }
}
function Receive-ReleaseZip($Plan, [string]$Destination) { Copy-Item -LiteralPath $script:Zip -Destination $Destination }

function Invoke-Case([string]$Name, [string]$Expected, [string]$AnalyticsToken = '') {
    $script:scenario = $Name
    $script:release = New-FixtureRelease $tagUnderTest
    $previous = New-FixtureRelease 'v0.9.9'
    $previous.id = 126
    $previous.body = 'Earlier stable release.'
    $script:history = @($previous, $script:release)
    $requested = $tagUnderTest
    switch ($Name) {
        'draft' { $script:release.draft = $true }
        'prerelease' { $script:release.prerelease = $true }
        'missing-zip' { $script:release.assets = @() }
        'wrong-url' { $script:release.assets[0].browser_download_url = "$DesktopUrl/releases/latest/download/$assetName" }
        'bad-hash' { $script:release.assets[0].digest = 'sha256:' + ('0' * 64) }
        'invalid-tag' { $requested = 'v1.0.0-rc.1' }
        'older' { $requested = $previous.tag_name }
        'newer-already-live' { $script:history = @($previous); $requested = $previous.tag_name }
        'replaced-asset' { $script:release.assets[0].digest = 'sha256:' + ('1' * 64) }
    }
    $before = Get-TreeHash $script:active
    $from = $script:active
    $count = $script:deployments
    $result = 'unexpected'
    try {
        $plan = Get-ReleasePlan $requested $AnalyticsToken $script:siteCommit
        if ($plan.skip) { $result = $plan.skip }
        else {
            $work = Join-Path $Destination "$Name-input"
            $output = Join-Path $Destination "$Name-site"
            New-ReleaseSite $plan $work $output
            if ($Name -eq 'changed-notes') { $script:release.body += 'Changed after build.' }
            if ($Name -eq 'newer-during-build') { $script:history += New-FixtureRelease 'v1.1.0' }
            if ($Name -eq 'website-changed-while-waiting') { $script:mainCommit = 'c' * 40 }
            if (Confirm-ReleasePlan $requested $plan.fingerprint $AnalyticsToken $script:siteCommit) {
                $pages = @(Get-ChildItem -LiteralPath $output -Recurse -Filter '*.html')
                Assert-True ($pages.Count -eq 21) 'Missing product, guide or manual pages.'
                foreach ($page in $pages) {
                    $html = [IO.File]::ReadAllText($page.FullName)
                    if ($AnalyticsToken) {
                        Assert-True ([regex]::Matches($html, 'https://static\.cloudflareinsights\.com/beacon\.min\.js').Count -eq 1 -and
                            $html.Contains("location.origin === 'https://stash-and-bench.github.io'") -and
                            $html.Contains('"token":"' + $AnalyticsToken + '"')) "Wrong analytics on $page."
                    } else {
                        Assert-True (!$html.Contains('cloudflareinsights.com')) "Unexpected analytics on $page."
                    }
                }
                $download = [IO.File]::ReadAllText("$output/download/index.html")
                $news = [IO.File]::ReadAllText("$output/whats-new/index.html")
                Assert-True ($download.Contains($plan.url) -and $download.Contains($checksum) -and !$download.Contains('pending')) 'Wrong download.'
                Assert-True ($news.Contains('Scalemates') -and $news.Contains('Earlier stable release.') -and $news.Contains($script:release.html_url) -and !$news.Contains('Draft ·')) 'Wrong release history.'
                foreach ($page in (Get-ChildItem -LiteralPath "$output/manual" -Filter '*.html')) {
                    Assert-True ([IO.File]::ReadAllText($page.FullName).Contains('v1.0.0')) 'Manual version absent.'
                }
                $manual = [IO.File]::ReadAllText("$output/manual/assets/index.js")
                Assert-True ($manual.Contains('backup-and-restore.html#restore-a-backup')) 'Manual search target missing.'
                foreach ($img in Get-ChildItem -LiteralPath "$output/manual/images" -File) {
                    Assert-True ((Get-FileHash $img.FullName).Hash -eq (Get-FileHash "$Desktop/docs/UserManual/images/$($img.Name)").Hash) 'Wrong screenshot.'
                }
                $script:receipt = Get-Content "$output/release.json" -Raw | ConvertFrom-Json
                Assert-True ($script:receipt.siteCommit -ceq $script:siteCommit) 'Website revision missing.'
                $script:active = $output
                $script:deployments++
                $result = 'deployed'
            } else { $result = 'stale at final gate' }
        }
    } catch { $result = $_.Exception.Message }
    Assert-True ($result -clike "$Expected*") "$Name expected '$Expected', received '$result'."
    Assert-True ((Get-TreeHash $from) -ceq $before) "Changed the existing site in $Name."
    if ($Expected -ne 'deployed') {
        Assert-True ($count -eq $script:deployments -and $from -ceq $script:active) "Unintended deployment in $Name."
    }
    $script:results.Add("$Name | $result")
    Write-Host "PASS $Name | $result"
}

Invoke-Case 'draft' 'No published stable'
Invoke-Case 'prerelease' 'No published stable'
Invoke-Case 'invalid-tag' 'Expected a stable'
Invoke-Case 'missing-zip' 'Expected one uploaded'
Invoke-Case 'wrong-url' 'Expected one uploaded'
Invoke-Case 'bad-hash' 'Release size or SHA-256 mismatch'
Invoke-Case 'broken-manual' 'Static site validation'
Invoke-Case 'changed-notes' 'Release changed'
Invoke-Case 'newer-during-build' 'stale at final gate'
Invoke-Case 'stable-retry' 'deployed'
# Older receipts need a single rebuild, even when the desktop tag and analytics are unchanged.
$script:receipt.PSObject.Properties.Remove('siteCommit')
$script:receipt.PSObject.Properties.Remove('analyticsToken')
Invoke-Case 'legacy-receipt' 'deployed'
Invoke-Case 'duplicate' 'Already deployed'
$script:siteCommit = $script:mainCommit = 'd' * 40
Invoke-Case 'website-changed-while-waiting' 'stale at final gate'
Invoke-Case 'obsolete-run' 'Website main has changed'
$script:siteCommit = $script:mainCommit
Invoke-Case 'website-only' 'deployed'
Invoke-Case 'website-retry' 'Already deployed'
$token = '0123456789abcdef0123456789abcdef'
Invoke-Case 'invalid-token' 'Expected the 32-character' '<script>'
Invoke-Case 'analytics-enabled' 'deployed' $token
Invoke-Case 'analytics-duplicate' 'Already deployed' $token
Invoke-Case 'analytics-disabled' 'deployed'
Invoke-Case 'older' 'A newer stable'
Invoke-Case 'newer-already-live' 'Newer version already deployed'
Invoke-Case 'replaced-asset' 'Published tag or package changed'
Assert-True ($script:deployments -eq 5) 'Expected initial, legacy, website and two analytics deployments.'
[IO.File]::WriteAllLines("$Destination/results.txt", $script:results)
Write-Host "Passed $($script:results.Count) cases. Five simulated deployments. No live calls."
