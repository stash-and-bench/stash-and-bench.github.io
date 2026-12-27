using System.Net;
using System.Xml.Linq;
using Markdig;

static class ProductPages
{
    public static void Add(Dictionary<string, string> documents, string root, string desktop,
        string templates, string viewer, string analytics, IReadOnlyList<Page> manual, SiteRelease? release)
    {
        string Template(string name) => File.ReadAllText(Path.Combine(templates, name));
        var layout = Template("site.html").Replace("{{icons}}", Template("icons.svg"))
            .Replace("{{analytics}}", analytics);
        var pipeline = new MarkdownPipelineBuilder().DisableHtml().Build();

        string version = release?.Tag[1..] ?? SiteRelease.DraftVersion;
        var terms = File.ReadAllText(Path.Combine(desktop, "LICENSE"));
        if (!terms.StartsWith("# PolyForm Strict License 1.0.0", StringComparison.Ordinal))
            throw new InvalidDataException("Review the changed desktop license before generating the site.");

        void AddPage(string name, string title, string description, string body, string? article = null)
        {
            var path = article != null ? "guides/" + article + ".html"
                : name == "home" ? "index.html" : name + "/index.html";
            var html = layout.Replace("{{body}}", body)
                .Replace("{{statusVersion}}", release == null ? $"v{version} preview" : $"v{version}")
                .Replace("{{root}}", name == "home" ? "" : "../")
                .Replace("{{head}}", SearchMetadata.Head(path, title, description, release))
                .Replace("{{page}}", name)
                .Replace("{{version}}", version)
                .Replace("{{repo}}", "https://github.com/stash-and-bench/desktop")
                .Replace("{{viewer}}", name is "home" or "guide" ? viewer : "");
            documents.Add(path, html);
        }

        // Keep gallery metadata and alternative text tied to the reviewed manual captures.
        var pictures = manual.SelectMany(p => p.Article.Descendants("img"))
            .ToDictionary(img => Path.GetFileNameWithoutExtension(img.Attribute("src")!.Value));
        string Screen(string key, string label, bool first, bool eager)
        {
            var img = new XElement(pictures[key]);
            var src = "manual/" + img.Attribute("src")!.Value;
            img.SetAttributeValue("src", src);
            if (eager && first)
            {
                img.SetAttributeValue("loading", "eager");
                img.SetAttributeValue("fetchpriority", "high");
            }
            return $"""<a href="{src}" class="shot" aria-label="Enlarge {label} screenshot"{(first ? "" : " hidden")}>{img}<svg aria-hidden="true"><use href="#expand"></use></svg></a>""";
        }
        var gallery = new (string Key, string Label, string Detail)[]
        {
            ("summary", "Summary", "See your builds by status, scale and kit type. Select a count to open the matching kits."),
            ("kit-details", "Kit details", "Keep the kit number, purchase price and build notes beside the collection list."),
            ("consumables", "Consumables", "Check a paint’s stock level, expiry date and storage location before opening the next kit."),
            ("maintenance-due", "Maintenance due", "Find overdue tools and see what needs attention today or in the next 30 days."),
            ("import-validation", "Scalemates import", "Check a My stash CSV for missing links and invalid rows before adding kits."),
            ("backup", "Backup", "Check which catalog is open and choose where to save a restorable copy.")
        };
        var home = Template("home.html")
            .Replace("{{hero}}", Screen("kits-overview", "Kits", true, true) + Screen("tools", "Tools", false, true))
            .Replace("{{screens}}", string.Join("\n", gallery.Select((g, i) => Screen(g.Key, g.Label, i == 0, false))))
            .Replace("{{choices}}", string.Join("\n", gallery.Select((g, i) =>
                $"""<button type="button" aria-pressed="{(i == 0 ? "true" : "false")}" data-detail="{WebUtility.HtmlEncode(g.Detail)}"><span>{i+1:00}</span>{g.Label}</button>""")))
            .Replace("{{first}}", gallery[0].Detail);
        AddPage("home", "Stash & Bench – Free Scale Model Kit Inventory Software",
            "Organize scale model kits, paints and tools on Windows. Import your Scalemates stash and work offline without an account. Free for noncommercial use.", home);

        var directory = new List<string>();
        foreach (var guide in Guide.ReadAll(root, pipeline, pictures))
        {
            var title = WebUtility.HtmlEncode(guide.Title);
            var summary = WebUtility.HtmlEncode(guide.Summary);
            directory.Add(Template("guide-link.html")
                .Replace("{{url}}", guide.Slug + ".html").Replace("{{thumbnail}}", guide.Thumbnail)
                .Replace("{{heading}}", title).Replace("{{summary}}", summary));
            AddPage("guide", guide.Title + " · Stash & Bench", guide.Summary,
                Template("guide.html").Replace("{{heading}}", title)
                    .Replace("{{summary}}", summary).Replace("{{article}}", guide.Body), guide.Slug);
        }
        AddPage("guides", "Scale Modeling Guides for Kits, Paints and Tools · Stash & Bench",
            "Follow illustrated Windows guides for organizing kits, importing Scalemates CSV files, tracking paint stock and recording airbrush maintenance.",
            Template("guides.html").Replace("{{guides}}", string.Join("\n", directory)));

        var download = Template("download.html")
            .Replace("{{availability}}", release == null
                ? Template("pending.html")
                : Template("asset.html").Replace("{{assetUrl}}", release.Url)
                    .Replace("{{sha256}}", release.Sha256))
            .Replace("{{getZip}}", release == null
                ? "Once the release is available, download the Windows x64 ZIP."
                : "Download the Windows x64 ZIP above.");
        AddPage("download", "Download Stash & Bench for Windows x64",
            "Check Windows x64 requirements, license terms and instructions for extracting and running Stash & Bench.", download);
        string Entry(ReleaseEntry item)
        {
            var status = item.Date == null ? "Draft · First release" :
                $"""<time datetime="{item.Date:yyyy-MM-dd}">{item.Date.Value.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture)}</time>""";
            var action = item.Date == null
                ? """<a class="next" href="../download/index.html">Windows setup <svg aria-hidden="true"><use href="#arrow"></use></svg></a>"""
                : $"""<a class="next" href="https://github.com/stash-and-bench/desktop/releases/tag/{item.Tag}">Release on GitHub <svg aria-hidden="true"><use href="#external"></use></svg></a>""";
            var notes = Markdown.ToHtml(item.Notes, pipeline);
            var parsed = XElement.Parse("<article>" + notes + "</article>");
            if (parsed.Descendants("img").Any() || parsed.Descendants("a").Any(a =>
                !Uri.TryCreate((string?)a.Attribute("href"), UriKind.Absolute, out var url) || url.Scheme != "https"))
                throw new InvalidDataException("Use text and absolute HTTPS links in release notes.");
            return Template("entry.html").Replace("{{entryVersion}}", item.Tag[1..])
                .Replace("{{status}}", status).Replace("{{action}}", action).Replace("{{notes}}", notes);
        }
        var entries = release?.History ??
            [new ReleaseEntry($"v{version}", null, File.ReadAllText(Path.Combine(root, "releases", $"v{version}.md")))];
        AddPage("whats-new", "Windows App Release Notes · Stash & Bench",
            "Read the release notes for Stash & Bench, the collection and workshop organizer for scale modelers.",
            Template("whats-new.html").Replace("{{entries}}", string.Join("\n", entries.Select(Entry))));
        AddPage("license", "PolyForm Strict License · Stash & Bench",
            "Read the PolyForm Strict License 1.0.0 for Stash & Bench, the source-available scale model organizer for noncommercial use.",
            $"""<article class="wrap prose terms">{Markdown.ToHtml(terms, pipeline)}</article>""");
    }
}
