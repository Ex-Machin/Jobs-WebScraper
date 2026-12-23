using System.Globalization;
using System.Text.Json;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Amazon's jobs near a place, read from the search behind https://www.amazon.jobs.
    /// The place is written as Amazon's search box takes it, for example "Gdansk, Poland",
    /// with the country's three-letter code, such as "POL".
    /// </summary>
    class Amazon(string place = "Gdansk, Poland", string countryCode = "POL") : IScraper
    {
        private const int PageSize = 100; // the most the search returns at once
        private const int MaxJobs = 2000;

        public string CompanyName => "Amazon";
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            for (int offset = 0; offset < MaxJobs; offset += PageSize)
            {
                string search = "https://www.amazon.jobs/en/search.json"
                    + $"?loc_query={Uri.EscapeDataString(place)}&country={countryCode}"
                    + $"&result_limit={PageSize}&offset={offset}&sort=recent";
                using var response = JsonDocument.Parse(await JobsHttp.Client.GetStringAsync(search));
                var jobs = response.RootElement.GetProperty("jobs");

                foreach (var job in jobs.EnumerateArray())
                {
                    jobsLink.Add(new Job
                    {
                        Title = Text(job, "title"),
                        Department = Text(job, "job_category"),
                        City = Text(job, "city"),
                        Company = CompanyName,
                        Link = "https://www.amazon.jobs" + Text(job, "job_path"),
                        // "December 23, 2026"
                        DatePublished = DateTime.TryParse(Text(job, "posted_date"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null,
                        WorkingType = Text(job, "city") == "Virtual" ? "Remote" : "",
                    });
                }

                int hits = response.RootElement.GetProperty("hits").GetInt32();
                if (jobs.GetArrayLength() < PageSize || offset + PageSize >= hits)
                {
                    break;
                }
            }

            return jobsLink;
        }

        private static string Text(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";
    }
}
