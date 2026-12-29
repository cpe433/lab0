using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;

namespace simple_crawler;

/// <summary>
/// Class <c>Crawler</c> access a webpage based on the given url, then retrieve content
/// of that webpage and recursively access to linked pages from that web page
/// </summary>
public partial class Crawler
{
    private static readonly HttpClient client = new();
    protected String? basedFolder = null;
    protected int maxLinksPerPage = 3;
    protected HashSet<String> visitedUrls = [];

    /// <summary>
    /// Method <c>SetBasedFolder</c> sets based folder to store retrieved contents.
    /// </summary>
    /// <param name="folder">the name of the based folder</param>
    public void SetBasedFolder(String folder)
    {
        if (String.IsNullOrEmpty(folder))
        {
            throw new ArgumentNullException(nameof(folder));
        }
        basedFolder = folder;
    }

    /// <summary>
    /// Method <c>SetMaxLinkPerPage</c> sets the maximum number of links that will be recurviely access from a page
    /// </summary>
    /// <param name="max">the maximum number of links</param>
    public void SetMaxLinksPerPage(int max)
{
    if (max <= 0)
    {
        throw new ArgumentOutOfRangeException(nameof(max),
            "Maximum links per page must be greater than 0.");
    }

    maxLinksPerPage = max;
}
    

    /// <summary>
    /// Method <c>GetPage</c> gets a web page based on the url, then recursively access the links in the web page
    /// to get the linked pages.
    /// </summary>
    /// <param name="url">the URL of the webpage to retreive</param>
    /// <param name="level">the number of level to recursively access to</param>
    public async Task GetPage(String url, int level)
    {
    if (String.IsNullOrEmpty(url))
    {
        throw new ArgumentNullException(nameof(url));
    }

    if (basedFolder == null)
    {
        throw new Exception("Please set the value of base folder using SetBasedFolder method first.");
    }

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

    if (!visitedUrls.Add(pageUri.AbsoluteUri))
    {
        return;
    }

        // For simplicity, we will use <c>HttpClient</c> here, but if you want you can try <c>TcpClient</c>
       

        try
        {
            // Get content from url
            HttpResponseMessage response = await client.GetAsync(pageUri);
            if (response.IsSuccessStatusCode)
            {
                String responseBody = await response.Content.ReadAsStringAsync();
                // Reformat URL to a valid filename
                String fileName = Convert.ToHexString(
                    SHA256.HashData(Encoding.UTF8.GetBytes(pageUri.AbsoluteUri))
                ) + ".html";

                Directory.CreateDirectory(basedFolder);

                String filePath = Path.Combine(basedFolder, fileName);

                await File.WriteAllTextAsync(filePath, responseBody);
                // Get list of links from content
                ISet<String> links = GetLinksFromPage(responseBody);
                Console.WriteLine($"Downloaded: {pageUri}");
                Console.WriteLine($"Found {links.Count} links");
                int count = 0;
                // For each link, let's recursive!!!
                foreach (String link in links)
                {
                  if (Uri.TryCreate(pageUri, link, out Uri? nextUrl) &&
                        (nextUrl.Scheme == "http" || nextUrl.Scheme == "https"))
                    {
                        if (level > 0)
                        {
                            await GetPage(nextUrl.AbsoluteUri, level - 1);
                        }

                        if (++count >= maxLinksPerPage) break;
                    }
                }
            }
            else
            {
                Console.WriteLine("Can't load content with return status {0}", response.StatusCode);
            }
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine("\nException caught:");
            Console.WriteLine("Message :{0}", ex.Message);
        }
    }

    // Template for regular express to extract links
    [GeneratedRegex("(?<=<a\\s*?href=(?:'|\"))[^'\"]*?(?=(?:'|\"))")]
    private static partial Regex MyRegex();

    /// <summary>
    /// Method <c>GetLInksFromPage</c> extracts links (i.e., <a href="link">...</a>) from web content.
    /// </summary>
    /// <param name="content">HTML page that will be processed to extract links</param>
    public static ISet<string> GetLinksFromPage(string content)
    {
        Regex regexLink = MyRegex();

        HashSet<string> newLinks = [];
        // We apply regular expression to find matches
        foreach (var match in regexLink.Matches(content))
        {
            // For each match, add to hashset (why set? why not list?)
            String? mString = match.ToString();
            if (String.IsNullOrEmpty(mString))
            {
                continue;
            }
            newLinks.Add(mString);
        }
        return newLinks;
    }

}
class Program
{
static async Task Main(string[] args)
{
    if (args.Length < 3)
    {
        Console.WriteLine("Usage: dotnet run -- <URL> <MaxLinksPerPage> <Level>");
        return;
    }

    string url = args[0];

    if (!int.TryParse(args[1], out int maxLinks) || maxLinks <= 0)
    {
        Console.WriteLine("MaxLinksPerPage must be a positive number.");
        return;
    }

    if (!int.TryParse(args[2], out int level) || level < 0)
    {
        Console.WriteLine("Level must be a non-negative number.");
        return;
    }

    Crawler cw = new();
    cw.SetBasedFolder(".");
    cw.SetMaxLinksPerPage(maxLinks);

    await cw.GetPage(url, level);
}
}
