using System.Text.Json;
using System.Text.RegularExpressions;

record ReleaseEntry(string Tag, DateTimeOffset? Date, string Notes);

record SiteRelease(string Tag, string Commit, string Url, string Sha256, ReleaseEntry[] History,
    string SiteCommit, string? AnalyticsToken = null)
{
    internal const string DraftVersion = "1.0.0";

    internal static SiteRelease Load(string path)
    {
        var data = JsonSerializer.Deserialize<SiteRelease>(File.ReadAllText(path), JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("Missing release metadata.");
        if (data.AnalyticsToken is { Length: > 0 } token && !Regex.IsMatch(token, @"\A[0-9a-fA-F]{32}\z"))
            throw new InvalidDataException("Invalid Cloudflare Web Analytics site token.");
        if (data.History.Length == 0 || data.History[0].Tag != data.Tag ||
            !Regex.IsMatch(data.SiteCommit ?? "", @"\A[0-9a-f]{40}\z") ||
            !Regex.IsMatch(data.Commit, @"\A[0-9a-f]{40}\z") || !Regex.IsMatch(data.Sha256, @"\A[0-9a-f]{64}\z"))
            throw new InvalidDataException("Release metadata does not match its history.");
        Version? previous = null;
        foreach (var entry in data.History)
        {
            if (!Regex.IsMatch(entry.Tag, @"\Av(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\z") ||
                entry.Date == null || entry.Notes == null)
                throw new InvalidDataException("Invalid release entry.");
            var version = Version.Parse(entry.Tag[1..]);
            if (previous != null && previous <= version)
                throw new InvalidDataException("Expected unique stable versions in descending order.");
            previous = version;
        }
        var asset = $"StashAndBench-{data.Tag[1..]}-win-x64.zip";
        if (data.Url != $"https://github.com/stash-and-bench/desktop/releases/download/{data.Tag}/{asset}" ||
            string.IsNullOrWhiteSpace(data.History[0].Notes))
            throw new InvalidDataException("Missing matching download or release notes.");
        return data;
    }
}
