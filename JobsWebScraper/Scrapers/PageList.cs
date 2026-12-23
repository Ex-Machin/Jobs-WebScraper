using HtmlAgilityPack;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// A career page that lists its offers in the HTML, one element per offer. Instead of a class per
    /// company, each site gives XPath expressions:
    /// <list type="bullet">
    /// <item><c>offer</c> finds every offer on the page;</item>
    /// <item><c>title</c>, <c>city</c> and <c>department</c> are read inside an offer;</item>
    /// <item><c>link</c> finds the offer's link inside it; without it, the first link in the offer, or the offer itself when it is a link;</item>
    /// <item><c>nextPages</c>, when offers are split into pages, is the address of page {0}; pages 2, 3, … are read until one adds nothing new.</item>
    /// </list>
    /// </summary>
    class PageList(
        string companyName,
        string offer,
        string title,
        string? city = null,
        string? department = null,
        string? link = null,
        string? nextPages = null,
        bool canBeEmpty = true) : IScraper
    {
        private const int MaxPages = 50;

        public string CompanyName => companyName;
        public bool CanBeEmpty => canBeEmpty;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var seen = new HashSet<string>();
            AddOffers(await JobsHttp.GetHtmlAsync(url), new Uri(url), seen);

            for (int pageNumber = 2; nextPages is not null && pageNumber <= MaxPages; pageNumber++)
            {
                string pageUrl = string.Format(nextPages, pageNumber);

                if (AddOffers(await JobsHttp.GetHtmlAsync(pageUrl), new Uri(pageUrl), seen) == 0)
                {
                    break;
                }
            }

            return jobsLink;
        }

        /// <returns>How many offers were new.</returns>
        private int AddOffers(HtmlDocument page, Uri address, HashSet<string> seen)
        {
            int added = 0;

            foreach (var node in page.DocumentNode.SelectNodes(offer) ?? Enumerable.Empty<HtmlNode>())
            {
                var anchor = link is not null
                    ? node.SelectSingleNode(link)
                    : node.Name == "a" ? node : node.SelectSingleNode(".//a[@href]");
                string href = HtmlEntity.DeEntitize(anchor?.GetAttributeValue("href", "") ?? "").Trim();
                string offerTitle = JobsHttp.CleanText(node.SelectSingleNode(title));

                if (offerTitle.Length == 0)
                {
                    continue;
                }

                string absolute = href.Length > 0 && Uri.TryCreate(address, href, out var resolved) ? resolved.ToString() : address.ToString();

                // offers without their own page share the list's address, so the title tells them apart
                if (!seen.Add(href.Length > 0 ? absolute : offerTitle))
                {
                    continue;
                }

                jobsLink.Add(new Job
                {
                    Title = offerTitle,
                    Department = department is null ? "" : JobsHttp.CleanText(node.SelectSingleNode(department)),
                    City = city is null ? "" : JobsHttp.CleanText(node.SelectSingleNode(city)),
                    Company = CompanyName,
                    Link = absolute,
                    DatePublished = null,
                    WorkingType = "",
                });
                added++;
            }

            return added;
        }
    }
}
