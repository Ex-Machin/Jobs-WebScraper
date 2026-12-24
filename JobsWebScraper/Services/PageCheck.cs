using System.Security.Cryptography;
using System.Text;
using HtmlAgilityPack;

namespace JobsWebScraper.Services
{
    /// <summary>
    /// A quick look at a career page before it is scraped: can it be reached, does it look like a
    /// "prove you are human" page, and a fingerprint of its layout.
    /// </summary>
    /// <param name="Status">The HTTP status, or null when the page could not be reached at all.</param>
    /// <param name="LooksBlocked">True when the site answered with a refusal or a bot check.</param>
    /// <param name="Signature">The layout fingerprint, or null when there was no usable page.</param>
    record PageCheck(int? Status, bool LooksBlocked, string? Signature)
    {
        /// <summary>
        /// Text found only on the pages that bot protection shows instead of the site
        /// (Cloudflare, Imperva/Incapsula, Akamai, PerimeterX, DataDome). Normal pages of
        /// protected sites load their scripts too, so only the block pages' own text counts.
        /// </summary>
        private static readonly string[] BlockPageMarkers =
        [
            "<title>Just a moment...</title>",
            "cf_chl_opt",
            "Request unsuccessful. Incapsula incident",
            "<title>Access Denied</title>",
            "px-captcha",
            "geo.captcha-delivery.com",
        ];

        /// <summary>Parts of a page that say nothing about its layout.</summary>
        private static readonly HashSet<string> SkippedElements = ["script", "style", "noscript", "svg", "template", "iframe"];

        public static async Task<PageCheck> RunAsync(string url)
        {
            try
            {
                using var response = await JobsHttp.Client.GetAsync(url);
                string body = await response.Content.ReadAsStringAsync();
                int status = (int)response.StatusCode;

                // HttpClient hands back the last redirect when a site keeps redirecting forever.
                bool refused = status is 401 or 403 or 429 or (>= 300 and < 400);
                bool blocked = refused || BlockPageMarkers.Any(m => body.Contains(m, StringComparison.OrdinalIgnoreCase));
                bool isHtml = response.Content.Headers.ContentType?.MediaType == "text/html";

                return new PageCheck(status, blocked, response.IsSuccessStatusCode && isHtml && !blocked ? Fingerprint(body) : null);
            }
            catch (Exception)
            {
                // unreachable, too slow or unreadable (an unknown charset, for example);
                // this check only adds detail, so it must never stop the scrape, and the scraper's own error will say more
                return new PageCheck(null, false, null);
            }
        }

        /// <summary>
        /// A short hash of the distinct element names and CSS classes on the page. The text is left out,
        /// and so are classes with digits in them, which are often generated anew on every build or visit.
        /// </summary>
        public static string Fingerprint(string html)
        {
            var page = new HtmlDocument();
            page.LoadHtml(html);

            var parts = new SortedSet<string>(StringComparer.Ordinal);
            Collect(page.DocumentNode, parts);

            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', parts)));
            return Convert.ToHexString(hash)[..16];
        }

        private static void Collect(HtmlNode node, SortedSet<string> parts)
        {
            foreach (var child in node.ChildNodes)
            {
                if (child.NodeType != HtmlNodeType.Element || SkippedElements.Contains(child.Name))
                {
                    continue;
                }

                parts.Add(child.Name);

                foreach (string cssClass in child.GetClasses().Where(c => !c.Any(char.IsDigit)))
                {
                    parts.Add($"{child.Name}.{cssClass}");
                }

                Collect(child, parts);
            }
        }
    }
}
