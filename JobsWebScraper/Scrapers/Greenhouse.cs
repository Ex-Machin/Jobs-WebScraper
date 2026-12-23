using System.Text.Json;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company that recruits through Greenhouse, read from its public job board API.
    /// <c>board</c> is the company's Greenhouse name, as in https://boards-api.greenhouse.io/v1/boards/{board}/jobs.
    /// Pass a country to keep only the jobs whose location names it.
    /// </summary>
    class Greenhouse(string companyName, string board, string? country = null) : IScraper
    {
        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            using var response = JsonDocument.Parse(await JobsHttp.Client.GetStringAsync($"https://boards-api.greenhouse.io/v1/boards/{board}/jobs"));

            foreach (var job in response.RootElement.GetProperty("jobs").EnumerateArray())
            {
                string location = job.GetProperty("location").GetProperty("name").GetString() ?? "";

                if (country is not null && !location.Contains(country, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                jobsLink.Add(new Job
                {
                    Title = job.GetProperty("title").GetString() ?? "",
                    Department = "",
                    City = location,
                    Company = CompanyName,
                    Link = job.GetProperty("absolute_url").GetString() ?? "",
                    DatePublished = job.TryGetProperty("first_published", out var published) && published.TryGetDateTime(out var date) ? date : null,
                    WorkingType = "",
                });
            }

            return jobsLink;
        }
    }
}
