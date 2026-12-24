using System.Text.RegularExpressions;
using HtmlAgilityPack;
using JobsWebScraper.Models;
using JobsWebScraper.Services;
using OpenQA.Selenium;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// A career page that lists its offers in the HTML, one element per offer. Instead of a class per
    /// company, each site gives XPath expressions:
    /// <list type="bullet">
    /// <item><c>offer</c> finds every offer on the page;</item>
    /// <item><c>title</c>, <c>city</c> and <c>department</c> are read inside an offer;</item>
    /// <item><c>link</c> finds the offer's link inside it; without it, the first link in the offer, or the offer itself when it is a link;</item>
    /// <item><c>nextPages</c>, when offers are split into pages, is the address of page {0}, or of the page starting after {1} offers; pages 2, 3, … are read until one adds nothing new;</item>
    /// <item><c>only</c>, for pages that list jobs in several countries, is a regular expression an offer's text has to match;</item>
    /// <item><c>rendered</c> loads the page in Chrome first, for pages that build the list with JavaScript;</item>
    /// <item><c>canBeEmpty</c>, off by default, lets a page with no offers clear the company's saved jobs. Off, an empty
    /// page keeps them, since a redesign or a slow script empties a page as well, and stale offers beat lost ones.</item>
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
        string? only = null,
        bool rendered = false,
        bool canBeEmpty = false) : IScraper
    {
        private const int MaxPages = 50;
        private readonly Regex? _only = only is null ? null : new Regex(only, RegexOptions.IgnoreCase);
        private int _offersRead;

        public string CompanyName => companyName;
        public bool CanBeEmpty => canBeEmpty;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var seen = new HashSet<string>();
            AddOffers(await LoadAsync(url, scraper), new Uri(url), seen);

            for (int pageNumber = 2; nextPages is not null && pageNumber <= MaxPages; pageNumber++)
            {
                string pageUrl = string.Format(nextPages, pageNumber, _offersRead);
                HtmlDocument page;

                try
                {
                    page = await LoadAsync(pageUrl, scraper);
                }
                catch (HttpRequestException ex) when (ex.StatusCode is not null)
                {
                    // many sites answer the page after the last one with an error, such as 404
                    break;
                }

                if (AddOffers(page, new Uri(pageUrl), seen) == 0)
                {
                    break;
                }
            }

            return jobsLink;
        }

        private async Task<HtmlDocument> LoadAsync(string url, SeleniumScraper scraper)
        {
            if (!rendered)
            {
                return await JobsHttp.GetHtmlAsync(url);
            }

            await scraper.Navigate(url);
            // wait for the script to show the offers; a page without offers simply times out
            await scraper.WaitForElementsAsync(By.XPath(offer), timeoutSeconds: 15);

            var document = new HtmlDocument();
            document.LoadHtml(scraper.PageSource);
            return document;
        }

        /// <returns>How many offers were new.</returns>
        private int AddOffers(HtmlDocument page, Uri address, HashSet<string> seen)
        {
            int added = 0;

            foreach (var node in page.DocumentNode.SelectNodes(offer) ?? Enumerable.Empty<HtmlNode>())
            {
                _offersRead++;
                var anchor = link is not null
                    ? node.SelectSingleNode(link)
                    : node.Name == "a" ? node : node.SelectSingleNode(".//a[@href]");
                string href = HtmlEntity.DeEntitize(anchor?.GetAttributeValue("href", "") ?? "").Trim();
                string offerTitle = JobsHttp.CleanText(node.SelectSingleNode(title));

                if (offerTitle.Length == 0 || (_only is not null && !_only.IsMatch(JobsHttp.CleanText(node))))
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
                    // pages often label the place, as in "Location: Gdańsk", sometimes after other details
                    City = city is null ? "" : Regex.Replace(JobsHttp.CleanText(node.SelectSingleNode(city)), @"^.*?\b(Location|Lokalizacja|Miejsce pracy)\s*:\s*", "", RegexOptions.IgnoreCase),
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
