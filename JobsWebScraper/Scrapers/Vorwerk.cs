using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>Reads the offers on https://www.vorwerk.com/pl/pl/c/strona-glowna/wspolpracuj-z-nami/vorwerk.html</summary>
    class Vorwerk : IScraper
    {
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var site = new Uri(url);
            var page = await JobsHttp.GetHtmlAsync(url);
            var seen = new HashSet<string>();

            // every offer is a teaser whose address ends in "-praca"
            foreach (var link in page.DocumentNode.SelectNodes("//a[contains(@class, 'teaser') and contains(@href, '-praca')]") ?? Enumerable.Empty<HtmlAgilityPack.HtmlNode>())
            {
                string href = new Uri(site, link.GetAttributeValue("href", "")).ToString();
                if (!seen.Add(href))
                {
                    continue;
                }

                jobsLink.Add(new Job
                {
                    Title = HtmlAgilityPack.HtmlEntity.DeEntitize(link.GetAttributeValue("data-analytics-content_id", "")),
                    Department = "",
                    City = "",
                    Company = CompanyName,
                    Link = href,
                    DatePublished = null,
                    WorkingType = ""
                });
            }

            return jobsLink;
        }

        public string CompanyName => "Vorwerk";
    }
}
