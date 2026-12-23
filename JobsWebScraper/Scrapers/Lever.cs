using System.Text.Json;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company whose jobs are on Lever, for example https://jobs.lever.co/pibenchmark.
    /// Reads Lever's public postings API and keeps the offers in Poland.
    /// </summary>
    class Lever(string companyName) : IScraper
    {
        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            string site = new Uri(url).AbsolutePath.Trim('/').Split('/')[0];
            using var postings = JsonDocument.Parse(await JobsHttp.Client.GetStringAsync($"https://api.lever.co/v0/postings/{site}?mode=json"));

            foreach (var posting in postings.RootElement.EnumerateArray().Where(p => Text(p, "country") == "PL"))
            {
                var categories = posting.GetProperty("categories");

                jobsLink.Add(new Job
                {
                    Title = Text(posting, "text"),
                    Department = Text(categories, "team"),
                    City = Text(categories, "location"),
                    Company = CompanyName,
                    Link = Text(posting, "hostedUrl"),
                    DatePublished = posting.TryGetProperty("createdAt", out var created)
                        ? DateTimeOffset.FromUnixTimeMilliseconds(created.GetInt64()).UtcDateTime
                        : null,
                    WorkingType = Text(posting, "workplaceType"),
                });
            }

            return jobsLink;
        }

        private static string Text(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
    }
}
