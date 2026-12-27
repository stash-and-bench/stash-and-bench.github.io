using System.Net;
using System.Text.Json;
using System.Xml.Linq;

static class SearchMetadata
{
    public const string Origin = "https://stash-and-bench.github.io/";

    // Keep the published chapter titles, search entries and fragments independent of search snippets.
    public static string ManualHead(Page page, SiteRelease? release)
    {
        var (title, description) = page.Source switch
        {
            "README.md" => ("Scale Model Organizer User Manual",
                "Browse illustrated instructions for managing a model kit collection, workshop tools, paint stock and local backups in Stash & Bench for Windows."),
            "GettingStarted.md" => ("Getting Started with Your Model Kit Catalog",
                "Open Stash & Bench on Windows, find your way around the collection and workshop, and learn where your catalog is stored."),
            "ManagingKits.md" => ("Add, Find and Edit Scale Model Kits",
                "Catalog kits by maker, kit number and scale. Filter by build status, record costs, write formatted notes and recover a kit from the trash."),
            "SummaryAndLookups.md" => ("Collection Totals, Scales and Storage Locations",
                "Read kit counts and costs by currency, open filtered lists from Summary and manage manufacturers, scales and workshop locations."),
            "ToolsAndMaintenance.md" => ("Workshop Tools and Maintenance Schedules",
                "Record tools, warranty details and service history. See how Stash & Bench selects the active maintenance date and lists upcoming work."),
            "Consumables.md" => ("Paint and Supply Stock Levels and Expiration Dates",
                "Set quantities or approximate levels for model paints and other supplies, adjust stock and find items that are low, empty or nearing expiry."),
            "PhotosAndRelationships.md" => ("Consumable Photos and Tool Compatibility",
                "Add a photo to a workshop supply and link it to the tools that use it. Review required consumables, compatible parts and stock levels."),
            "ImportAndExport.md" => ("Scalemates CSV Import and Excel Export Reference",
                "Check required Scalemates My stash CSV columns, field mappings, duplicate handling and error reports. Compare CSV and Excel export contents."),
            "BackupAndRestore.md" => ("Back Up and Restore Your Model Kit Catalog",
                "Create a local database backup, restore kits and workshop photos, or move an older ModelKitManager catalog to Stash & Bench."),
            "Settings.md" => ("Desktop Themes, Local Currency and Exchange Rates",
                "Choose a theme and local currency, check cached exchange rates and see how settings affect saved model kit and workshop costs."),
            "Troubleshooting.md" => ("Troubleshooting and Catalog Recovery",
                "Diagnose startup problems, find local logs and check how to protect your Stash & Bench catalog when an operation fails."),
            _ => throw new InvalidDataException($"Missing search metadata for {page.Source}.")
        };
        return Head("manual/" + page.Url, title + " · Stash & Bench", description, release);
    }

    static string Canonical(string path) =>
        Origin + (path.EndsWith("/index.html", StringComparison.Ordinal) || path == "index.html"
            ? path[..^"index.html".Length] : path);

    public static string Head(string path, string title, string description, SiteRelease? release)
    {
        var head = $"""
            <title>{WebUtility.HtmlEncode(title)}</title>
              <meta name="description" content="{WebUtility.HtmlEncode(description)}">
            """;
        if (release == null) return head + "\n  <meta name=\"robots\" content=\"noindex\">";
        head += $"\n  <link rel=\"canonical\" href=\"{Canonical(path)}\">";
        if (path != "index.html") return head;

        var app = new Dictionary<string, object>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "SoftwareApplication",
            ["name"] = "Stash & Bench",
            ["description"] = description,
            ["url"] = Origin,
            ["operatingSystem"] = "Windows x64",
            ["applicationCategory"] = "UtilitiesApplication",
            ["softwareVersion"] = release.Tag[1..],
            ["license"] = Origin + "license/",
            ["downloadUrl"] = release.Url,
            ["screenshot"] = Origin + "manual/images/kits-overview.png",
            ["offers"] = new Dictionary<string, object>
            {
                ["@type"] = "Offer", ["price"] = 0, ["description"] = "Free for noncommercial use"
            }
        };
        return head + "\n" + $"""
              <meta name="google-site-verification" content="yOm-yr-bfEuLteZ7ZgHKrgI_yrz2kJ9MXXVlOPAKlUg" />
              <script type="application/ld+json">{JsonSerializer.Serialize(app)}</script>
            """;
    }

    public static string Sitemap(IEnumerable<string> documents)
    {
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var urls = documents.Select(Canonical).Order(StringComparer.Ordinal);
        return new XElement(ns + "urlset", urls.Select(url =>
            new XElement(ns + "url", new XElement(ns + "loc", url)))) + "\n";
    }

    public const string Robots = "User-agent: *\nAllow: /\n\nSitemap: " + Origin + "sitemap.xml\n";
}
