using System.Text.Json;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company that recruits through BambooHR, for example https://bluestonepim.bamboohr.com/careers.
    /// The site lists its openings at /careers/list. Pass a country, such as "Poland", to keep only the jobs there.
    /// </summary>
    class BambooHr(string companyName, string? country = null) : IScraper
    {
        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var site = new Uri(url);
            using var response = JsonDocument.Parse(await JobsHttp.Client.GetStringAsync(new Uri(site, "/careers/list")));

            foreach (var job in response.RootElement.GetProperty("result").EnumerateArray())
            {
                // the place is either free text (city and "state", which often holds the country) or a structured address
                var location = job.GetProperty("location");
                var address = job.TryGetProperty("atsLocation", out var ats) ? ats : default;
                string city = Text(location, "city") is { Length: > 0 } c ? c : Text(address, "city");
                string[] region = [Text(location, "state"), Text(address, "country"), Text(address, "state")];

                if (country is not null && !region.Any(r => r.Equals(country, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                jobsLink.Add(new Job
                {
                    Title = Text(job, "jobOpeningName"),
                    Department = Text(job, "departmentLabel"),
                    City = city,
                    Company = CompanyName,
                    Link = new Uri(site, $"/careers/{Text(job, "id")}").ToString(),
                    DatePublished = null,
                    WorkingType = "",
                });
            }

            return jobsLink;
        }

        private static string Text(JsonElement element, string name)
            => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()!.Trim()
                : "";
    }
}
