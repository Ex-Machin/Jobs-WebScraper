using System.Globalization;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company whose career site runs on SAP SuccessFactors, read without a browser.
    /// The url is the site's search page, for example https://careers.kemira.com/search/?q=&amp;locationsearch=Poland
    /// Sites show results either as a table or as tiles; both are read.
    /// </summary>
    class SuccessFactors(string companyName) : IScraper
    {
        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var site = new Uri(url);
            int total = int.MaxValue;
            var seen = new HashSet<string>();

            while (jobsLink.Count < total)
            {
                var page = await JobsHttp.GetHtmlAsync($"{url}&startrow={jobsLink.Count}");

                // "Results 1 – 25 of 40", or in the site's language, such as "… od 1 do 20 z 242"
                var label = page.DocumentNode.SelectSingleNode("//span[@class='paginationLabel' or @id='tile-search-results-label']");
                var count = Regex.Match(JobsHttp.CleanText(label), @"([\d.,\s]*\d)\s*$");
                total = count.Success ? int.Parse(Regex.Replace(count.Groups[1].Value, @"\D", ""), CultureInfo.InvariantCulture) : 0;

                var rows = page.DocumentNode.SelectNodes("//tr[contains(@class, 'data-row')] | //li[contains(@class, 'job-tile')]");
                if (rows == null)
                {
                    break;
                }

                int before = jobsLink.Count;

                foreach (var row in rows)
                {
                    var title = row.SelectSingleNode(".//a[contains(@class, 'jobTitle-link')]");
                    string link = new Uri(site, HtmlEntity.DeEntitize(title?.GetAttributeValue("href", "") ?? "")).ToString();

                    if (title is null || !seen.Add(link))
                    {
                        continue;
                    }

                    // each row also holds a copy for phones, so read the desktop columns
                    var location = row.SelectSingleNode(".//td[contains(@class, 'colLocation')] | .//div[contains(@id, '-desktop-section-city-value') or contains(@id, '-desktop-section-location-value')]");
                    var facility = row.SelectSingleNode(".//td[contains(@class, 'colFacility')] | .//div[contains(@id, '-desktop-section-department-value')]");
                    var date = row.SelectSingleNode(".//span[contains(@class, 'jobDate')] | .//div[contains(@id, '-desktop-section-date-value')]");

                    jobsLink.Add(new Job
                    {
                        Title = JobsHttp.CleanText(title),
                        Department = JobsHttp.CleanText(facility),
                        City = JobsHttp.CleanText(location),
                        Company = CompanyName,
                        Link = link,
                        DatePublished = DateTime.TryParseExact(JobsHttp.CleanText(date), "d MMM yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var published) ? published : null,
                        WorkingType = ""
                    });
                }

                if (jobsLink.Count == before)
                {
                    break;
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
