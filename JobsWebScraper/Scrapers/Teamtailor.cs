using System.Globalization;
using System.Xml.Linq;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company whose career site runs on Teamtailor, for example https://careers.abax.com/.
    /// Every Teamtailor site publishes its open jobs at /jobs.rss. Pass a country, such as "Poland",
    /// to keep only the jobs there.
    /// </summary>
    class Teamtailor(string companyName, string? country = null) : IScraper
    {

        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            string feed = await JobsHttp.Client.GetStringAsync(new Uri(new Uri(url), "/jobs.rss"));

            foreach (var item in XDocument.Parse(feed).Descendants("item"))
            {
                var locations = item.Descendants().Where(e => e.Name.LocalName == "location").ToList();
                string Field(XElement element, string name) => element.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim() ?? "";

                if (country is not null && !locations.Any(l => Field(l, "country").Equals(country, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                jobsLink.Add(new Job
                {
                    Title = Field(item, "title"),
                    Department = Field(item, "department"),
                    City = string.Join(", ", locations.Select(l => Field(l, "city")).Where(c => c.Length > 0).Distinct()),
                    Company = CompanyName,
                    Link = Field(item, "link"),
                    DatePublished = DateTime.TryParse(Field(item, "pubDate"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null,
                    WorkingType = Field(item, "remoteStatus"),
                });
            }

            return jobsLink;
        }
    }
}
