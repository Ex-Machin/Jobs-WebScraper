using System.Globalization;
using System.Text.RegularExpressions;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company whose career site runs on SAP SuccessFactors, read without a browser.
    /// The url is the site's search page, for example https://careers.kemira.com/search/?q=&amp;locationsearch=Poland
    /// </summary>
    class SuccessFactors(string companyName) : IScraper
    {
        public string CompanyName => companyName;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var site = new Uri(url);
            int total = int.MaxValue;

            while (jobsLink.Count < total)
            {
                var page = await JobsHttp.GetHtmlAsync($"{url}&startrow={jobsLink.Count}");

                // "Results 1 – 25 of 40"
                var label = page.DocumentNode.SelectSingleNode("//span[@class='paginationLabel']");
                var count = Regex.Match(JobsHttp.CleanText(label), @"of\s+([\d,]+)");
                total = count.Success ? int.Parse(count.Groups[1].Value, NumberStyles.AllowThousands, CultureInfo.InvariantCulture) : 0;

                var rows = page.DocumentNode.SelectNodes("//tr[contains(@class, 'data-row')]");
                if (rows == null)
                {
                    break;
                }

                foreach (var row in rows)
                {
                    var title = row.SelectSingleNode(".//a[contains(@class, 'jobTitle-link')]");
                    // each row also holds a copy for phones, so read the table columns
                    var location = row.SelectSingleNode(".//td[contains(@class, 'colLocation')]");
                    var facility = row.SelectSingleNode(".//td[contains(@class, 'colFacility')]");
                    var date = row.SelectSingleNode(".//span[contains(@class, 'jobDate')]");

                    jobsLink.Add(new Job
                    {
                        Title = JobsHttp.CleanText(title),
                        Department = JobsHttp.CleanText(facility),
                        City = JobsHttp.CleanText(location),
                        Company = CompanyName,
                        Link = new Uri(site, title.GetAttributeValue("href", "")).ToString(),
                        DatePublished = DateTime.TryParseExact(JobsHttp.CleanText(date), "d MMM yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var published) ? published : null,
                        WorkingType = ""
                    });
                }
            }

            if (jobsLink.Count < total && total != int.MaxValue)
            {
                throw new InvalidOperationException($"Found only {jobsLink.Count} of {total} jobs");
            }

            return jobsLink;
        }
    }
}
