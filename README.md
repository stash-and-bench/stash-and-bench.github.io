# Stash & Bench website

The static product site targets `https://stash-and-bench.github.io/`. The homepage, Download, What’s new and License share a build with five illustrated articles at `/guides/` and the searchable user manual at `/manual/`. The sibling desktop checkout supplies the manual text, screenshots, icon and application license. The generator uses .NET 11 and Markdig 1.6.0. Search runs in the browser and fonts are local.

## Build and preview

From this checkout, with the .NET 11 SDK installed and the desktop checkout beside it under `stash-and-bench`, use these commands.

```powershell
dotnet run --project tools/Manual -- --check
dotnet run --project tools/Manual
dotnet run --project tools/Manual -- --serve
```

The first command validates the site in memory, including local links, images, fragments and search results. The second writes the static site to `_site`. The third builds and serves the generated files on [127.0.0.1:4173](http://127.0.0.1:4173/). Stop it with Ctrl+C. Rebuild after changing content or templates. For offline use, open `_site/index.html` directly.

To choose another desktop source, pass its root after `--` as shown below.

```powershell
dotnet run --project tools/Manual -- 'D:\work\stash-and-bench' --serve
```

Generated output is ignored by Git. Keep previews private until publication is approved. The generator owns `_site` and refuses unexpected files there. Review any extras before moving them aside.

## Search and Google verification

The generator gives each page a distinct title and description. Release builds use the same public HTTPS address in each canonical link and in `sitemap.xml`. Directory addresses end in `/`. Chapters and individual guides keep their `.html` filenames. Ordinary links use relative files so the site works offline. The root `robots.txt` points to the sitemap.

Only the release homepage includes the owner's Google verification tag and the app's `SoftwareApplication` JSON-LD. [SearchMetadata.cs](tools/Manual/SearchMetadata.cs) sets the tag in the initial HTML and takes the version and download URL from the verified release. The app is free for noncommercial use. Do not publish invented reviews or ratings. [Google's software app results](https://developers.google.com/search/docs/appearance/structured-data/software-app) require a real rating or review for eligibility.

Preview builds mark pages `noindex` and omit canonical links, verification, structured data, analytics, the ZIP link, public receipt, sitemap and robots file.

### Publish a website change for an existing release

1. After review, put the website changes on `main`. In this repository open **Actions → Update GitHub Pages → Run workflow**. Choose `main` and enter the latest published stable desktop tag, such as `v1.0.0`. No new Windows package is needed.
2. Check that [release.json](https://stash-and-bench.github.io/release.json) shows the website commit under `siteCommit` and the intended desktop tag and commit. If `main` moved during the run, start a new dispatch from the current revision.
3. Check the [homepage](https://stash-and-bench.github.io/) source for exactly one `google-site-verification` meta tag in `<head>`. Open the [Guides directory](https://stash-and-bench.github.io/guides/), [sitemap](https://stash-and-bench.github.io/sitemap.xml) and [robots file](https://stash-and-bench.github.io/robots.txt).

### Verify ownership and submit the sitemap

1. In [Google Search Console](https://search.google.com/search-console/), use the URL-prefix property `https://stash-and-bench.github.io/` and the account that provided the HTML tag.
2. Select **HTML tag** and confirm that the content value matches the published tag. Select **Verify**. Keep the tag in later builds so Google can [recheck ownership](https://support.google.com/webmasters/answer/9008080?hl=en).
3. Open **Sitemaps**, enter `sitemap.xml` after the site prefix and choose **Submit**. Check the processing status. Use [URL Inspection](https://developers.google.com/search/docs/crawling-indexing/ask-google-to-recrawl) to check the homepage and a guide. Google decides when to crawl and index each page.

## Website analytics

The published product pages, guides and manual use [Cloudflare Web Analytics](https://developers.cloudflare.com/web-analytics/about/) to count visits and page views. The footer links to Cloudflare’s data collection details. Preview builds omit the integration. Even a downloaded release page loads the script only on the exact production origin `https://stash-and-bench.github.io`. The desktop app is independent of website analytics.

1. In [Web Analytics](https://dash.cloudflare.com/?to=/:account/web-analytics), select `stash-and-bench.github.io` or add that hostname using [manual setup](https://developers.cloudflare.com/web-analytics/get-started/). GitHub Pages continues to serve the site.
2. Under **Manage site**, find the public `token` inside `data-cf-beacon`. The release workflow stores this identifier in `CLOUDFLARE_WEB_ANALYTICS_TOKEN` in `.github/workflows/pages.yml`. It appears in the public HTML and release receipt. Never put an API key here. Set the value to `''` to disable analytics.
3. After changing the token on `main`, run **Update GitHub Pages** with the latest published stable desktop tag. The workflow rebuilds that version once for the changed setting. Check the public homepage and a manual chapter, then allow a few minutes for visits to appear in the dashboard. Content blockers can prevent a visit from being counted.

## Edit the product pages

- The shared product navigation and footer live in `tools/Manual/templates/site.html`. Edit `home.html`, `download.html`, `whats-new.html`, `icons.svg`, `site.css` and `site.js` in that folder. All paths are relative so the offline copy works.
- `tools/Manual/templates/feedback.html` supplies both GitHub issue links in the product, guide and manual footers. Keep the template filenames in sync with `.github/ISSUE_TEMPLATE/` in the desktop repository.
- `ProductPages.cs` reads gallery image descriptions and dimensions from the generated manual. Select only reviewed images. The product gallery and manual share the `viewer` templates, styles and script.
- A local build uses [the draft notes](releases/v1.0.0.md) and marks Download as pending. Use this text as the first release body. Live builds read the stable release history from GitHub. The license comes from the tagged desktop `LICENSE`.
- Review the desktop repository, issue links and release notes as an outside visitor at launch. Check the ZIP and SHA-256 independently before relying on the published link.

## Edit the illustrated guides

- Edit the [guide Markdown files](guides). Their order and filenames come from [Guide.cs](tools/Manual/Guide.cs). Each article starts with a single H1 and a short plain paragraph used for its introduction, directory summary and search description.
- Use a standalone screenshot reference such as `![Check the counts before importing.](import-validation)`. The key is a reviewed manual image name without the extension. Its original alt text and dimensions stay intact. The bracketed text becomes the figure caption. The first screenshot supplies the directory thumbnail.
- Link to related manual sections with relative paths such as `../manual/import-and-export.html#required-csv-columns`. Keep the guide useful on its own. The shared templates add the Windows download and directory links.
- The directory uses `guides.html` and `guide-link.html`. Articles use `guide.html`. They share the product navigation, styles and screenshot viewer. Keep the article list, release file counts and test expectations in sync when adding pages.

## Edit the user manual

1. Edit `docs/UserManual/README.md` or a linked chapter in the desktop repository. The third opening paragraph supplies the overview introduction. The ordered list under **Contents** determines chapter order. The first heading supplies the chapter heading and navigation title. The website sets the search title and description by filename in `SearchMetadata.cs`.
2. Keep relative Markdown links, stable headings and descriptive alt text. Place each screenshot in its own paragraph. The generator converts local links to HTML, preserves heading fragments, wraps tables for small screens, and includes only referenced PNGs. `ManualCoverage.md` stays in the desktop project.
3. For screenshot updates, follow `docs/UserManual/ManualCoverage.md`. Render the isolated fixture into private staging and inspect the images before replacing approved files. The generator blocks the three known pre-review image hashes. That check cannot detect new personal data.
4. Change layout, drawing, controls and styles in `tools/Manual/templates`. Keep the short navigation labels in `Program.cs` aligned with source filenames. Run the checks and inspect the preview again.

## Verify a change

Run the standalone site checks from PowerShell 7 using a fresh private output directory. They render a preview and a sample release without contacting GitHub or requiring the desktop ZIP. They check metadata, canonical URLs, links, the sitemap, the exact verification tag and the public file list. Keep the synthetic release private.

```powershell
dotnet build tools/Manual -c Release
./tests/Site.Tests.ps1 -Destination (Join-Path $env:TEMP ([guid]::NewGuid().ToString()))
```

- Confirm the build reports 21 pages and all 40 screenshots for the Workshop manual (35 for v1.0.0). Check for missing targets, duplicate IDs and broken fragments. Check external attribution links separately.
- Switch between Kits and Tools, then navigate all six screenshots with the arrow keys or buttons. Check the mobile menu and FAQ. Follow the links between the homepage, Download, License, What’s new, Guides and the manual. At wide and narrow widths, open each guide, enlarge a screenshot and follow the manual and Download links. Check that a private build offers no downloadable ZIP.
- Press `/` or `Ctrl+K` (`⌘K` on macOS). Search for “restore a backup” and press Enter. Chapter 8 should open directly at [Restore a backup](http://127.0.0.1:4173/manual/backup-and-restore.html#restore-a-backup), with the replacement warning visible. Also search for a phrase from the body, try the arrow keys and check an empty result.
- Tab to a screenshot and press Enter or Space. Use `+`, `-`, `0`, `F` and the arrows to zoom, show actual size, fit and pan. Escape should return focus and the previous reading position.
- At phone width, use the chapter menu, follow a section link, read a wide table and zoom an image. Check the previous and next links on the first and last pages.

The manual uses the real desktop icon. Release preparation should verify the selected revision, the app license and third-party notices before any public upload.

## Stable release updates

The website receives only a tag from `stash-and-bench/desktop`. A release published through GitHub’s interface starts the desktop notification workflow. A job publishing with `GITHUB_TOKEN` calls that workflow explicitly. See `docs/windows-publishing.md` in the desktop repository for both paths. Avoid sending a second notification for the same release.

### One-time setup after owner approval

1. Check the exact desktop tag includes the reviewed manual, all referenced screenshots, real icon, settings and license. The ZIP must be built at that commit. Use an immutable stable release with a `vX.Y.Z` tag and a body containing the reviewed Markdown notes. Keep images in the manual and use absolute HTTPS links in the notes.
2. Install both reviewed workflows on the respective `main` branches before releasing. Make the repositories public only with explicit approval. In the website repository select **Settings → Pages → GitHub Actions**. Allow the pinned GitHub actions. Restrict deployment to `main` in the `github-pages` environment. Configure required reviewers if desired.
3. In the desktop repository only, set the Actions secret `SITE_ACTIONS_TOKEN` to an expiring fine-grained token restricted to the website repository with **Actions: Read and write** plus the automatic metadata permission. Check organization approval. Never pass the secret as a workflow input. The website requires no desktop credentials. The build job reads site contents. Only the deployment job has Pages and OIDC write permissions.
4. Verify the release is public, the ZIP and its checksum are uploaded, and the exact asset is named like `StashAndBench-1.0.0-win-x64.zip`. Compare the uploaded digest with the independently recorded candidate checksum. Verify the tag, package and notes together before announcing the release.

### What the workflow checks

- [Workflow dispatch](https://docs.github.com/en/rest/actions/workflows#create-a-workflow-dispatch-event) starts `.github/workflows/pages.yml`. Its [concurrency queue](https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax#concurrency) serializes complete runs, including environment waits. `queue: max` keeps newer work from being displaced by a delayed event. Older actionlint releases may flag this property.
- `tools/Release.ps1` uses anonymous GitHub reads. It selects the highest published stable numeric version across every release page and verifies the exact release, tag commit, canonical ZIP URL, size and GitHub SHA-256 digest. The workflow checks that the website revision still matches `main` at build and deploy time. A matching `release.json` skips duplicates when the website revision and analytics setting are unchanged. An older receipt without `siteCommit` triggers one rebuild. A newer receipt blocks rollback. Changed bytes or a moved tag for the deployed version require investigation.
- The Windows build extracts only the four expected root files in temporary storage. It checks the executable's x64 PE header, name, file version and informational version including its commit, plus the notice file, settings and tagged license. The executable never runs. Only regular files from the exact desktop tag are checked out as inputs. No desktop build scripts run.
- The .NET generator renders the website guides, tagged manual and screenshots, stable Markdown release history, metadata, release links, download and digest. It checks the full site before writing to an unused directory. The upload contains only generated web files and the public receipt with the tag, desktop and website commits, SHA-256 digest and analytics token. The workspace, ZIP, raw inputs and private review files are excluded.
- The deployment job repeats the release and receipt checks after any approval wait. A different commit, asset or release history stops the deployment. After [Pages deployment](https://docs.github.com/en/pages/getting-started-with-github-pages/using-custom-workflows-with-github-pages), it waits for the public receipt before releasing the queue.

### Rehearse offline

Use PowerShell 7 on Windows, .NET 11, the reviewed desktop tree and a private folder outside the repositories. Set `$desktop`, `$zip`, `$output` and `$commit` to the desktop path, verified ZIP path, unused output path and 40-character source commit recorded for the package. Place the checksum beside the archive with a `.sha256` suffix.

```powershell
dotnet build tools/Manual -c Release
./tests/Release.Tests.ps1 -Desktop $desktop -Zip $zip -Destination $output -Commit $commit
```

The fixture suite simulates public API responses and tag contents. It exercises package verification, rendering and the final deployment decision. The bad-link case deliberately causes a generator error. Each failure and skip must preserve the simulated working site byte for byte. The suite simulates five successful deployments covering a stable retry, a legacy receipt, a website change and enabling and disabling analytics. It checks that stale revisions and identical retries skip deployment. These test pages contain synthetic release dates and example history. Keep them private.

### Retry and recovery

- Check both Actions runs. A dispatch response confirms only that GitHub accepted the request. Resolve access errors, approval delays, API rate limits or a missing asset first. A failed validation or rejected gate leaves the current Pages site in place.
- In **Actions → Update GitHub Pages → Run workflow**, select `main` and supply the existing published tag. A fresh dispatch rebuilds the artifact even if the prior one expired. Do not create another release solely to retry a failed deployment.
- If Pages accepted a deployment but verification timed out, inspect [the receipt](https://stash-and-bench.github.io/release.json), environment status and Download before retrying. A current receipt makes retries a no-op. For an incorrect shipped binary or tagged manual, prepare a corrected higher stable version. Never move a public tag or overwrite a released ZIP to bypass the checks.
- After deployment, compare the signed-out download checksum to the reviewed ZIP and check the release history, manual version, search, screenshots and source and feedback links.
