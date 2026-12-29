# Standalone rendering checks with synthetic release data. No GitHub access or ZIP required.
param(
    [Parameter(Mandatory)][string]$Destination,
    [string]$Desktop = "$PSScriptRoot/../../stash-and-bench"
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../tools/Release.ps1"
if (Test-Path -LiteralPath $Destination) { throw 'Choose a new private test folder.' }
$Destination = (New-Item -ItemType Directory -Path $Destination).FullName
$renderer = "$PSScriptRoot/../tools/Manual"
$origin = 'https://stash-and-bench.github.io/'
$verification = '<meta name="google-site-verification" content="yOm-yr-bfEuLteZ7ZgHKrgI_yrz2kJ9MXXVlOPAKlUg" />'
$plan = @{
    tag = 'v2.3.4'; commit = ('a' * 40); siteCommit = ('b' * 40); sha256 = ('c' * 64)
    analyticsToken = '0123456789abcdef0123456789abcdef'
    url = "$DesktopUrl/releases/download/v2.3.4/StashAndBench-2.3.4-win-x64.zip"
    history = @(@{ tag='v2.3.4'; date='2026-01-01T00:00:00Z'; notes='Sample release.' })
}
$fixture = "$Destination/plan.json"
[IO.File]::WriteAllText($fixture, ($plan | ConvertTo-Json -Depth 4))

function Assert-Site($Condition, [string]$Message) { if (!$Condition) { throw $Message } }

function Test-RenderedPages([string]$Folder, [switch]$Preview) {
    $pages = @(Get-ChildItem -LiteralPath $Folder -Recurse -Filter '*.html' -File)
    Assert-Site ($pages.Count -eq 21) 'Expected 21 pages.'
    $expected = (Get-ChildItem -LiteralPath "$Desktop/docs/UserManual/images" -File -Filter '*.png').Name
    $actual = (Get-ChildItem -LiteralPath "$Folder/manual/images" -File -Filter '*.png').Name
    Assert-Site (!(Compare-Object $expected $actual -CaseSensitive)) 'Published screenshots differ from the manual.'
    $titles = [Collections.Generic.HashSet[string]]::new()
    $descriptions = [Collections.Generic.HashSet[string]]::new()
    $directory = [IO.File]::ReadAllText("$Folder/guides/index.html")
    Assert-Site ([regex]::Matches($directory, 'class="guide-link"').Count -eq 5) 'Expected five guide links.'
    $urls = foreach ($page in $pages) {
        $path = [IO.Path]::GetRelativePath($Folder, $page.FullName).Replace('\', '/')
        $html = [IO.File]::ReadAllText($page.FullName)
        $footer = [regex]::Match($html, '(?s)<footer>(.*?)</footer>').Groups[1].Value
        Assert-Site ($footer.Contains('href="' + $DesktopUrl + '/issues/new?template=bug_report.yml">Report a bug</a>')) "Missing bug report form in $path"
        Assert-Site ($footer.Contains('href="' + $DesktopUrl + '/issues/new?template=feature_request.yml">Request a feature</a>')) "Missing feature request form in $path"
        $head = [regex]::Match($html,'(?s)<head>(.*?)</head>').Groups[1].Value
        $title = [regex]::Matches($head, '<title>([^<]+)</title>')
        $description = [regex]::Matches($head, '<meta name="description" content="([^"]+)">')
        Assert-Site ($title.Count -eq 1 -and $titles.Add($title[0].Groups[1].Value)) "Missing or duplicate title in $path"
        Assert-Site ($description.Count -eq 1 -and $descriptions.Add($description[0].Groups[1].Value)) "Missing or duplicate description in $path"
        if ($path -clike 'guides/*' -and $path -cne 'guides/index.html') {
            $article = [regex]::Match($html, '(?s)<article>(.*?)</article>').Groups[1].Value
            Assert-Site ($directory.Contains('href="' + $page.Name + '"') -and $article.Contains('class="shot"') -and
                $article.Contains('href="../manual/') -and $html.Contains('class="primary" href="../download/index.html"')) "Incomplete guide $path"
        }
        if (!$Preview -and $path -ceq 'index.html') {
            Assert-Site ($head.Contains($verification) -and [regex]::Matches($html,'google-site-verification').Count -eq 1) 'Wrong verification tag.'
            $data = [regex]::Match($head,'(?s)<script type="application/ld\+json">(.*?)</script>').Groups[1].Value | ConvertFrom-Json
            Assert-Site ($data.'@type' -ceq 'SoftwareApplication' -and $data.name -ceq 'Stash & Bench' -and
                $data.downloadUrl -ceq $plan.url -and $data.softwareVersion -ceq '2.3.4' -and
                $data.offers.'@type' -ceq 'Offer' -and $data.offers.price -eq 0 -and
                !$data.review -and !$data.aggregateRating) 'Invalid application metadata.'
        } else {
            Assert-Site ($html -cnotmatch 'google-site-verification|application/ld\+json') "Unexpected production homepage data in $path"
        }
        if ($Preview) {
            Assert-Site ($head.Contains('content="noindex"') -and
                $html -cnotmatch 'rel="canonical"|cloudflareinsights\.com|/releases/download/') "Live content in preview $path"
            continue
        }
        $url = $origin + ($path -creplace '(^|/)index\.html$', '$1')
        Assert-Site ($head.Contains('<link rel="canonical" href="' + $url + '">') -and
            [regex]::Matches($head,'rel="canonical"').Count -eq 1 -and !$head.Contains('noindex')) "Wrong canonical URL in $path"
        $url
    }
    if ($Preview) {
        foreach ($path in 'sitemap.xml','robots.txt','release.json') {
            Assert-Site (!(Test-Path -LiteralPath "$Folder/$path")) "Unexpected preview file $path"
        }
        return
    }
    [xml]$map = Get-Content -LiteralPath "$Folder/sitemap.xml" -Raw
    Assert-Site ($map.DocumentElement.NamespaceURI -ceq 'http://www.sitemaps.org/schemas/sitemap/0.9' -and
        !(Compare-Object $urls $map.urlset.url.loc -CaseSensitive)) 'Sitemap and canonical pages differ.'
    $robots = Get-Content -LiteralPath "$Folder/robots.txt"
    Assert-Site ($robots -ccontains "Sitemap: $($origin)sitemap.xml" -and $robots -ccontains 'Allow: /') 'Wrong robots.txt.'
}

$preview = "$Destination/preview"
$release = "$Destination/release"
dotnet run --no-build -c Release --project $renderer -- $Desktop "--output=$preview"
if ($LASTEXITCODE) { throw 'Preview failed.' }
Test-RenderedPages $preview -Preview
dotnet run --no-build -c Release --project $renderer -- $Desktop "--output=$release" "--release=$fixture"
if ($LASTEXITCODE) { throw 'Release rendering failed.' }
Test-ReleaseOutput $plan $release
Test-RenderedPages $release

# Keep the file count constant while testing an unexpected text file.
$invalid = "$Destination/unexpected"
Copy-Item -LiteralPath $release -Destination $invalid -Recurse
Rename-Item -LiteralPath "$invalid/robots.txt" -NewName 'private.txt'
try {
    Test-ReleaseOutput $plan $invalid
    throw 'Accepted an unexpected file.'
} catch {
    if ($_.Exception.Message -cne 'Unexpected public output.') { throw }
}
Write-Host 'PASS Preview, release, guide links, search metadata, sitemap and public file checks.'
