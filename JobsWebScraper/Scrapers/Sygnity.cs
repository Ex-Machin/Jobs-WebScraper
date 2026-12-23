using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>Reads the offers listed on https://www.sygnity.pl/kariera/oferty-pracy/</summary>
    class Sygnity : IScraper
    {
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var page = await JobsHttp.GetHtmlAsync(url);
            var seen = new HashSet<string>();

            foreach (var title in page.DocumentNode.SelectNodes("//div[contains(@class, 'job-info')]//a[span[contains(@class, 'job-title')]]") ?? Enumerable.Empty<HtmlAgilityPack.HtmlNode>())
            {
                string link = title.GetAttributeValue("href", "");
                if (!seen.Add(link))
                {
                    continue;
                }

                jobsLink.Add(new Job
                {
                    Title = JobsHttp.CleanText(title),
                    Department = "",
                    City = "",
                    Company = CompanyName,
                    Link = link,
                    DatePublished = null,
                    WorkingType = ""
                });
            }

            return jobsLink;
        }

        public string CompanyName => "Sygnity";
    }
}
