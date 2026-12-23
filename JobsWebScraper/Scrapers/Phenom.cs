using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company whose career site runs on Phenom, for example https://jobs.bechtel.com/us/en.
    /// The page carries the site's settings; with them the site's own search returns the jobs in a country,
    /// given by its English name, such as "Poland".
    /// </summary>
    class Phenom(string companyName, string country = "Poland") : IScraper
    {
        private const int PageSize = 50;

        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var site = new Uri(url);
            string page = await JobsHttp.Client.GetStringAsync(site);
            string Setting(string name) => Regex.Match(page, $@"""{name}""\s*:\s*""([^""]+)""").Groups[1].Value;

            string refNum = Setting("refNum");
            if (refNum.Length == 0)
            {
                throw new InvalidOperationException("The page has no Phenom settings");
            }

            // job pages sit under the site's country and language, e.g. /us/en/job/123
            string[] segments = site.AbsolutePath.Trim('/').Split('/');
            string root = segments.Length >= 2 ? $"{site.Scheme}://{site.Host}/{segments[0]}/{segments[1]}" : $"{site.Scheme}://{site.Host}";
            int total = 0;
            var seen = new HashSet<string>();

            do
            {
                var response = await JobsHttp.Client.PostAsJsonAsync($"{site.Scheme}://{site.Host}/widgets", new
                {
                    lang = Setting("locale"),
                    deviceType = "desktop",
                    country = Setting("country"),
                    pageName = "search-results",
                    ddoKey = "refineSearch",
                    from = seen.Count,
                    size = PageSize,
                    jobs = true,
                    counts = true,
                    all_fields = new[] { "country" },
                    clearAll = false,
                    jdsource = "facets",
                    siteType = "external",
                    keywords = "",
                    global = true,
                    selected_fields = new Dictionary<string, string[]> { ["country"] = [country] },
                    refNum,
                });
                response.EnsureSuccessStatusCode();

                using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var search = result.RootElement.GetProperty("refineSearch");
                total = search.TryGetProperty("totalHits", out var hits) && hits.TryGetInt32(out int count) ? count : 0;
                var jobs = search.GetProperty("data").GetProperty("jobs").EnumerateArray().ToList();
                int before = seen.Count;

                foreach (var job in jobs)
                {
                    string id = Text(job, "jobId");
                    if (!seen.Add(id))
                    {
                        continue;
                    }

                    jobsLink.Add(new Job
                    {
                        Title = Text(job, "title"),
                        Department = Text(job, "category") is { Length: > 0 } category ? category : Text(job, "department"),
                        City = Text(job, "city"),
                        Company = CompanyName,
                        Link = $"{root}/job/{id}",
                        DatePublished = DateTime.TryParse(Text(job, "postedDate"), out var date) ? date : null,
                        WorkingType = "",
                    });
                }

                if (seen.Count == before)
                {
                    break;
                }
            }
            while (seen.Count < total);

            if (seen.Count < total)
            {
                throw new InvalidOperationException($"Found only {seen.Count} of {total} jobs");
            }

            return jobsLink;
        }

        private static string Text(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";
    }
}
