using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company whose career site runs on Radancy (TalentBrew), read page by page without a browser.
    /// The url is a search page already filtered to Poland, for example
    /// https://careers.ing.com/en/search-jobs/Poland/3121/2/798544/52/19/50/2
    /// </summary>
    class Radancy(string companyName) : IScraper
    {
        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var site = new Uri(url);
            var seen = new HashSet<string>();
            int pages = 1;

            for (int pageNumber = 1; pageNumber <= pages; pageNumber++)
            {
                var page = await JobsHttp.GetHtmlAsync($"{url}?p={pageNumber}");
                var list = page.DocumentNode.SelectSingleNode("//section[@id='search-results']")
                    ?? throw new InvalidOperationException("The search results were not found on the page");
                pages = list.GetAttributeValue("data-total-pages", 1);

                foreach (var link in list.SelectNodes(".//a[contains(@href, '/job/')]") ?? Enumerable.Empty<HtmlAgilityPack.HtmlNode>())
                {
                    string href = new Uri(site, link.GetAttributeValue("href", "")).ToString();
                    var title = link.SelectSingleNode(".//h2|.//h3");

                    // a job can be linked twice, once from its title and once from a button
                    if (title == null || !seen.Add(href))
                    {
                        continue;
                    }

                    jobsLink.Add(new Job
                    {
                        Title = JobsHttp.CleanText(title),
                        Department = "",
                        // the location sits next to the link, not inside it
                        City = JobsHttp.CleanText(link.ParentNode?.SelectSingleNode(".//span[contains(@class, 'job-location')]")),
                        Company = CompanyName,
                        Link = href,
                        DatePublished = null,
                        WorkingType = ""
                    });
                }
            }

            return jobsLink;
        }
    }
}
