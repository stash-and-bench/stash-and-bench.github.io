# Shared by the workflow and the offline fixture suite. No credentials are used for public reads.
$DesktopUrl = 'https://github.com/stash-and-bench/desktop'
$DesktopApi = 'https://api.github.com/repos/stash-and-bench/desktop'
$WebsiteMain = 'https://api.github.com/repos/stash-and-bench/stash-and-bench.github.io/git/ref/heads/main'
$StableTag = '\Av(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\z'

function Get-TagVersion([string]$Tag) {
    if ($Tag -cnotmatch $StableTag) { throw 'Expected a stable vX.Y.Z tag.' }
    return [version]$Tag.Substring(1)
}

function Get-PublicJson([string]$Url, [switch]$AllowMissing) {
    $response = Invoke-WebRequest -Uri $Url -TimeoutSec 45 -SkipHttpErrorCheck -MaximumRedirection 0 -Headers @{
        Accept = 'application/json'
        'Cache-Control' = 'no-cache'
    }
    if ($AllowMissing -and $response.StatusCode -eq 404) { return $null }
    if ($response.StatusCode -ne 200) { throw "Public metadata request failed (HTTP $($response.StatusCode))." }
    # Preserve date strings for deterministic comparison between runners.
    $json = $response.Content
    if ($json -is [byte[]]) { $json = [Text.Encoding]::UTF8.GetString($json) }
    return ($json | ConvertFrom-Json -DateKind String)
}

function Get-LiveReceipt {
    $receipt = Get-PublicJson "https://stash-and-bench.github.io/release.json?check=$([guid]::NewGuid())" -AllowMissing
    if ($null -ne $receipt) {
        $null = Get-TagVersion $receipt.tag
        if (($null -ne $receipt.siteCommit -and $receipt.siteCommit -cnotmatch '\A[0-9a-f]{40}\z') -or
            $receipt.commit -cnotmatch '\A[0-9a-f]{40}\z' -or $receipt.sha256 -cnotmatch '\A[0-9a-f]{64}\z') {
            throw 'Invalid deployed release receipt.'
        }
    }
    return $receipt
}

function Get-PublicReleases {
    for ($page = 1; ; $page++) {
        $batch = @(Get-PublicJson "$DesktopApi/releases?per_page=100&page=$page")
        $batch
        if ($batch.Count -lt 100) { break }
    }
}

function Resolve-ReleaseCommit([string]$Tag) {
    $ref = Get-PublicJson "$DesktopApi/git/ref/tags/$Tag"
    if ($ref.ref -cne "refs/tags/$Tag") { throw 'Exact tag not found.' }
    $target = $ref.object
    # Follow annotated tags as well as lightweight refs.
    for ($i = 0; $i -lt 8; $i++) {
        if ($target.sha -cnotmatch '\A[0-9a-f]{40}\z') { throw 'Invalid Git object ID.' }
        if ($target.type -ceq 'commit') { return $target.sha }
        if ($target.type -cne 'tag') { break }
        $target = (Get-PublicJson "$DesktopApi/git/tags/$($target.sha)").object
    }
    throw 'The tag does not resolve to a commit.'
}

function Get-ReleasePlan([string]$Tag, [string]$AnalyticsToken = '', [string]$SiteCommit = $env:GITHUB_SHA) {
    $version = Get-TagVersion $Tag
    if ($AnalyticsToken -and $AnalyticsToken -cnotmatch '\A[0-9a-fA-F]{32}\z') {
        throw 'Expected the 32-character Cloudflare Web Analytics site token.'
    }
    # Recheck the website revision both before building and after any deployment approval wait.
    if ($SiteCommit -cnotmatch '\A[0-9a-f]{40}\z') { throw 'Expected the website commit SHA.' }
    $main = Get-PublicJson $WebsiteMain
    if ($main.ref -cne 'refs/heads/main' -or $main.object.type -cne 'commit' -or
        $main.object.sha -cnotmatch '\A[0-9a-f]{40}\z') { throw 'Invalid website main reference.' }
    if ($main.object.sha -cne $SiteCommit) { return @{ skip = 'Website main has changed' } }
    $repo = Get-PublicJson $DesktopApi
    if ($repo.full_name -cne 'stash-and-bench/desktop' -or $repo.visibility -cne 'public' -or $repo.private -ne $false) {
        throw 'The desktop source is not public.'
    }
    $stable = @(Get-PublicReleases | Where-Object {
        $_.tag_name -cmatch $StableTag -and $_.draft -eq $false -and $_.prerelease -eq $false -and $_.published_at
    } | Sort-Object { Get-TagVersion $_.tag_name } -Descending)
    $matchesForTag = @($stable | Where-Object tag_name -CEQ $Tag)
    if (!$matchesForTag.Count) { return @{ skip = 'No published stable release for this tag' } }
    if ($matchesForTag.Count -ne 1) { throw 'Ambiguous release tag.' }
    if ($stable[0].tag_name -cne $Tag) { return @{ skip = 'A newer stable release exists' } }
    $live = Get-LiveReceipt
    if ($live -and (Get-TagVersion $live.tag) -gt $version) { return @{ skip = 'Newer version already deployed' } }

    $release = Get-PublicJson "$DesktopApi/releases/tags/$Tag"
    if ($release.id -ne $stable[0].id -or $release.tag_name -cne $Tag -or $release.draft -ne $false -or
        $release.prerelease -ne $false -or !$release.published_at -or
        $release.html_url -cne "$DesktopUrl/releases/tag/$Tag" -or [string]::IsNullOrWhiteSpace($release.body)) {
        throw 'Release identity, publication status or release notes changed.'
    }
    $name = "StashAndBench-$version-win-x64.zip"
    $assets = @($release.assets | Where-Object name -CEQ $name)
    $url = "$DesktopUrl/releases/download/$Tag/$name"
    if ($assets.Count -ne 1 -or $assets[0].state -cne 'uploaded' -or $assets[0].size -le 0 -or
        $assets[0].browser_download_url -cne $url -or $assets[0].digest -cnotmatch '\Asha256:[0-9a-f]{64}\z') {
        throw "Expected one uploaded $name with its canonical URL and GitHub SHA-256 digest."
    }
    $commit = Resolve-ReleaseCommit $Tag
    $sha256 = $assets[0].digest.Substring(7)
    if ($live.tag -ceq $Tag) {
        if ($live.sha256 -cne $sha256 -or $live.commit -cne $commit) { throw 'Published tag or package changed. Investigate before proceeding.' }
        # A receipt from before siteCommit was introduced needs one rebuild.
        if ($live.siteCommit -ceq $SiteCommit -and [string]$live.analyticsToken -ceq $AnalyticsToken) {
            return @{ skip = 'Already deployed' }
        }
    }

    $stable[0] = $release
    $history = @(foreach ($entry in $stable) {
        [ordered]@{ tag = $entry.tag_name; date = $entry.published_at; notes = [string]$entry.body }
    })
    $plan = [ordered]@{
        tag = $Tag; commit = $commit; asset = $name; url = $url; sha256 = $sha256
        size = $assets[0].size; id = $release.id; assetId = $assets[0].id; history = $history
        siteCommit = $SiteCommit; analyticsToken = $AnalyticsToken
    }
    $bytes = [Text.Encoding]::UTF8.GetBytes(($plan | ConvertTo-Json -Depth 6 -Compress))
    $plan.fingerprint = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant()
    return $plan
}

function Get-TaggedDesktop($Plan, [string]$Destination) {
    # Fetch data only. Never build projects, run scripts, or restore packages from the desktop tree.
    $env:GIT_TERMINAL_PROMPT = '0'
    git init --quiet $Destination
    if ($LASTEXITCODE) { throw 'Unable to create the tag checkout.' }
    git -C $Destination fetch --quiet --no-tags --depth=1 "$DesktopUrl.git" "refs/tags/$($Plan.tag)"
    if ($LASTEXITCODE) { throw 'Unable to fetch the exact release tag.' }
    $commit = git -C $Destination rev-parse 'FETCH_HEAD^{commit}'
    if ($LASTEXITCODE -or $commit -cne $Plan.commit) { throw 'Tag moved during fetch.' }
    $paths = @('docs/UserManual', 'LICENSE', 'src/StashAndBench.Desktop/Assets/app-icon.ico', 'src/StashAndBench.Desktop/appsettings.json')
    $entries = git -C $Destination ls-tree -r $commit -- $paths
    if ($LASTEXITCODE -or !$entries -or ($entries -notmatch '^100(644|755) blob ')) {
        throw 'Expected regular files in the tagged inputs.'
    }
    git -C $Destination -c core.autocrlf=false checkout --quiet $commit -- $paths
    if ($LASTEXITCODE) { throw 'Unable to read the manual and assets at the release commit.' }
}

function Receive-ReleaseZip($Plan, [string]$Destination) {
    Invoke-WebRequest -Uri $Plan.url -OutFile $Destination -TimeoutSec 180
}

function Test-ReleaseZip($Plan, [string]$Path, [string]$Desktop) {
    $actual = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
    if ((Get-Item -LiteralPath $Path).Length -ne $Plan.size -or $actual -cne $Plan.sha256) {
        throw 'Release size or SHA-256 mismatch.'
    }
    $limits = @{ 'StashAndBench.exe' = 512MB; 'appsettings.json' = 1MB; 'LICENSE' = 1MB; 'THIRD-PARTY-NOTICES.txt' = 16MB }
    $archive = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        if ($archive.Entries.Count -ne $limits.Count -or
            (Compare-Object @($limits.Keys) @($archive.Entries.FullName) -CaseSensitive)) {
            throw 'Expected only the four reviewed ZIP members at archive root.'
        }
        foreach ($entry in $archive.Entries) {
            if ($entry.Length -le 0 -or $entry.Length -gt $limits[$entry.FullName]) { throw 'Invalid ZIP member size.' }
            # Write only fixed, validated names in private scratch space. Do not launch the executable.
            $file = Join-Path (Split-Path $Path) $entry.FullName
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $file, $false)
        }
    } finally { $archive.Dispose() }

    $dir = Split-Path $Path
    $exe = Join-Path $dir 'StashAndBench.exe'
    $pe = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
    $version = $Plan.tag.Substring(1)
    if ($pe.ProductName -cne 'Stash & Bench' -or $pe.FileDescription -cne 'Stash & Bench' -or
        $pe.FileVersion -cne "$version.0" -or $pe.ProductVersion -cne "$version+$($Plan.commit)") {
        throw 'Executable identity, version or source revision mismatch.'
    }
    $reader = [IO.BinaryReader]::new([IO.File]::OpenRead($exe))
    try {
        if ($reader.ReadUInt16() -ne 0x5a4d) { throw 'Missing DOS header.' }
        $reader.BaseStream.Position = 60
        $reader.BaseStream.Position = $reader.ReadUInt32()
        if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne 0x8664) { throw 'Expected a Windows x64 PE.' }
    } finally { $reader.Dispose() }
    foreach ($name in @('LICENSE','appsettings.json')) {
        $inputPath = if ($name -eq 'LICENSE') { 'LICENSE' } else { 'src/StashAndBench.Desktop/appsettings.json' }
        $source = [IO.File]::ReadAllText((Join-Path $Desktop $inputPath)).Replace("`r`n", "`n")
        $shipped = [IO.File]::ReadAllText((Join-Path $dir $name)).Replace("`r`n", "`n")
        if ($source -cne $shipped) { throw "Tagged $name differs from the package." }
    }
    $null = Get-Content -LiteralPath "$dir/appsettings.json" -Raw | ConvertFrom-Json
    if ([string]::IsNullOrWhiteSpace([IO.File]::ReadAllText("$dir/THIRD-PARTY-NOTICES.txt"))) { throw 'Empty notices.' }
}

function New-ReleaseSite($Plan, [string]$Work, [string]$Output) {
    if ((Test-Path -LiteralPath $Work) -or (Test-Path -LiteralPath $Output)) { throw 'Use fresh staging directories.' }
    $null = New-Item -ItemType Directory -Path $Work
    $desktop = Join-Path $Work 'desktop'
    $zip = Join-Path $Work $Plan.asset
    $json = Join-Path $Work 'plan.json'
    Get-TaggedDesktop $Plan $desktop
    Receive-ReleaseZip $Plan $zip
    Test-ReleaseZip $Plan $zip $desktop
    [IO.File]::WriteAllText($json, ($Plan | ConvertTo-Json -Depth 6))
    dotnet run --no-build --project "$PSScriptRoot/Manual" -c Release -- $desktop "--release=$json" "--output=$Output" | Out-Host
    if ($LASTEXITCODE) { throw 'Static site validation or generation failed.' }
    Test-ReleaseOutput $Plan $Output
}

function Test-ReleaseOutput($Plan, [string]$Output) {
    $receipt = Get-Content -LiteralPath "$Output/release.json" -Raw | ConvertFrom-Json
    if ($receipt.tag -cne $Plan.tag -or $receipt.commit -cne $Plan.commit -or $receipt.sha256 -cne $Plan.sha256 -or
        $receipt.siteCommit -cne $Plan.siteCommit -or [string]$receipt.analyticsToken -cne [string]$Plan.analyticsToken) {
        throw 'Generated receipt differs from the reviewed inputs.'
    }
    $paths = @(Get-ChildItem -LiteralPath $Output -File -Force -Recurse | ForEach-Object {
        [IO.Path]::GetRelativePath($Output, $_.FullName).Replace('\', '/')
    })
    # Only the three named metadata files may fall outside the static asset types.
    $metadata = @($paths -cnotmatch '\.(html|ico|png|css|js)$')
    # The original manual has 35 screenshots. The unified Workshop manual has 40.
    $screenshots = @($paths -cmatch '^manual/images/[a-z0-9-]+\.png$')
    $expectedScreenshots = if ($paths -ccontains 'manual/images/inventory.png') { 40 } else { 35 }
    if ($screenshots.Count -ne $expectedScreenshots -or $paths.Count -ne (32 + $expectedScreenshots) -or
        @($paths -cmatch '\.html$').Count -ne 21 -or
        $metadata.Count -ne 3 -or (Compare-Object @('release.json','robots.txt','sitemap.xml') $metadata -CaseSensitive)) {
        throw 'Unexpected public output.'
    }
}

function Confirm-ReleasePlan([string]$Tag, [string]$Fingerprint, [string]$AnalyticsToken = '',
    [string]$SiteCommit = $env:GITHUB_SHA) {
    $current = Get-ReleasePlan $Tag $AnalyticsToken $SiteCommit
    if ($current.skip) {
        Write-Host $current.skip
        return $false
    }
    if ($current.fingerprint -cne $Fingerprint) { throw 'Release changed while waiting. Retry with a fresh build.' }
    return $true
}
