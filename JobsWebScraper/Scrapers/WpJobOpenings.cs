using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any WordPress site that lists jobs with the "WP Job Openings" plugin, for example https://ars-traffic.com/careers/
    /// </summary>
    class WpJobOpenings(string companyName) : IScraper
    {
        public string CompanyName => companyName;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var page = await JobsHttp.GetHtmlAsync(url);

            foreach (var item in page.DocumentNode.SelectNodes("//div[contains(@class, 'awsm-job-listing-item')]") ?? Enumerable.Empty<HtmlAgilityPack.HtmlNode>())
            {
                var link = item.SelectSingleNode(".//a[contains(@class, 'awsm-job-item')]");

                jobsLink.Add(new Job
                {
                    Title = JobsHttp.CleanText(item.SelectSingleNode(".//*[contains(@class, 'awsm-job-post-title')]")),
                    Department = JobsHttp.CleanText(item.SelectSingleNode(".//div[contains(@class, 'awsm-job-specification-job-category')]")),
                    City = JobsHttp.CleanText(item.SelectSingleNode(".//div[contains(@class, 'awsm-job-specification-job-location')]")),
                    Company = CompanyName,
                    Link = link?.GetAttributeValue("href", "") ?? "",
                    DatePublished = null,
                    WorkingType = JobsHttp.CleanText(item.SelectSingleNode(".//div[contains(@class, 'awsm-job-specification-job-type')]"))
                });
            }

            return jobsLink;
        }
    }
}
