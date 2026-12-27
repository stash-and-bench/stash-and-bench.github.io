using System.Xml.Linq;
using Markdig;

record Guide(string Slug, string Title, string Summary, string Thumbnail, string Body)
{
    // This order is independent of the ten chapters in the tagged desktop manual.
    static readonly string[] Slugs = [
        "organize-model-kits", "import-scalemates-csv", "model-paint-inventory",
        "model-collection-without-excel", "airbrush-maintenance"
    ];

    public static IEnumerable<Guide> ReadAll(string root, MarkdownPipeline pipeline,
        IReadOnlyDictionary<string, XElement> pictures)
    {
        foreach (var slug in Slugs)
        {
            var source = File.ReadAllText(Path.Combine(root, "guides", slug + ".md"));
            var article = XElement.Parse("<article>" + Markdown.ToHtml(source, pipeline) + "</article>");
            var heading = article.Elements("h1").Single();
            var summary = heading.ElementsAfterSelf().First();
            if (summary.Name != "p" || summary.HasElements || string.IsNullOrWhiteSpace(summary.Value))
                throw new InvalidDataException($"Expected a plain summary after the heading in {slug}.");
            heading.Remove();
            summary.Remove();

            // Only use reviewed manual images. Preserve their dimensions, alt text and zoom controls.
            foreach (var image in article.Descendants("img").ToList())
            {
                var key = (string?)image.Attribute("src") ?? "";
                var caption = (string?)image.Attribute("alt");
                var paragraph = image.Parent!;
                if (!pictures.TryGetValue(key, out var original) || string.IsNullOrWhiteSpace(caption) ||
                    paragraph.Name != "p" || paragraph.Elements().Count() != 1 || paragraph.Value.Trim().Length != 0)
                    throw new InvalidDataException($"Invalid guide screenshot in {slug}: {key}");
                var figure = new XElement(original.Ancestors("figure").Single());
                var url = "../manual/" + original.Attribute("src")!.Value;
                figure.Element("a")!.SetAttributeValue("href", url);
                figure.Descendants("img").Single().SetAttributeValue("src", url);
                figure.Element("figcaption")!.Value = caption;
                paragraph.ReplaceWith(figure);
            }

            var cover = article.Descendants("img").FirstOrDefault()
                ?? throw new InvalidDataException($"Missing guide screenshot in {slug}.");
            var thumbnail = new XElement(cover);
            thumbnail.SetAttributeValue("alt", "");
            yield return new Guide(slug, heading.Value, summary.Value, thumbnail.ToString(),
                article.ToString(SaveOptions.DisableFormatting));
        }
    }
}
