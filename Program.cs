using System.Text;
using System.Text.RegularExpressions;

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

    static Crawler()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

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
        maxLinksPerPage = max;
    }

    /// <summary>
    /// Method <c>GetPage</c> gets a web page based on the url, then recursively access the links in the web page
    /// to get the linked pages.
    /// </summary>
    /// <param name="url">the URL of the webpage to retreive</param>
    /// <param name="level">the number of page levels to download, including the starting page</param>
    public async Task GetPage(String url, int level)
    {
        if (level <= 0)
        {
            return;
        }

        if (basedFolder == null)
        {
            throw new Exception("Please set the value of base folder using SetBasedFolder method first.");
        }
        if (String.IsNullOrEmpty(url))
        {
            throw new ArgumentNullException(nameof(url));
        }

        try
        {
            // Get content from url
            using HttpResponseMessage response = await client.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                String responseBody = await response.Content.ReadAsStringAsync();
                string fileName = url.Replace(':', '_').Replace('/', '_').Replace('.', '_');
                fileName = Uri.EscapeDataString(fileName) + ".html";
                await File.WriteAllTextAsync(Path.Combine(basedFolder, fileName), responseBody, Encoding.UTF8);

                if (level == 1 || maxLinksPerPage <= 0)
                {
                    return;
                }

                Uri pageUri = response.RequestMessage?.RequestUri ?? new Uri(url);
                HashSet<Uri> followedLinks = [];
                foreach (string link in GetLinksFromPage(responseBody))
                {
                    if (!Uri.TryCreate(pageUri, link, out Uri? linkedPage) ||
                        linkedPage.Scheme is not ("http" or "https"))
                    {
                        continue;
                    }

                    Uri nextPage = new UriBuilder(linkedPage) { Fragment = string.Empty }.Uri;
                    if (nextPage == pageUri || !followedLinks.Add(nextPage))
                    {
                        continue;
                    }

                    await GetPage(nextPage.AbsoluteUri, level - 1);

                    if (followedLinks.Count >= maxLinksPerPage)
                    {
                        break;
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
        catch (InvalidOperationException ex) when (ex.InnerException is ArgumentException encodingError)
        {
            Console.Error.WriteLine("Can't decode content from {0}: {1}", url, encodingError.Message);
        }
    }

    [GeneratedRegex(
        """<a(?=\s)(?:[^>"']|"[^"]*"|'[^']*')*?\s+href\s*=\s*(?:"(?<href>[^"]*)"|'(?<href>[^']*)'|(?<href>[^\s"'=<>\x60]+))""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MyRegex();

    /// <summary>
    /// Method <c>GetLInksFromPage</c> extracts links (i.e., <a href="link">...</a>) from web content.
    /// </summary>
    /// <param name="content">HTML page that will be processed to extract links</param>
    public static ISet<string> GetLinksFromPage(string content)
    {
        Regex regexLink = MyRegex();

        HashSet<string> newLinks = [];
        foreach (Match match in regexLink.Matches(content))
        {
            string link = System.Net.WebUtility.HtmlDecode(match.Groups["href"].Value).Trim();
            if (!string.IsNullOrEmpty(link))
            {
                newLinks.Add(link);
            }
        }
        return newLinks;
    }

}
class Program
{
    static async Task Main()
    {
        Console.WriteLine("Please enter URL:");
        if (!Uri.TryCreate(Console.ReadLine(), UriKind.Absolute, out Uri? url) ||
            url.Scheme is not ("http" or "https"))
        {
            Console.WriteLine("Invalid URL. Enter a URL starting with http:// or https://.");
            return;
        }

        Console.WriteLine("Please enter level (1 downloads only the starting page):");
        if (!int.TryParse(Console.ReadLine(), out int level) || level < 1)
        {
            Console.WriteLine("Invalid level. Enter a whole number of at least 1.");
            return;
        }

        Crawler cw = new();
        cw.SetBasedFolder(".");
        cw.SetMaxLinksPerPage(5);
        await cw.GetPage(url.AbsoluteUri, level);
    }
}
