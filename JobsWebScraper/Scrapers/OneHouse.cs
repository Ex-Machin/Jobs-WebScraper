using HtmlAgilityPack;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>Reads the offers on https://one-house.pl/kariera-w-oh/</summary>
    class OneHouse : IScraper
    {
        public string CompanyName => "One House";
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var page = await JobsHttp.GetHtmlAsync(url);

            foreach (var title in page.DocumentNode.SelectNodes("//div[contains(@class, 'job-el')]//div[@class='title']//a") ?? Enumerable.Empty<HtmlNode>())
            {
                jobsLink.Add(new Job
                {
                    Title = JobsHttp.CleanText(title),
                    Department = "",
                    City = "",
                    Company = CompanyName,
                    Link = title.GetAttributeValue("href", ""),
                    DatePublished = null,
                    WorkingType = "",
                });
            }

            return jobsLink;
        }
    }
}
