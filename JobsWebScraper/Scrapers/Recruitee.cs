using System.Text.Json;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company whose career site runs on Recruitee, for example https://emploi.armatis.com/.
    /// Every Recruitee site lists its offers at /api/offers/. Pass a two-letter country code,
    /// such as "PL", to keep only the offers there.
    /// </summary>
    class Recruitee(string companyName, string? countryCode = null) : IScraper
    {
        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            using var response = JsonDocument.Parse(await JobsHttp.Client.GetStringAsync(new Uri(new Uri(url), "/api/offers/")));

            foreach (var offer in response.RootElement.GetProperty("offers").EnumerateArray())
            {
                if (countryCode is not null && !string.Equals(Text(offer, "country_code"), countryCode, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                jobsLink.Add(new Job
                {
                    Title = Text(offer, "title"),
                    Department = Text(offer, "department"),
                    City = Text(offer, "city"),
                    Company = CompanyName,
                    Link = Text(offer, "careers_url"),
                    // "2026-12-22 15:53:56 UTC"
                    DatePublished = DateTime.TryParse(Text(offer, "published_at").Replace(" UTC", "Z"), out var date) ? date : null,
                    WorkingType = offer.TryGetProperty("remote", out var remote) && remote.ValueKind == JsonValueKind.True ? "Remote"
                        : offer.TryGetProperty("hybrid", out var hybrid) && hybrid.ValueKind == JsonValueKind.True ? "Hybrid"
                        : "",
                });
            }

            return jobsLink;
        }

        private static string Text(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";
    }
}
