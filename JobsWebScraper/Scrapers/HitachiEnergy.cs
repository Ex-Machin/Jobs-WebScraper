using System.Text.Json;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Hitachi Energy's jobs in Poland. The page https://www.hitachienergy.com/pl/pl/careers/open-jobs loads
    /// its list from a JSON address beside it, 20 jobs at a time, which can be filtered by country.
    /// </summary>
    class HitachiEnergy : IScraper
    {
        private const string List = "https://www.hitachienergy.com/pl/pl/careers/open-jobs/_jcr_content/root/container/content_1/content/grid_0/joblist.listsearchresults.json";
        private const int MaxJobs = 2000;

        public string CompanyName => "Hitachi Energy";
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var seen = new HashSet<string>();

            while (jobsLink.Count < MaxJobs)
            {
                int offset = seen.Count;
                using var response = JsonDocument.Parse(await JobsHttp.Client.GetStringAsync(
                    $"{List}?location=Poland&offset={offset}&calculatedOffset={offset}"));
                var items = response.RootElement.GetProperty("items");
                int before = seen.Count;

                foreach (var item in items.EnumerateArray())
                {
                    string link = Text(item, "url");
                    if (!seen.Add(link))
                    {
                        continue;
                    }

                    jobsLink.Add(new Job
                    {
                        Title = Text(item, "title"),
                        Department = Text(item, "jobFunction"),
                        City = PolishCities(Text(item, "location") is { Length: > 0 } location ? location : Text(item, "primaryLocation")),
                        Company = CompanyName,
                        Link = link,
                        DatePublished = item.TryGetProperty("publicationDate", out var date) && date.TryGetDateTime(out var published) ? published : null,
                        // "On-Site", "Hybrid" or "Remote"
                        WorkingType = Text(item, "remoteType"),
                    });
                }

                bool more = response.RootElement.TryGetProperty("loadMore", out var loadMore) && loadMore.ValueKind == JsonValueKind.True;
                if (!more || seen.Count == before || seen.Count >= response.RootElement.GetProperty("totalNumber").GetInt32())
                {
                    break;
                }
            }

            return jobsLink;
        }

        /// <summary>
        /// "Kraków, Lesser Poland, Poland;\nVaesteras, Vastmanland County, Sweden" -> "Kraków": a job can be offered
        /// in several countries, and only the Polish places matter here.
        /// </summary>
        private static string PolishCities(string locations)
        {
            var cities = locations.Split([';', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Where(place => place.Contains("Poland", StringComparison.OrdinalIgnoreCase))
                .Select(place => place.Split(',')[0].Trim())
                .Distinct()
                .ToList();

            return cities.Count > 0 ? string.Join(", ", cities) : locations;
        }

        private static string Text(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";
    }
}
