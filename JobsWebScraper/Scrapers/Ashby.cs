using System.Text.Json;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company that recruits through Ashby, for example https://jobs.ashbyhq.com/telus-digital,
    /// read from Ashby's public job board API. Pass a country, such as "Poland", to keep only the jobs there.
    /// </summary>
    class Ashby(string companyName, string? country = null) : IScraper
    {
        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            string board = new Uri(url).AbsolutePath.Trim('/').Split('/')[0];
            using var response = JsonDocument.Parse(await JobsHttp.Client.GetStringAsync($"https://api.ashbyhq.com/posting-api/job-board/{board}"));

            foreach (var job in response.RootElement.GetProperty("jobs").EnumerateArray())
            {
                if (job.TryGetProperty("isListed", out var listed) && listed.ValueKind == JsonValueKind.False)
                {
                    continue;
                }

                // a job can be in several places; keep it if any of them is in the country
                var countries = new[] { job }
                    .Concat(job.TryGetProperty("secondaryLocations", out var others) && others.ValueKind == JsonValueKind.Array ? others.EnumerateArray() : [])
                    .Select(place => place.TryGetProperty("address", out var address) && address.TryGetProperty("postalAddress", out var postal)
                        ? Text(postal, "addressCountry")
                        : "");

                if (country is not null && !countries.Any(c => c.Equals(country, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                jobsLink.Add(new Job
                {
                    Title = Text(job, "title"),
                    Department = Text(job, "department"),
                    City = Text(job, "location"),
                    Company = CompanyName,
                    Link = Text(job, "jobUrl"),
                    DatePublished = DateTime.TryParse(Text(job, "publishedAt"), out var date) ? date : null,
                    WorkingType = Text(job, "workplaceType"),
                });
            }

            return jobsLink;
        }

        private static string Text(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";
    }
}
