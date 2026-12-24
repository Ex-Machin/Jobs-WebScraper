using System.Net;
using HtmlAgilityPack;

namespace JobsWebScraper.Services
{
    /// <summary>HTTP client shared by scrapers that read a page or a public API instead of driving Chrome.</summary>
    static class JobsHttp
    {
        /// <summary>
        /// Keeps the cookies sites set, as a browser does: some set one and redirect to the same page,
        /// and without it would redirect forever. Cookies are kept per site, so sites don't see each other's.
        /// </summary>
        public static readonly HttpClient Client = CreateClient(new CookieContainer());

        /// <summary>A client with its own cookies, for sites that keep state between pages.</summary>
        public static HttpClient CreateClient(CookieContainer? cookies = null)
        {
            var handler = new HttpClientHandler
            {
                CookieContainer = cookies ?? new CookieContainer(),
                UseCookies = cookies != null,
                AutomaticDecompression = DecompressionMethods.All
            };
            var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
            // some career sites refuse requests that don't look like a browser
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36");
            return client;
        }

        public static async Task<HtmlDocument> GetHtmlAsync(string url, HttpClient? client = null)
        {
            string html = await (client ?? Client).GetStringAsync(url);
            var document = new HtmlDocument();
            document.LoadHtml(html);
            return document;
        }

        /// <summary>Text of a node with tags removed, entities decoded and spaces collapsed.</summary>
        public static string CleanText(HtmlNode? node) => CleanText(node?.InnerText);

        public static string CleanText(string? text) =>
            string.Join(' ', HtmlEntity.DeEntitize(text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
