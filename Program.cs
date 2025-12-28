using System.Text.RegularExpressions;

namespace simple_crawler;

public partial class Crawler
{
    protected string? basedFolder;
    protected int maxLinksPerPage = 3;

    private readonly HashSet<string> visited =
        new(StringComparer.InvariantCultureIgnoreCase);

    private static readonly HttpClient client = new();

    public void SetBasedFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            throw new ArgumentNullException(nameof(folder));

        basedFolder = folder;
        Directory.CreateDirectory(folder);
    }

    public void SetMaxLinksPerPage(int max)
    {
        maxLinksPerPage = max;
    }

    public async Task GetPage(string url, int level)
    {
        if (basedFolder == null)
            throw new InvalidOperationException(
                "Base folder must be set before crawling.");

        if (string.IsNullOrWhiteSpace(url) || level < 0)
            return;

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? baseUri))
            return;

        if (!visited.Add(baseUri.AbsoluteUri))
            return;

        try
        {
            HttpResponseMessage response =
                await client.GetAsync(baseUri);

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine(
                    $"Failed to load {baseUri} ({response.StatusCode})");
                return;
            }

            string htmlContent =
                await response.Content.ReadAsStringAsync();

            string safeFileName =
                baseUri.AbsoluteUri
                    .Replace(":", string.Empty)
                    .Replace("/", string.Empty)
                    .Replace(".", "_") + ".html";

            File.WriteAllText(
                Path.Combine(basedFolder, safeFileName),
                htmlContent);

            if (level == 0)
                return;

            ISet<string> extractedLinks =
                GetLinksFromPage(htmlContent);

            int processed = 0;

            foreach (string href in extractedLinks)
            {
                if (processed >= maxLinksPerPage)
                    break;

                if (!Uri.TryCreate(baseUri, href, out Uri? nextUri))
                    continue;

                if (nextUri.Scheme != Uri.UriSchemeHttp &&
                    nextUri.Scheme != Uri.UriSchemeHttps)
                    continue;

                processed++;
                await GetPage(nextUri.AbsoluteUri, level - 1);
            }
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"Request error: {ex.Message}");
        }
    }

    [GeneratedRegex(
        "(?<=<a\\s*?href=(?:'|\"))[^'\"]*?(?=(?:'|\"))",
        RegexOptions.IgnoreCase)]
    private static partial Regex LinkRegex();

    public static ISet<string> GetLinksFromPage(string content)
    {
        HashSet<string> results = [];

        foreach (Match match in LinkRegex().Matches(content))
        {
            if (!string.IsNullOrWhiteSpace(match.Value))
                results.Add(match.Value);
        }

        return results;
    }
}

class Program
{
    static async Task Main(string[] args)
    {
        Crawler crawler = new();

        crawler.SetBasedFolder("downloads");
        crawler.SetMaxLinksPerPage(5);

        await crawler.GetPage(
            "https://dandadan.net/",
            2);
    }
}
