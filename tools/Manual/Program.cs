using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Markdig;
using Markdig.Extensions.AutoIdentifiers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
var desktop = Path.GetFullPath(args.FirstOrDefault(a => !a.StartsWith("--"))
    ?? Path.Combine(root, "../stash-and-bench"));
var source = Path.Combine(desktop, "docs", "UserManual");
var templates = Path.Combine(root, "tools", "Manual", "templates");
string? Option(string key) => args.SingleOrDefault(a => a.StartsWith(key, StringComparison.Ordinal))?[key.Length..];
var outputPath = Option("--output=");
var output = Path.GetFullPath(outputPath ?? Path.Combine(root, "_site"));
var releasePath = Option("--release=");
var release = releasePath == null ? null : SiteRelease.Load(releasePath);
if (release != null && (outputPath == null || Directory.Exists(output) || args.Contains("--serve")))
    throw new InvalidOperationException("Release builds require a fresh, separate --output directory.");
var version = release?.Tag[1..] ?? SiteRelease.DraftVersion;
var pipeline = new MarkdownPipelineBuilder().DisableHtml().UsePipeTables()
    .UseAutoIdentifiers(AutoIdentifierOptions.GitHub).Build();

XElement Read(string file)
{
    var html = Markdown.ToHtml(File.ReadAllText(Path.Combine(source, file)), pipeline);
    return XElement.Parse("<article>" + html + "</article>", LoadOptions.PreserveWhitespace);
}

var overview = Read("README.md");
var contents = overview.Elements("h2").Single(h => h.Value == "Contents")
    .ElementsAfterSelf().First();
var sources = contents.Descendants("a").Select(a => (string)a.Attribute("href")!).Prepend("README.md").ToArray();
if (contents.Name != "ol" || sources.Length != 11 || sources.Distinct().Count() != 11 ||
    sources.Any(s => !Regex.IsMatch(s, @"^[A-Za-z]+\.md$") || s == "ManualCoverage.md"))
    throw new InvalidDataException("Expected ten distinct chapter files in the manual contents.");

var pages = sources.Select((file, index) =>
{
    var article = index == 0 ? overview : Read(file);
    var title = article.Element("h1")!.Value;
    var slug = index == 0 ? "index" : Regex.Replace(Path.GetFileNameWithoutExtension(file),
        @"([a-z])([A-Z])", "$1-$2").ToLowerInvariant();
    return new Page(index, file, slug + ".html", title, article);
}).ToList();
var viewer = File.ReadAllText(Path.Combine(templates, "viewer.html"));
var analytics = release?.AnalyticsToken is { Length: > 0 } token
    ? File.ReadAllText(Path.Combine(templates, "analytics.html")).Replace("{{token}}", token)
    : "";
var feedback = File.ReadAllText(Path.Combine(templates, "feedback.html"));
string Layout(string name) => File.ReadAllText(Path.Combine(templates, name))
    .Replace("{{feedback}}", feedback)
    .Replace("{{repo}}", "https://github.com/stash-and-bench/desktop")
    .Replace("{{analytics}}", analytics);

var layout = Layout("layout.html").Replace("{{viewer}}", viewer)
    .Replace("{{manualVersion}}", release == null ? $"v{version} preview" : $"v{version}");
var search = new List<Entry>();
var images = new HashSet<string>(StringComparer.Ordinal);
// Refuse the three pre-review screenshots if a build targets the older desktop tree.
var excludedImages = new HashSet<string>
{
    "33666DEAE04525B24DD13B7E7814BC4476D128D1A0191930A8F496B9C44F9BA8",
    "140E8E1D85BE528989A5B291EA1ADD8ECA08AF31188AD64F0EF73B7904CCDE70",
    "8282C1F57F45D48EACF25D55779A449AE49E424C67C39E9D02DC11314CF388DB"
};
var documents = new Dictionary<string, string>();
var links = new List<(string From, string Href)>();
var chapters = string.Join("\n", pages.Skip(1).Select(p =>
    $"""<li><a href="{p.Url}"><span>{p.Number:00}</span>{E(p.Title)}{Icon("arrow")}</a></li>"""));
// The third introductory paragraph describes the tasks covered by the guide.
var intro = overview.Elements("p").ElementAt(2);
var introText = intro.Value;
intro.Remove();
var hero = File.ReadAllText(Path.Combine(templates, "overview.html"))
    .Replace("{{id}}", overview.Element("h1")!.Attribute("id")!.Value)
    .Replace("{{intro}}", E(introText)).Replace("{{start}}", pages[1].Url);
foreach (var page in pages)
{
    var article = page.Article;
    if (page.Number > 0)
    {
        var back = article.Elements("p").First();
        if ((string?)back.Element("a")?.Attribute("href") == "README.md") back.Remove();
    }
    foreach (var a in article.Descendants("a"))
    {
        var href = (string)a.Attribute("href")!;
        if (href.StartsWith("https://", StringComparison.Ordinal)) continue;
        var parts = href.Split('#', 2);
        var target = parts[0] == "" ? page : pages.SingleOrDefault(p => p.Source == parts[0])
            ?? throw new InvalidDataException($"Unknown reference in {page.Source}: {href}");
        a.SetAttributeValue("href", target.Url + (parts.Length == 2 ? "#" + parts[1] : ""));
    }

    var headings = article.Elements().Where(e => e.Name.LocalName is "h1" or "h2" or "h3").ToArray();
    foreach (var h in headings)
    {
        var id = (string)h.Attribute("id")!;
        var blocks = h.ElementsAfterSelf().TakeWhile(e => !headings.Contains(e));
        var body = string.Join(" ", blocks.Select(e => e.Name == "p" && e.Element("img") is { } img
            ? (string?)img.Attribute("alt") : e.Value));
        if (page.Number == 0 && h.Name == "h1") body += " " + introText;
        search.Add(new(page.Number, page.Title, h.Value, Regex.Replace(body, @"\s+", " ").Trim(),
            page.Url + "#" + id));
    }

    var sections = string.Join("\n", headings.Where(h => h.Name == "h2").Select(h =>
        $"""<a href="#{h.Attribute("id")!.Value}">{E(h.Value)}</a>"""));
    foreach (var h in headings)
    {
        var id = (string)h.Attribute("id")!;
        h.SetAttributeValue("tabindex", "-1");
        if (h.Name != "h1")
            h.Add(new XElement("a", new XAttribute("class", "anchor"), new XAttribute("href", "#" + id),
                new XAttribute("aria-label", "Link to " + h.Value),
                new XElement("span", new XAttribute("aria-hidden", "true"), "#")));
    }
    if (page.Number == 0)
    {
        headings[0].Remove();
        contents.ReplaceWith(XElement.Parse($"""<ol class="directory">{chapters}</ol>"""));
        // Place the chapter directory first. Keep all other overview content in the source.
        var directory = overview.Element("ol")!;
        var about = overview.Elements().TakeWhile(e => e.Name != "h2").ToArray();
        foreach (var element in about) element.Remove();
        directory.AddAfterSelf(about);
    }
    foreach (var img in article.Descendants("img").ToList())
    {
        string path = (string)img.Attribute("src")!, alt = (string)img.Attribute("alt")!;
        if (!Regex.IsMatch(path, @"^images/[a-z0-9-]+\.png$") || string.IsNullOrWhiteSpace(alt))
            throw new InvalidDataException($"Invalid image in {page.Source}");
        images.Add(path);
        using var png = File.OpenRead(Path.Combine(source, path));
        if (excludedImages.Contains(Convert.ToHexString(SHA256.HashData(png))))
            throw new InvalidDataException($"Replace the unredacted capture {path} with the reviewed version.");
        png.Position = 0;
        var header = new byte[24];
        png.ReadExactly(header);
        if (!header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            throw new InvalidDataException($"Invalid PNG in {page.Source}");
        int width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16));
        int height = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20));
        img.SetAttributeValue("width", width);
        img.SetAttributeValue("height", height);
        img.SetAttributeValue("loading", "lazy");
        var paragraph = img.Parent!;
        if (paragraph.Name != "p" || paragraph.Elements().Count() != 1 || paragraph.Value.Trim().Length > 0)
            throw new InvalidDataException($"Expected standalone screenshot in {page.Source}");
        paragraph.ReplaceWith(new XElement("figure",
            new XElement("a", new XAttribute("href", path), new XAttribute("class", "shot"),
                new XAttribute("aria-label", "Enlarge " + alt), new XElement(img),
                XElement.Parse(Icon("expand"))), new XElement("figcaption", alt)));
    }
    foreach (var table in article.Elements("table").ToList())
        table.ReplaceWith(new XElement("div", new XAttribute("class", "table-wrap"), new XAttribute("tabindex", 0),
            new XAttribute("role", "region"), new XAttribute("aria-label", table.ElementsBeforeSelf()
                .Last(h => headings.Contains(h)).Value.TrimEnd('#') + " table"), new XElement(table)));
    foreach (var el in article.Descendants().Where(e => e.IsEmpty && e.Name.LocalName is "td" or "th"))
        el.Value = "";

    var sidebar = string.Join("\n", pages.Select(p =>
        $"""<a href="{p.Url}"{(p == page ? " aria-current=\"page\"" : "")}><span>{(p.Number == 0 ? Icon("book") : $"{p.Number:00}")}</span>{E(p.ShortTitle)}</a>"""));
    string Neighbor(int offset)
    {
        var i = page.Number + offset;
        if (i < 0 || i >= pages.Count) return "<span></span>";
        var neighbor = pages[i];
        var dir = offset < 0 ? "Previous" : "Next";
        return $"""<a class="{dir.ToLowerInvariant()}" href="{neighbor.Url}"><small>{dir}</small>{E(neighbor.ShortTitle)}{Icon("arrow")}</a>""";
    }
    var breadcrumb = page.Number == 0 ? "" :
        $"""<div class="crumb"><a href="index.html">User manual</a><span>/</span> Chapter {page.Number:00}</div>""";
    var html = layout.Replace("{{head}}", SearchMetadata.ManualHead(page, release)).Replace("{{sidebar}}", sidebar)
        .Replace("{{type}}", page.Number == 0 ? "overview" : "chapter")
        .Replace("{{heading}}", page.Number == 0 ? hero : breadcrumb)
        .Replace("{{article}}", article.ToString(SaveOptions.DisableFormatting))
        .Replace("{{sections}}", sections)
        .Replace("{{pager}}", Neighbor(-1) + Neighbor(1));
    documents.Add("manual/" + page.Url, html);
}

var suppliedImages = Directory.EnumerateFiles(Path.Combine(source, "images"), "*.png")
    .Select(file => "images/" + Path.GetFileName(file));
if (!images.SetEquals(suppliedImages))
    throw new InvalidDataException("The illustrated manual must reference every supplied screenshot.");
if (!search.Any(e => e.Chapter == 8 && e.Url == "backup-and-restore.html#restore-a-backup"))
    throw new InvalidDataException("The restore instructions are no longer reachable at their published anchor.");
ProductPages.Add(documents, root, desktop, templates, viewer, Layout("site.html"), pages, release);
var assets = new Dictionary<string, string>
{
    ["manual/assets/app-icon.ico"] = Path.Combine(desktop, "src/StashAndBench.Desktop/Assets/app-icon.ico")
};
foreach (var image in images) assets.Add("manual/" + image, Path.Combine(source, image));
foreach (var name in new[] { "manual.css", "manual.js", "viewer.css", "viewer.js", "site.css", "site.js" })
    assets.Add((name.StartsWith("manual") ? "manual/assets/" : "assets/") + name, Path.Combine(templates, name));
foreach (var path in assets.Values)
    if (!File.Exists(path)) throw new FileNotFoundException("Missing asset", path);

const string index = "manual/assets/index.js";
var manifest = documents.Keys.Concat(assets.Keys).Append(index).ToHashSet(StringComparer.Ordinal);
if (release != null) manifest.UnionWith(["release.json", "robots.txt", "sitemap.xml"]);
var ids = new Dictionary<string, HashSet<string>>();
foreach (var (name, html) in documents)
{
    if (html.Contains("{{")) throw new InvalidDataException($"Unresolved template in {name}");
    var keys = ids[name] = new();
    foreach (Match match in Regex.Matches(html, " id=\"([^\"]+)\""))
        if (!keys.Add(match.Groups[1].Value)) throw new InvalidDataException($"Duplicate ID in {name}: {match.Value}");
    foreach (Match match in Regex.Matches(html, " (?:href|src)=\"([^\"]+)\""))
        links.Add((name, WebUtility.HtmlDecode(match.Groups[1].Value)));
}
links.AddRange(search.Select(e => ("manual/index.html", e.Url)));
var origin = new Uri(SearchMetadata.Origin);
foreach (var (from, href) in links)
{
    var uri = new Uri(new Uri(origin, from), href);
    if (uri.Scheme != "https") throw new InvalidDataException($"Unexpected URL in {from}: {href}");
    if (uri.Host != origin.Host) continue;
    var target = uri.AbsolutePath.TrimStart('/');
    if (target.Length == 0 || target.EndsWith('/')) target += "index.html";
    if (!manifest.Contains(target) || (uri.Fragment.Length > 1 &&
        (!ids.TryGetValue(target, out var keys) || !keys.Contains(Uri.UnescapeDataString(uri.Fragment[1..])))))
        throw new InvalidDataException($"Broken link in {from}: {href}");
}
Console.WriteLine($"Verified {documents.Count} pages, {search.Count} manual sections, {images.Count} screenshots, {links.Count} references.");
if (args.Contains("--check")) return;

if (Directory.Exists(output))
{
    var extras = Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories)
        .Select(f => Path.GetRelativePath(output, f).Replace('\\', '/')).Except(manifest).ToList();
    if (extras.Count > 0) throw new InvalidDataException("Unexpected files in site output: " + string.Join(", ", extras));
}
foreach (var name in manifest) Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(output, name))!);
foreach (var (name, html) in documents) File.WriteAllText(Path.Combine(output, name), html);
foreach (var (name, path) in assets) File.Copy(path, Path.Combine(output, name), true);
File.WriteAllText(Path.Combine(output, index), "window.manualIndex=" +
    JsonSerializer.Serialize(search, JsonSerializerOptions.Web) + ";\n");
if (release != null)
{
    File.WriteAllText(Path.Combine(output, "sitemap.xml"), SearchMetadata.Sitemap(documents.Keys));
    File.WriteAllText(Path.Combine(output, "robots.txt"), SearchMetadata.Robots);
    File.WriteAllText(Path.Combine(output, "release.json"),
        JsonSerializer.Serialize(new { tag = release.Tag, commit = release.Commit, sha256 = release.Sha256,
            siteCommit = release.SiteCommit, analyticsToken = release.AnalyticsToken }) + "\n");
}
if (args.Contains("--serve"))
{
    var builder = WebApplication.CreateBuilder();
    builder.WebHost.UseUrls("http://127.0.0.1:4173");
    var app = builder.Build();
    app.Use(async (context, next) =>
    {
        var path = context.Request.Path.Value!.TrimStart('/');
        var file = path.Length == 0 || path.EndsWith('/') ? path + "index.html" : path;
        if (!manifest.Contains(file) && !manifest.Contains(path + "/index.html"))
        {
            context.Response.StatusCode = 404;
            return;
        }
        context.Response.Headers.CacheControl = "no-store";
        await next();
    });
    app.UseFileServer(new FileServerOptions { FileProvider = new PhysicalFileProvider(output) });
    app.Run();
}

static string E(string value) => WebUtility.HtmlEncode(value);
static string Icon(string name) => $"""<svg aria-hidden="true"><use href="#{name}"></use></svg>""";
record Entry(int Chapter, string Title, string Heading, string Text, string Url);
record Page(int Number, string Source, string Url, string Title, XElement Article)
{
    public string ShortTitle => Source switch
    {
        "README.md" => "Overview",
        "GettingStarted.md" => "Getting started",
        "ManagingKits.md" => "Managing kits",
        "SummaryAndLookups.md" => "Summary & lookups",
        "ToolsAndMaintenance.md" => "Tools & maintenance",
        "Consumables.md" => "Consumables",
        "PhotosAndRelationships.md" => "Photos & relationships",
        "ImportAndExport.md" => "Import & export",
        "BackupAndRestore.md" => "Backup & restore",
        "Settings.md" => "Settings",
        "Troubleshooting.md" => "Troubleshooting",
        _ => Title
    };
}
