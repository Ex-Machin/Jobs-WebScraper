using System.Text.Json;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// EPAM's jobs in Poland, from the search behind https://careers.epam.com/en/jobs/poland.
    /// The page itself holds only the first ten; the search returns the rest, 50 at a time.
    /// </summary>
    class Epam : IScraper
    {
        private const string Search = "https://careers.epam.com/api/jobs/v2/search/careers-i18n";
        private const string PolandId = "4060741400006011393"; // EPAM's own id for the country
        private const int PageSize = 50; // the most the search returns at once
        private const int MaxJobs = 2000;

        public string CompanyName => "EPAM";
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            for (int from = 0; from < MaxJobs; from += PageSize)
            {
                using var response = JsonDocument.Parse(await JobsHttp.Client.GetStringAsync(
                    $"{Search}?lang=en&facets=country={PolandId}&sortBy=created_at;relocation=asc&size={PageSize}&from={from}"));
                var data = response.RootElement.GetProperty("data");
                var jobs = data.GetProperty("jobs");

                foreach (var job in jobs.EnumerateArray())
                {
                    jobsLink.Add(new Job
                    {
                        Title = Text(job, "name"),
                        Department = Text(job, "primary_skill"),
                        City = PolishCities(job),
                        Company = CompanyName,
                        Link = "https://careers.epam.com" + Text(job.GetProperty("seo"), "url"),
                        DatePublished = job.TryGetProperty("created_at", out var date) && date.TryGetDateTime(out var created) ? created : null,
                        // "Remote", "Hybrid" or "Office"
                        WorkingType = Text(job, "vacancy_type"),
                    });
                }

                if (jobs.GetArrayLength() < PageSize || from + PageSize >= data.GetProperty("total").GetInt32())
                {
                    break;
                }
            }

            return jobsLink;
        }

        /// <summary>The job's cities in Poland, or "Poland" for a job open anywhere in the country.</summary>
        private static string PolishCities(JsonElement job)
        {
            if (!job.TryGetProperty("city", out var cities) || cities.ValueKind != JsonValueKind.Array)
            {
                return "Poland";
            }

            var names = cities.EnumerateArray()
                .Where(city => city.TryGetProperty("country", out var country) && Text(country, "id") == PolandId)
                .Select(city => Text(city, "name"))
                .Where(name => name.Length > 0)
                .ToList();

            return names.Count > 0 ? string.Join(", ", names) : "Poland";
        }

        private static string Text(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";
    }
}
