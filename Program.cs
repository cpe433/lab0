
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace simple_crawler;

/// <summary>
/// Downloads webpages and recursively visits links found inside them.
/// </summary>
public partial class Crawler
{
    private string? basedFolder = null;
    private int maxLinksPerPage = 3;

    // Store URLs that have already been visited.
    private readonly HashSet<string> visitedUrls = new(StringComparer.OrdinalIgnoreCase);

    // Reuse one HttpClient for all webpage requests.
    private static readonly HttpClient client = new();

    /// <summary>
    /// Sets the folder used to store downloaded webpages.
    /// </summary>
    public void SetBasedFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            throw new ArgumentException("Folder cannot be empty.", nameof(folder));
        }

        basedFolder = folder;
        Directory.CreateDirectory(folder);
    }

    /// <summary>
    /// Sets the maximum number of links to visit from each webpage.
    /// </summary>
    public void SetMaxLinksPerPage(int max)
    {
        if (max < 1)
        {
            throw new ArgumentException("Maximum links must be at least 1.");
        }

        maxLinksPerPage = max;
    }

    /// <summary>
    /// Downloads a webpage and recursively visits its linked pages.
    /// </summary>
    /// <param name="url">The URL of the webpage.</param>
    /// <param name="level">The remaining crawling depth.</param>
    public async Task GetPage(string url, int level)
    {
        if (basedFolder == null)
        {
            throw new InvalidOperationException(
                "Please set the base folder using SetBasedFolder first.");
        }

        if (string.IsNullOrWhiteSpace(url))
        {
            throw new ArgumentException("URL cannot be empty.", nameof(url));
        }

        // Stop when the crawling depth is exceeded.
        if (level < 0)
        {
            return;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? pageUri) ||
            (pageUri.Scheme != Uri.UriSchemeHttp &&
             pageUri.Scheme != Uri.UriSchemeHttps))
        {
            Console.WriteLine($"Invalid URL: {url}");
            return;
        }

        // Skip webpages that have already been visited.
        if (!visitedUrls.Add(pageUri.AbsoluteUri))
        {
            Console.WriteLine($"Already visited: {pageUri}");
            return;
        }

        try
        {
            Console.WriteLine($"Downloading (Depth {level}): {pageUri}");

            // Download webpage content.
            HttpResponseMessage response = await client.GetAsync(pageUri);

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine(
                    $"Cannot download {pageUri}. Status: {response.StatusCode}");
                return;
            }

            string responseBody = await response.Content.ReadAsStringAsync();

            // Generate a safe and unique filename from the URL.
            string fileHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(pageUri.AbsoluteUri)));

            string fileName = fileHash + ".html";
            string filePath = Path.Combine(basedFolder, fileName);

            // Save the downloaded webpage.
            await File.WriteAllTextAsync(filePath, responseBody);

            Console.WriteLine($"Saved: {filePath}");

            // Stop following links when the depth reaches zero.
            if (level == 0)
            {
                return;
            }

            // Extract links from the downloaded webpage.
            ISet<string> links = GetLinksFromPage(responseBody);

            int count = 0;

            foreach (string link in links)
            {
                // Convert relative links into absolute URLs.
                if (!Uri.TryCreate(pageUri, link, out Uri? linkedUri))
                {
                    continue;
                }

                // Only visit HTTP and HTTPS links.
                if (linkedUri.Scheme != Uri.UriSchemeHttp &&
                    linkedUri.Scheme != Uri.UriSchemeHttps)
                {
                    continue;
                }

                // Limit the number of links visited per webpage.
                if (count >= maxLinksPerPage)
                {
                    break;
                }

                count++;

                // Recursive operation: visit the linked webpage.
                await GetPage(linkedUri.AbsoluteUri, level - 1);
            }
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"HTTP error: {ex.Message}");
        }
        catch (TaskCanceledException ex)
        {
            Console.WriteLine($"Request timed out: {ex.Message}");
        }
        catch (IOException ex)
        {
            Console.WriteLine($"File error: {ex.Message}");
        }
    }

    // Regular expression for extracting hyperlinks.
    [GeneratedRegex("(?<=<a\\s*?href=(?:'|\"))[^'\"]*?(?=(?:'|\"))",
        RegexOptions.IgnoreCase)]
    private static partial Regex MyRegex();

    /// <summary>
    /// Extracts hyperlinks from HTML webpage content.
    /// </summary>
    public static ISet<string> GetLinksFromPage(string content)
    {
        Regex regexLink = MyRegex();

        HashSet<string> newLinks = [];

        foreach (Match match in regexLink.Matches(content))
        {
            string link = match.Value;

            if (!string.IsNullOrWhiteSpace(link))
            {
                newLinks.Add(link);
            }
        }

        return newLinks;
    }
}

/// <summary>
/// Main program for running the web crawler.
/// </summary>
class Program
{
    static async Task Main(string[] args)
    {
        // Read settings from command-line arguments.
        string startUrl = args.Length > 0
            ? args[0]
            : "https://www.iana.org/domains/reserved";

        string folder = args.Length > 1
            ? args[1]
            : "downloaded_pages";

        int maxLinks = 5;
        if (args.Length > 2 && !int.TryParse(args[2], out maxLinks))
        {
            Console.WriteLine("Invalid maximum links value.");
            return;
        }

        int depth = 2;
        if (args.Length > 3 && !int.TryParse(args[3], out depth))
        {
            Console.WriteLine("Invalid crawling depth.");
            return;
        }

        // Validate the starting URL.
        if (!Uri.TryCreate(startUrl, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp &&
             uri.Scheme != Uri.UriSchemeHttps))
        {
            Console.WriteLine("Please enter a valid HTTP or HTTPS URL.");
            return;
        }

        if (maxLinks < 1 || depth < 0)
        {
            Console.WriteLine("Maximum links must be positive and depth cannot be negative.");
            return;
        }

        // Create and configure the crawler.
        Crawler crawler = new();

        crawler.SetBasedFolder(folder);
        crawler.SetMaxLinksPerPage(maxLinks);

        Console.WriteLine("===== Web Crawler Started =====");
        Console.WriteLine($"Starting URL: {startUrl}");
        Console.WriteLine($"Save folder: {folder}");
        Console.WriteLine($"Maximum links per page: {maxLinks}");
        Console.WriteLine($"Crawling depth: {depth}");
        Console.WriteLine("===============================");

        // Start crawling.
        await crawler.GetPage(startUrl, depth);

        Console.WriteLine("===== Crawling Completed =====");
    }
}
